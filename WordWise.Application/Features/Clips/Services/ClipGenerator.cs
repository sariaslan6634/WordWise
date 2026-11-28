using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using System.Text.RegularExpressions;
using WordWise.Application.Common.Exceptions;
using WordWise.Application.Common.Interfaces;
using WordWise.Application.Features.Clips.Dtos;
using WordWise.Application.Features.Clips.Models;
using WordWise.Domain.Entities;
using WordWise.Domain.Enums;

namespace WordWise.Application.Features.Clips.Services
{
    /// <summary>Altyazı çek → klip seç → kalite kontrol et → kaydet akışı (aday videodan veya doğrudan YouTube bağlantısından).</summary>
    public class ClipGenerator(
        IWordWiseDbContext _context,
        ICaptionService _captionService,
        IVideoDetailsService _detailsService,
        ILogger<ClipGenerator>? _logger = null)
    {
        private static readonly Regex IdRegex = new(@"^[A-Za-z0-9_-]{11}$", RegexOptions.Compiled);
        private static readonly Regex UrlIdRegex = new(
            @"(?:v=|youtu\.be/|/shorts/|/embed/|/live/)([A-Za-z0-9_-]{11})", RegexOptions.Compiled);

        /// <summary>YouTube bağlantısından veya düz kimlikten 11 karakterlik video kimliğini çıkarır. Bulamazsa null.</summary>
        public static string? ExtractYoutubeId(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;
            var trimmed = input.Trim();
            if (IdRegex.IsMatch(trimmed)) return trimmed;
            var match = UrlIdRegex.Match(trimmed);
            return match.Success ? match.Groups[1].Value : null;
        }

        private static string? Truncate(string? value, int max)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            value = value.Trim();
            return value.Length > max ? value[..max] : value;
        }

        private void ThrowIfNotEnglish(LanguageVerdict verdict, string youtubeId)
        {
            if (verdict.IsEnglish) return;
            _logger?.LogInformation("[Klip] {VideoId}: İngilizce konuşma yok, atlandı. {Reason}", youtubeId, verdict.Reason);
            throw new BusinessException($"Video atlandı: {verdict.Reason}");
        }

        public async Task<List<VideoClipDto>> GenerateAsync(
            string youtubeId, Guid? candidateId, CancellationToken cancellationToken, bool autoPublish = false, bool requireRealTimings = false,
            ClipSelectorOptions? options = null, int? maxVideoSeconds = null)
        {
            const string NoVideoInfo = "Video bilgileri YouTube'dan alınamadı (video silinmiş/gizli olabilir veya API anahtarı hatalı).";

            // Süre sınırı varsa uzun videonun altyazısı indirilmeden önce reddedilir.
            VideoDetails? details = null;
            if (maxVideoSeconds.HasValue)
            {
                details = await _detailsService.GetVideoDetailsAsync(youtubeId, cancellationToken)
                    ?? throw new BusinessException(NoVideoInfo);
                if (details.DurationSeconds > maxVideoSeconds.Value)
                    throw new BusinessException($"Videonun tamamı en fazla {maxVideoSeconds.Value / 60} dakikalık videolar için alınabilir. Daha kısa bir video seç ya da \"Otomatik klip al\" seçeneğini kullan.");
                ThrowIfNotEnglish(LanguageGuard.CheckMetadata(details), youtubeId);
            }

            var track = await _captionService.GetCaptionsAsync(youtubeId, cancellationToken);
            if (track is null || track.Lines.Count == 0)
                throw new BusinessException("Bu video için İngilizce altyazı bulunamadı (videoda altyazı olmayabilir veya YouTube altyazıyı vermedi; API günlüklerine bakın).");

            details ??= await _detailsService.GetVideoDetailsAsync(youtubeId, cancellationToken)
                ?? throw new BusinessException(NoVideoInfo);

            // Altyazı İngilizce olsa bile konuşma Filipince/İspanyolca vb. olabilir (çeviri altyazılı videolar); o videolardan klip üretilmez.
            ThrowIfNotEnglish(LanguageGuard.Check(details, track), youtubeId);

            var stats = new ClipSelectionStats();
            var picked = ClipSelector.Select(track.Lines, options, details.DurationSeconds, track.TimedWords, stats);

            // Aynı videodan yayınlanmamış önceki üretimleri sil (yeniden üretimde kopya birikmesin).
            // Yayınlanmış klipler korunur; aynı cümle tekrar eklenmez.
            var previous = await _context.VideoClips
                .Where(x => x.YoutubeId == youtubeId)
                .ToListAsync(cancellationToken);
            foreach (var old in previous.Where(x => !x.IsPublished)) old.IsDeleted = true;
            var burnedIn = previous.Any(x => x.HasBurnedInCaptions); // admin daha önce işaretlediyse yeni üretimde de korunur
            var publishedKeys = previous.Where(x => x.IsPublished)
                .Select(x => ClipSelector.Normalize(x.Text)).ToHashSet();

            var created = new List<VideoClip>();
            foreach (var clip in picked)
            {
                if (publishedKeys.Contains(ClipSelector.Normalize(clip.Text))) continue;
                var qc = ClipQualityChecker.Check(clip, details, track);
                var entity = new VideoClip
                {
                    VideoCandidateId = candidateId,
                    YoutubeId = youtubeId,
                    SourceTitle = details.Title.Length > 500 ? details.Title[..500] : details.Title,
                    SourceChannel = Truncate(details.ChannelTitle, 200),
                    StartSec = clip.Start,
                    EndSec = clip.End,
                    Text = clip.Text,
                    WordTimingsJson = JsonSerializer.Serialize(clip.Words, VideoClipMapper.JsonOptions),
                    IsAutoCaption = track.IsAutoGenerated,
                    QcStatus = qc.Passed ? ClipQcStatus.Passed : ClipQcStatus.Failed,
                    // Kelime zamanları tahmin edilen klipler kayabildiği için (istenirse) otomatik yayınlanmaz; admin onayı bekler.
                    IsPublished = autoPublish && qc.Passed && (!requireRealTimings || clip.TimingsReal),
                    HasBurnedInCaptions = burnedIn,
                    LanguageCheckedAt = DateTime.UtcNow, // üretimde LanguageGuard'dan geçti (ASR dili dahil)
                    QcReasons = qc.Reasons.Count > 0 ? string.Join("\n", qc.Reasons) : null,
                    QcWarnings = qc.Warnings.Count > 0 ? string.Join("\n", qc.Warnings) : null,
                };
                created.Add(entity);
                await _context.VideoClips.AddAsync(entity, cancellationToken);
            }

            await _context.SaveChangesAsync(cancellationToken);

            // Teşhis: neden bazı cümlelerin atlandığı günlükte görülebilsin.
            if (_logger is not null)
            {
                var failed = created.Where(c => c.QcStatus != ClipQcStatus.Passed).ToList();
                var topReasons = failed
                    .SelectMany(c => (c.QcReasons ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries))
                    .GroupBy(r => r).OrderByDescending(g => g.Count()).Take(3)
                    .Select(g => $"{g.Count()}× {g.Key}");
                _logger.LogInformation("[Klip] {VideoId}: {Stats}; kalite kontrolü: {Passed} uygun, {Failed} uygun değil. {Reasons}",
                    youtubeId, stats, created.Count - failed.Count, failed.Count, string.Join(" | ", topReasons));
            }

            return created.Select(VideoClipMapper.ToDto).ToList();
        }
    }
}

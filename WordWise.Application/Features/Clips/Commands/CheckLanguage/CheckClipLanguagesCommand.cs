using MediatR;
using Microsoft.EntityFrameworkCore;
using WordWise.Application.Common.Exceptions;
using WordWise.Application.Common.Interfaces;
using WordWise.Application.Features.Clips.Models;
using WordWise.Application.Features.Clips.Services;

namespace WordWise.Application.Features.Clips.Commands.CheckLanguage
{
    public record FlaggedVideoDto(string YoutubeId, string? Title, string Reason, int ClipCount);

    /// <param name="PendingVideos">Henüz dil kontrolünden geçmemiş (reddedilmemiş kliplerin) video sayısı. 0 ise "Kontrol et" butonu pasif olur.</param>
    public record LanguageCheckStatusDto(int PendingVideos, int PendingClips, int TotalVideos);

    public record LanguageCheckResultDto(
        int CheckedVideos, int UnverifiedVideos, int FlaggedVideos, int ClipsDeactivated, int RemainingVideos, List<FlaggedVideoDto> Flagged);

    public record GetLanguageCheckStatusQuery : IRequest<LanguageCheckStatusDto>;

    public class GetLanguageCheckStatusQueryHandler(IWordWiseDbContext _context)
        : IRequestHandler<GetLanguageCheckStatusQuery, LanguageCheckStatusDto>
    {
        public async Task<LanguageCheckStatusDto> Handle(GetLanguageCheckStatusQuery request, CancellationToken cancellationToken)
        {
            var active = _context.VideoClips.Where(c => !c.IsRejected);
            var pendingClips = await active.CountAsync(c => c.LanguageCheckedAt == null, cancellationToken);
            var pendingVideos = await active.Where(c => c.LanguageCheckedAt == null).Select(c => c.YoutubeId).Distinct().CountAsync(cancellationToken);
            var totalVideos = await active.Select(c => c.YoutubeId).Distinct().CountAsync(cancellationToken);
            return new LanguageCheckStatusDto(pendingVideos, pendingClips, totalVideos);
        }
    }

    /// <summary>
    /// "Kontrol et" butonu: dil kontrolünden henüz geçmemiş ilk <see cref="BatchSize"/> videoyu YouTube meta verisi + klip metinleriyle dil bekçisinden geçirir.
    /// İngilizce olmayanların klipleri pasife alınır (IsRejected=true, IsPublished=false). Kontrol edilen her video işaretlenir (LanguageCheckedAt),
    /// bir sonraki tıklamada sıradaki videolar alınır; yeni eklenen klipler işaretsiz olduğu için sonraki taramaya girer.
    /// </summary>
    public record CheckClipLanguagesCommand : IRequest<LanguageCheckResultDto>;

    public class CheckClipLanguagesCommandHandler(IWordWiseDbContext _context, IVideoDetailsService _details)
        : IRequestHandler<CheckClipLanguagesCommand, LanguageCheckResultDto>
    {
        public const int BatchSize = 50;

        public async Task<LanguageCheckResultDto> Handle(CheckClipLanguagesCommand request, CancellationToken cancellationToken)
        {
            var batch = await _context.VideoClips
                .Where(c => !c.IsRejected && c.LanguageCheckedAt == null)
                .Select(c => c.YoutubeId).Distinct().OrderBy(id => id).Take(BatchSize)
                .ToListAsync(cancellationToken);
            if (batch.Count == 0) return new LanguageCheckResultDto(0, 0, 0, 0, 0, new List<FlaggedVideoDto>());

            var clips = await _context.VideoClips
                .Where(c => !c.IsRejected && batch.Contains(c.YoutubeId))
                .ToListAsync(cancellationToken);

            var detailsById = new Dictionary<string, VideoDetails?>();
            foreach (var id in batch)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try { detailsById[id] = await _details.GetSnippetAsync(id, cancellationToken); }
                catch (Exception) { detailsById[id] = null; }
            }

            // Hiçbirine ulaşılamadıysa (kota bitti, ağ yok) hiçbir şeyi "kontrol edildi" diye işaretleme; yoksa tarama boşuna ilerler.
            if (detailsById.Values.All(d => d is null))
                throw new BusinessException("YouTube'a ulaşılamadı (API anahtarı/kotası ya da bağlantı); hiçbir video işaretlenmedi, daha sonra tekrar dene.");

            var now = DateTime.UtcNow;
            var flagged = new List<FlaggedVideoDto>();
            var unverified = 0; var deactivated = 0;
            foreach (var id in batch)
            {
                var videoClips = clips.Where(c => c.YoutubeId == id).ToList();
                foreach (var clip in videoClips) clip.LanguageCheckedAt = now;

                var details = detailsById[id];
                if (details is null) { unverified++; continue; } // silinmiş/gizli video: doğrulanamadı, tekrar tekrar takılmasın diye işaretlendi

                var lines = videoClips.Select(c => new CaptionLine(c.StartSec, Math.Max(0.1, c.EndSec - c.StartSec), c.Text)).ToList();
                var verdict = LanguageGuard.Check(details, new CaptionTrack("en", false, lines));
                if (verdict.IsEnglish) continue;

                flagged.Add(new FlaggedVideoDto(id, details.Title, verdict.Reason ?? "İngilizce değil", videoClips.Count));
                foreach (var clip in videoClips)
                {
                    clip.IsRejected = true;
                    clip.IsPublished = false;
                    deactivated++;
                }
            }

            await _context.SaveChangesAsync(cancellationToken);

            var remaining = await _context.VideoClips
                .Where(c => !c.IsRejected && c.LanguageCheckedAt == null)
                .Select(c => c.YoutubeId).Distinct().CountAsync(cancellationToken);
            return new LanguageCheckResultDto(batch.Count - unverified, unverified, flagged.Count, deactivated, remaining, flagged);
        }
    }
}

using MediatR;
using Microsoft.EntityFrameworkCore;
using WordWise.Application.Common.Interfaces;
using WordWise.Application.Features.Clips.Models;
using WordWise.Application.Features.Clips.Services;

namespace WordWise.Application.Features.Clips.Commands.RecheckLanguage
{
    /// <summary>
    /// Mevcut (reddedilmemiş) kliplerin videolarını dil bekçisinden geçirir: YouTube meta verisi (ses dili, başlık, açıklama) + klip metinleri.
    /// Apply=false ise sadece rapor verir; true ise işaretlenen videoların klipleri pasife alınır (IsRejected=true, IsPublished=false).
    /// Her çağrıda en çok <see cref="MaxTake"/> video taranır; Skip ile sonraki gruba geçilir.
    /// </summary>
    public record RecheckClipLanguagesCommand(int Skip = 0, int Take = 25, bool Apply = false) : IRequest<RecheckLanguageResult>;

    public record FlaggedVideoDto(string YoutubeId, string? Title, string Reason, int ClipCount);

    public record RecheckLanguageResult(int TotalVideos, int Checked, int Skipped, int FlaggedVideos, int ClipsDeactivated, List<FlaggedVideoDto> Flagged);

    public class RecheckClipLanguagesCommandHandler(IWordWiseDbContext _context, IVideoDetailsService _details)
        : IRequestHandler<RecheckClipLanguagesCommand, RecheckLanguageResult>
    {
        public const int MaxTake = 50;

        public async Task<RecheckLanguageResult> Handle(RecheckClipLanguagesCommand request, CancellationToken cancellationToken)
        {
            var take = Math.Clamp(request.Take, 1, MaxTake);
            var skip = Math.Max(0, request.Skip);

            var allIds = await _context.VideoClips
                .Where(c => !c.IsRejected)
                .Select(c => c.YoutubeId).Distinct().OrderBy(id => id)
                .ToListAsync(cancellationToken);

            var batch = allIds.Skip(skip).Take(take).ToList();
            var clips = await _context.VideoClips
                .Where(c => !c.IsRejected && batch.Contains(c.YoutubeId))
                .ToListAsync(cancellationToken);

            var flagged = new List<FlaggedVideoDto>();
            var checkedCount = 0; var skipped = 0; var deactivated = 0;
            foreach (var id in batch)
            {
                cancellationToken.ThrowIfCancellationRequested();
                VideoDetails? details = null;
                try { details = await _details.GetSnippetAsync(id, cancellationToken); }
                catch (Exception) { /* YouTube'a ulaşılamadı: bu video atlanır */ }
                if (details is null) { skipped++; continue; }

                checkedCount++;
                var videoClips = clips.Where(c => c.YoutubeId == id).ToList();
                var lines = videoClips.Select(c => new CaptionLine(c.StartSec, Math.Max(0.1, c.EndSec - c.StartSec), c.Text)).ToList();
                var verdict = LanguageGuard.Check(details, new CaptionTrack("en", false, lines));
                if (verdict.IsEnglish) continue;

                flagged.Add(new FlaggedVideoDto(id, details.Title, verdict.Reason ?? "İngilizce değil", videoClips.Count));
                if (!request.Apply) continue;
                foreach (var clip in videoClips)
                {
                    clip.IsRejected = true;
                    clip.IsPublished = false;
                    deactivated++;
                }
            }

            if (deactivated > 0) await _context.SaveChangesAsync(cancellationToken);
            return new RecheckLanguageResult(allIds.Count, checkedCount, skipped, flagged.Count, deactivated, flagged);
        }
    }
}

using MediatR;
using Microsoft.EntityFrameworkCore;
using WordWise.Application.Common.Interfaces;
using WordWise.Application.Features.Clips.Dtos;
using WordWise.Application.Features.Clips.Services;
using WordWise.Domain.Entities;

namespace WordWise.Application.Features.Clips.Queries.GetClipsByWord
{
    /// <summary>
    /// Bir kelimenin geçtiği YAYINDAKİ klipler (kelimeye ayrıca video bağlamak yerine doğrudan klip cümlelerinden). Kelimenin çekimleri de aranır
    /// (went → go). Farklı videolardan örnekler öne alınır, ortalama uzunlukta cümleler tercih edilir.
    /// </summary>
    public record GetClipsByWordQuery(Guid UserId, string Text, int Count = GetClipsByWordQuery.DefaultCount) : IRequest<List<LearnerClipDto>>
    {
        public const int DefaultCount = 8;
        public const int MaxCount = 20;
    }

    public class GetClipsByWordQueryHandler(IWordWiseDbContext _context) : IRequestHandler<GetClipsByWordQuery, List<LearnerClipDto>>
    {
        /// <summary>Her biçim için veritabanından en çok bu kadar aday cümle alınır (kısa kelimelerde tabloyu baştan sona okumamak için).</summary>
        private const int CandidatesPerForm = 120;
        private const int PreferredWordCount = 9;

        public async Task<List<LearnerClipDto>> Handle(GetClipsByWordQuery request, CancellationToken cancellationToken)
        {
            var forms = WordClipMatcher.FormsOf(request.Text);
            if (forms.Count == 0) return new List<LearnerClipDto>();
            var count = Math.Clamp(request.Count, 1, GetClipsByWordQuery.MaxCount);

            var candidates = new Dictionary<Guid, VideoClip>();
            foreach (var form in forms)
            {
                var found = await _context.VideoClips
                    .Where(c => c.IsPublished && !c.IsRejected && c.Text.ToLower().Contains(form))
                    .OrderBy(c => c.Id)
                    .Take(CandidatesPerForm)
                    .ToListAsync(cancellationToken);
                foreach (var clip in found) candidates.TryAdd(clip.Id, clip);
            }

            var matches = candidates.Values
                .Select(c => (Clip: c, Matched: WordClipMatcher.FindMatch(c.Text, forms)))
                .Where(x => x.Matched is not null)
                .Select(x => (x.Clip, Matched: x.Matched!, Distance: Math.Abs(x.Clip.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length - PreferredWordCount)))
                .ToList();

            // Önce her videodan en uygun bir klip, sonra ikinci klipler... (çeşitlilik için)
            var chosen = matches
                .GroupBy(x => x.Clip.YoutubeId)
                .SelectMany(g => g.OrderBy(x => x.Distance).ThenBy(x => x.Clip.Id).Select((x, rank) => (x, rank)))
                .OrderBy(t => t.rank).ThenBy(t => t.x.Distance).ThenBy(t => t.x.Clip.Id)
                .Take(count)
                .Select(t => t.x)
                .ToList();
            if (chosen.Count == 0) return new List<LearnerClipDto>();

            var ids = chosen.Select(x => x.Clip.Id).ToList();
            var saved = (await _context.UserClips
                .Where(u => u.UserId == request.UserId && ids.Contains(u.ClipId))
                .Select(u => u.ClipId).ToListAsync(cancellationToken)).ToHashSet();

            return chosen.Select(x =>
            {
                var dto = LearnerClipMapper.ToDto(x.Clip, saved.Contains(x.Clip.Id));
                // Konuşmacı etiketi temizlenmiş metinde geçen yazılışı bul (etiket kelimeyi içeriyorsa null olabilir).
                dto.MatchedWord = WordClipMatcher.FindMatch(dto.Text, WordClipMatcher.FormsOf(request.Text)) ?? x.Matched;
                return dto;
            }).ToList();
        }
    }
}

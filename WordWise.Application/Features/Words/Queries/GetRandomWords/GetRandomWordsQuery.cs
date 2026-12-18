using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using WordWise.Application.Common.Interfaces;
using WordWise.Application.Features.Words.Dtos;

namespace WordWise.Application.Features.Words.Queries.GetRandomWords
{
    /// <summary>Kelime Avı kartı: kelime, anlam (İngilizce + Türkçe karşılıklar), ses ve kaydedilme durumu.</summary>
    public class HuntWordDto
    {
        public Guid WordId { get; set; }
        public string Text { get; set; } = string.Empty;
        public string? Ipa { get; set; }
        public string? PartOfSpeech { get; set; }
        public string? CefrLevel { get; set; }
        public string Definition { get; set; } = string.Empty;
        /// <summary>Türkçe karşılıklar (sevmek, hoşlanmak). Veri yoksa boş: arayüz "Türkçe anlam yok" der.</summary>
        public List<string> Turkish { get; set; } = new();
        public string? Example { get; set; }
        public List<string> AudioAccents { get; set; } = new();
        public bool IsSaved { get; set; }
    }

    /// <summary>
    /// Rastgele kelimeler. Kullanıcının zaten kaydettiği kelimeler gelmez; Türkçe karşılığı olanlar öncelikli seçilir,
    /// yetmezse Türkçesi olmayanlarla tamamlanır.
    /// </summary>
    public record GetRandomWordsQuery(Guid UserId, int Count) : IRequest<List<HuntWordDto>>;

    public class GetRandomWordsQueryHandler(IWordWiseDbContext _context, IWordAudioService _audio)
        : IRequestHandler<GetRandomWordsQuery, List<HuntWordDto>>
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        public async Task<List<HuntWordDto>> Handle(GetRandomWordsQuery request, CancellationToken cancellationToken)
        {
            var count = Math.Clamp(request.Count, 1, 30);

            var saved = await _context.UserWords
                .Where(u => u.UserId == request.UserId)
                .Select(u => u.WordId)
                .ToListAsync(cancellationToken);

            IQueryable<Domain.Entities.Word> pool = _context.Words
                .Where(w => w.IsPublished && !w.IsDeleted && w.Definition != "" && w.Text.Length >= 3 && w.Text.Length <= 14
                            && !w.Text.Contains(" ") && !saved.Contains(w.Id));

            // Türkçe karşılığı olabilecek kelimeler (SensesJson'da "turkish" alanı var); gerçekten dolu olup olmadığı bellekte doğrulanır.
            var withTurkish = await pool
                .Where(w => w.SensesJson != null && w.SensesJson.Contains("turkish"))
                .OrderBy(w => Guid.NewGuid())
                .Take(count * 4)
                .ToListAsync(cancellationToken);

            var chosen = withTurkish.Where(w => TurkishOf(w).Count > 0).Take(count).ToList();

            if (chosen.Count < count)
            {
                var taken = chosen.Select(w => w.Id).ToList();
                var rest = await pool
                    .Where(w => !taken.Contains(w.Id))
                    .OrderBy(w => Guid.NewGuid())
                    .Take(count - chosen.Count)
                    .ToListAsync(cancellationToken);
                chosen.AddRange(rest);
            }

            return chosen
                .OrderBy(_ => Guid.NewGuid())
                .Select(w => new HuntWordDto
                {
                    WordId = w.Id,
                    Text = w.Text,
                    Ipa = w.Ipa,
                    PartOfSpeech = w.PartOfSpeech,
                    CefrLevel = w.CefrLevel?.ToString(),
                    Definition = w.Definition,
                    Turkish = TurkishOf(w),
                    Example = ExampleOf(w),
                    AudioAccents = _audio.GetAccents(w.Text).ToList(),
                    IsSaved = false,
                })
                .ToList();
        }

        private static List<WordSenseGroupDto> Senses(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new List<WordSenseGroupDto>();
            try { return JsonSerializer.Deserialize<List<WordSenseGroupDto>>(json, JsonOptions) ?? new List<WordSenseGroupDto>(); }
            catch (JsonException) { return new List<WordSenseGroupDto>(); }
        }

        /// <summary>Kelimenin türüne uyan grubun Türkçe karşılıkları önce gelir; en fazla 6.</summary>
        public static List<string> TurkishOf(Domain.Entities.Word word) =>
            Senses(word.SensesJson)
                .OrderByDescending(g => string.Equals(g.PartOfSpeech, word.PartOfSpeech, StringComparison.OrdinalIgnoreCase))
                .SelectMany(g => g.Turkish)
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(6)
                .ToList();

        private static string? ExampleOf(Domain.Entities.Word word)
        {
            var fromSenses = Senses(word.SensesJson).SelectMany(g => g.Meanings).Select(m => m.Example).FirstOrDefault(e => !string.IsNullOrWhiteSpace(e));
            if (fromSenses is not null) return fromSenses;
            if (string.IsNullOrWhiteSpace(word.ExampleSentencesJson)) return null;
            try { return JsonSerializer.Deserialize<List<string>>(word.ExampleSentencesJson)?.FirstOrDefault(); }
            catch (JsonException) { return null; }
        }
    }
}

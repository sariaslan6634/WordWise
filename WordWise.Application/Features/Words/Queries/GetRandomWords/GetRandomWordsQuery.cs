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

    public class GetRandomWordsQueryHandler(IWordWiseDbContext _context, IWordAudioService _audio, ICacheService _cache)
        : IRequestHandler<GetRandomWordsQuery, List<HuntWordDto>>
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
        private const string TurkishPoolKey = "wordhunt:pool:turkish";
        private const string OtherPoolKey = "wordhunt:pool:other";
        private static readonly TimeSpan PoolTtl = TimeSpan.FromHours(6);
        /// <summary>SensesJson sıkıştırılmış camelCase yazılır; dolu bir Türkçe karşılık listesi bu kalıpla başlar.</summary>
        private const string TurkishMarker = "\"turkish\":[\"";

        public async Task<List<HuntWordDto>> Handle(GetRandomWordsQuery request, CancellationToken cancellationToken)
        {
            var count = Math.Clamp(request.Count, 1, 30);

            var saved = (await _context.UserWords
                .Where(u => u.UserId == request.UserId)
                .Select(u => u.WordId)
                .ToListAsync(cancellationToken)).ToHashSet();

            // Havuzlar yalnızca kimliklerden oluşur ve önbellekte tutulur: her istekte tabloyu NEWID() ile sıralamak yavaştı.
            var turkishPool = await _cache.GetOrSetAsync(TurkishPoolKey, () => LoadPoolAsync(true, cancellationToken), PoolTtl, cancellationToken) ?? new List<Guid>();
            var ids = Sample(turkishPool, saved, count);

            if (ids.Count < count)
            {
                var otherPool = await _cache.GetOrSetAsync(OtherPoolKey, () => LoadPoolAsync(false, cancellationToken), PoolTtl, cancellationToken) ?? new List<Guid>();
                var exclude = new HashSet<Guid>(saved);
                exclude.UnionWith(ids);
                ids.AddRange(Sample(otherPool, exclude, count - ids.Count));
            }
            if (ids.Count == 0) return new List<HuntWordDto>();

            var words = await _context.Words
                .Where(w => ids.Contains(w.Id) && w.IsPublished)
                .ToListAsync(cancellationToken);

            // Türkçe karşılığı olanlar önce gelir (kendi içlerinde karışık); sonra Türkçesizler.
            var turkishFirst = words
                .Select(w => (Word: w, Turkish: TurkishOf(w)))
                .OrderByDescending(x => x.Turkish.Count > 0)
                .ThenBy(_ => Random.Shared.Next())
                .ToList();

            return turkishFirst
                .Select(x => new HuntWordDto
                {
                    WordId = x.Word.Id,
                    Text = x.Word.Text,
                    Ipa = x.Word.Ipa,
                    PartOfSpeech = x.Word.PartOfSpeech,
                    CefrLevel = x.Word.CefrLevel?.ToString(),
                    Definition = x.Word.Definition,
                    Turkish = x.Turkish,
                    Example = ExampleOf(x.Word),
                    AudioAccents = _audio.GetAccents(x.Word.Text).ToList(),
                    IsSaved = false,
                })
                .ToList();
        }

        private async Task<List<Guid>> LoadPoolAsync(bool turkish, CancellationToken cancellationToken)
        {
            IQueryable<Domain.Entities.Word> pool = _context.Words
                .Where(w => w.IsPublished && !w.IsDeleted && w.Definition != "" && w.Text.Length >= 3 && w.Text.Length <= 14 && !w.Text.Contains(" "));
            pool = turkish
                ? pool.Where(w => w.SensesJson != null && w.SensesJson.Contains(TurkishMarker))
                : pool.Where(w => w.SensesJson == null || !w.SensesJson.Contains(TurkishMarker));
            return await pool.Select(w => w.Id).ToListAsync(cancellationToken);
        }

        /// <summary>Havuzdan, dışlananlar hariç, en fazla n farklı rastgele kimlik.</summary>
        private static List<Guid> Sample(IReadOnlyList<Guid> pool, ISet<Guid> exclude, int n)
        {
            var chosen = new List<Guid>();
            if (pool.Count == 0 || n <= 0) return chosen;

            // Büyük havuzda rastgele indeks çekmek tüm listeyi karıştırmaktan çok daha ucuzdur.
            var picked = new HashSet<Guid>();
            for (var attempt = 0; attempt < n * 30 && chosen.Count < n; attempt++)
            {
                var id = pool[Random.Shared.Next(pool.Count)];
                if (exclude.Contains(id) || !picked.Add(id)) continue;
                chosen.Add(id);
            }
            if (chosen.Count < n)
            {
                // Havuz küçük ya da çoğu dışlanmış: kalanları sırayla tamamla.
                chosen.AddRange(pool.Where(id => !exclude.Contains(id) && !picked.Contains(id)).OrderBy(_ => Random.Shared.Next()).Take(n - chosen.Count));
            }
            return chosen;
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

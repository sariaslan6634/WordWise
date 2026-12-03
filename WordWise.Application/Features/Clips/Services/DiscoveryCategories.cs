namespace WordWise.Application.Features.Clips.Services
{
    /// <param name="Key">Ayarlarda ("AutoDiscovery:Categories") kullanılan sabit anahtar.</param>
    /// <param name="Label">Admin'e gösterilen Türkçe ad.</param>
    /// <param name="VideoDuration">Bu kategori için YouTube süre filtresi (null ise genel ayar). Müzik videoları 4 dakikadan kısa olduğu için "short".</param>
    public record DiscoveryCategory(string Key, string Label, string[] Queries, string? VideoDuration = null);

    public record PlannedQuery(DiscoveryCategory Category, string Query);

    /// <summary>
    /// Video arama ajanının kategorileri: film/dizi, belgesel, YouTube, podcast/konuşma, çizgi film, müzik.
    /// Her çalışmada en az taranmış kategoriler öncelikli seçilir; böylece kategoriler zamanla dengeli dolar.
    /// </summary>
    public static class DiscoveryCategories
    {
        public const string CustomKey = "custom";

        public static readonly DiscoveryCategory[] All =
        {
            new("movies", "Film ve diziler", new[]
            {
                "english movie scene dialogue", "tv show scene english conversation", "sitcom funny scene english",
                "movie clip english subtitles", "drama series scene english dialogue",
            }),
            new("documentary", "Belgeseller", new[]
            {
                "documentary english short clip", "nature documentary english narration",
                "history documentary english clip", "science documentary english explained",
            }),
            new("youtube", "YouTube videoları", new[]
            {
                "english vlog daily life", "youtuber story time english",
                "english speaking practice vlog", "english how to tutorial video",
            }),
            new("podcast", "Podcast ve konuşmalar", new[]
            {
                "english podcast conversation clip", "ted talk short english",
                "english interview short clip", "english motivational speech talk",
            }),
            new("cartoon", "Çizgi filmler", new[]
            {
                "cartoon episode english clip", "animated movie scene english dialogue",
                "kids cartoon english conversation", "animated series scene english",
            }),
            new("music", "Müzik videoları", new[]
            {
                "english song official lyric video", "english acoustic song lyrics video", "english pop song lyrics video",
            }, VideoDuration: "short"),
        };

        /// <summary>Eski kodla uyum için tüm varsayılan sorguların düz listesi.</summary>
        public static IEnumerable<string> AllQueries => All.SelectMany(c => c.Queries);

        /// <summary>
        /// Hangi kategorilerin kullanılacağı: özel sorgu girilmişse yalnızca onlar ("Özel sorgular" kategorisi, eski davranış);
        /// aksi halde açık kategoriler (anahtar listesi boş ya da hiçbiri tanınmıyorsa hepsi).
        /// </summary>
        public static IReadOnlyList<DiscoveryCategory> Resolve(IEnumerable<string>? customQueries, IEnumerable<string>? enabledKeys)
        {
            var custom = (customQueries ?? Enumerable.Empty<string>()).Where(q => !string.IsNullOrWhiteSpace(q)).Select(q => q.Trim()).ToArray();
            if (custom.Length > 0) return new[] { new DiscoveryCategory(CustomKey, "Özel sorgular", custom) };

            var keys = (enabledKeys ?? Enumerable.Empty<string>()).Where(k => !string.IsNullOrWhiteSpace(k)).Select(k => k.Trim()).ToList();
            if (keys.Count == 0) return All;
            var chosen = All.Where(c => keys.Contains(c.Key, StringComparer.OrdinalIgnoreCase)).ToList();
            return chosen.Count == 0 ? All : chosen;
        }

        /// <summary>
        /// Bir çalışmada denenecek sorgular: en az bulunmuş (son kayıtlı videolardaki SearchQuery'ye göre) kategoriden başlayarak,
        /// her kategoriden sırayla rastgele bir sorgu. Aynı sorgu iki kez seçilmez.
        /// </summary>
        public static List<PlannedQuery> Plan(IReadOnlyList<DiscoveryCategory> categories, IEnumerable<string> recentQueries, int count, Random random)
        {
            var recent = recentQueries.Where(q => !string.IsNullOrWhiteSpace(q)).ToList();
            var counts = categories.ToDictionary(c => c.Key, c => recent.Count(q => c.Queries.Contains(q, StringComparer.OrdinalIgnoreCase)));
            var ordered = categories.OrderBy(c => counts[c.Key]).ThenBy(_ => random.Next()).ToList();

            var plan = new List<PlannedQuery>();
            var maxRounds = categories.Count == 0 ? 0 : categories.Max(c => c.Queries.Length);
            for (var round = 0; round < maxRounds && plan.Count < count; round++)
            {
                foreach (var category in ordered)
                {
                    if (plan.Count >= count) break;
                    var unused = category.Queries.Where(q => plan.All(p => !string.Equals(p.Query, q, StringComparison.OrdinalIgnoreCase))).ToList();
                    if (unused.Count > 0) plan.Add(new PlannedQuery(category, unused[random.Next(unused.Count)]));
                }
            }
            return plan;
        }
    }
}

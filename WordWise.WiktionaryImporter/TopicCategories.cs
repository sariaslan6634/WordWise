namespace WordWise.WiktionaryImporter;

/// <summary>Wiktionary konu etiketlerini (biochemistry, law...) İngilizce kategori adlarına (DB'de saklanan sabit anahtarlar) çevirir; Türkçe gösterim frontend/lib/categories.ts'te ve kelimenin kategorisine karar verir.</summary>
public static class TopicCategories
{
    public const string General = "General";

    // Konu → İngilizce kategori (birden çok konu aynı kategoriye gidebilir).
    private static readonly Dictionary<string, string> Labels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["biochemistry"] = "Biochemistry", ["chemistry"] = "Chemistry", ["organic chemistry"] = "Chemistry", ["inorganic chemistry"] = "Chemistry",
        ["medicine"] = "Medicine", ["pathology"] = "Medicine", ["pharmacology"] = "Medicine", ["surgery"] = "Medicine", ["dentistry"] = "Medicine",
        ["immunology"] = "Medicine", ["psychiatry"] = "Medicine", ["oncology"] = "Medicine", ["cardiology"] = "Medicine", ["neurology"] = "Medicine",
        ["epidemiology"] = "Medicine", ["veterinary"] = "Medicine", ["anatomy"] = "Anatomy", ["physiology"] = "Anatomy",
        ["biology"] = "Biology", ["genetics"] = "Biology", ["microbiology"] = "Biology", ["molecular biology"] = "Biology",
        ["cytology"] = "Biology", ["ecology"] = "Biology", ["entomology"] = "Biology", ["mycology"] = "Biology",
        ["botany"] = "Botany", ["zoology"] = "Zoology", ["ornithology"] = "Zoology", ["ichthyology"] = "Zoology",
        ["taxonomy"] = "Biology", ["paleontology"] = "Geology", ["geology"] = "Geology", ["mineralogy"] = "Geology",
        ["petrology"] = "Geology", ["meteorology"] = "Geography", ["geography"] = "Geography", ["oceanography"] = "Geography",
        ["astronomy"] = "Astronomy", ["astrophysics"] = "Astronomy", ["cosmology"] = "Astronomy",
        ["physics"] = "Physics", ["quantum mechanics"] = "Physics", ["mechanics"] = "Physics", ["optics"] = "Physics",
        ["thermodynamics"] = "Physics", ["electromagnetism"] = "Physics", ["nuclear physics"] = "Physics",
        ["mathematics"] = "Mathematics", ["algebra"] = "Mathematics", ["geometry"] = "Mathematics", ["calculus"] = "Mathematics",
        ["statistics"] = "Mathematics", ["topology"] = "Mathematics", ["number theory"] = "Mathematics", ["trigonometry"] = "Mathematics",
        ["computing"] = "Computing", ["computer science"] = "Computing", ["programming"] = "Computing", ["software"] = "Computing",
        ["internet"] = "Computing", ["engineering"] = "Engineering", ["electronics"] = "Engineering", ["electrical engineering"] = "Engineering",
        ["mechanical engineering"] = "Engineering", ["civil engineering"] = "Engineering", ["metallurgy"] = "Engineering",
        ["law"] = "Law", ["legal"] = "Law", ["finance"] = "Economics", ["economics"] = "Economics", ["business"] = "Economics",
        ["accounting"] = "Economics", ["banking"] = "Economics", ["commerce"] = "Economics", ["politics"] = "Politics", ["government"] = "Politics",
        ["military"] = "Military", ["weaponry"] = "Military", ["firearms"] = "Military", ["religion"] = "Religion", ["christianity"] = "Religion",
        ["islam"] = "Religion", ["judaism"] = "Religion", ["buddhism"] = "Religion", ["hinduism"] = "Religion", ["theology"] = "Religion", ["mythology"] = "Mythology",
        ["history"] = "History", ["archaeology"] = "History", ["heraldry"] = "History", ["linguistics"] = "Linguistics", ["grammar"] = "Linguistics",
        ["phonetics"] = "Linguistics", ["philosophy"] = "Philosophy", ["logic"] = "Philosophy", ["psychology"] = "Psychology",
        ["sociology"] = "Sociology", ["anthropology"] = "Sociology", ["music"] = "Music", ["art"] = "Art", ["architecture"] = "Architecture",
        ["literature"] = "Literature", ["poetry"] = "Literature", ["theater"] = "Art", ["theatre"] = "Art", ["film"] = "Art",
        ["photography"] = "Art", ["sports"] = "Sports", ["sport"] = "Sports", ["football"] = "Sports", ["baseball"] = "Sports", ["golf"] = "Sports",
        ["cricket"] = "Sports", ["tennis"] = "Sports", ["boxing"] = "Sports", ["games"] = "Games", ["chess"] = "Games", ["gambling"] = "Games",
        ["cooking"] = "Food", ["food"] = "Food", ["cuisine"] = "Food", ["beverages"] = "Food", ["nautical"] = "Nautical",
        ["sailing"] = "Nautical", ["aviation"] = "Aviation", ["aeronautics"] = "Aviation", ["transport"] = "Transport",
        ["railways"] = "Transport", ["automotive"] = "Transport", ["agriculture"] = "Agriculture", ["horticulture"] = "Agriculture", ["forestry"] = "Agriculture",
        ["textiles"] = "Fashion", ["fashion"] = "Fashion", ["clothing"] = "Fashion", ["jewelry"] = "Fashion", ["construction"] = "Construction",
        ["mining"] = "Mining", ["telecommunications"] = "Telecommunications", ["media"] = "Media", ["journalism"] = "Media",
        ["education"] = "Education",
    };

    public static bool IsKnownTopic(string topic) => Labels.ContainsKey(topic);

    /// <summary>Kategori adı (İngilizce). Bilinmeyen konularda konu adının baş harfi büyütülür.</summary>
    public static string LabelOf(string topic) =>
        Labels.TryGetValue(topic, out var label) ? label : char.ToUpperInvariant(topic[0]) + topic[1..];

    /// <summary>
    /// Kelimenin tüm girdilerinin anlamlarına bakar: anlamların YARISINDAN FAZLASI aynı kategorideki bir konuya aitse o kategori,
    /// değilse "General" (örn. "cell": hem biyoloji hem genel anlamı var → General; "arabanase": tek anlam, biyokimya → Biochemistry).
    /// </summary>
    public static string Decide(IEnumerable<TopicEntry> entries)
    {
        var topics = entries.SelectMany(e => e.SenseTopics).ToList();
        if (topics.Count == 0) return General;

        var top = topics.Where(t => t is not null)
            .GroupBy(t => LabelOf(t!))
            .OrderByDescending(g => g.Count())
            .FirstOrDefault();

        return top is not null && top.Count() * 2 > topics.Count ? top.Key : General;
    }
}

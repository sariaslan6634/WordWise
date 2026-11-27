namespace WordWise.WiktionaryImporter;

/// <summary>Wiktionary konu etiketlerini (biochemistry, law...) Türkçe kategori adlarına çevirir ve kelimenin kategorisine karar verir.</summary>
public static class TopicCategories
{
    public const string General = "Genel";

    // Konu → Türkçe kategori (birden çok konu aynı kategoriye gidebilir).
    private static readonly Dictionary<string, string> Labels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["biochemistry"] = "Biyokimya", ["chemistry"] = "Kimya", ["organic chemistry"] = "Kimya", ["inorganic chemistry"] = "Kimya",
        ["medicine"] = "Tıp", ["pathology"] = "Tıp", ["pharmacology"] = "Tıp", ["surgery"] = "Tıp", ["dentistry"] = "Tıp",
        ["immunology"] = "Tıp", ["psychiatry"] = "Tıp", ["oncology"] = "Tıp", ["cardiology"] = "Tıp", ["neurology"] = "Tıp",
        ["epidemiology"] = "Tıp", ["veterinary"] = "Tıp", ["anatomy"] = "Anatomi", ["physiology"] = "Anatomi",
        ["biology"] = "Biyoloji", ["genetics"] = "Biyoloji", ["microbiology"] = "Biyoloji", ["molecular biology"] = "Biyoloji",
        ["cytology"] = "Biyoloji", ["ecology"] = "Biyoloji", ["entomology"] = "Biyoloji", ["mycology"] = "Biyoloji",
        ["botany"] = "Botanik", ["zoology"] = "Zooloji", ["ornithology"] = "Zooloji", ["ichthyology"] = "Zooloji",
        ["taxonomy"] = "Biyoloji", ["paleontology"] = "Jeoloji", ["geology"] = "Jeoloji", ["mineralogy"] = "Jeoloji",
        ["petrology"] = "Jeoloji", ["meteorology"] = "Coğrafya", ["geography"] = "Coğrafya", ["oceanography"] = "Coğrafya",
        ["astronomy"] = "Astronomi", ["astrophysics"] = "Astronomi", ["cosmology"] = "Astronomi",
        ["physics"] = "Fizik", ["quantum mechanics"] = "Fizik", ["mechanics"] = "Fizik", ["optics"] = "Fizik",
        ["thermodynamics"] = "Fizik", ["electromagnetism"] = "Fizik", ["nuclear physics"] = "Fizik",
        ["mathematics"] = "Matematik", ["algebra"] = "Matematik", ["geometry"] = "Matematik", ["calculus"] = "Matematik",
        ["statistics"] = "Matematik", ["topology"] = "Matematik", ["number theory"] = "Matematik", ["trigonometry"] = "Matematik",
        ["computing"] = "Bilgisayar", ["computer science"] = "Bilgisayar", ["programming"] = "Bilgisayar", ["software"] = "Bilgisayar",
        ["internet"] = "Bilgisayar", ["engineering"] = "Mühendislik", ["electronics"] = "Mühendislik", ["electrical engineering"] = "Mühendislik",
        ["mechanical engineering"] = "Mühendislik", ["civil engineering"] = "Mühendislik", ["metallurgy"] = "Mühendislik",
        ["law"] = "Hukuk", ["legal"] = "Hukuk", ["finance"] = "Ekonomi", ["economics"] = "Ekonomi", ["business"] = "Ekonomi",
        ["accounting"] = "Ekonomi", ["banking"] = "Ekonomi", ["commerce"] = "Ekonomi", ["politics"] = "Siyaset", ["government"] = "Siyaset",
        ["military"] = "Askeri", ["weaponry"] = "Askeri", ["firearms"] = "Askeri", ["religion"] = "Din", ["christianity"] = "Din",
        ["islam"] = "Din", ["judaism"] = "Din", ["buddhism"] = "Din", ["hinduism"] = "Din", ["theology"] = "Din", ["mythology"] = "Mitoloji",
        ["history"] = "Tarih", ["archaeology"] = "Tarih", ["heraldry"] = "Tarih", ["linguistics"] = "Dilbilim", ["grammar"] = "Dilbilim",
        ["phonetics"] = "Dilbilim", ["philosophy"] = "Felsefe", ["logic"] = "Felsefe", ["psychology"] = "Psikoloji",
        ["sociology"] = "Sosyoloji", ["anthropology"] = "Sosyoloji", ["music"] = "Müzik", ["art"] = "Sanat", ["architecture"] = "Mimari",
        ["literature"] = "Edebiyat", ["poetry"] = "Edebiyat", ["theater"] = "Sanat", ["theatre"] = "Sanat", ["film"] = "Sanat",
        ["photography"] = "Sanat", ["sports"] = "Spor", ["sport"] = "Spor", ["football"] = "Spor", ["baseball"] = "Spor", ["golf"] = "Spor",
        ["cricket"] = "Spor", ["tennis"] = "Spor", ["boxing"] = "Spor", ["games"] = "Oyun", ["chess"] = "Oyun", ["gambling"] = "Oyun",
        ["cooking"] = "Yemek", ["food"] = "Yemek", ["cuisine"] = "Yemek", ["beverages"] = "Yemek", ["nautical"] = "Denizcilik",
        ["sailing"] = "Denizcilik", ["aviation"] = "Havacılık", ["aeronautics"] = "Havacılık", ["transport"] = "Ulaşım",
        ["railways"] = "Ulaşım", ["automotive"] = "Ulaşım", ["agriculture"] = "Tarım", ["horticulture"] = "Tarım", ["forestry"] = "Tarım",
        ["textiles"] = "Giyim", ["fashion"] = "Giyim", ["clothing"] = "Giyim", ["jewelry"] = "Giyim", ["construction"] = "İnşaat",
        ["mining"] = "Madencilik", ["telecommunications"] = "Haberleşme", ["media"] = "Medya", ["journalism"] = "Medya",
        ["education"] = "Eğitim",
    };

    public static bool IsKnownTopic(string topic) => Labels.ContainsKey(topic);

    /// <summary>Türkçe kategori adı. Bilinmeyen konularda İngilizce konu adının baş harfi büyütülür.</summary>
    public static string LabelOf(string topic) =>
        Labels.TryGetValue(topic, out var label) ? label : char.ToUpperInvariant(topic[0]) + topic[1..];

    /// <summary>
    /// Kelimenin tüm girdilerinin anlamlarına bakar: anlamların YARISINDAN FAZLASI aynı kategorideki bir konuya aitse o kategori,
    /// değilse "Genel" (örn. "cell": hem biyoloji hem genel anlamı var → Genel; "arabanase": tek anlam, biyokimya → Biyokimya).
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

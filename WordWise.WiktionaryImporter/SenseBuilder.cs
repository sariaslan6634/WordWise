using System.Text.Json;
using System.Text.Json.Serialization;

namespace WordWise.WiktionaryImporter;

/// <summary>Bir kelimenin tüm girdilerini (fiil, edat, isim...) tek bir Words.SensesJson değerine birleştirir.</summary>
public static class SenseBuilder
{
    public const int MaxGroups = 5;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private sealed record Group(string PartOfSpeech, List<SenseMeaning> Meanings, List<string> Turkish);

    /// <summary>Aynı türdeki girdiler (farklı köken bölümleri) birleşir; tür sırası dosyadaki sırayı korur. Girdi yoksa null.</summary>
    public static string? Build(IEnumerable<SenseEntry> entries)
    {
        var groups = new List<Group>();
        foreach (var entry in entries)
        {
            var group = groups.FirstOrDefault(g => g.PartOfSpeech == entry.PartOfSpeech);
            if (group is null)
            {
                if (groups.Count >= MaxGroups) continue;
                group = new Group(entry.PartOfSpeech, new List<SenseMeaning>(), new List<string>());
                groups.Add(group);
            }

            foreach (var meaning in entry.Meanings)
            {
                if (group.Meanings.Count >= WiktionaryParser.MaxMeaningsPerPos) break;
                if (!group.Meanings.Any(m => m.Definition == meaning.Definition)) group.Meanings.Add(meaning);
            }
            foreach (var turkish in entry.Turkish)
            {
                if (group.Turkish.Count >= WiktionaryParser.MaxTurkish) break;
                if (!group.Turkish.Contains(turkish, StringComparer.OrdinalIgnoreCase)) group.Turkish.Add(turkish);
            }
        }

        if (groups.Count == 0) return null;

        return JsonSerializer.Serialize(
            groups.Select(g => new
            {
                partOfSpeech = g.PartOfSpeech,
                meanings = g.Meanings.Select(m => new { definition = m.Definition, example = m.Example }),
                turkish = g.Turkish,
            }),
            Options);
    }
}

using System.Text.RegularExpressions;
using WordWise.Application.Features.Words;

namespace WordWise.Application.Features.Clips.Services
{
    /// <summary>
    /// Bir kelimenin klip cümlelerinde geçtiği yerleri bulur: kelimenin kendisi, düzenli çekimleri (-s, -es, -ed, -ing, -ies...)
    /// ve düzensiz biçimleri (go → went, gone). Tam sözcük eşleşmesi yapılır ("go", "good" içinde bulunmaz).
    /// </summary>
    public static class WordClipMatcher
    {
        /// <summary>Kelimenin cümlelerde aranacak biçimleri (küçük harf). Çok sözcüklü ifadelerde yalnızca ifadenin kendisi.</summary>
        public static IReadOnlyList<string> FormsOf(string word)
        {
            var w = (word ?? string.Empty).Trim().ToLowerInvariant();
            if (w.Length == 0) return Array.Empty<string>();

            var forms = new List<string> { w };
            void Add(string form) { if (form.Length > 1 && !forms.Contains(form)) forms.Add(form); }
            if (w.Contains(' ') || w.Contains('-')) return forms;

            foreach (var irregular in IrregularForms.FormsOf(w)) Add(irregular);

            Add(w + "s");
            if (EndsWithAny(w, "s", "x", "z", "ch", "sh", "o")) Add(w + "es");

            if (w.Length > 2 && w.EndsWith('y') && !IsVowel(w[^2]))
            {
                var stem = w[..^1];
                Add(stem + "ies"); Add(stem + "ied"); Add(stem + "ier"); Add(stem + "iest"); Add(w + "ing");
            }
            else if (w.EndsWith('e'))
            {
                Add(w + "d"); Add(w + "r"); Add(w + "st"); Add(w[..^1] + "ing");
            }
            else
            {
                Add(w + "ed"); Add(w + "ing"); Add(w + "er"); Add(w + "est");
                // Kısa ünsüz-ünlü-ünsüz sözcüklerde son harf ikilenir: stop → stopping/stopped, big → bigger
                if (w.Length is >= 3 and <= 5 && !IsVowel(w[^1]) && IsVowel(w[^2]) && !IsVowel(w[^3]) && w[^1] is not ('w' or 'x' or 'y'))
                {
                    Add(w + w[^1] + "ing"); Add(w + w[^1] + "ed"); Add(w + w[^1] + "er"); Add(w + w[^1] + "est");
                }
            }
            return forms;
        }

        /// <summary>Metinde kelimenin herhangi bir biçimi tam sözcük olarak geçiyorsa metindeki yazılışını (büyük/küçük harfi korunmuş), yoksa null döner.</summary>
        public static string? FindMatch(string text, IReadOnlyList<string> forms)
        {
            if (string.IsNullOrWhiteSpace(text) || forms.Count == 0) return null;
            var alternation = string.Join("|", forms.OrderByDescending(f => f.Length).Select(Regex.Escape));
            var match = Regex.Match(text, $@"(?<![\p{{L}}\p{{N}}])({alternation})(?![\p{{L}}\p{{N}}])",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250));
            return match.Success ? match.Groups[1].Value : null;
        }

        private static bool IsVowel(char c) => "aeiou".Contains(char.ToLowerInvariant(c));

        private static bool EndsWithAny(string value, params string[] suffixes) => suffixes.Any(suffix => value.EndsWith(suffix, StringComparison.Ordinal));
    }
}

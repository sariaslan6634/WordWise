namespace WordWise.Application.Features.Words
{
    /// <param name="Form">Tıklanan kısaltma (i'd).</param>
    /// <param name="LookupWord">Anlamı gösterilecek sözlük kelimesi (would, be, have, do...).</param>
    /// <param name="Expansion">Açılımı ("I would / I had").</param>
    public sealed record ContractionInfo(string Form, string LookupWord, string Expansion, string Description);

    /// <summary>
    /// İngilizce kısaltmaları (I'd, we'll, don't, let's...) açar. Böylece "I'd" kelimesi sözlükte "id" (Freud) diye aranmaz;
    /// "we'll" → "well", "she'll" → "shell" gibi yanlış eşleşmeler de olmaz.
    /// </summary>
    public static class Contractions
    {
        // 'd / 'll / 're / 've / 'm / 's öncesinde kısaltma olarak kabul edilen özneler (John's gibi iyelikler kısaltma sayılmaz).
        private static readonly HashSet<string> Subjects = new(StringComparer.Ordinal)
        {
            "i", "you", "he", "she", "it", "we", "they", "that", "there", "here", "who", "what", "where", "when", "why", "how", "this",
        };

        private static readonly Dictionary<string, (string Expansion, string Lookup)> Negatives = new(StringComparer.Ordinal)
        {
            ["don't"] = ("do not", "do"), ["doesn't"] = ("does not", "do"), ["didn't"] = ("did not", "do"),
            ["isn't"] = ("is not", "be"), ["aren't"] = ("are not", "be"), ["wasn't"] = ("was not", "be"), ["weren't"] = ("were not", "be"),
            ["hasn't"] = ("has not", "have"), ["haven't"] = ("have not", "have"), ["hadn't"] = ("had not", "have"),
            ["won't"] = ("will not", "will"), ["wouldn't"] = ("would not", "would"), ["can't"] = ("cannot", "can"),
            ["couldn't"] = ("could not", "could"), ["shouldn't"] = ("should not", "should"), ["mustn't"] = ("must not", "must"),
            ["needn't"] = ("need not", "need"), ["shan't"] = ("shall not", "shall"), ["ain't"] = ("am / is / are not", "be"),
            ["let's"] = ("let us", "let"),
        };

        /// <summary>Kısaltma değilse (ya da iyelik 's ise) null döner.</summary>
        public static ContractionInfo? Find(string raw)
        {
            var word = WordForms.Clean(raw);
            var apostrophe = word.IndexOf('\'');
            if (apostrophe <= 0) return null;

            if (Negatives.TryGetValue(word, out var negative))
            {
                var description = word == "let's"
                    ? "let's, \"let us\" (haydi / …alım) kısaltmasıdır"
                    : $"{word}, \"{negative.Expansion}\" (olumsuz) kısaltmasıdır";
                return new ContractionInfo(word, negative.Lookup, negative.Expansion, description);
            }

            var head = word[..apostrophe];
            var tail = word[(apostrophe + 1)..];
            if (!Subjects.Contains(head)) return null;
            var subject = head == "i" ? "I" : head;

            return tail switch
            {
                "d" => new ContractionInfo(word, "would", $"{subject} would / {subject} had",
                    $"{word}, \"{subject} would\" ya da \"{subject} had\" kısaltmasıdır: fiilin yalın hali gelirse would (I'd go), 3. hali gelirse had (I'd gone)"),
                "ll" => new ContractionInfo(word, "will", $"{subject} will", $"{word}, \"{subject} will\" kısaltmasıdır"),
                "re" => new ContractionInfo(word, "be", $"{subject} are", $"{word}, \"{subject} are\" kısaltmasıdır"),
                "ve" => new ContractionInfo(word, "have", $"{subject} have", $"{word}, \"{subject} have\" kısaltmasıdır"),
                "m" when head == "i" => new ContractionInfo(word, "be", "I am", "I'm, \"I am\" kısaltmasıdır"),
                "s" when head != "i" && head != "you" && head != "we" && head != "they" =>
                    new ContractionInfo(word, "be", $"{subject} is / {subject} has",
                        $"{word}, \"{subject} is\" ya da \"{subject} has\" kısaltmasıdır: -ing ya da sıfat gelirse is, fiilin 3. hali gelirse has"),
                _ => null,
            };
        }
    }
}

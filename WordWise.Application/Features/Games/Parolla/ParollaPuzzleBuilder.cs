using System.Text;
using Microsoft.EntityFrameworkCore;
using WordWise.Application.Common.Interfaces;
using WordWise.Domain.Entities;
using WordWise.Domain.Enums;

namespace WordWise.Application.Features.Games.Parolla
{
    /// <summary>
    /// Günün Parolla'sı: A–Z her harf için o harfle başlayan bir kelime ve açıklaması.
    /// Seçim gün + harfe göre deterministiktir; aynı gün herkes aynı soruları görür.
    /// </summary>
    public static class ParollaPuzzleBuilder
    {
        private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        private const int CandidatesPerLetter = 12;

        private const int EasyDefinitionMax = 150;

        /// <summary>
        /// Kolaydan zora aday havuzları; bir harf için ilk uygun kelimeyi veren havuz kazanır.
        /// 1) En sık kullanılan ilk 3000 kelime. 2) İlk 10 bin kelime. 3) Seviyesi A1–B1 olanlar. 4) Bir klipte geçenler.
        /// 5–6) Eski geniş aralıklar (hiçbiri çıkmazsa). CEFR verisi neredeyse boş olduğu için asıl ölçüt kelime sıklığıdır
        /// (CommonWords). Kolay havuzlarda kelime kısa (3–8 harf) ve açıklama da kısa olmalı: uzun, ansiklopedik açıklamalar
        /// soruyu zorlaştırıyordu.
        /// </summary>
        private static readonly (int Min, int Max, Func<IQueryable<Word>, char, IQueryable<Word>> Filter)[] Tiers =
        {
            (3, 8, (q, c) => FilterCommon(q, c, 3000)),
            (3, 8, (q, c) => FilterCommon(q, c, 10000)),
            (3, 8, (q, c) => q.Where(w => w.CefrLevel != null && w.CefrLevel <= CefrLevel.B1 && w.Definition.Length <= EasyDefinitionMax)),
            (3, 8, (q, c) => q.Where(w => w.Videos.Any() && w.Definition.Length <= EasyDefinitionMax)),
            (3, 10, (q, c) => q),
            (2, 14, (q, c) => q),
        };

        private static IQueryable<Word> FilterCommon(IQueryable<Word> query, char letter, int maxRank)
        {
            var common = CommonWords.StartingWith(letter, maxRank);
            return query.Where(w => common.Contains(w.Text) && w.Definition.Length <= EasyDefinitionMax);
        }

        // Wiktionary'de sık geçen, soru olmaya uygun olmayan "çekim / türev" açıklamaları.
        private static readonly string[] BadDefinitionStarts =
        {
            "plural of", "alternative", "obsolete", "archaic", "dated form", "misspelling", "inflection", "past tense", "past participle",
            "present participle", "simple past", "third-person", "comparative", "superlative", "abbreviation", "initialism", "acronym",
            "eye dialect", "nonstandard", "form of", "variant of", "synonym of", "short for", "clipping of", "contraction of",
        };

        public static bool IsPlainWord(string? text) =>
            !string.IsNullOrEmpty(text) && text.All(c => c is >= 'a' and <= 'z');

        public static bool IsGoodDefinition(string answer, string? definition)
        {
            if (string.IsNullOrWhiteSpace(definition)) return false;
            var d = definition.Trim();
            if (d.Length < 12) return false;
            if (BadDefinitionStarts.Any(b => d.StartsWith(b, StringComparison.OrdinalIgnoreCase))) return false;
            // Açıklama cevabı içermemeli (hem kendisi hem kökü): "apple: the fruit of an apple tree" gibi.
            var stem = answer.Length > 5 ? answer[..(answer.Length - 1)] : answer;
            return d.IndexOf(stem, StringComparison.OrdinalIgnoreCase) < 0;
        }

        /// <summary>FNV-1a: string.GetHashCode süreç başına rastgele olduğu için sabit bir özet kullanılır.</summary>
        public static uint StableHash(string value)
        {
            uint hash = 2166136261;
            foreach (var b in Encoding.UTF8.GetBytes(value)) { hash ^= b; hash *= 16777619; }
            return hash;
        }

        public static async Task<List<ParollaLetter>> BuildAsync(IWordWiseDbContext context, string dayKey, CancellationToken cancellationToken)
        {
            var letters = new List<ParollaLetter>();
            foreach (var ch in Alphabet)
            {
                var lower = ch.ToString().ToLowerInvariant();
                Candidate? picked = null;

                // Önce kısa, tanıdık kelimeler (car, big…); o harfte yoksa (q, x, z…) aralık genişler.
                foreach (var (minLength, maxLength, filter) in Tiers)
                {
                    IQueryable<Word> pool = filter(context.Words
                        .Where(w => w.IsPublished && !w.IsDeleted && w.Definition != "" && w.Text.Length >= minLength && w.Text.Length <= maxLength && w.Text.StartsWith(lower)), ch);

                    var total = await pool.CountAsync(cancellationToken);
                    if (total == 0) continue;

                    var start = (int)(StableHash(dayKey + ch) % (uint)total);
                    picked = Pick(await pool.OrderBy(w => w.Id).Skip(start).Take(CandidatesPerLetter).Select(w => new Candidate(w.Id, w.Text, w.Definition)).ToListAsync(cancellationToken));
                    if (picked is null && start > 0)
                        picked = Pick(await pool.OrderBy(w => w.Id).Take(CandidatesPerLetter).Select(w => new Candidate(w.Id, w.Text, w.Definition)).ToListAsync(cancellationToken));
                    if (picked is not null) break;
                }
                if (picked is null) continue;

                letters.Add(new ParollaLetter
                {
                    Letter = ch.ToString(),
                    WordId = picked.Id,
                    Answer = picked.Text.ToLowerInvariant(),
                    Hint = Shorten(picked.Definition),
                });
            }
            return letters;
        }

        private sealed record Candidate(Guid Id, string Text, string Definition);

        private static Candidate? Pick(List<Candidate> candidates) =>
            candidates.FirstOrDefault(c => IsPlainWord(c.Text.ToLowerInvariant()) && IsGoodDefinition(c.Text.ToLowerInvariant(), c.Definition));

        private static string Shorten(string definition)
        {
            var d = definition.Trim();
            return d.Length <= 240 ? d : d[..237].TrimEnd() + "…";
        }
    }
}

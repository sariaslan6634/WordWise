using System.Text.RegularExpressions;
using WordWise.Application.Features.Clips.Models;

namespace WordWise.Application.Features.Clips.Services
{
    public record LanguageVerdict(bool IsEnglish, string? Reason)
    {
        public static readonly LanguageVerdict Ok = new(true, null);
    }

    /// <summary>
    /// Dil bekçisi: videoda gerçekten İngilizce konuşulduğundan emin olur. Altyazı İngilizce olsa bile konuşma Filipince/İspanyolca olabilir
    /// (elle girilmiş İngilizce altyazılı yabancı filmler, YouTube'un otomatik çeviri altyazıları). Kararı sırasıyla şu işaretlere dayandırır:
    /// 1) YouTube'un ses dili ve ASR (otomatik altyazı) dili, 2) altyazı parçasının dili, 3) başlık/açıklama/altyazı metnindeki yabancı dil sözcükleri.
    /// </summary>
    public static class LanguageGuard
    {
        private const int MinTokens = 8;
        private const double ForeignRatio = 0.15;
        private const double NonLatinRatio = 0.30;

        private static readonly Regex TokenRegex = new(@"[\p{L}']+", RegexOptions.Compiled);

        /// <summary>Dil kodu İngilizce mi (en, en-US, en-orig...)? Boş/bilinmeyen kodlar "bilinmiyor" sayılır ve burada false döner.</summary>
        public static bool IsEnglishCode(string? code) =>
            !string.IsNullOrWhiteSpace(code) && code.Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase)
            && (code.Trim().Length == 2 || !char.IsLetter(code.Trim()[2]));

        /// <summary>"und", "zxx" gibi anlamsız kodlar ve boş değer: dil bilinmiyor.</summary>
        public static bool IsUnknownCode(string? code)
        {
            if (string.IsNullOrWhiteSpace(code)) return true;
            var c = code.Trim().ToLowerInvariant();
            return c is "und" or "zxx" or "mul" or "mis";
        }

        public static string NameOf(string? code)
        {
            var c = (code ?? "").Trim().ToLowerInvariant();
            var main = c.Split('-', '_')[0];
            return main switch
            {
                "tl" or "fil" => "Filipince", "es" => "İspanyolca", "pt" => "Portekizce", "id" => "Endonezce", "ms" => "Malayca",
                "hi" => "Hintçe", "ur" => "Urduca", "bn" => "Bengalce", "fr" => "Fransızca", "de" => "Almanca", "it" => "İtalyanca",
                "nl" => "Felemenkçe", "tr" => "Türkçe", "ru" => "Rusça", "uk" => "Ukraynaca", "pl" => "Lehçe", "ar" => "Arapça",
                "ja" => "Japonca", "ko" => "Korece", "zh" => "Çince", "th" => "Tayca", "vi" => "Vietnamca", "fa" => "Farsça",
                "" => "bilinmeyen dil", _ => $"\"{code}\" dili",
            };
        }

        /// <summary>Sadece YouTube meta verisi (ses dili, varsayılan dil, başlık/açıklama). Altyazı indirilmeden önce ucuz bir ön eleme.</summary>
        public static LanguageVerdict CheckMetadata(VideoDetails details) => Check(details, null);

        public static LanguageVerdict Check(VideoDetails details, CaptionTrack? track)
        {
            // 1) Konuşma dili açıkça biliniyorsa karar budur (ASR dili, yt-dlp'nin bildirdiği dil, YouTube'un ses dili).
            foreach (var spoken in new[] { track?.SpokenLanguage, details.AudioLanguage })
            {
                if (IsUnknownCode(spoken)) continue;
                if (!IsEnglishCode(spoken))
                    return new LanguageVerdict(false, $"Videoda konuşulan dil İngilizce değil ({NameOf(spoken)}); altyazı çeviri olabilir.");
            }
            var spokenConfirmedEnglish = IsEnglishCode(track?.SpokenLanguage) || IsEnglishCode(details.AudioLanguage);

            // 2) Altyazı parçası İngilizce değilse.
            if (track is not null && !IsUnknownCode(track.Language) && !IsEnglishCode(track.Language))
                return new LanguageVerdict(false, $"Altyazı İngilizce değil ({NameOf(track.Language)}).");

            if (spokenConfirmedEnglish) return LanguageVerdict.Ok;

            // 3) Konuşma dili bilinmiyor: YouTube'un varsayılan (başlık) dili İngilizce değilse.
            if (!IsUnknownCode(details.DefaultLanguage) && !IsEnglishCode(details.DefaultLanguage))
                return new LanguageVerdict(false, $"Video {NameOf(details.DefaultLanguage)} olarak işaretlenmiş; İngilizce konuşma doğrulanamadı.");

            // 4) Başlık, açıklama ve altyazı metninde İngilizce dışı dil işaretleri.
            var meta = string.Join(' ', details.Title, Truncate(details.Description, 600), string.Join(' ', details.Tags.Take(15)));
            var metaGuess = GuessForeignLanguage(meta);
            if (metaGuess is not null)
                return new LanguageVerdict(false, $"Başlık/açıklama {metaGuess} görünüyor; İngilizce konuşma doğrulanamadı.");

            if (track is not null && track.Lines.Count > 0)
            {
                var text = string.Join(' ', track.Lines.Take(300).Select(l => l.Text));
                var textGuess = GuessForeignLanguage(text);
                if (textGuess is not null)
                    return new LanguageVerdict(false, $"Altyazı metni {textGuess} görünüyor.");
            }

            // 5) Otomatik çeviri olabilecek altyazı (yt-dlp, "en-orig" bulunamadı) ve konuşma dili hâlâ bilinmiyorsa temkinli ol.
            if (track is { MaybeTranslated: true } && IsUnknownCode(details.DefaultLanguage))
                return new LanguageVerdict(false, "Altyazı YouTube'un otomatik çevirisi olabilir ve konuşma dili doğrulanamadı.");

            return LanguageVerdict.Ok;
        }

        /// <summary>Metin açıkça İngilizce dışı bir dile benziyorsa dilin adını (ya da "farklı alfabe") döner; emin değilse null (kısa metinlerde de null).</summary>
        public static string? GuessForeignLanguage(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;

            var letters = 0; var nonLatin = 0;
            foreach (var ch in text)
            {
                if (!char.IsLetter(ch)) continue;
                letters++;
                if (ch > 0x24F) nonLatin++; // Latin Extended-B üstü: Devanagari, Kiril, Arap, Tay, CJK...
            }
            if (letters >= 20 && nonLatin / (double)letters >= NonLatinRatio) return "farklı bir alfabede";

            var tokens = TokenRegex.Matches(text.ToLowerInvariant()).Select(m => m.Value.Trim('\'')).Where(t => t.Length > 0).ToList();
            if (tokens.Count < MinTokens) return null;

            var english = tokens.Count(t => EnglishWords.Contains(t));
            string? bestLanguage = null; var bestHits = 0;
            var foreignTotal = 0;
            foreach (var (language, words) in ForeignWords)
            {
                var hits = tokens.Count(t => words.Contains(t) && !EnglishWords.Contains(t));
                foreignTotal += hits;
                if (hits > bestHits) { bestHits = hits; bestLanguage = language; }
            }

            var foreignRatio = foreignTotal / (double)tokens.Count;
            var englishRatio = english / (double)tokens.Count;
            return foreignRatio >= ForeignRatio && foreignRatio > englishRatio ? bestLanguage : null;
        }

        private static string Truncate(string? value, int max) =>
            string.IsNullOrEmpty(value) ? string.Empty : value.Length > max ? value[..max] : value;

        private static readonly HashSet<string> EnglishWords = new(StringComparer.Ordinal)
        {
            "the", "a", "an", "and", "or", "but", "is", "are", "was", "were", "be", "been", "am", "i", "you", "he", "she", "it", "we", "they",
            "me", "him", "her", "us", "them", "my", "your", "his", "its", "our", "their", "this", "that", "these", "those", "to", "of", "in",
            "on", "at", "for", "with", "from", "by", "not", "no", "do", "does", "did", "have", "has", "had", "will", "would", "can", "could",
            "should", "what", "who", "how", "why", "when", "where", "so", "if", "just", "all", "there", "here", "about", "up", "out", "get",
            "got", "go", "know", "like", "don't", "i'm", "it's", "that's", "you're", "can't", "i'll", "what's", "let's", "yes", "okay", "oh",
            "then", "than", "now", "one", "very", "really", "because", "think", "want", "see", "come", "going", "good", "she's", "he's",
            "we're", "they're", "isn't", "didn't", "doesn't", "won't", "i've", "you've", "i'd", "you'll",
        };

        // Her dil için sık kullanılan işlev sözcükleri. İngilizce'yle çakışanlar (a, no, me, son, come...) bilerek yok; çakışma yine de EnglishWords ile elenir.
        private static readonly (string Language, HashSet<string> Words)[] ForeignWords =
        {
            ("Filipince", new HashSet<string>(StringComparer.Ordinal)
            {
                "ang", "ng", "sa", "mga", "na", "ako", "ikaw", "siya", "hindi", "po", "naman", "lang", "yung", "ito", "ay", "may", "kasi", "ba",
                "din", "rin", "mo", "ko", "ka", "niya", "nila", "namin", "tayo", "kayo", "sila", "para", "kung", "ano", "bakit", "paano", "salamat",
                "wala", "mayroon", "talaga", "pero", "ni", "kay", "nang", "sana", "huwag", "gusto", "alam", "ikaw", "akin", "iyong", "mahal", "opo",
            }),
            ("İspanyolca", new HashSet<string>(StringComparer.Ordinal)
            {
                "el", "la", "los", "las", "de", "que", "y", "en", "un", "una", "es", "por", "con", "para", "se", "del", "lo", "como", "pero",
                "más", "yo", "tú", "está", "muy", "esto", "eso", "qué", "estoy", "tengo", "tiene", "hay", "bien", "todo", "nada", "porque", "cuando",
            }),
            ("Portekizce", new HashSet<string>(StringComparer.Ordinal)
            {
                "não", "você", "uma", "com", "mais", "está", "isso", "os", "as", "um", "eu", "ele", "ela", "nós", "são", "mas", "também", "muito",
                "tem", "vai", "obrigado", "então", "aqui", "porque", "quando", "ainda", "só", "meu", "minha",
            }),
            ("Endonezce", new HashSet<string>(StringComparer.Ordinal)
            {
                "yang", "dan", "di", "ini", "itu", "dengan", "untuk", "tidak", "saya", "kamu", "aku", "dia", "ada", "akan", "dari", "ke", "juga",
                "apa", "kita", "mereka", "bisa", "sudah", "nggak", "gak", "ya", "banget", "kalau", "karena", "udah",
            }),
            ("Hintçe (Latin harfleriyle)", new HashSet<string>(StringComparer.Ordinal)
            {
                "hai", "hain", "nahi", "nahin", "kya", "ki", "ko", "se", "mein", "aur", "ka", "ke", "tum", "main", "mera", "tera", "bhi", "yeh",
                "woh", "kuch", "toh", "kaise", "hum", "aap", "tujhe", "mujhe", "kuchh", "bahut", "acha", "accha", "kyun", "nahi",
            }),
            ("Fransızca", new HashSet<string>(StringComparer.Ordinal)
            {
                "le", "les", "des", "est", "une", "pas", "que", "qui", "je", "vous", "nous", "dans", "pour", "avec", "sur", "ce", "mais", "c'est",
                "ça", "très", "être", "avoir", "oui", "bonjour", "merci", "d'accord", "j'ai", "il", "elle",
            }),
            ("Almanca", new HashSet<string>(StringComparer.Ordinal)
            {
                "der", "die", "das", "und", "ist", "nicht", "ich", "du", "sie", "ein", "eine", "zu", "mit", "auf", "für", "wir", "ja", "nein",
                "aber", "auch", "wie", "dass", "haben", "sein", "bitte", "danke", "mein", "dein",
            }),
            ("Türkçe", new HashSet<string>(StringComparer.Ordinal)
            {
                "bir", "bu", "ve", "için", "ben", "sen", "ne", "çok", "değil", "var", "ama", "da", "de", "mi", "mı", "evet", "hayır", "gibi", "şey",
                "daha", "benim", "senin", "biz", "siz", "onlar", "nasıl", "neden", "tamam",
            }),
        };
    }
}

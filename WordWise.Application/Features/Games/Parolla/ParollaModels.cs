using System.Text.Json;

namespace WordWise.Application.Features.Games.Parolla
{
    public enum ParollaStatus { Pending = 0, Correct = 1, Passed = 2, Wrong = 3, Failed = 4 }

    public class ParollaLetter
    {
        public string Letter { get; set; } = string.Empty;
        public Guid WordId { get; set; }
        public string Answer { get; set; } = string.Empty;
        public string Hint { get; set; } = string.Empty;
        public ParollaStatus Status { get; set; }
    }

    public class ParollaState
    {
        public List<ParollaLetter> Letters { get; set; } = new();
        /// <summary>Şu an sorulan harfin sırası; -1 ise oyun bitti.</summary>
        public int Cursor { get; set; }

        public string ToJson() => JsonSerializer.Serialize(this);

        public static ParollaState FromJson(string json)
        {
            try { return JsonSerializer.Deserialize<ParollaState>(json) ?? new ParollaState(); }
            catch (JsonException) { return new ParollaState(); }
        }
    }

    public static class ParollaRules
    {
        public const int TimeLimitSeconds = 300;
        public const int MinLetters = 10;
    }

    public class ParollaLetterDto
    {
        public string Letter { get; set; } = string.Empty;
        public string Status { get; set; } = nameof(ParollaStatus.Pending);
        public int Length { get; set; }
        /// <summary>Yalnızca harf kesinleştiyse (doğru / vazgeçildi) ya da oyun bittiyse dolu gelir; yanlış cevaplanan harfin cevabı oyun bitene kadar gizli kalır.</summary>
        public string? Answer { get; set; }
    }

    public class ParollaCurrentDto
    {
        public string Letter { get; set; } = string.Empty;
        public string Hint { get; set; } = string.Empty;
        public int Length { get; set; }
        /// <summary>1: ilk tur. 2: pas geçilenler tekrar soruluyor (artık pas yok, yalnızca "vazgeç"). 3: yanlış cevaplananlar, süre bitene kadar tekrar denenir.</summary>
        public int Round { get; set; } = 1;
    }

    /// <summary>Bitmiş oyunda tek kelime: sonucum + diğer oyuncuların bu kelimeyi bilme oranı + defter durumu.</summary>
    public class ParollaWordInsightDto
    {
        public string Letter { get; set; } = string.Empty;
        public string Word { get; set; } = string.Empty;
        public Guid WordId { get; set; }
        public string Status { get; set; } = nameof(ParollaStatus.Failed);
        /// <summary>Bu kelimenin (tüm zamanlar, tüm oyuncular) kaç kez sorulduğu ve yüzde kaçının bildiği.</summary>
        public int Attempts { get; set; }
        public int KnownPercent { get; set; }
        public bool IsSaved { get; set; }
    }

    public class ParollaInsightsDto
    {
        /// <summary>Bugün oyunu bitiren diğer oyuncu sayısı.</summary>
        public int OtherPlayers { get; set; }
        public int MyCorrect { get; set; }
        public int MySeconds { get; set; }
        public double? AverageCorrect { get; set; }
        public double? AverageSeconds { get; set; }
        public List<ParollaWordInsightDto> Words { get; set; } = new();
        /// <summary>Benim kelimelerim içinde en az bilinen (yüzde 100'den az ise).</summary>
        public ParollaWordInsightDto? Hardest { get; set; }
    }

    /// <summary>İpucu: cevabın doğru başlangıcı (yazılanın doğru kısmı + bir harf). Sınırsız, puan düşmez.</summary>
    public class ParollaHintDto
    {
        public string Prefix { get; set; } = string.Empty;
    }

    public class ParollaDto
    {
        /// <summary>NotStarted, Playing, Finished.</summary>
        public string Status { get; set; } = "NotStarted";
        public string DayKey { get; set; } = string.Empty;
        /// <summary>Test modu: oyun bitince "Yeniden başla" gösterilir.</summary>
        public bool CanRestart { get; set; }
        public int TimeLimitSeconds { get; set; } = ParollaRules.TimeLimitSeconds;
        public int RemainingSeconds { get; set; } = ParollaRules.TimeLimitSeconds;
        public DateTime NextResetUtc { get; set; }
        public List<ParollaLetterDto> Letters { get; set; } = new();
        public ParollaCurrentDto? Current { get; set; }
        public int Correct { get; set; }
        public int Wrong { get; set; }
        public int Failed { get; set; }
        public int Passed { get; set; }
        public int Points { get; set; }
    }
}

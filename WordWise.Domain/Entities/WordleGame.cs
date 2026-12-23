namespace WordWise.Domain.Entities
{
    /// <summary>Bir kullanıcının bir günkü Wordle oyunu (günde bir kez). Cevap yalnızca sunucuda kalır.</summary>
    public class WordleGame : BaseEntity
    {
        public Guid UserId { get; set; }
        public string DayKey { get; set; } = string.Empty;
        public Guid WordId { get; set; }

        /// <summary>5 harfli gizli kelime (küçük harf).</summary>
        public string Answer { get; set; } = string.Empty;

        /// <summary>Yapılan tahminler: JSON string dizisi.</summary>
        public string GuessesJson { get; set; } = "[]";

        public DateTime? FinishedAt { get; set; }
        public bool Won { get; set; }
        public int Points { get; set; }
    }
}

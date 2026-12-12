namespace WordWise.Domain.Entities
{
    /// <summary>Bir kullanıcının bir günkü Parolla oyunu (günde bir kez). Durum JSON olarak tutulur.</summary>
    public class ParollaGame : BaseEntity
    {
        public Guid UserId { get; set; }
        public string DayKey { get; set; } = string.Empty;
        public DateTime StartedAt { get; set; }
        public DateTime? FinishedAt { get; set; }

        /// <summary>Harfler, cevaplar ve durumları (ParollaState). Cevaplar yalnızca sunucuda kalır.</summary>
        public string StateJson { get; set; } = "{}";

        public int Points { get; set; }
    }
}

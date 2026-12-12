using WordWise.Domain.Enums;

namespace WordWise.Domain.Entities
{
    /// <summary>
    /// Bir etkinlikteki tek bir deneme: Writing'de bir klip, Parolla'da bir harf.
    /// İstatistikler (gün / toplam / başarılı / başarısız) ve sıralama bu satırlardan hesaplanır.
    /// </summary>
    public class GameResult : BaseEntity
    {
        public Guid UserId { get; set; }
        public GameType Game { get; set; }

        /// <summary>Türkiye saatine göre gün: "yyyy-MM-dd". Oyunlar her gün 00:00'da (TR) sıfırlanır.</summary>
        public string DayKey { get; set; } = string.Empty;

        public bool Success { get; set; }
        public int Points { get; set; }

        /// <summary>"Show details" listesinde görünen kısa açıklama (örn. "A — apple" ya da klip cümlesi).</summary>
        public string Label { get; set; } = string.Empty;
    }
}

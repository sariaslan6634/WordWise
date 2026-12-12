using System.Globalization;

namespace WordWise.Application.Features.Games
{
    /// <summary>Oyunlar Türkiye saatine göre her gün 00:00'da sıfırlanır (Türkiye sabit UTC+3, yaz saati yok).</summary>
    public static class GameClock
    {
        public static readonly TimeSpan Offset = TimeSpan.FromHours(3);

        public static string DayKey(DateTime utcNow) =>
            utcNow.Add(Offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        /// <summary>Bir sonraki sıfırlanma anı (UTC).</summary>
        public static DateTime NextResetUtc(DateTime utcNow) =>
            DateTime.SpecifyKind(utcNow.Add(Offset).Date.AddDays(1) - Offset, DateTimeKind.Utc);

        public static bool IsValidDayKey(string? value) =>
            DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    }

    public static class GamePoints
    {
        public const int ParollaCorrect = 10;
        public const int WritingSolved = 5;
        /// <summary>Writing'de sonuç istemciden bildirildiği için günlük puan tavanı vardır (hileye karşı).</summary>
        public const int WritingDailyCap = 200;
    }
}

namespace WordWise.Application.Features.Games.Parolla
{
    /// <summary>Parolla kuralları (saf mantık, veritabanı yok).</summary>
    public static class ParollaEngine
    {
        public static string Normalize(string? value) => (value ?? string.Empty).Trim().ToLowerInvariant();

        /// <summary>
        /// "from" sırasından sonra (dairesel) sıradaki harf: önce hiç sorulmamışlar, yoksa pas geçilenler. Hiçbiri kalmadıysa -1.
        /// </summary>
        public static int Next(ParollaState state, int from)
        {
            var n = state.Letters.Count;
            foreach (var status in new[] { ParollaStatus.Pending, ParollaStatus.Passed })
                for (var i = 1; i <= n; i++)
                {
                    var index = (from + i) % n;
                    if (state.Letters[index].Status == status) return index;
                }
            return -1;
        }

        public static bool IsFinal(ParollaStatus status) =>
            status is ParollaStatus.Correct or ParollaStatus.Wrong or ParollaStatus.Failed;

        /// <summary>İkinci tur: sorulmamış harf kalmadı, yalnızca pas geçilenler soruluyor.</summary>
        public static bool IsSecondRound(ParollaState state) =>
            state.Letters.All(l => l.Status != ParollaStatus.Pending);
    }
}

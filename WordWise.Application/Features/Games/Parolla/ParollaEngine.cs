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

        /// <summary>
        /// İpucu: yazılanın cevapla ortak başlangıcına bir harf eklenir. İlk harf zaten halkada göründüğü için
        /// boş kutuda bile en az iki harf verilir. Son harf verilmez (otomatik doğru kabulü yüzünden).
        /// </summary>
        public static string HintPrefix(string answer, string? typed)
        {
            var t = Normalize(typed);
            var common = 0;
            while (common < t.Length && common < answer.Length && t[common] == answer[common]) common++;
            // Son harf hiçbir zaman verilmez: ipucuyla bile cevap kendiliğinden tamamlanmaz (otomatik doğru kabulü yüzünden).
            var length = Math.Min(Math.Max(answer.Length - 1, 1), Math.Max(common, 1) + 1);
            return answer[..length];
        }

        public static bool IsFinal(ParollaStatus status) =>
            status is ParollaStatus.Correct or ParollaStatus.Wrong or ParollaStatus.Failed;

        /// <summary>İkinci tur: sorulmamış harf kalmadı, yalnızca pas geçilenler soruluyor.</summary>
        public static bool IsSecondRound(ParollaState state) =>
            state.Letters.All(l => l.Status != ParollaStatus.Pending);
    }
}

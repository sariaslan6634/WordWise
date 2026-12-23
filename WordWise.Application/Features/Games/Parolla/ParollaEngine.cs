namespace WordWise.Application.Features.Games.Parolla
{
    /// <summary>Parolla kuralları (saf mantık, veritabanı yok).</summary>
    public static class ParollaEngine
    {
        public static string Normalize(string? value) => (value ?? string.Empty).Trim().ToLowerInvariant();

        /// <summary>
        /// "from" sırasından sonra (dairesel) sıradaki harf: önce hiç sorulmamışlar, sonra pas geçilenler, en son yanlış
        /// cevaplananlar (süre bitene kadar tekrar denenebilir). Hiçbiri kalmadıysa -1.
        /// </summary>
        public static int Next(ParollaState state, int from)
        {
            var n = state.Letters.Count;
            foreach (var status in new[] { ParollaStatus.Pending, ParollaStatus.Passed, ParollaStatus.Wrong })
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

        /// <summary>Kesinleşen durum (cevabı açılır). Yanlış cevap kesin değildir: süre varken tekrar denenebilir.</summary>
        public static bool IsFinal(ParollaStatus status) =>
            status is ParollaStatus.Correct or ParollaStatus.Failed;

        /// <summary>1: sorulmamışlar · 2: sorulmamış kalmadı, pas geçilenler · 3: yalnızca yanlış cevaplananlar tekrar soruluyor.</summary>
        public static int RoundOf(ParollaState state) =>
            state.Letters.Any(l => l.Status == ParollaStatus.Pending) ? 1
            : state.Letters.Any(l => l.Status == ParollaStatus.Passed) ? 2
            : 3;
    }
}

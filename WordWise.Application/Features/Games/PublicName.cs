using System.Globalization;

namespace WordWise.Application.Features.Games
{
    /// <summary>Sıralamada görünen ad: ad tam, soyadın yalnızca ilk harfi ("WordWise Mert" → "WordWise M.").</summary>
    public static class PublicName
    {
        private static readonly CultureInfo Turkish = Create();

        private static CultureInfo Create()
        {
            try { return CultureInfo.GetCultureInfo("tr-TR"); }
            catch (CultureNotFoundException) { return CultureInfo.InvariantCulture; }
        }

        public static string Format(string? name)
        {
            var parts = (name ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length == 0) return "Anonim";
            if (parts.Length == 1) return parts[0];
            var initial = char.ToUpper(parts[^1][0], Turkish);
            return $"{string.Join(' ', parts[..^1])} {initial}.";
        }
    }
}

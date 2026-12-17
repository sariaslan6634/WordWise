namespace WordWise.Application.Common.Settings
{
    /// <summary>Oyun ayarları (appsettings: "Games").</summary>
    public class GameSettings
    {
        public const string SectionName = "Games";

        /// <summary>
        /// true ise Parolla günde bir kez sınırı olmadan, bitince "Yeniden başla" ile tekrar oynanır (test için).
        /// Geliştirme ortamında varsayılan true; canlıda false olmalıdır.
        /// </summary>
        public bool ParollaUnlimited { get; set; } = false;
    }
}

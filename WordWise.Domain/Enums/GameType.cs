namespace WordWise.Domain.Enums
{
    /// <summary>Puan ve istatistik tutulan etkinlikler.</summary>
    public enum GameType
    {
        Writing = 1,
        Parolla = 2,
        /// <summary>Kelime Avı: kullanıcının kendi beyanı (biliyorum / bilmiyorum); puan verilmez.</summary>
        WordHunt = 3,
        /// <summary>Günlük 5 harfli kelime bulmaca (Wordle).</summary>
        Wordle = 4,
    }
}

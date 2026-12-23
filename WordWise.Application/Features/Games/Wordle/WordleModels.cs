namespace WordWise.Application.Features.Games.Wordle
{
    public class WordleGuessDto
    {
        public string Word { get; set; } = string.Empty;
        /// <summary>Harf başına "c" / "p" / "a" (WordleEngine.Evaluate).</summary>
        public string Marks { get; set; } = string.Empty;
    }

    public class WordleResultWordDto
    {
        public Guid WordId { get; set; }
        public string Definition { get; set; } = string.Empty;
        public List<string> Turkish { get; set; } = new();
        public bool IsSaved { get; set; }
    }

    public class WordleDto
    {
        /// <summary>Playing, Won, Lost.</summary>
        public string Status { get; set; } = "Playing";
        public string DayKey { get; set; } = string.Empty;
        public int MaxGuesses { get; set; } = WordleRules.MaxGuesses;
        public int WordLength { get; set; } = WordleRules.WordLength;
        public List<WordleGuessDto> Guesses { get; set; } = new();
        /// <summary>Yalnızca oyun bittiğinde dolu gelir.</summary>
        public string? Answer { get; set; }
        public WordleResultWordDto? Word { get; set; }
        public int Points { get; set; }
        public bool CanRestart { get; set; }
        public DateTime NextResetUtc { get; set; }
    }
}

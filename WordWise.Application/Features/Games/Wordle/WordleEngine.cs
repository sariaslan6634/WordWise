namespace WordWise.Application.Features.Games.Wordle
{
    public static class WordleRules
    {
        public const int WordLength = 5;
        public const int MaxGuesses = 6;
    }

    public static class WordleEngine
    {
        /// <summary>
        /// Harf başına işaret: "c" doğru yer (yeşil), "p" kelimede var ama yeri yanlış (sarı), "a" yok (gri).
        /// Tekrarlı harflerde standart Wordle kuralı: önce yeşiller, sonra kalan harf sayısı kadar sarı.
        /// </summary>
        public static string Evaluate(string answer, string guess)
        {
            var marks = new char[guess.Length];
            var remaining = new Dictionary<char, int>();
            for (var i = 0; i < guess.Length; i++)
            {
                if (guess[i] == answer[i]) { marks[i] = 'c'; continue; }
                remaining[answer[i]] = remaining.GetValueOrDefault(answer[i]) + 1;
            }
            for (var i = 0; i < guess.Length; i++)
            {
                if (marks[i] == 'c') continue;
                if (remaining.GetValueOrDefault(guess[i]) > 0) { marks[i] = 'p'; remaining[guess[i]]--; }
                else marks[i] = 'a';
            }
            return new string(marks);
        }

        /// <summary>Kaçıncı tahminde bulunduysa: 1→30, 2→25 … 6→5.</summary>
        public static int PointsFor(int attempts) =>
            attempts is >= 1 and <= WordleRules.MaxGuesses ? (WordleRules.MaxGuesses + 1 - attempts) * 5 : 0;
    }
}

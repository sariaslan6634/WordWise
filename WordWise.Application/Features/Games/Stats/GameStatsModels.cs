namespace WordWise.Application.Features.Games.Stats
{
    public class StatsGameDto
    {
        public string Game { get; set; } = string.Empty;
        public int Total { get; set; }
        public int Success { get; set; }
        public int Fail { get; set; }
        public int Points { get; set; }
    }

    public class StatsDayDto
    {
        public string DayKey { get; set; } = string.Empty;
        public int Total { get; set; }
        public int Success { get; set; }
        public int Fail { get; set; }
        public int Points { get; set; }
        public List<StatsGameDto> Games { get; set; } = new();
    }

    public class StatsDto
    {
        public string Today { get; set; } = string.Empty;
        public List<StatsDayDto> Days { get; set; } = new();
        /// <summary>Tüm zamanlar, oyun bazında.</summary>
        public List<StatsGameDto> Totals { get; set; } = new();
    }

    public class StatsDetailDto
    {
        public string Label { get; set; } = string.Empty;
        public bool Success { get; set; }
        public int Points { get; set; }
        public DateTime At { get; set; }
    }

    public class RankingRowDto
    {
        public int Rank { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Points { get; set; }
        public int Success { get; set; }
        public int Total { get; set; }
        public bool IsMe { get; set; }
    }

    public class RankingsDto
    {
        public string Period { get; set; } = "today";
        public string? Game { get; set; }
        public List<RankingRowDto> Top { get; set; } = new();
        /// <summary>İlk 20'de değilsen kendi satırın; en az bir sonucu yoksa null.</summary>
        public RankingRowDto? Me { get; set; }
    }
}

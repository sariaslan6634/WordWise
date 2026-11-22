using WordWise.Application.Features.Clips.Dtos;

namespace WordWise.Application.Features.Tickets.Dtos
{
    /// <summary>Ticket numarası: bildirimin kimliğinden türetilen kısa kod (örn. T-3F9A12BC).</summary>
    public static class TicketCode
    {
        public static string From(Guid reportId) => "T-" + reportId.ToString("N")[..8].ToUpperInvariant();
    }

    /// <summary>Tabloda bir satır: tek bir video ve onun hakkındaki bildirimlerin özeti.</summary>
    public class ClipTicketRowDto
    {
        public Guid ClipId { get; set; }
        public string YoutubeId { get; set; } = string.Empty;
        public string? SourceTitle { get; set; }
        public string? SourceChannel { get; set; }
        public string Text { get; set; } = string.Empty;
        public int ReportCount { get; set; }
        public DateTime LastReportedAt { get; set; }

        /// <summary>Neden → adet (Quality, CaptionSync, Inappropriate, Other).</summary>
        public Dictionary<string, int> ReasonCounts { get; set; } = new();

        /// <summary>false ise video yayından kaldırılmış (pasif).</summary>
        public bool IsActive { get; set; }
    }

    public class TicketNoteDto
    {
        public string TicketNo { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string Note { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class ClipTicketDetailDto
    {
        public VideoClipDto Clip { get; set; } = new();
        public int ReportCount { get; set; }
        public Dictionary<string, int> ReasonCounts { get; set; } = new();
        public bool IsActive { get; set; }

        /// <summary>Sadece not bırakan kullanıcıların bildirimleri (en yeni üstte).</summary>
        public List<TicketNoteDto> Notes { get; set; } = new();
    }

    public class ResolveTicketRequest
    {
        /// <summary>"Remove" (yayından kaldır) veya "Keep" (yayında tut).</summary>
        public string Action { get; set; } = string.Empty;
    }

    public class UserNotificationDto
    {
        public Guid Id { get; set; }
        public string Type { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public bool IsRead { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}

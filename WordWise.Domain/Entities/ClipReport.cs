using WordWise.Domain.Enums;

namespace WordWise.Domain.Entities
{
    /// <summary>Öğrencinin bir klibi bildirmesi. Kullanıcı başına klip başına tek kayıt tutulur.</summary>
    public class ClipReport : BaseEntity
    {
        public Guid ClipId { get; set; }
        public VideoClip Clip { get; set; } = null!;

        public Guid UserId { get; set; }

        public ClipReportReason Reason { get; set; }
        public string? Note { get; set; }

        /// <summary>true ise bildiren kullanıcıya bu klip bir daha gösterilmez (varsayılan); false ise bildirse de görmeye devam eder.</summary>
        public bool HideFromReporter { get; set; } = true;

        /// <summary>"Open" (admin incelemesi bekliyor) veya "Resolved".</summary>
        public string Status { get; set; } = "Open";

        /// <summary>Admin kararı: "Removed" (video yayından kaldırıldı) veya "Kept" (yayında tutuldu). Açık ticket'ta boş.</summary>
        public string? Resolution { get; set; }

        public DateTime? ResolvedAt { get; set; }
    }
}

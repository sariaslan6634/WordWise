namespace WordWise.Domain.Entities
{
    /// <summary>Kullanıcıya gönderilen uygulama içi bildirim (örn. bildirdiği video kaldırıldığında teşekkür mesajı).</summary>
    public class UserNotification : BaseEntity
    {
        public Guid UserId { get; set; }

        /// <summary>Örn. "TicketResolved".</summary>
        public string Type { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;

        public bool IsRead { get; set; }
    }
}

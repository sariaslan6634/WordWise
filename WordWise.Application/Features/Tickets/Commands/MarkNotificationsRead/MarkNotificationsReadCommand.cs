using MediatR;
using Microsoft.EntityFrameworkCore;
using WordWise.Application.Common.Interfaces;

namespace WordWise.Application.Features.Tickets.Commands.MarkNotificationsRead
{
    /// <summary>NotificationId verilirse yalnızca o bildirim, verilmezse kullanıcının tüm bildirimleri okundu olur.</summary>
    public record MarkNotificationsReadCommand(Guid UserId, Guid? NotificationId = null) : IRequest<Unit>;

    public class MarkNotificationsReadCommandHandler(IWordWiseDbContext _context)
        : IRequestHandler<MarkNotificationsReadCommand, Unit>
    {
        public async Task<Unit> Handle(MarkNotificationsReadCommand request, CancellationToken cancellationToken)
        {
            var unread = await _context.UserNotifications
                .Where(n => n.UserId == request.UserId && !n.IsRead && (request.NotificationId == null || n.Id == request.NotificationId))
                .ToListAsync(cancellationToken);

            foreach (var item in unread) item.IsRead = true;
            if (unread.Count > 0) await _context.SaveChangesAsync(cancellationToken);
            return Unit.Value;
        }
    }
}

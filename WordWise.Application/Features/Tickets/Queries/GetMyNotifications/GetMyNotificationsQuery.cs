using MediatR;
using Microsoft.EntityFrameworkCore;
using WordWise.Application.Common.Interfaces;
using WordWise.Application.Features.Tickets.Dtos;

namespace WordWise.Application.Features.Tickets.Queries.GetMyNotifications
{
    public record GetMyNotificationsQuery(Guid UserId, int Take = 20) : IRequest<List<UserNotificationDto>>;

    public class GetMyNotificationsQueryHandler(IWordWiseDbContext _context)
        : IRequestHandler<GetMyNotificationsQuery, List<UserNotificationDto>>
    {
        public Task<List<UserNotificationDto>> Handle(GetMyNotificationsQuery request, CancellationToken cancellationToken) =>
            _context.UserNotifications
                .Where(n => n.UserId == request.UserId)
                .OrderByDescending(n => n.CreatedAt)
                .Take(Math.Clamp(request.Take, 1, 50))
                .Select(n => new UserNotificationDto
                {
                    Id = n.Id,
                    Type = n.Type,
                    Title = n.Title,
                    Message = n.Message,
                    IsRead = n.IsRead,
                    CreatedAt = n.CreatedAt,
                })
                .ToListAsync(cancellationToken);
    }
}

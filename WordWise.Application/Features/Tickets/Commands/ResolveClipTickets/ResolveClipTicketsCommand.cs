using MediatR;
using Microsoft.EntityFrameworkCore;
using WordWise.Application.Common.Exceptions;
using WordWise.Application.Common.Interfaces;
using WordWise.Application.Features.Tickets.Dtos;
using WordWise.Domain.Entities;

namespace WordWise.Application.Features.Tickets.Commands.ResolveClipTickets
{
    /// <param name="Action">"Remove": videoyu yayından kaldır (pasif yap) ve bildirenlere teşekkür bildirimi gönder; "Keep": yayında tut.</param>
    public record ResolveClipTicketsCommand(Guid ClipId, string Action) : IRequest<int>;

    /// <summary>Bir videonun tüm açık ticket'larını kapatır. Dönen değer: kapatılan ticket sayısı.</summary>
    public class ResolveClipTicketsCommandHandler(IWordWiseDbContext _context)
        : IRequestHandler<ResolveClipTicketsCommand, int>
    {
        public async Task<int> Handle(ResolveClipTicketsCommand request, CancellationToken cancellationToken)
        {
            var remove = request.Action.Equals("Remove", StringComparison.OrdinalIgnoreCase);
            if (!remove && !request.Action.Equals("Keep", StringComparison.OrdinalIgnoreCase))
                throw new BusinessException("Geçersiz işlem. 'Remove' veya 'Keep' olmalı.");

            var clip = await _context.VideoClips.FirstOrDefaultAsync(c => c.Id == request.ClipId, cancellationToken)
                ?? throw new NotFoundException(nameof(VideoClip), request.ClipId);

            var open = await _context.ClipReports
                .Where(r => r.ClipId == clip.Id && r.Status == "Open")
                .ToListAsync(cancellationToken);

            var now = DateTime.UtcNow;

            if (remove)
            {
                // Pasif: öğrenci sorgularının hepsi IsRejected klipleri dışarıda bırakır.
                clip.IsRejected = true;
                clip.IsPublished = false;
            }

            foreach (var report in open)
            {
                report.Status = "Resolved";
                report.Resolution = remove ? "Removed" : "Kept";
                report.ResolvedAt = now;

                if (remove)
                {
                    await _context.UserNotifications.AddAsync(new UserNotification
                    {
                        UserId = report.UserId,
                        Type = "TicketResolved",
                        Title = "Ticket'ınız sonuçlandı",
                        Message = $"{TicketCode.From(report.Id)} numaralı ticket'ınız sayesinde video yayından kaldırıldı. Desteğiniz için teşekkürler!",
                    }, cancellationToken);
                }
            }

            await _context.SaveChangesAsync(cancellationToken);
            return open.Count;
        }
    }
}

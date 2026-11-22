using MediatR;
using Microsoft.EntityFrameworkCore;
using WordWise.Application.Common.Exceptions;
using WordWise.Application.Common.Interfaces;
using WordWise.Application.Features.Clips.Dtos;
using WordWise.Application.Features.Tickets.Dtos;
using WordWise.Domain.Entities;

namespace WordWise.Application.Features.Tickets.Queries.GetClipTicketDetail
{
    public record GetClipTicketDetailQuery(Guid ClipId, string Status = "open") : IRequest<ClipTicketDetailDto>;

    public class GetClipTicketDetailQueryHandler(IWordWiseDbContext _context)
        : IRequestHandler<GetClipTicketDetailQuery, ClipTicketDetailDto>
    {
        public async Task<ClipTicketDetailDto> Handle(GetClipTicketDetailQuery request, CancellationToken cancellationToken)
        {
            var status = request.Status.Equals("resolved", StringComparison.OrdinalIgnoreCase) ? "Resolved" : "Open";

            var clip = await _context.VideoClips.FirstOrDefaultAsync(c => c.Id == request.ClipId, cancellationToken)
                ?? throw new NotFoundException(nameof(VideoClip), request.ClipId);

            var reports = await _context.ClipReports
                .Where(r => r.ClipId == clip.Id && r.Status == status)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync(cancellationToken);

            return new ClipTicketDetailDto
            {
                Clip = VideoClipMapper.ToDto(clip),
                IsActive = !clip.IsRejected,
                ReportCount = reports.Count,
                ReasonCounts = reports.GroupBy(r => r.Reason.ToString()).ToDictionary(g => g.Key, g => g.Count()),
                Notes = reports
                    .Where(r => !string.IsNullOrWhiteSpace(r.Note))
                    .Select(r => new TicketNoteDto
                    {
                        TicketNo = TicketCode.From(r.Id),
                        Reason = r.Reason.ToString(),
                        Note = r.Note!,
                        CreatedAt = r.UpdatedAt ?? r.CreatedAt,
                    })
                    .ToList(),
            };
        }
    }
}

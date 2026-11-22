using MediatR;
using Microsoft.EntityFrameworkCore;
using WordWise.Application.Common.Interfaces;
using WordWise.Application.Common.Models;
using WordWise.Application.Features.Tickets.Dtos;

namespace WordWise.Application.Features.Tickets.Queries.GetClipTickets
{
    /// <param name="Status">"open" (varsayılan) veya "resolved".</param>
    public record GetClipTicketsQuery(string Status = "open", int Page = 1, int PageSize = 10)
        : IRequest<PagedResponse<ClipTicketRowDto>>;

    public class GetClipTicketsQueryHandler(IWordWiseDbContext _context)
        : IRequestHandler<GetClipTicketsQuery, PagedResponse<ClipTicketRowDto>>
    {
        public async Task<PagedResponse<ClipTicketRowDto>> Handle(GetClipTicketsQuery request, CancellationToken cancellationToken)
        {
            var status = request.Status.Equals("resolved", StringComparison.OrdinalIgnoreCase) ? "Resolved" : "Open";
            var page = Math.Max(1, request.Page);
            var pageSize = Math.Clamp(request.PageSize, 1, 50);

            var reports = _context.ClipReports.Where(r => r.Status == status);

            var totalCount = await reports.Select(r => r.ClipId).Distinct().CountAsync(cancellationToken);

            // En çok bildirilen video en üstte; eşitlikte en son bildirilen önce.
            var groups = await reports
                .GroupBy(r => r.ClipId)
                .Select(g => new { ClipId = g.Key, Count = g.Count(), Last = g.Max(r => r.CreatedAt) })
                .OrderByDescending(g => g.Count)
                .ThenByDescending(g => g.Last)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            var ids = groups.Select(g => g.ClipId).ToList();
            var clips = await _context.VideoClips.Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken);
            var reasonRows = await reports.Where(r => ids.Contains(r.ClipId))
                .GroupBy(r => new { r.ClipId, r.Reason })
                .Select(g => new { g.Key.ClipId, g.Key.Reason, Count = g.Count() })
                .ToListAsync(cancellationToken);

            var items = new List<ClipTicketRowDto>();
            foreach (var group in groups)
            {
                if (!clips.TryGetValue(group.ClipId, out var clip)) continue;
                items.Add(new ClipTicketRowDto
                {
                    ClipId = clip.Id,
                    YoutubeId = clip.YoutubeId,
                    SourceTitle = clip.SourceTitle,
                    SourceChannel = clip.SourceChannel,
                    Text = clip.Text,
                    ReportCount = group.Count,
                    LastReportedAt = group.Last,
                    IsActive = !clip.IsRejected,
                    ReasonCounts = reasonRows.Where(r => r.ClipId == clip.Id).ToDictionary(r => r.Reason.ToString(), r => r.Count),
                });
            }

            return PagedResponse<ClipTicketRowDto>.Create(items, totalCount, page, pageSize);
        }
    }
}

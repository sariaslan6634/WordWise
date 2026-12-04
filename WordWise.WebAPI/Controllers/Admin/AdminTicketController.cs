using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using WordWise.Application.Common.Models;
using WordWise.Application.Features.Clips.Commands.ReviewClip;
using WordWise.Application.Features.Clips.Dtos;
using WordWise.Application.Features.Tickets.Commands.ResolveClipTickets;
using WordWise.Application.Features.Tickets.Dtos;
using WordWise.Application.Features.Tickets.Queries.GetClipTicketDetail;
using WordWise.Application.Features.Tickets.Queries.GetClipTickets;

namespace WordWise.WebAPI.Controllers.Admin
{
    /// <summary>Öğrencilerin bildirdiği videolar (ticket'lar): en çok bildirilen üstte.</summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class AdminTicketController(IMediator _mediator) : ControllerBase
    {
        [HttpGet]
        [ProducesResponseType(typeof(ApiResponse<PagedResponse<ClipTicketRowDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> List(
            [FromQuery] string status = "open",
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10,
            CancellationToken cancellationToken = default)
        {
            var result = await _mediator.Send(new GetClipTicketsQuery(status, page, pageSize), cancellationToken);
            return Ok(ApiResponse<PagedResponse<ClipTicketRowDto>>.Ok(result));
        }

        [HttpGet("{clipId:guid}")]
        [ProducesResponseType(typeof(ApiResponse<ClipTicketDetailDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Detail(
            Guid clipId,
            [FromQuery] string status = "open",
            CancellationToken cancellationToken = default)
        {
            var result = await _mediator.Send(new GetClipTicketDetailQuery(clipId, status), cancellationToken);
            return Ok(ApiResponse<ClipTicketDetailDto>.Ok(result));
        }

        /// <summary>Remove: videoyu yayından kaldırır ve bildirenlere bildirim gönderir. Keep: yayında tutar.</summary>
        /// <summary>
        /// Bildirilen klibin başlangıç/bitiş saniyesini düzeltir. Video klipleri sayfasından farkı: YAYINDAKİ klip de düzenlenebilir
        /// (ticket genellikle yayındaki klip içindir). Altyazı bilgisi için AdminVideo/clips/by-video/{id}/burned-in kullanılır.
        /// </summary>
        [HttpPut("{clipId:guid}/timing")]
        [ProducesResponseType(typeof(ApiResponse<VideoClipDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> AdjustTiming(Guid clipId, [FromBody] AdjustClipTimingRequest request, CancellationToken cancellationToken)
        {
            var clip = await _mediator.Send(new AdjustClipTimingCommand(clipId, request.StartSec, request.EndSec, AllowPublished: true), cancellationToken);
            return Ok(ApiResponse<VideoClipDto>.Ok(clip, "Klibin süresi güncellendi."));
        }

        [HttpPost("{clipId:guid}/resolve")]
        [ProducesResponseType(typeof(ApiResponse<int>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Resolve(
            Guid clipId,
            [FromBody] ResolveTicketRequest request,
            CancellationToken cancellationToken)
        {
            var closed = await _mediator.Send(new ResolveClipTicketsCommand(clipId, request.Action), cancellationToken);
            return Ok(ApiResponse<int>.Ok(closed));
        }
    }
}

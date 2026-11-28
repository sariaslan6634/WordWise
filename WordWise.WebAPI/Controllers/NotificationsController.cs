using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using WordWise.Application.Common.Models;
using WordWise.Application.Features.Tickets.Commands.MarkNotificationsRead;
using WordWise.Application.Features.Tickets.Dtos;
using WordWise.Application.Features.Tickets.Queries.GetMyNotifications;

namespace WordWise.WebAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class NotificationsController(IMediator _mediator) : ControllerBase
    {
        private Guid UserId => Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

        [HttpGet]
        [ProducesResponseType(typeof(ApiResponse<List<UserNotificationDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Mine(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetMyNotificationsQuery(UserId), cancellationToken);
            return Ok(ApiResponse<List<UserNotificationDto>>.Ok(result));
        }

        [HttpPost("{id:guid}/read")]
        [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
        public async Task<IActionResult> ReadOne(Guid id, CancellationToken cancellationToken)
        {
            await _mediator.Send(new MarkNotificationsReadCommand(UserId, id), cancellationToken);
            return Ok(ApiResponse.OkNoData("Bildirim okundu olarak işaretlendi."));
        }

        [HttpPost("read-all")]
        [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
        public async Task<IActionResult> ReadAll(CancellationToken cancellationToken)
        {
            await _mediator.Send(new MarkNotificationsReadCommand(UserId), cancellationToken);
            return Ok(ApiResponse.OkNoData("Bildirimler okundu olarak işaretlendi."));
        }
    }
}

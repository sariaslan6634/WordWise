using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using WordWise.Application.Common.Exceptions;
using WordWise.Application.Common.Models;
using WordWise.Application.Features.Games.Parolla;
using WordWise.Application.Features.Games.Wordle;
using WordWise.Application.Features.Games.Stats;
using WordWise.Domain.Enums;

namespace WordWise.WebAPI.Controllers
{
    /// <summary>Oyunlar (Parolla), Writing sonuç kaydı, istatistikler ve sıralama.</summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class GamesController(IMediator _mediator) : ControllerBase
    {
        private Guid UserId => Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

        public record ParollaGuessRequest(string? Answer);
        public record WordleGuessRequest(string? Guess);
        public record GameResultRequest(string Game, bool Success, string? Label, bool UsedHint = false);

        private static GameType ParseGame(string? value) =>
            Enum.TryParse<GameType>(value, true, out var game) && Enum.IsDefined(game)
                ? game
                : throw new BusinessException("Bilinmeyen oyun.");

        // ---- Parolla ----

        [HttpGet("parolla")]
        [ProducesResponseType(typeof(ApiResponse<ParollaDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Parolla(CancellationToken cancellationToken) =>
            Ok(ApiResponse<ParollaDto>.Ok(await _mediator.Send(new GetParollaQuery(UserId), cancellationToken)));

        [HttpPost("parolla/start")]
        [ProducesResponseType(typeof(ApiResponse<ParollaDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> StartParolla(CancellationToken cancellationToken) =>
            Ok(ApiResponse<ParollaDto>.Ok(await _mediator.Send(new StartParollaCommand(UserId), cancellationToken)));

        [HttpPost("parolla/guess")]
        [ProducesResponseType(typeof(ApiResponse<ParollaDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Guess([FromBody] ParollaGuessRequest request, CancellationToken cancellationToken) =>
            Ok(ApiResponse<ParollaDto>.Ok(await _mediator.Send(new ParollaActionCommand(UserId, ParollaAction.Guess, request.Answer), cancellationToken)));

        /// <summary>Otomatik kabul: yazı cevapla eşleşirse doğru sayılır; eşleşmezse hiçbir şey olmaz.</summary>
        [HttpPost("parolla/match")]
        [ProducesResponseType(typeof(ApiResponse<ParollaDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Match([FromBody] ParollaGuessRequest request, CancellationToken cancellationToken) =>
            Ok(ApiResponse<ParollaDto>.Ok(await _mediator.Send(new ParollaActionCommand(UserId, ParollaAction.Match, request.Answer), cancellationToken)));

        [HttpGet("parolla/insights")]
        [ProducesResponseType(typeof(ApiResponse<ParollaInsightsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Insights(CancellationToken cancellationToken) =>
            Ok(ApiResponse<ParollaInsightsDto>.Ok(await _mediator.Send(new GetParollaInsightsQuery(UserId), cancellationToken)));

        [HttpPost("parolla/pass")]
        [ProducesResponseType(typeof(ApiResponse<ParollaDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Pass(CancellationToken cancellationToken) =>
            Ok(ApiResponse<ParollaDto>.Ok(await _mediator.Send(new ParollaActionCommand(UserId, ParollaAction.Pass), cancellationToken)));

        [HttpPost("parolla/hint")]
        [ProducesResponseType(typeof(ApiResponse<ParollaHintDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Hint([FromBody] ParollaGuessRequest request, CancellationToken cancellationToken) =>
            Ok(ApiResponse<ParollaHintDto>.Ok(await _mediator.Send(new ParollaHintCommand(UserId, request.Answer), cancellationToken)));

        // ---- Wordle ----

        [HttpGet("wordle")]
        [ProducesResponseType(typeof(ApiResponse<WordleDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Wordle(CancellationToken cancellationToken) =>
            Ok(ApiResponse<WordleDto>.Ok(await _mediator.Send(new GetWordleQuery(UserId), cancellationToken)));

        [HttpPost("wordle/guess")]
        [ProducesResponseType(typeof(ApiResponse<WordleDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> WordleGuess([FromBody] WordleGuessRequest request, CancellationToken cancellationToken) =>
            Ok(ApiResponse<WordleDto>.Ok(await _mediator.Send(new WordleGuessCommand(UserId, request.Guess), cancellationToken)));

        /// <summary>Yalnızca test modunda: biten oyunu yeni kelimeyle yeniden başlatır.</summary>
        [HttpPost("wordle/restart")]
        [ProducesResponseType(typeof(ApiResponse<WordleDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> WordleRestart(CancellationToken cancellationToken) =>
            Ok(ApiResponse<WordleDto>.Ok(await _mediator.Send(new RestartWordleCommand(UserId), cancellationToken)));

        // ---- Sonuç kaydı (yalnızca Writing) ----

        [HttpPost("results")]
        [ProducesResponseType(typeof(ApiResponse<int>), StatusCodes.Status200OK)]
        public async Task<IActionResult> RecordResult([FromBody] GameResultRequest request, CancellationToken cancellationToken)
        {
            var points = await _mediator.Send(new RecordGameResultCommand(UserId, ParseGame(request.Game), request.Success, request.Label, request.UsedHint), cancellationToken);
            return Ok(ApiResponse<int>.Ok(points, "Sonuç kaydedildi."));
        }

        // ---- İstatistik / sıralama ----

        [HttpGet("points")]
        [ProducesResponseType(typeof(ApiResponse<int>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Points(CancellationToken cancellationToken) =>
            Ok(ApiResponse<int>.Ok(await _mediator.Send(new GetMyPointsQuery(UserId), cancellationToken)));

        [HttpGet("stats")]
        [ProducesResponseType(typeof(ApiResponse<StatsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Stats([FromQuery] int days = 30, CancellationToken cancellationToken = default) =>
            Ok(ApiResponse<StatsDto>.Ok(await _mediator.Send(new GetMyStatsQuery(UserId, days), cancellationToken)));

        [HttpGet("stats/details")]
        [ProducesResponseType(typeof(ApiResponse<List<StatsDetailDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> StatsDetails([FromQuery] string day, [FromQuery] string game, CancellationToken cancellationToken) =>
            Ok(ApiResponse<List<StatsDetailDto>>.Ok(await _mediator.Send(new GetMyStatsDetailsQuery(UserId, day, ParseGame(game)), cancellationToken)));

        [HttpGet("rankings")]
        [ProducesResponseType(typeof(ApiResponse<RankingsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Rankings([FromQuery] string period = "today", [FromQuery] string? game = null, CancellationToken cancellationToken = default) =>
            Ok(ApiResponse<RankingsDto>.Ok(
                await _mediator.Send(new GetRankingsQuery(UserId, period, string.IsNullOrWhiteSpace(game) ? null : ParseGame(game)), cancellationToken)));
    }
}

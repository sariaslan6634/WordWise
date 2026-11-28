using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using WordWise.Application.Common.Models;
using WordWise.Application.Features.Clips.Commands.GenerateClips;
using WordWise.Application.Features.Clips.Commands.ReviewClip;
using WordWise.Application.Features.Clips.Commands.CheckLanguage;
using WordWise.Application.Features.Clips.Commands.RunDiscovery;
using WordWise.Application.Features.Clips.Models;
using WordWise.Application.Features.Clips.Services;
using WordWise.Application.Features.Clips.Dtos;
using WordWise.Application.Features.Clips.Queries.GetClips;
using WordWise.Application.Features.Videos.Commands.ApproveVideoCandidate;
using WordWise.Application.Features.Videos.Commands.FetchVideoCandidates;
using WordWise.Application.Features.Videos.Commands.RejectVideoCandidate;
using WordWise.Application.Features.Videos.Dtos;
using WordWise.Application.Features.Videos.Queries.GetVideoCandidateReview;
using WordWise.Application.Features.Videos.Queries.GetVideoCandidatesByWordId;

namespace WordWise.WebAPI.Controllers.Admin
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class AdminVideoController(IMediator _mediator) : ControllerBase
    {
        [HttpGet("candidates/{wordId:guid}")]
        [ProducesResponseType(typeof(ApiResponse<List<VideoCandidateDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetCandidates(
            Guid wordId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetVideoCandidatesByWordIdQuery(wordId), cancellationToken);

            return Ok(ApiResponse<List<VideoCandidateDto>>.Ok(result));
        }

        [HttpGet("candidates/{candidateId:guid}/review")]
        [ProducesResponseType(typeof(ApiResponse<VideoCandidateReviewDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetCandidateReview(
            Guid candidateId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetVideoCandidateReviewQuery(candidateId), cancellationToken);

            return Ok(ApiResponse<VideoCandidateReviewDto>.Ok(result));
        }

        [HttpPost("fetch-candidates/{wordId:guid}")]
        [ProducesResponseType(typeof(ApiResponse<int>), StatusCodes.Status200OK)]
        public async Task<IActionResult> FetchCandidates(
            Guid wordId,
            CancellationToken cancellationToken)
        {
            var count = await _mediator.Send(
                new FetchVideoCandidatesCommand(wordId), cancellationToken);

            return Ok(ApiResponse<int>.Ok(count, $"{count} video candidates fetched."));
        }

        /// <summary>Kelimeden bağımsız: bir YouTube bağlantısından/kimliğinden klip üretir.</summary>
        [HttpPost("clips/from-video")]
        [ProducesResponseType(typeof(ApiResponse<List<VideoClipDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GenerateClipsFromVideo(
            [FromBody] GenerateClipsFromVideoDto dto,
            CancellationToken cancellationToken)
        {
            var clips = await _mediator.Send(new GenerateClipsFromVideoCommand(dto.Url), cancellationToken);
            var passed = clips.Count(c => c.QcStatus == "Passed");
            return Ok(ApiResponse<List<VideoClipDto>>.Ok(clips, $"{clips.Count} clips generated, {passed} passed quality control."));
        }

        /// <summary>Otomatik keşif ajanını hemen bir kez çalıştırır (zamanlayıcıyı beklemeden).</summary>
        [HttpPost("auto-discovery/run")]
        [ProducesResponseType(typeof(ApiResponse<DiscoveryRunResult>), StatusCodes.Status200OK)]
        public async Task<IActionResult> RunAutoDiscovery(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new RunDiscoveryCommand(), cancellationToken);
            return Ok(ApiResponse<DiscoveryRunResult>.Ok(result,
                $"{result.VideosProcessed} videos processed, {result.ClipsCreated} clips created, {result.ClipsPublished} published."));
        }

        /// <summary>"Klip getir" butonunun kalan tıklama hakkı ve (hak bittiyse) tekrar tıklanabileceği an.</summary>
        [HttpGet("auto-discovery/status")]
        [ProducesResponseType(typeof(ApiResponse<DiscoveryRunStatus>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAutoDiscoveryStatus(CancellationToken cancellationToken)
        {
            var status = await _mediator.Send(new GetDiscoveryRunStatusQuery(), cancellationToken);
            return Ok(ApiResponse<DiscoveryRunStatus>.Ok(status));
        }

        [HttpGet("clips")]
        [ProducesResponseType(typeof(ApiResponse<List<VideoClipDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetRecentClips(CancellationToken cancellationToken)
        {
            var clips = await _mediator.Send(new GetRecentClipsQuery(), cancellationToken);
            return Ok(ApiResponse<List<VideoClipDto>>.Ok(clips));
        }

        /// <summary>Dil kontrolü durumu: henüz kontrol edilmemiş video sayısı (0 ise "Kontrol et" butonu pasif).</summary>
        [HttpGet("clips/language-check/status")]
        [ProducesResponseType(typeof(ApiResponse<LanguageCheckStatusDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> LanguageCheckStatus(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetLanguageCheckStatusQuery(), cancellationToken);
            return Ok(ApiResponse<LanguageCheckStatusDto>.Ok(result));
        }

        /// <summary>Kontrol edilmemiş ilk 50 videonun klip dilini kontrol eder; İngilizce olmayanları pasife alır. Her tıklamada sıradaki 50 video alınır.</summary>
        [HttpPost("clips/language-check")]
        [ProducesResponseType(typeof(ApiResponse<LanguageCheckResultDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> CheckClipLanguages(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CheckClipLanguagesCommand(), cancellationToken);
            return Ok(ApiResponse<LanguageCheckResultDto>.Ok(result,
                $"{result.CheckedVideos} video kontrol edildi, {result.FlaggedVideos} video İngilizce değil ({result.ClipsDeactivated} klip pasife alındı), {result.RemainingVideos} video kaldı."));
        }

        [HttpPost("clips/{clipId:guid}/publish")]
        [ProducesResponseType(typeof(ApiResponse<VideoClipDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> PublishClip(Guid clipId, CancellationToken cancellationToken)
        {
            var clip = await _mediator.Send(new PublishClipCommand(clipId), cancellationToken);
            return Ok(ApiResponse<VideoClipDto>.Ok(clip, "Clip published."));
        }

        /// <summary>Onay bekleyen klibin başlangıç/bitiş saniyesini elle ayarlar (yayındaki klip için hata döner).</summary>
        [HttpPut("clips/{clipId:guid}/timing")]
        [ProducesResponseType(typeof(ApiResponse<VideoClipDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> AdjustClipTiming(Guid clipId, [FromBody] AdjustClipTimingRequest request, CancellationToken cancellationToken)
        {
            var clip = await _mediator.Send(new AdjustClipTimingCommand(clipId, request.StartSec, request.EndSec), cancellationToken);
            return Ok(ApiResponse<VideoClipDto>.Ok(clip, "Clip timing updated."));
        }

        [HttpPost("clips/{clipId:guid}/reject")]
        [ProducesResponseType(typeof(ApiResponse<VideoClipDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> RejectClip(Guid clipId, CancellationToken cancellationToken)
        {
            var clip = await _mediator.Send(new RejectClipCommand(clipId), cancellationToken);
            return Ok(ApiResponse<VideoClipDto>.Ok(clip, "Clip rejected."));
        }

        /// <summary>Videonun kendi altyazısı varsa işaretler; öğrenciye bizim altyazımız gösterilmez.</summary>
        [HttpPost("clips/by-video/{youtubeId}/burned-in")]
        [ProducesResponseType(typeof(ApiResponse<int>), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetBurnedInCaptions(
            string youtubeId,
            [FromBody] SetBurnedInCaptionsRequest request,
            CancellationToken cancellationToken)
        {
            var count = await _mediator.Send(new SetBurnedInCaptionsCommand(youtubeId, request.Value), cancellationToken);
            return Ok(ApiResponse<int>.Ok(count, $"{count} clips updated."));
        }

        [HttpPost("candidates/{candidateId:guid}/approve")]
        [ProducesResponseType(typeof(ApiResponse<Guid>), StatusCodes.Status201Created)]
        public async Task<IActionResult> Approve(
            Guid candidateId,
            [FromBody] ApproveVideoCandidateDto dto,
            CancellationToken cancellationToken)
        {
            var adminId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

            var videoId = await _mediator.Send(
                new ApproveVideoCandidateCommand(
                    candidateId,
                    adminId,
                    dto.StartSec,
                    dto.EndSec,
                    dto.Transcript),
                cancellationToken);

            return StatusCode(201, ApiResponse<Guid>.Created(videoId, "Video approved and published."));
        }

        [HttpPost("candidates/{candidateId:guid}/reject")]
        [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Reject(
            Guid candidateId,
            CancellationToken cancellationToken)
        {
            await _mediator.Send(
                new RejectVideoCandidateCommand(candidateId), cancellationToken);

            return Ok(ApiResponse.OkNoData("Video candidate rejected."));
        }
    }
}

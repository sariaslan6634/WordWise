using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using WordWise.Application.Common.Models;
using WordWise.Application.Features.Words.Dtos;
using WordWise.Application.Features.Words.Queries.GetRandomWords;
using WordWise.Application.Features.Words.Queries.GetWordByText;
using WordWise.Application.Features.Words.Queries.SuggestWords;
using WordWise.Domain.Enums;

namespace WordWise.WebAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class WordsController(IMediator _mediator) : ControllerBase
    {
        /// <summary>Kelime Avı: rastgele kelimeler (kaydettiklerin gelmez; Türkçe karşılığı olanlar öncelikli).</summary>
        [HttpGet("random")]
        [ProducesResponseType(typeof(ApiResponse<List<HuntWordDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Random([FromQuery] int count = 15, CancellationToken cancellationToken = default)
        {
            var userId = Guid.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
            var result = await _mediator.Send(new GetRandomWordsQuery(userId, count), cancellationToken);
            return Ok(ApiResponse<List<HuntWordDto>>.Ok(result));
        }

        /// <summary>Arama kutusu önerileri: yazılan harflerle başlayan yayındaki kelimeler.</summary>
        [HttpGet("suggest")]
        [ProducesResponseType(typeof(ApiResponse<List<WordSuggestionDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Suggest(
            [FromQuery] string prefix = "",
            [FromQuery] int limit = 8,
            CancellationToken cancellationToken = default)
        {
            var result = await _mediator.Send(new SuggestWordsQuery(prefix ?? string.Empty, limit), cancellationToken);
            return Ok(ApiResponse<List<WordSuggestionDto>>.Ok(result));
        }

        /// <summary>
        /// Altyazıda tıklanan sözcüğün anlamı: önce sözcüğün kendisi, yoksa olası ana biçimleri (giving → give) aranır.
        /// </summary>
        [HttpGet("lookup")]
        [ProducesResponseType(typeof(ApiResponse<WordDetailDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Lookup([FromQuery] string text, CancellationToken cancellationToken)
        {
            var claim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            Guid? userId = Guid.TryParse(claim, out var parsed) ? parsed : null;
            var clicked = WordWise.Application.Features.Words.WordForms.Clean(text);

            // Kısaltma (I'd, we'll, don't, let's): açılımı ve yardımcı fiilin anlamı. "I'd" asla "id" (Freud) diye aranmaz.
            var contraction = WordWise.Application.Features.Words.Contractions.Find(clicked);
            if (contraction is not null)
            {
                var entry = await TryLookupAsync(contraction.LookupWord, userId, cancellationToken);
                if (entry is not null)
                {
                    entry.FormInfo = new WordFormInfoDto
                    {
                        Form = contraction.Form,
                        Base = contraction.LookupWord,
                        Description = contraction.Description,
                        Summary = contraction.Expansion,
                    };
                    return Ok(ApiResponse<WordDetailDto>.Ok(entry, "Kelime Bulundu."));
                }
            }

            // Düzensiz biçim (went → go, children → child, better → good): önce ana sözcüğün anlamı, üstüne biçim açıklaması.
            var irregular = WordWise.Application.Features.Words.IrregularForms.Find(clicked);
            if (irregular is not null)
            {
                var baseEntry = await TryLookupAsync(irregular.Base, userId, cancellationToken);
                if (baseEntry is not null)
                {
                    baseEntry.FormInfo = new WordFormInfoDto
                    {
                        Form = irregular.Form,
                        Base = irregular.Base,
                        Description = irregular.Description,
                        Summary = irregular.Summary,
                    };
                    // saw, left, found gibi sözcüklerin kendi anlamı da varsa kullanıcıya bağlantı olarak sunulur.
                    var own = await TryLookupAsync(clicked, userId, cancellationToken);
                    baseEntry.AlsoEntryText = own?.Text;
                    return Ok(ApiResponse<WordDetailDto>.Ok(baseEntry, "Kelime Bulundu."));
                }
            }

            foreach (var candidate in WordWise.Application.Features.Words.WordForms.Candidates(text).Take(12))
            {
                var result = await TryLookupAsync(candidate, userId, cancellationToken);
                if (result is null) continue; // sıradaki adayı dene

                if (!string.Equals(result.Text, clicked, StringComparison.OrdinalIgnoreCase))
                    result.FormInfo = new WordFormInfoDto
                    {
                        Form = clicked,
                        Base = result.Text,
                        Description = $"{clicked}, {result.Text} sözcüğünün çekimli hali",
                    };
                return Ok(ApiResponse<WordDetailDto>.Ok(result, "Kelime Bulundu."));
            }
            throw new WordWise.Application.Common.Exceptions.NotFoundException("Word", text);
        }

        private async Task<WordDetailDto?> TryLookupAsync(string word, Guid? userId, CancellationToken cancellationToken)
        {
            try { return await _mediator.Send(new GetWordByTextQuery(word, userId), cancellationToken); }
            catch (WordWise.Application.Common.Exceptions.NotFoundException) { return null; }
        }

        [HttpGet("search")]
        [ProducesResponseType(typeof(ApiResponse<WordDetailDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Search(
           [FromQuery] string text,
           CancellationToken cancellationToken)
        {
            var claim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            Guid? userId = Guid.TryParse(claim, out var parsed) ? parsed : null;
            var result = await _mediator.Send(new GetWordByTextQuery(text, userId), cancellationToken);
            return Ok(ApiResponse<WordDetailDto>.Ok(result, "Kelime Bulundu."));
        }
    }
}

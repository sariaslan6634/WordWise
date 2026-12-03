using MediatR;
using Microsoft.Extensions.Options;
using WordWise.Application.Common.Settings;
using WordWise.Application.Common.Exceptions;
using WordWise.Application.Features.Clips.Dtos;
using WordWise.Application.Features.Clips.Models;
using WordWise.Application.Features.Clips.Services;

namespace WordWise.Application.Features.Clips.Commands.GenerateClips
{
    /// <summary>
    /// Kelimeden bağımsız: herhangi bir YouTube bağlantısı/kimliğinden klip üretir. Keşif ajanındaki gibi videodaki TÜM uygun tek cümleler alınır
    /// (üst sınır ve en uzun video süresi AutoDiscovery ayarlarından: MaxClipsPerVideo, MaxVideoMinutes). Klipler admin onayı için yayınlanmadan kalır.
    /// </summary>
    public record GenerateClipsFromVideoCommand(string UrlOrId) : IRequest<List<VideoClipDto>>;

    public class GenerateClipsFromVideoCommandHandler(ClipGenerator _generator, IOptions<AutoDiscoverySettings> _options)
        : IRequestHandler<GenerateClipsFromVideoCommand, List<VideoClipDto>>
    {
        public async Task<List<VideoClipDto>> Handle(GenerateClipsFromVideoCommand request, CancellationToken cancellationToken)
        {
            var youtubeId = ClipGenerator.ExtractYoutubeId(request.UrlOrId)
                ?? throw new BusinessException("Geçerli bir YouTube bağlantısı veya video kimliği girin.");

            var settings = _options.Value;
            return await _generator.GenerateAsync(youtubeId, null, cancellationToken, autoPublish: false,
                options: ClipSelectorOptions.ForWholeVideo(Math.Max(1, settings.MaxClipsPerVideo)),
                maxVideoSeconds: Math.Max(1, settings.MaxVideoMinutes) * 60);
        }
    }
}

using MediatR;

namespace WordWise.Application.Features.Games.Parolla
{
    public record GetParollaQuery(Guid UserId) : IRequest<ParollaDto>;
    public record StartParollaCommand(Guid UserId) : IRequest<ParollaDto>;
    public record ParollaActionCommand(Guid UserId, ParollaAction Action, string? Answer = null) : IRequest<ParollaDto>;

    public record ParollaHintCommand(Guid UserId, string? Typed) : IRequest<ParollaHintDto>;

    public class ParollaHintCommandHandler(ParollaService _service) : IRequestHandler<ParollaHintCommand, ParollaHintDto>
    {
        public Task<ParollaHintDto> Handle(ParollaHintCommand request, CancellationToken cancellationToken) =>
            _service.HintAsync(request.UserId, request.Typed, cancellationToken);
    }

    public record GetParollaInsightsQuery(Guid UserId) : IRequest<ParollaInsightsDto>;

    public class GetParollaInsightsQueryHandler(ParollaService _service) : IRequestHandler<GetParollaInsightsQuery, ParollaInsightsDto>
    {
        public Task<ParollaInsightsDto> Handle(GetParollaInsightsQuery request, CancellationToken cancellationToken) =>
            _service.InsightsAsync(request.UserId, cancellationToken);
    }

    public class GetParollaQueryHandler(ParollaService _service) : IRequestHandler<GetParollaQuery, ParollaDto>
    {
        public Task<ParollaDto> Handle(GetParollaQuery request, CancellationToken cancellationToken) =>
            _service.GetAsync(request.UserId, cancellationToken);
    }

    public class StartParollaCommandHandler(ParollaService _service) : IRequestHandler<StartParollaCommand, ParollaDto>
    {
        public Task<ParollaDto> Handle(StartParollaCommand request, CancellationToken cancellationToken) =>
            _service.StartAsync(request.UserId, cancellationToken);
    }

    public class ParollaActionCommandHandler(ParollaService _service) : IRequestHandler<ParollaActionCommand, ParollaDto>
    {
        public Task<ParollaDto> Handle(ParollaActionCommand request, CancellationToken cancellationToken) =>
            _service.ActAsync(request.UserId, request.Action, request.Answer, cancellationToken);
    }
}

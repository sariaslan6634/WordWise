using MediatR;

namespace WordWise.Application.Features.Games.Wordle
{
    public record GetWordleQuery(Guid UserId) : IRequest<WordleDto>;
    public record WordleGuessCommand(Guid UserId, string? Guess) : IRequest<WordleDto>;
    public record RestartWordleCommand(Guid UserId) : IRequest<WordleDto>;

    public class GetWordleQueryHandler(WordleService _service) : IRequestHandler<GetWordleQuery, WordleDto>
    {
        public Task<WordleDto> Handle(GetWordleQuery request, CancellationToken cancellationToken) =>
            _service.GetAsync(request.UserId, cancellationToken);
    }

    public class WordleGuessCommandHandler(WordleService _service) : IRequestHandler<WordleGuessCommand, WordleDto>
    {
        public Task<WordleDto> Handle(WordleGuessCommand request, CancellationToken cancellationToken) =>
            _service.GuessAsync(request.UserId, request.Guess, cancellationToken);
    }

    public class RestartWordleCommandHandler(WordleService _service) : IRequestHandler<RestartWordleCommand, WordleDto>
    {
        public Task<WordleDto> Handle(RestartWordleCommand request, CancellationToken cancellationToken) =>
            _service.RestartAsync(request.UserId, cancellationToken);
    }
}

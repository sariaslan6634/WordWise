using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WordWise.Application.Common.Exceptions;
using WordWise.Application.Common.Interfaces;
using WordWise.Application.Common.Settings;
using WordWise.Application.Features.Games.Parolla;
using WordWise.Application.Features.Words.Queries.GetRandomWords;
using WordWise.Domain.Entities;
using WordWise.Domain.Enums;

namespace WordWise.Application.Features.Games.Wordle
{
    /// <summary>Günlük Wordle: gizli kelime seçimi, tahmin doğrulama, renklendirme ve puan.</summary>
    public class WordleService(IWordWiseDbContext _context, TimeProvider _time, IOptions<GameSettings>? _settings = null)
    {
        private const int CandidateWindow = 25;
        private bool Unlimited => _settings?.Value.ParollaUnlimited ?? false;

        public async Task<WordleDto> GetAsync(Guid userId, CancellationToken ct)
        {
            var now = _time.GetUtcNow().UtcDateTime;
            var game = await FindTodayAsync(userId, now, ct) ?? await CreateAsync(userId, now, ct);
            return await ToDtoAsync(game, now, ct);
        }

        public async Task<WordleDto> GuessAsync(Guid userId, string? guess, CancellationToken ct)
        {
            var now = _time.GetUtcNow().UtcDateTime;
            var game = await FindTodayAsync(userId, now, ct)
                ?? throw new BusinessException("Bugünkü Wordle henüz başlamadı.");
            if (game.FinishedAt is not null) throw new BusinessException("Bugünkü Wordle bitti. Yarın yeni kelime gelir.");

            var word = (guess ?? string.Empty).Trim().ToLowerInvariant();
            if (word.Length != WordleRules.WordLength || !ParollaPuzzleBuilder.IsPlainWord(word))
                throw new BusinessException("5 harfli bir İngilizce kelime yaz.");
            if (!await _context.Words.AnyAsync(w => w.IsPublished && !w.IsDeleted && w.Text == word, ct))
                throw new BusinessException("Kelime listesinde yok.");

            var guesses = ReadGuesses(game);
            guesses.Add(word);
            game.GuessesJson = JsonSerializer.Serialize(guesses);
            game.UpdatedAt = now;

            var won = word == game.Answer;
            if (won || guesses.Count >= WordleRules.MaxGuesses)
            {
                game.FinishedAt = now;
                game.Won = won;
                game.Points = won ? WordleEngine.PointsFor(guesses.Count) : 0;
                _context.GameResults.Add(new GameResult
                {
                    UserId = userId,
                    Game = GameType.Wordle,
                    DayKey = game.DayKey,
                    Success = won,
                    Points = game.Points,
                    Label = game.Answer,
                });
            }
            await _context.SaveChangesAsync(ct);
            return await ToDtoAsync(game, now, ct);
        }

        /// <summary>Yalnızca test modunda: biten oyun aynı satır üzerinde yeni bir kelimeyle sıfırlanır.</summary>
        public async Task<WordleDto> RestartAsync(Guid userId, CancellationToken ct)
        {
            var now = _time.GetUtcNow().UtcDateTime;
            var game = await FindTodayAsync(userId, now, ct);
            if (game is null) return await GetAsync(userId, ct);
            if (!Unlimited || game.FinishedAt is null) return await ToDtoAsync(game, now, ct);

            var picked = await PickAnswerAsync(game.DayKey + Guid.NewGuid().ToString("N"), ct);
            game.WordId = picked.Id;
            game.Answer = picked.Text;
            game.GuessesJson = "[]";
            game.FinishedAt = null;
            game.Won = false;
            game.Points = 0;
            game.UpdatedAt = now;
            await _context.SaveChangesAsync(ct);
            return await ToDtoAsync(game, now, ct);
        }

        // ---- yardımcılar ----

        private Task<WordleGame?> FindTodayAsync(Guid userId, DateTime now, CancellationToken ct)
        {
            var day = GameClock.DayKey(now);
            return _context.WordleGames.FirstOrDefaultAsync(g => g.UserId == userId && g.DayKey == day, ct);
        }

        private async Task<WordleGame> CreateAsync(Guid userId, DateTime now, CancellationToken ct)
        {
            var day = GameClock.DayKey(now);
            var picked = await PickAnswerAsync(day, ct);
            var game = new WordleGame { UserId = userId, DayKey = day, WordId = picked.Id, Answer = picked.Text };
            _context.WordleGames.Add(game);
            try
            {
                await _context.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Aynı anda iki istek: biri kazandı, diğeri onun oyununu okur.
                _context.WordleGames.Remove(game);
                return await FindTodayAsync(userId, now, ct) ?? throw new BusinessException("Wordle başlatılamadı.");
            }
            return game;
        }

        private sealed record Picked(Guid Id, string Text);

        /// <summary>Gün tohumuna göre havuzdan deterministik seçim (aynı gün herkese aynı kelime).</summary>
        private async Task<Picked> PickAnswerAsync(string seed, CancellationToken ct)
        {
            var pool = _context.Words.Where(w => w.IsPublished && !w.IsDeleted && w.Text.Length == WordleRules.WordLength);
            var total = await pool.CountAsync(ct);
            if (total == 0) throw new BusinessException("Wordle için yeterli kelime yok. Önce kelime havuzunu doldurun.");

            var start = (int)(ParollaPuzzleBuilder.StableHash(seed) % (uint)total);
            var picked = await PickPlainAsync(pool, start, ct);
            if (picked is null && start > 0) picked = await PickPlainAsync(pool, 0, ct);
            return picked ?? throw new BusinessException("Wordle için uygun kelime bulunamadı.");
        }

        private static async Task<Picked?> PickPlainAsync(IQueryable<Word> pool, int skip, CancellationToken ct)
        {
            var window = await pool.OrderBy(w => w.Id).Skip(skip).Take(CandidateWindow).Select(w => new { w.Id, w.Text }).ToListAsync(ct);
            var hit = window.FirstOrDefault(c => ParollaPuzzleBuilder.IsPlainWord(c.Text.ToLowerInvariant()));
            return hit is null ? null : new Picked(hit.Id, hit.Text.ToLowerInvariant());
        }

        private static List<string> ReadGuesses(WordleGame game)
        {
            try { return JsonSerializer.Deserialize<List<string>>(game.GuessesJson) ?? new(); }
            catch (JsonException) { return new(); }
        }

        private async Task<WordleDto> ToDtoAsync(WordleGame game, DateTime now, CancellationToken ct)
        {
            var finished = game.FinishedAt is not null;
            var dto = new WordleDto
            {
                Status = !finished ? "Playing" : game.Won ? "Won" : "Lost",
                DayKey = game.DayKey,
                Points = game.Points,
                CanRestart = finished && Unlimited,
                NextResetUtc = GameClock.NextResetUtc(now),
                Guesses = ReadGuesses(game).Select(g => new WordleGuessDto { Word = g, Marks = WordleEngine.Evaluate(game.Answer, g) }).ToList(),
            };
            if (!finished) return dto;

            dto.Answer = game.Answer;
            var word = await _context.Words.FirstOrDefaultAsync(w => w.Id == game.WordId, ct);
            dto.Word = new WordleResultWordDto
            {
                WordId = game.WordId,
                Definition = word?.Definition ?? string.Empty,
                Turkish = word is null ? new List<string>() : GetRandomWordsQueryHandler.TurkishOf(word),
                IsSaved = await _context.UserWords.AnyAsync(u => u.UserId == game.UserId && u.WordId == game.WordId, ct),
            };
            return dto;
        }
    }
}

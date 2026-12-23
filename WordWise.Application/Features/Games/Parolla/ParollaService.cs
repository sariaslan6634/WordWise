using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WordWise.Application.Common.Exceptions;
using WordWise.Application.Common.Interfaces;
using WordWise.Application.Common.Settings;
using WordWise.Domain.Entities;
using WordWise.Domain.Enums;

namespace WordWise.Application.Features.Games.Parolla
{
    /// <summary>Günlük Parolla oyununun yaşam döngüsü: durum, başlatma, tahmin / pas, süre dolması.</summary>
    public class ParollaService(IWordWiseDbContext _context, TimeProvider _time, IOptions<GameSettings>? _settings = null)
    {
        private bool Unlimited => _settings?.Value.ParollaUnlimited ?? false;

        public async Task<ParollaDto> GetAsync(Guid userId, CancellationToken ct)
        {
            var now = _time.GetUtcNow().UtcDateTime;
            var game = await FindTodayAsync(userId, now, ct);
            if (game is null) return NotStarted(now);

            var state = ParollaState.FromJson(game.StateJson);
            if (game.FinishedAt is null && IsExpired(game, now))
            {
                Expire(game, state, userId, now);
                await _context.SaveChangesAsync(ct);
            }
            return ToDto(game, state, now);
        }

        public async Task<ParollaDto> StartAsync(Guid userId, CancellationToken ct)
        {
            var now = _time.GetUtcNow().UtcDateTime;
            var existing = await FindTodayAsync(userId, now, ct);
            // Test modu: biten oyun yeniden başlatılabilir (kullanıcı+gün tek satır olduğu için aynı satır sıfırlanır).
            var restart = Unlimited && existing is not null && existing.FinishedAt is not null;
            if (existing is not null && !restart) return await GetAsync(userId, ct);

            var day = GameClock.DayKey(now);
            // Test modunda her seferinde farklı sorular gelsin diye tohum rastgeleleşir; normalde gün+harf sabittir.
            var letters = await ParollaPuzzleBuilder.BuildAsync(_context, Unlimited ? day + Guid.NewGuid().ToString("N") : day, ct);
            if (letters.Count < ParollaRules.MinLetters)
                throw new BusinessException("Parolla için yeterli kelime yok. Önce kelime havuzunu doldurun.");

            var state = new ParollaState { Letters = letters };
            state.Cursor = ParollaEngine.Next(state, -1);
            if (restart)
            {
                existing!.StartedAt = now;
                existing.FinishedAt = null;
                existing.StateJson = state.ToJson();
                existing.Points = 0;
                existing.UpdatedAt = now;
                await _context.SaveChangesAsync(ct);
                return ToDto(existing, state, now);
            }
            var game = new ParollaGame { UserId = userId, DayKey = day, StartedAt = now, StateJson = state.ToJson() };
            _context.ParollaGames.Add(game);
            try
            {
                await _context.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Aynı anda iki başlatma isteği: biri kazandı, diğeri onun oyununu okur.
                return await GetAsync(userId, ct);
            }
            return ToDto(game, state, now);
        }

        public async Task<ParollaDto> ActAsync(Guid userId, ParollaAction action, string? answer, CancellationToken ct)
        {
            var now = _time.GetUtcNow().UtcDateTime;
            var game = await FindTodayAsync(userId, now, ct)
                ?? throw new BusinessException("Bugünkü Parolla henüz başlamadı.");
            var state = ParollaState.FromJson(game.StateJson);

            if (game.FinishedAt is not null)
                throw new BusinessException("Bugünkü Parolla bitti. Yarın yeni oyun açılır.");

            if (IsExpired(game, now))
            {
                Expire(game, state, userId, now);
                await _context.SaveChangesAsync(ct);
                return ToDto(game, state, now);
            }

            if (state.Cursor < 0 || state.Cursor >= state.Letters.Count)
                throw new BusinessException("Oyun durumu bozuk.");

            var current = state.Letters[state.Cursor];
            // Otomatik kabul: yazı cevapla tam eşleşiyorsa doğru sayılır, eşleşmiyorsa hiçbir şey olmaz (ceza yok).
            if (action == ParollaAction.Match && ParollaEngine.Normalize(answer) != current.Answer)
                return ToDto(game, state, now);

            if (action is ParollaAction.Guess or ParollaAction.Match)
            {
                if (string.IsNullOrWhiteSpace(answer)) throw new BusinessException("Bir cevap yaz ya da pas geç.");
                var correct = ParollaEngine.Normalize(answer) == current.Answer;
                var retry = current.Status == ParollaStatus.Wrong; // üçüncü tur: önceki yanlış zaten başarısız olarak kaydedildi
                current.Status = correct ? ParollaStatus.Correct : ParollaStatus.Wrong;
                if (correct || !retry) AddResult(userId, game.DayKey, correct, current);
            }
            else if (current.Status == ParollaStatus.Pending)
            {
                current.Status = ParollaStatus.Passed; // ilk turda pas: sona kalır, puan/başarısızlık yazılmaz
            }
            else
            {
                var retry = current.Status == ParollaStatus.Wrong;
                current.Status = ParollaStatus.Failed; // ikinci/üçüncü turda pas yok: vazgeçmek başarısızlıktır
                if (!retry) AddResult(userId, game.DayKey, false, current);
            }

            state.Cursor = ParollaEngine.Next(state, state.Cursor);
            if (state.Cursor < 0) game.FinishedAt = now;
            game.StateJson = state.ToJson();
            game.Points = Points(state);
            game.UpdatedAt = now;
            await _context.SaveChangesAsync(ct);
            return ToDto(game, state, now);
        }

        public async Task<ParollaHintDto> HintAsync(Guid userId, string? typed, CancellationToken ct)
        {
            var now = _time.GetUtcNow().UtcDateTime;
            var game = await FindTodayAsync(userId, now, ct)
                ?? throw new BusinessException("Bugünkü Parolla henüz başlamadı.");
            if (game.FinishedAt is not null || IsExpired(game, now))
                throw new BusinessException("Bugünkü Parolla bitti.");

            var state = ParollaState.FromJson(game.StateJson);
            if (state.Cursor < 0 || state.Cursor >= state.Letters.Count)
                throw new BusinessException("Oyun durumu bozuk.");

            return new ParollaHintDto { Prefix = ParollaEngine.HintPrefix(state.Letters[state.Cursor].Answer, typed) };
        }

        /// <summary>Bitmiş bugünkü oyunun karşılaştırmaları: diğer oyuncularla süre/doğru, kelime bazında bilinme oranı.</summary>
        public async Task<ParollaInsightsDto> InsightsAsync(Guid userId, CancellationToken ct)
        {
            var now = _time.GetUtcNow().UtcDateTime;
            var game = await FindTodayAsync(userId, now, ct)
                ?? throw new BusinessException("Bugünkü Parolla henüz başlamadı.");
            var state = ParollaState.FromJson(game.StateJson);
            if (game.FinishedAt is null && IsExpired(game, now))
            {
                Expire(game, state, userId, now);
                await _context.SaveChangesAsync(ct);
            }
            if (game.FinishedAt is null) throw new BusinessException("Karşılaştırma oyun bitince açılır.");

            var dto = new ParollaInsightsDto
            {
                MyCorrect = state.Letters.Count(l => l.Status == ParollaStatus.Correct),
                MySeconds = (int)(game.FinishedAt.Value - game.StartedAt).TotalSeconds,
            };

            var others = await _context.ParollaGames
                .Where(g => g.DayKey == game.DayKey && g.FinishedAt != null && g.UserId != userId)
                .Select(g => new { g.StartedAt, g.FinishedAt, g.Points })
                .Take(5000)
                .ToListAsync(ct);
            dto.OtherPlayers = others.Count;
            if (others.Count > 0)
            {
                dto.AverageCorrect = Math.Round(others.Average(o => (double)o.Points / GamePoints.ParollaCorrect), 1);
                dto.AverageSeconds = Math.Round(others.Average(o => (o.FinishedAt!.Value - o.StartedAt).TotalSeconds), 0);
            }

            var labels = state.Letters.Select(Label).ToList();
            var perLabel = await _context.GameResults
                .Where(r => r.Game == GameType.Parolla && labels.Contains(r.Label))
                .GroupBy(r => r.Label)
                .Select(g => new { Label = g.Key, Attempts = g.Count(), Known = g.Count(r => r.Success) })
                .ToListAsync(ct);
            var wordIds = state.Letters.Select(l => l.WordId).ToList();
            var saved = (await _context.UserWords
                .Where(u => u.UserId == userId && wordIds.Contains(u.WordId))
                .Select(u => u.WordId)
                .ToListAsync(ct)).ToHashSet();

            dto.Words = state.Letters.Select(l =>
            {
                var stat = perLabel.FirstOrDefault(p => p.Label == Label(l));
                var attempts = stat?.Attempts ?? 0;
                return new ParollaWordInsightDto
                {
                    Letter = l.Letter,
                    Word = l.Answer,
                    WordId = l.WordId,
                    Status = l.Status.ToString(),
                    Attempts = attempts,
                    KnownPercent = attempts == 0 ? 0 : (int)Math.Round(100.0 * (stat!.Known) / attempts),
                    IsSaved = saved.Contains(l.WordId),
                };
            }).ToList();

            dto.Hardest = dto.Words
                .Where(w => w.Attempts > 0 && w.KnownPercent < 100)
                .OrderBy(w => w.KnownPercent).ThenByDescending(w => w.Attempts).ThenBy(w => w.Letter)
                .FirstOrDefault();
            return dto;
        }

        private static string Label(ParollaLetter letter) => $"{letter.Letter} — {letter.Answer}";

        // ---- yardımcılar ----

        private Task<ParollaGame?> FindTodayAsync(Guid userId, DateTime now, CancellationToken ct)
        {
            var day = GameClock.DayKey(now);
            return _context.ParollaGames.FirstOrDefaultAsync(g => g.UserId == userId && g.DayKey == day, ct);
        }

        private static bool IsExpired(ParollaGame game, DateTime now) =>
            now >= game.StartedAt.AddSeconds(ParollaRules.TimeLimitSeconds);

        private static int Points(ParollaState state) =>
            state.Letters.Count(l => l.Status == ParollaStatus.Correct) * GamePoints.ParollaCorrect;

        /// <summary>Süre doldu: sonuçlanmamış tüm harfler başarısız sayılır ve oyun biter.</summary>
        private void Expire(ParollaGame game, ParollaState state, Guid userId, DateTime now)
        {
            foreach (var letter in state.Letters.Where(l => l.Status is ParollaStatus.Pending or ParollaStatus.Passed))
            {
                letter.Status = ParollaStatus.Failed;
                AddResult(userId, game.DayKey, false, letter);
            }
            state.Cursor = -1;
            game.FinishedAt = game.StartedAt.AddSeconds(ParollaRules.TimeLimitSeconds);
            game.StateJson = state.ToJson();
            game.Points = Points(state);
            game.UpdatedAt = now;
        }

        private void AddResult(Guid userId, string dayKey, bool success, ParollaLetter letter) =>
            _context.GameResults.Add(new GameResult
            {
                UserId = userId,
                Game = GameType.Parolla,
                DayKey = dayKey,
                Success = success,
                Points = success ? GamePoints.ParollaCorrect : 0,
                Label = Label(letter),
            });

        private static ParollaDto NotStarted(DateTime now) => new()
        {
            Status = "NotStarted",
            DayKey = GameClock.DayKey(now),
            NextResetUtc = GameClock.NextResetUtc(now),
        };

        private ParollaDto ToDto(ParollaGame game, ParollaState state, DateTime now)
        {
            var finished = game.FinishedAt is not null;
            var elapsedUntil = finished ? game.FinishedAt!.Value : now;
            var remaining = Math.Max(0, ParollaRules.TimeLimitSeconds - (int)(elapsedUntil - game.StartedAt).TotalSeconds);

            var dto = new ParollaDto
            {
                Status = finished ? "Finished" : "Playing",
                CanRestart = finished && Unlimited,
                DayKey = game.DayKey,
                RemainingSeconds = remaining,
                NextResetUtc = GameClock.NextResetUtc(now),
                Correct = state.Letters.Count(l => l.Status == ParollaStatus.Correct),
                Wrong = state.Letters.Count(l => l.Status == ParollaStatus.Wrong),
                Failed = state.Letters.Count(l => l.Status == ParollaStatus.Failed),
                Passed = state.Letters.Count(l => l.Status == ParollaStatus.Passed),
                Points = game.Points,
                Letters = state.Letters.Select(l => new ParollaLetterDto
                {
                    Letter = l.Letter,
                    Status = l.Status.ToString(),
                    Length = l.Answer.Length,
                    Answer = finished || ParollaEngine.IsFinal(l.Status) ? l.Answer : null,
                }).ToList(),
            };

            if (!finished && state.Cursor >= 0 && state.Cursor < state.Letters.Count)
            {
                var current = state.Letters[state.Cursor];
                dto.Current = new ParollaCurrentDto
                {
                    Letter = current.Letter,
                    Hint = current.Hint,
                    Length = current.Answer.Length,
                    Round = ParollaEngine.RoundOf(state),
                };
            }
            return dto;
        }
    }

    public enum ParollaAction { Guess, Pass, Match }
}

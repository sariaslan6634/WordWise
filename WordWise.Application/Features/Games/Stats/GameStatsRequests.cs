using MediatR;
using Microsoft.EntityFrameworkCore;
using WordWise.Application.Common.Exceptions;
using WordWise.Application.Common.Interfaces;
using WordWise.Domain.Entities;
using WordWise.Domain.Enums;

namespace WordWise.Application.Features.Games.Stats
{
    // ---------- Sonuç kaydı (Writing) ----------

    /// <summary>Writing'de bir klip bitti (başarılı: yazıldı, başarısız: atlandı). Parolla sonuçları yalnızca sunucuda oluşur.</summary>
    /// <param name="UsedHint">Writing'de ipucu alındıysa sonuç yine başarılı sayılır ama puan verilmez.</param>
    public record RecordGameResultCommand(Guid UserId, GameType Game, bool Success, string? Label, bool UsedHint = false) : IRequest<int>;

    public class RecordGameResultCommandHandler(IWordWiseDbContext _context, TimeProvider _time)
        : IRequestHandler<RecordGameResultCommand, int>
    {
        public async Task<int> Handle(RecordGameResultCommand request, CancellationToken cancellationToken)
        {
            if (request.Game is not (GameType.Writing or GameType.WordHunt))
                throw new BusinessException("Bu oyunun sonucu istemciden kaydedilemez.");

            var day = GameClock.DayKey(_time.GetUtcNow().UtcDateTime);
            var points = 0;
            // Puan yalnızca Writing'de ve ipucu kullanılmadan kazanılır; Kelime Avı kendi beyanı olduğu için puansızdır.
            if (request.Success && request.Game == GameType.Writing && !request.UsedHint)
            {
                var earned = await _context.GameResults
                    .Where(r => r.UserId == request.UserId && r.DayKey == day && r.Game == GameType.Writing)
                    .SumAsync(r => (int?)r.Points, cancellationToken) ?? 0;
                points = Math.Max(0, Math.Min(GamePoints.WritingSolved, GamePoints.WritingDailyCap - earned));
            }

            var label = (request.Label ?? string.Empty).Trim();
            if (label.Length > 200) label = label[..197] + "…";

            _context.GameResults.Add(new GameResult
            {
                UserId = request.UserId,
                Game = request.Game,
                DayKey = day,
                Success = request.Success,
                Points = points,
                Label = label.Length == 0 ? (request.Success ? "Çözüldü" : "Atlandı") : label,
            });
            await _context.SaveChangesAsync(cancellationToken);
            return points;
        }
    }

    // ---------- İstatistikler ----------

    public record GetMyStatsQuery(Guid UserId, int Days = 30) : IRequest<StatsDto>;

    public class GetMyStatsQueryHandler(IWordWiseDbContext _context, TimeProvider _time)
        : IRequestHandler<GetMyStatsQuery, StatsDto>
    {
        public async Task<StatsDto> Handle(GetMyStatsQuery request, CancellationToken cancellationToken)
        {
            var now = _time.GetUtcNow().UtcDateTime;
            var days = Math.Clamp(request.Days, 1, 3650);
            var from = GameClock.DayKey(now.AddDays(-(days - 1)));

            var rows = await _context.GameResults
                .Where(r => r.UserId == request.UserId && string.Compare(r.DayKey, from) >= 0)
                .GroupBy(r => new { r.DayKey, r.Game })
                .Select(g => new { g.Key.DayKey, g.Key.Game, Total = g.Count(), Success = g.Count(r => r.Success), Points = g.Sum(r => r.Points) })
                .ToListAsync(cancellationToken);

            var totals = await _context.GameResults
                .Where(r => r.UserId == request.UserId)
                .GroupBy(r => r.Game)
                .Select(g => new { Game = g.Key, Total = g.Count(), Success = g.Count(r => r.Success), Points = g.Sum(r => r.Points) })
                .ToListAsync(cancellationToken);

            var result = new StatsDto { Today = GameClock.DayKey(now) };
            foreach (var group in rows.GroupBy(r => r.DayKey).OrderByDescending(g => g.Key))
            {
                var day = new StatsDayDto { DayKey = group.Key };
                foreach (var row in group.OrderBy(r => r.Game))
                    day.Games.Add(new StatsGameDto { Game = row.Game.ToString(), Total = row.Total, Success = row.Success, Fail = row.Total - row.Success, Points = row.Points });
                day.Total = day.Games.Sum(g => g.Total);
                day.Success = day.Games.Sum(g => g.Success);
                day.Fail = day.Total - day.Success;
                day.Points = day.Games.Sum(g => g.Points);
                result.Days.Add(day);
            }
            result.Totals = totals.OrderBy(t => t.Game)
                .Select(t => new StatsGameDto { Game = t.Game.ToString(), Total = t.Total, Success = t.Success, Fail = t.Total - t.Success, Points = t.Points })
                .ToList();
            return result;
        }
    }

    /// <summary>"Show details": bir günün bir oyundaki tek tek sonuçları.</summary>
    public record GetMyStatsDetailsQuery(Guid UserId, string DayKey, GameType Game) : IRequest<List<StatsDetailDto>>;

    public class GetMyStatsDetailsQueryHandler(IWordWiseDbContext _context)
        : IRequestHandler<GetMyStatsDetailsQuery, List<StatsDetailDto>>
    {
        public async Task<List<StatsDetailDto>> Handle(GetMyStatsDetailsQuery request, CancellationToken cancellationToken)
        {
            if (!GameClock.IsValidDayKey(request.DayKey))
                throw new BusinessException("Geçersiz tarih. Biçim: yyyy-MM-dd.");

            return await _context.GameResults
                .Where(r => r.UserId == request.UserId && r.DayKey == request.DayKey && r.Game == request.Game)
                .OrderBy(r => r.CreatedAt)
                .Take(300)
                .Select(r => new StatsDetailDto { Label = r.Label, Success = r.Success, Points = r.Points, At = r.CreatedAt })
                .ToListAsync(cancellationToken);
        }
    }

    // ---------- Toplam puan (navbar) ----------

    /// <summary>Kullanıcının kazandığı toplam puan (tüm oyunlar, tüm zamanlar).</summary>
    public record GetMyPointsQuery(Guid UserId) : IRequest<int>;

    public class GetMyPointsQueryHandler(IWordWiseDbContext _context) : IRequestHandler<GetMyPointsQuery, int>
    {
        public async Task<int> Handle(GetMyPointsQuery request, CancellationToken cancellationToken) =>
            await _context.GameResults.Where(r => r.UserId == request.UserId).SumAsync(r => (int?)r.Points, cancellationToken) ?? 0;
    }

    // ---------- Sıralama ----------

    public record GetRankingsQuery(Guid UserId, string Period, GameType? Game) : IRequest<RankingsDto>;

    public class GetRankingsQueryHandler(IWordWiseDbContext _context, TimeProvider _time)
        : IRequestHandler<GetRankingsQuery, RankingsDto>
    {
        private const int TopCount = 20;

        public async Task<RankingsDto> Handle(GetRankingsQuery request, CancellationToken cancellationToken)
        {
            var now = _time.GetUtcNow().UtcDateTime;
            var period = request.Period?.ToLowerInvariant() switch { "week" => "week", "all" => "all", _ => "today" };

            IQueryable<GameResult> results = _context.GameResults;
            if (request.Game is GameType game) results = results.Where(r => r.Game == game);
            if (period == "today")
            {
                var today = GameClock.DayKey(now);
                results = results.Where(r => r.DayKey == today);
            }
            else if (period == "week")
            {
                var from = GameClock.DayKey(now.AddDays(-6));
                results = results.Where(r => string.Compare(r.DayKey, from) >= 0);
            }

            var perUser = results.GroupBy(r => r.UserId)
                .Select(g => new { UserId = g.Key, Points = g.Sum(r => r.Points), Success = g.Count(r => r.Success), Total = g.Count() });

            var top = await perUser.OrderByDescending(x => x.Points).ThenByDescending(x => x.Success).Take(TopCount).ToListAsync(cancellationToken);
            var mine = await perUser.Where(x => x.UserId == request.UserId).FirstOrDefaultAsync(cancellationToken);

            var ids = top.Select(t => t.UserId).Append(request.UserId).Distinct().ToList();
            var names = await _context.Users.Where(u => ids.Contains(u.Id)).Select(u => new { u.Id, u.Name }).ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken);
            string NameOf(Guid id) => PublicName.Format(names.TryGetValue(id, out var name) ? name : null);

            var dto = new RankingsDto { Period = period, Game = request.Game?.ToString() };
            var rank = 0; var lastPoints = int.MinValue; var position = 0;
            foreach (var row in top)
            {
                position++;
                if (row.Points != lastPoints) { rank = position; lastPoints = row.Points; }
                dto.Top.Add(new RankingRowDto { Rank = rank, Name = NameOf(row.UserId), Points = row.Points, Success = row.Success, Total = row.Total, IsMe = row.UserId == request.UserId });
            }

            if (mine is not null && dto.Top.All(r => !r.IsMe))
            {
                var better = await perUser.CountAsync(x => x.Points > mine.Points, cancellationToken);
                dto.Me = new RankingRowDto { Rank = better + 1, Name = NameOf(request.UserId), Points = mine.Points, Success = mine.Success, Total = mine.Total, IsMe = true };
            }
            return dto;
        }
    }
}

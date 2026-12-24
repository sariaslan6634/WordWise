using Microsoft.EntityFrameworkCore;
using WordWise.Application.Common.Exceptions;
using WordWise.Application.Features.Games;
using WordWise.Application.Features.Games.Parolla;
using WordWise.Application.Features.Games.Stats;
using WordWise.Domain.Entities;
using WordWise.Domain.Enums;
using WordWise.Infrastructure.Persistence.Context;
using Xunit;

namespace WordWise.Tests;

public class GamesTests
{
    private sealed class FakeTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static WordWiseDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<WordWiseDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    // 2026-12-10 12:00 UTC = 15:00 Türkiye.
    private static FakeTime Clock() => new(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));

    private static async Task SeedWords(WordWiseDbContext context)
    {
        foreach (var letter in "abcdefghijklmnopqrstuvwxyz")
            for (var i = 0; i < 3; i++)
                context.Words.Add(new Word
                {
                    Text = $"{letter}{"abcdefg"[i]}rtle",
                    Definition = "a long enough description of something very ordinary",
                    IsPublished = true,
                    IsApproved = true,
                });
        // Çekim biçimi ve cevabı açıklamada geçen kelime elenmeli.
        context.Words.Add(new Word { Text = "zzzzz", Definition = "plural of zzzz", IsPublished = true });
        await context.SaveChangesAsync();
    }

    private static string AnswerOf(WordWiseDbContext context, Guid userId, string letter) =>
        ParollaState.FromJson(context.ParollaGames.Single(g => g.UserId == userId).StateJson)
            .Letters.Single(l => l.Letter == letter).Answer;

    [Fact]
    public void Day_resets_at_midnight_turkey_time()
    {
        Assert.Equal("2026-12-10", GameClock.DayKey(new DateTime(2026, 12, 10, 20, 59, 0, DateTimeKind.Utc)));
        Assert.Equal("2026-12-11", GameClock.DayKey(new DateTime(2026, 12, 10, 21, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(new DateTime(2026, 12, 10, 21, 0, 0, DateTimeKind.Utc), GameClock.NextResetUtc(new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public async Task Start_builds_one_question_per_letter_and_hides_answers()
    {
        await using var context = CreateContext();
        await SeedWords(context);
        var service = new ParollaService(context, Clock());
        var userId = Guid.NewGuid();

        Assert.Equal("NotStarted", (await service.GetAsync(userId, default)).Status);
        var dto = await service.StartAsync(userId, default);

        Assert.Equal("Playing", dto.Status);
        Assert.Equal(26, dto.Letters.Count);
        Assert.All(dto.Letters, l => Assert.Null(l.Answer));
        Assert.Equal("A", dto.Current!.Letter);
        Assert.Equal(1, dto.Current.Round);
    }

    [Fact]
    public async Task Same_day_is_the_same_game_and_next_day_a_new_one()
    {
        await using var context = CreateContext();
        await SeedWords(context);
        var clock = Clock();
        var service = new ParollaService(context, clock);
        var userId = Guid.NewGuid();

        await service.StartAsync(userId, default);
        await service.StartAsync(userId, default);
        Assert.Equal(1, await context.ParollaGames.CountAsync());

        clock.Now = clock.Now.AddHours(10); // 22:00 UTC = ertesi gün (TR)
        Assert.Equal("NotStarted", (await service.GetAsync(userId, default)).Status);
        await service.StartAsync(userId, default);
        Assert.Equal(2, await context.ParollaGames.CountAsync());
    }

    [Fact]
    public async Task Correct_answer_scores_and_wrong_answer_fails_the_letter()
    {
        await using var context = CreateContext();
        await SeedWords(context);
        var service = new ParollaService(context, Clock());
        var userId = Guid.NewGuid();
        await service.StartAsync(userId, default);

        var afterA = await service.ActAsync(userId, ParollaAction.Guess, "  " + AnswerOf(context, userId, "A").ToUpperInvariant() + " ", default);
        Assert.Equal(1, afterA.Correct);
        Assert.Equal(GamePoints.ParollaCorrect, afterA.Points);
        Assert.Equal("B", afterA.Current!.Letter);

        var afterB = await service.ActAsync(userId, ParollaAction.Guess, "nope", default);
        Assert.Equal(1, afterB.Wrong);
        Assert.Equal("C", afterB.Current!.Letter);
        Assert.Null(afterB.Letters.Single(l => l.Letter == "B").Answer); // yanlış cevap kesin değil: oyun bitene kadar gizli
        Assert.NotNull(afterA.Letters.Single(l => l.Letter == "A").Answer); // doğru bilinen harfin cevabı açılır

        Assert.Equal(1, await context.GameResults.CountAsync(r => r.Success));
        Assert.Equal(1, await context.GameResults.CountAsync(r => !r.Success));
    }

    [Fact]
    public async Task Passed_letters_come_back_at_the_end_and_cannot_be_passed_twice()
    {
        await using var context = CreateContext();
        await SeedWords(context);
        var service = new ParollaService(context, Clock());
        var userId = Guid.NewGuid();
        await service.StartAsync(userId, default);

        // A'yı pas geç, kalan 25 harfi doğru bil.
        var dto = await service.ActAsync(userId, ParollaAction.Pass, null, default);
        Assert.Equal(1, dto.Passed);
        Assert.Equal(0, await context.GameResults.CountAsync()); // pas henüz sonuç değildir
        while (dto.Current!.Letter != "A")
            dto = await service.ActAsync(userId, ParollaAction.Guess, AnswerOf(context, userId, dto.Current.Letter), default);

        Assert.Equal("A", dto.Current.Letter);
        Assert.Equal(2, dto.Current.Round);
        Assert.Equal(25, dto.Correct);

        dto = await service.ActAsync(userId, ParollaAction.Pass, null, default); // ikinci turda pas = vazgeç
        Assert.Equal("Finished", dto.Status);
        Assert.Equal(1, dto.Failed);
        Assert.Equal(25 * GamePoints.ParollaCorrect, dto.Points);
        Assert.Equal(26, await context.GameResults.CountAsync());
        await Assert.ThrowsAsync<BusinessException>(() => service.ActAsync(userId, ParollaAction.Pass, null, default));
    }

    [Fact]
    public async Task Wrong_letters_come_back_in_a_third_round_and_can_be_retried_until_time_runs_out()
    {
        await using var context = CreateContext();
        await SeedWords(context);
        var service = new ParollaService(context, Clock());
        var userId = Guid.NewGuid();
        await service.StartAsync(userId, default);

        // B ve C'ye yanlış, diğer 24 harfe doğru cevap ver.
        var dto = await service.GetAsync(userId, default);
        while (dto.Current is { Round: 1 })
        {
            var letter = dto.Current.Letter;
            var guess = letter is "B" or "C" ? "nope" : AnswerOf(context, userId, letter);
            dto = await service.ActAsync(userId, ParollaAction.Guess, guess, default);
        }

        // Oyun bitmedi: yanlışlar üçüncü turda geri geldi, cevapları hâlâ gizli.
        Assert.Equal("Playing", dto.Status);
        Assert.Equal(3, dto.Current!.Round);
        Assert.Equal(24, dto.Correct);
        Assert.Equal(2, dto.Wrong);
        Assert.All(dto.Letters.Where(l => l.Status == "Wrong"), l => Assert.Null(l.Answer));
        Assert.Equal(26, await context.GameResults.CountAsync()); // 24 doğru + 2 ilk yanlış

        // Yine yanlış: ceza/yeni kayıt yok, harf kuyrukta kalır.
        dto = await service.ActAsync(userId, ParollaAction.Guess, "still wrong", default);
        Assert.Equal(2, dto.Wrong);
        Assert.Equal(26, await context.GameResults.CountAsync());

        // Doğru bilince puan kazanılır ve başarılı sonuç yazılır.
        dto = await service.ActAsync(userId, ParollaAction.Guess, AnswerOf(context, userId, dto.Current!.Letter), default);
        Assert.Equal(25, dto.Correct);
        Assert.Equal(1, dto.Wrong);
        Assert.Equal(25 * GamePoints.ParollaCorrect, dto.Points);
        Assert.Equal(27, await context.GameResults.CountAsync());
        Assert.Equal(25, await context.GameResults.CountAsync(r => r.Success));

        // Kalan yanlıştan vazgeç: Failed olur, ek başarısızlık kaydı yazılmaz; oyun biter, cevaplar açılır.
        dto = await service.ActAsync(userId, ParollaAction.Pass, null, default);
        Assert.Equal("Finished", dto.Status);
        Assert.Equal(1, dto.Failed);
        Assert.Equal(27, await context.GameResults.CountAsync());
        Assert.All(dto.Letters, l => Assert.NotNull(l.Answer));
    }

    [Fact]
    public async Task Wrong_letters_stay_wrong_and_are_revealed_when_time_runs_out()
    {
        await using var context = CreateContext();
        await SeedWords(context);
        var clock = Clock();
        var service = new ParollaService(context, clock);
        var userId = Guid.NewGuid();
        await service.StartAsync(userId, default);
        await service.ActAsync(userId, ParollaAction.Guess, "nope", default); // A yanlış

        clock.Now = clock.Now.AddSeconds(ParollaRules.TimeLimitSeconds + 1);
        var dto = await service.GetAsync(userId, default);

        Assert.Equal("Finished", dto.Status);
        Assert.Equal(1, dto.Wrong);
        Assert.Equal(25, dto.Failed);
        Assert.NotNull(dto.Letters.Single(l => l.Letter == "A").Answer);
        Assert.Equal(26, await context.GameResults.CountAsync()); // A'nın ilk yanlışı tekrar sayılmaz
    }

    [Fact]
    public async Task Time_limit_fails_everything_that_is_left()
    {
        await using var context = CreateContext();
        await SeedWords(context);
        var clock = Clock();
        var service = new ParollaService(context, clock);
        var userId = Guid.NewGuid();
        await service.StartAsync(userId, default);
        await service.ActAsync(userId, ParollaAction.Guess, AnswerOf(context, userId, "A"), default);

        clock.Now = clock.Now.AddSeconds(ParollaRules.TimeLimitSeconds + 1);
        var dto = await service.GetAsync(userId, default);

        Assert.Equal("Finished", dto.Status);
        Assert.Equal(1, dto.Correct);
        Assert.Equal(25, dto.Failed);
        Assert.Equal(0, dto.RemainingSeconds);
        Assert.Equal(26, await context.GameResults.CountAsync());
    }

    [Fact]
    public async Task Puzzle_prefers_easy_level_words_and_falls_back_when_a_letter_has_none()
    {
        await using var context = CreateContext();
        await SeedWords(context); // seviyesiz, "brrtle" gibi kelimeler: her harf için geri dönüş havuzu
        context.Words.Add(new Word { Text = "bat", Definition = "a small flying night animal that eats insects", IsPublished = true, CefrLevel = CefrLevel.A1 });
        context.Words.Add(new Word { Text = "bonanza", Definition = "a sudden large amount of something good", IsPublished = true, CefrLevel = CefrLevel.C2 });
        await context.SaveChangesAsync();

        var letters = await ParollaPuzzleBuilder.BuildAsync(context, "2026-12-10", default);

        Assert.Equal("bat", letters.Single(l => l.Letter == "B").Answer); // A1 olan seçilir, C2 ve seviyesizler değil
        Assert.Equal(26, letters.Count);                                   // kolay kelimesi olmayan harfler geri dönüş havuzundan dolar
    }

    [Fact]
    public async Task Puzzle_prefers_frequent_everyday_words_over_rare_ones()
    {
        await using var context = CreateContext();
        await SeedWords(context);
        // "window" ilk 3000 sık kelimede; "wickerwork" listede yok. Rare, Id sırasında daha önce eklense de seçilmemeli.
        context.Words.Add(new Word { Text = "wickers", Definition = "thin flexible twigs woven into baskets and chairs", IsPublished = true });
        context.Words.Add(new Word { Text = "window", Definition = "an opening in a wall that lets in light and air", IsPublished = true });
        await context.SaveChangesAsync();

        foreach (var day in new[] { "2026-12-10", "2026-12-11", "2026-12-12", "2027-01-01" })
        {
            var letters = await ParollaPuzzleBuilder.BuildAsync(context, day, default);
            Assert.Equal("window", letters.Single(l => l.Letter == "W").Answer);
        }
        Assert.Contains("window", CommonWords.StartingWith('w', 3000));
        Assert.DoesNotContain("the", CommonWords.StartingWith('t', 10000)); // işlev sözcükleri atlanır
    }

    [Fact]
    public async Task Puzzle_skips_inflections_and_definitions_that_give_the_answer_away()
    {
        Assert.False(ParollaPuzzleBuilder.IsGoodDefinition("cats", "plural of cat"));
        Assert.False(ParollaPuzzleBuilder.IsGoodDefinition("apple", "an apple is a fruit that grows on trees"));
        Assert.False(ParollaPuzzleBuilder.IsGoodDefinition("tree", "short"));
        Assert.True(ParollaPuzzleBuilder.IsGoodDefinition("apple", "a round fruit with red or green skin"));
        Assert.Equal(ParollaPuzzleBuilder.StableHash("2026-12-10A"), ParollaPuzzleBuilder.StableHash("2026-12-10A"));

        await using var context = CreateContext();
        await SeedWords(context);
        var letters = await ParollaPuzzleBuilder.BuildAsync(context, "2026-12-10", default);
        Assert.DoesNotContain(letters, l => l.Answer == "zzzzz");
        Assert.Equal(26, letters.Count);
    }

    [Fact]
    public async Task Writing_results_are_recorded_with_a_daily_point_cap_and_parolla_cannot_be_forged()
    {
        await using var context = CreateContext();
        var handler = new RecordGameResultCommandHandler(context, Clock());
        var userId = Guid.NewGuid();

        Assert.Equal(GamePoints.WritingSolved, await handler.Handle(new RecordGameResultCommand(userId, GameType.Writing, true, "Hello there"), default));
        Assert.Equal(0, await handler.Handle(new RecordGameResultCommand(userId, GameType.Writing, false, null), default));
        await Assert.ThrowsAsync<BusinessException>(() => handler.Handle(new RecordGameResultCommand(userId, GameType.Parolla, true, null), default));

        for (var i = 0; i < GamePoints.WritingDailyCap / GamePoints.WritingSolved; i++)
            await handler.Handle(new RecordGameResultCommand(userId, GameType.Writing, true, null), default);
        Assert.Equal(0, await handler.Handle(new RecordGameResultCommand(userId, GameType.Writing, true, null), default));
        Assert.Equal(GamePoints.WritingDailyCap, await context.GameResults.SumAsync(r => r.Points));
    }

    [Fact]
    public async Task Stats_group_by_day_and_game_and_details_are_per_user()
    {
        await using var context = CreateContext();
        var clock = Clock();
        var me = Guid.NewGuid();
        var other = Guid.NewGuid();
        var writing = new RecordGameResultCommandHandler(context, clock);
        await writing.Handle(new RecordGameResultCommand(me, GameType.Writing, true, "one"), default);
        await writing.Handle(new RecordGameResultCommand(me, GameType.Writing, true, "two"), default);
        await writing.Handle(new RecordGameResultCommand(me, GameType.Writing, false, "three"), default);
        await writing.Handle(new RecordGameResultCommand(other, GameType.Writing, true, "not mine"), default);

        var stats = await new GetMyStatsQueryHandler(context, clock).Handle(new GetMyStatsQuery(me), default);
        var day = Assert.Single(stats.Days);
        Assert.Equal("2026-12-10", day.DayKey);
        Assert.Equal(3, day.Total);
        Assert.Equal(2, day.Success);
        Assert.Equal(1, day.Fail);
        var game = Assert.Single(day.Games);
        Assert.Equal("Writing", game.Game);
        Assert.Equal(2 * GamePoints.WritingSolved, game.Points);
        Assert.Equal(3, Assert.Single(stats.Totals).Total);

        var details = await new GetMyStatsDetailsQueryHandler(context)
            .Handle(new GetMyStatsDetailsQuery(me, "2026-12-10", GameType.Writing), default);
        Assert.Equal(new[] { "one", "two", "three" }, details.Select(d => d.Label));
        await Assert.ThrowsAsync<BusinessException>(() => new GetMyStatsDetailsQueryHandler(context)
            .Handle(new GetMyStatsDetailsQuery(me, "not-a-date", GameType.Writing), default));
    }

    [Fact]
    public async Task Rankings_order_by_points_share_ranks_on_ties_and_show_my_row_outside_the_top()
    {
        await using var context = CreateContext();
        var clock = Clock();
        var names = new Dictionary<Guid, string>();
        Guid NewUser(string name)
        {
            var user = new User { Name = name, Email = name + "@x.com" };
            context.Users.Add(user);
            names[user.Id] = name;
            return user.Id;
        }
        var ayse = NewUser("Ayşe"); var can = NewUser("Can"); var deniz = NewUser("Deniz");
        var writing = new RecordGameResultCommandHandler(context, clock);
        for (var i = 0; i < 3; i++) await writing.Handle(new RecordGameResultCommand(ayse, GameType.Writing, true, null), default);
        for (var i = 0; i < 3; i++) await writing.Handle(new RecordGameResultCommand(can, GameType.Writing, true, null), default);
        await writing.Handle(new RecordGameResultCommand(deniz, GameType.Writing, true, null), default);

        var handler = new GetRankingsQueryHandler(context, clock);
        var board = await handler.Handle(new GetRankingsQuery(deniz, "today", null), default);

        Assert.Equal(3, board.Top.Count);
        Assert.Equal(new[] { 1, 1, 3 }, board.Top.Select(r => r.Rank));
        Assert.Equal("Deniz", board.Top[2].Name);
        Assert.True(board.Top[2].IsMe);
        Assert.Null(board.Me);

        var parolla = await handler.Handle(new GetRankingsQuery(deniz, "all", GameType.Parolla), default);
        Assert.Empty(parolla.Top);
        Assert.Null(parolla.Me);
    }

    [Fact]
    public async Task Short_words_and_rare_letters_are_included()
    {
        await using var context = CreateContext();
        context.Words.Add(new Word { Text = "car", Definition = "a road vehicle with an engine and four wheels", IsPublished = true });
        context.Words.Add(new Word { Text = "qi", Definition = "the vital energy believed to flow through the body", IsPublished = true });
        await context.SaveChangesAsync();

        var letters = await ParollaPuzzleBuilder.BuildAsync(context, "2026-12-10", default);

        Assert.Equal("car", letters.Single(l => l.Letter == "C").Answer);
        Assert.Equal("qi", letters.Single(l => l.Letter == "Q").Answer); // 3–10 aralığında yok, geniş aralıkta bulunur
    }

    [Fact]
    public async Task Hint_reveals_the_correct_prefix_one_letter_at_a_time_without_ending_the_game()
    {
        Assert.Equal("ap", ParollaEngine.HintPrefix("apple", ""));
        Assert.Equal("ap", ParollaEngine.HintPrefix("apple", "a"));
        Assert.Equal("app", ParollaEngine.HintPrefix("apple", "ap"));
        Assert.Equal("ap", ParollaEngine.HintPrefix("apple", "axe"));      // yanlış harften sonrası atılır
        Assert.Equal("appl", ParollaEngine.HintPrefix("apple", "apple"));   // son harf verilmez
        Assert.Equal("ca", ParollaEngine.HintPrefix("car", "  C"));

        await using var context = CreateContext();
        await SeedWords(context);
        var service = new ParollaService(context, Clock());
        var userId = Guid.NewGuid();
        await Assert.ThrowsAsync<BusinessException>(() => service.HintAsync(userId, "", default)); // başlamadan ipucu yok

        await service.StartAsync(userId, default);
        var answer = AnswerOf(context, userId, "A");
        var hint = await service.HintAsync(userId, "", default);
        Assert.Equal(answer[..2], hint.Prefix);
        Assert.Equal(answer[..3], (await service.HintAsync(userId, hint.Prefix, default)).Prefix); // sınırsız
        Assert.Equal(0, await context.GameResults.CountAsync()); // ipucu sonuç yazmaz
    }

    [Fact]
    public async Task Unlimited_mode_lets_a_finished_game_restart_but_normal_mode_does_not()
    {
        await using var context = CreateContext();
        await SeedWords(context);
        var userId = Guid.NewGuid();
        var options = Microsoft.Extensions.Options.Options.Create(new WordWise.Application.Common.Settings.GameSettings { ParollaUnlimited = true });
        var clock = Clock();
        var service = new ParollaService(context, clock, options);

        await service.StartAsync(userId, default);
        clock.Now = clock.Now.AddSeconds(ParollaRules.TimeLimitSeconds + 1);
        Assert.True((await service.GetAsync(userId, default)).CanRestart);

        var again = await service.StartAsync(userId, default);
        Assert.Equal("Playing", again.Status);
        Assert.Equal(0, again.Correct);
        Assert.Equal(1, await context.ParollaGames.CountAsync()); // aynı satır sıfırlandı

        var normal = new ParollaService(context, clock);
        clock.Now = clock.Now.AddSeconds(ParollaRules.TimeLimitSeconds + 1);
        var finished = await normal.GetAsync(userId, default);
        Assert.Equal("Finished", finished.Status);
        Assert.False(finished.CanRestart);
        Assert.Equal("Finished", (await normal.StartAsync(userId, default)).Status); // normal modda yeniden başlamaz
    }

    [Fact]
    public async Task Match_accepts_only_exact_answers_and_never_penalises_a_miss()
    {
        await using var context = CreateContext();
        await SeedWords(context);
        var service = new ParollaService(context, Clock());
        var userId = Guid.NewGuid();
        await service.StartAsync(userId, default);

        var miss = await service.ActAsync(userId, ParollaAction.Match, "nope", default);
        Assert.Equal("A", miss.Current!.Letter);
        Assert.Equal(0, miss.Wrong);
        Assert.Equal(0, await context.GameResults.CountAsync());

        var hit = await service.ActAsync(userId, ParollaAction.Match, AnswerOf(context, userId, "A"), default);
        Assert.Equal(1, hit.Correct);
        Assert.Equal("B", hit.Current!.Letter);
    }

    [Fact]
    public async Task Insights_compare_with_other_players_and_find_the_hardest_word()
    {
        await using var context = CreateContext();
        await SeedWords(context);
        var clock = Clock();
        var service = new ParollaService(context, clock);
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        await service.StartAsync(first, default);
        clock.Now = clock.Now.AddSeconds(ParollaRules.TimeLimitSeconds + 1);
        await service.GetAsync(first, default); // süre doldu: 0 doğru

        await service.StartAsync(second, default);
        await service.ActAsync(second, ParollaAction.Guess, AnswerOf(context, second, "A"), default);
        clock.Now = clock.Now.AddSeconds(ParollaRules.TimeLimitSeconds + 1);

        var insights = await service.InsightsAsync(second, default);

        Assert.Equal(1, insights.OtherPlayers);
        Assert.Equal(1, insights.MyCorrect);
        Assert.Equal(0, insights.AverageCorrect);
        Assert.Equal(ParollaRules.TimeLimitSeconds, insights.MySeconds);
        Assert.Equal(26, insights.Words.Count);
        var a = insights.Words.Single(w => w.Letter == "A");
        Assert.Equal(2, a.Attempts);
        Assert.Equal(50, a.KnownPercent);
        Assert.Equal("Correct", a.Status);
        Assert.NotNull(insights.Hardest);
        Assert.Equal(0, insights.Hardest!.KnownPercent);

        await Assert.ThrowsAsync<BusinessException>(() => service.InsightsAsync(Guid.NewGuid(), default)); // oyunu yok
    }

    [Fact]
    public async Task Writing_with_a_hint_counts_as_success_without_points_and_word_hunt_never_scores()
    {
        await using var context = CreateContext();
        var handler = new RecordGameResultCommandHandler(context, Clock());
        var userId = Guid.NewGuid();

        Assert.Equal(0, await handler.Handle(new RecordGameResultCommand(userId, GameType.Writing, true, "hinted", UsedHint: true), default));
        Assert.Equal(GamePoints.WritingSolved, await handler.Handle(new RecordGameResultCommand(userId, GameType.Writing, true, "clean"), default));
        Assert.Equal(0, await handler.Handle(new RecordGameResultCommand(userId, GameType.WordHunt, true, "apple"), default));

        Assert.Equal(2, await context.GameResults.CountAsync(r => r.Game == GameType.Writing && r.Success)); // ipuçlu olan da başarılı
        Assert.Equal(0, await context.GameResults.CountAsync(r => r.Game == GameType.Writing && !r.Success));
        Assert.Equal(GamePoints.WritingSolved, await context.GameResults.SumAsync(r => r.Points));
        Assert.Equal(1, await context.GameResults.CountAsync(r => r.Game == GameType.WordHunt));
    }

    [Theory]
    [InlineData("WordWise Mert", "WordWise M.")]
    [InlineData("Ayşe Nur İpek", "Ayşe Nur İ.")]
    [InlineData("ibrahim", "ibrahim")]
    [InlineData("  ", "Anonim")]
    [InlineData(null, "Anonim")]
    public void Public_name_shows_the_first_name_and_only_the_initial_of_the_surname(string? name, string expected) =>
        Assert.Equal(expected, PublicName.Format(name));

    [Fact]
    public async Task Total_points_sum_all_games_for_the_user_only()
    {
        await using var context = CreateContext();
        var clock = Clock();
        var me = Guid.NewGuid();
        var writing = new RecordGameResultCommandHandler(context, clock);
        await writing.Handle(new RecordGameResultCommand(me, GameType.Writing, true, null), default);
        await writing.Handle(new RecordGameResultCommand(me, GameType.Writing, true, null), default);
        await writing.Handle(new RecordGameResultCommand(Guid.NewGuid(), GameType.Writing, true, null), default);
        context.GameResults.Add(new GameResult { UserId = me, Game = GameType.Parolla, DayKey = "2026-12-10", Success = true, Points = GamePoints.ParollaCorrect, Label = "A — apple" });
        await context.SaveChangesAsync();

        var points = await new GetMyPointsQueryHandler(context).Handle(new GetMyPointsQuery(me), default);
        Assert.Equal(2 * GamePoints.WritingSolved + GamePoints.ParollaCorrect, points);
        Assert.Equal(0, await new GetMyPointsQueryHandler(context).Handle(new GetMyPointsQuery(Guid.NewGuid()), default));
    }
}

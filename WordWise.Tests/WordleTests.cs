using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WordWise.Application.Common.Exceptions;
using WordWise.Application.Common.Settings;
using WordWise.Application.Features.Games;
using WordWise.Application.Features.Games.Wordle;
using WordWise.Domain.Entities;
using WordWise.Domain.Enums;
using WordWise.Infrastructure.Persistence.Context;
using Xunit;

namespace WordWise.Tests;

public class WordleTests
{
    private sealed class FakeTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static WordWiseDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<WordWiseDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static FakeTime Clock() => new(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));

    private static readonly string[] Pool = { "apple", "grape", "lemon", "mango", "peach", "berry" };

    private static async Task Seed(WordWiseDbContext context)
    {
        foreach (var w in Pool) context.Words.Add(new Word { Text = w, Definition = "a fruit", IsPublished = true });
        context.Words.Add(new Word { Text = "hidden", Definition = "not 5 letters", IsPublished = true });
        context.Words.Add(new Word { Text = "tired", Definition = "unpublished five", IsPublished = false });
        await context.SaveChangesAsync();
    }

    private static string AnswerOf(WordWiseDbContext context, Guid userId) =>
        context.WordleGames.Single(g => g.UserId == userId).Answer;

    private static string WrongWord(string answer) => Pool.First(w => w != answer);

    [Theory]
    [InlineData("apple", "apple", "ccccc")]
    [InlineData("apple", "paper", "ppcpa")]   // tekrarlı p: yalnızca bir tanesi sarı, e doğru yerde değil
    [InlineData("abbey", "babes", "ppcca")]
    [InlineData("crane", "slime", "aaaac")]
    public void Evaluate_follows_wordle_rules_with_repeated_letters(string answer, string guess, string expected) =>
        Assert.Equal(expected, WordleEngine.Evaluate(answer, guess));

    [Theory]
    [InlineData(1, 30)] [InlineData(2, 25)] [InlineData(3, 20)] [InlineData(4, 15)] [InlineData(5, 10)] [InlineData(6, 5)] [InlineData(7, 0)]
    public void Points_decrease_with_attempts(int attempts, int expected) =>
        Assert.Equal(expected, WordleEngine.PointsFor(attempts));

    [Fact]
    public async Task Get_creates_todays_game_without_leaking_answer_and_picks_only_published_five_letter_words()
    {
        await using var context = CreateContext();
        await Seed(context);
        var userId = Guid.NewGuid();
        var dto = await new WordleService(context, Clock()).GetAsync(userId, default);

        Assert.Equal("Playing", dto.Status);
        Assert.Null(dto.Answer);
        Assert.Null(dto.Word);
        Assert.Empty(dto.Guesses);
        Assert.Contains(AnswerOf(context, userId), Pool);
    }

    [Fact]
    public async Task Answer_is_same_for_everyone_on_the_same_day_and_stable_across_calls()
    {
        await using var context = CreateContext();
        await Seed(context);
        var service = new WordleService(context, Clock());
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        await service.GetAsync(a, default); await service.GetAsync(b, default); await service.GetAsync(a, default);

        Assert.Equal(AnswerOf(context, a), AnswerOf(context, b));
        Assert.Equal(2, await context.WordleGames.CountAsync());
    }

    [Fact]
    public async Task New_day_gets_a_new_game_row()
    {
        await using var context = CreateContext();
        await Seed(context);
        var time = Clock();
        var service = new WordleService(context, time);
        var userId = Guid.NewGuid();
        await service.GetAsync(userId, default);
        time.Now = time.Now.AddDays(1);
        await service.GetAsync(userId, default);
        Assert.Equal(2, await context.WordleGames.CountAsync());
    }

    [Theory]
    [InlineData("abc")]        // kısa
    [InlineData("apples")]     // uzun
    [InlineData("app1e")]      // harf değil
    [InlineData("")]
    [InlineData(null)]
    public async Task Invalid_guess_is_rejected_and_does_not_burn_an_attempt(string? guess)
    {
        await using var context = CreateContext();
        await Seed(context);
        var service = new WordleService(context, Clock());
        var userId = Guid.NewGuid();
        await service.GetAsync(userId, default);

        await Assert.ThrowsAsync<BusinessException>(() => service.GuessAsync(userId, guess, default));
        Assert.Empty((await service.GetAsync(userId, default)).Guesses);
    }

    [Fact]
    public async Task Nonsense_guess_outside_the_word_list_is_accepted_and_uses_an_attempt()
    {
        await using var context = CreateContext();
        await Seed(context);
        var service = new WordleService(context, Clock());
        var userId = Guid.NewGuid();
        await service.GetAsync(userId, default);

        var dto = await service.GuessAsync(userId, "aeidl", default);

        Assert.Equal("Playing", dto.Status);
        Assert.Equal("aeidl", dto.Guesses.Single().Word);
        Assert.Equal(5, dto.Guesses.Single().Marks.Length);
    }

    [Fact]
    public async Task Guess_is_case_insensitive_and_win_on_first_try_gives_30_points_and_reveals_answer()
    {
        await using var context = CreateContext();
        await Seed(context);
        var service = new WordleService(context, Clock());
        var userId = Guid.NewGuid();
        await service.GetAsync(userId, default);
        var answer = AnswerOf(context, userId);

        var dto = await service.GuessAsync(userId, answer.ToUpperInvariant(), default);

        Assert.Equal("Won", dto.Status);
        Assert.Equal(answer, dto.Answer);
        Assert.Equal(30, dto.Points);
        Assert.Equal("ccccc", dto.Guesses.Single().Marks);
        Assert.NotNull(dto.Word);
        var result = await context.GameResults.SingleAsync();
        Assert.Equal((GameType.Wordle, true, 30), (result.Game, result.Success, result.Points));
    }

    [Fact]
    public async Task Six_wrong_guesses_lose_with_zero_points_and_finished_game_rejects_more_guesses()
    {
        await using var context = CreateContext();
        await Seed(context);
        var service = new WordleService(context, Clock());
        var userId = Guid.NewGuid();
        await service.GetAsync(userId, default);
        var wrong = WrongWord(AnswerOf(context, userId));

        WordleDto dto = null!;
        for (var i = 0; i < 6; i++) dto = await service.GuessAsync(userId, wrong, default);

        Assert.Equal("Lost", dto.Status);
        Assert.Equal(0, dto.Points);
        Assert.NotNull(dto.Answer);
        Assert.False((await context.GameResults.SingleAsync()).Success);
        await Assert.ThrowsAsync<BusinessException>(() => service.GuessAsync(userId, wrong, default));
    }

    [Fact]
    public async Task Late_win_on_sixth_try_gives_five_points()
    {
        await using var context = CreateContext();
        await Seed(context);
        var service = new WordleService(context, Clock());
        var userId = Guid.NewGuid();
        await service.GetAsync(userId, default);
        var answer = AnswerOf(context, userId);
        var wrong = WrongWord(answer);
        for (var i = 0; i < 5; i++) await service.GuessAsync(userId, wrong, default);

        var dto = await service.GuessAsync(userId, answer, default);
        Assert.Equal((("Won"), 5), (dto.Status, dto.Points));
    }

    [Fact]
    public async Task Restart_only_works_in_unlimited_mode_after_finish()
    {
        await using var context = CreateContext();
        await Seed(context);
        var userId = Guid.NewGuid();
        var locked = new WordleService(context, Clock());
        await locked.GetAsync(userId, default);
        await locked.GuessAsync(userId, AnswerOf(context, userId), default);
        Assert.Equal("Won", (await locked.RestartAsync(userId, default)).Status);

        var open = new WordleService(context, Clock(), Options.Create(new GameSettings { ParollaUnlimited = true }));
        var finished = await open.GetAsync(userId, default);
        Assert.True(finished.CanRestart);
        var fresh = await open.RestartAsync(userId, default);
        Assert.Equal("Playing", fresh.Status);
        Assert.Empty(fresh.Guesses);
        Assert.Equal(1, await context.WordleGames.CountAsync());
    }

    [Fact]
    public async Task Empty_pool_gives_a_clear_error()
    {
        await using var context = CreateContext();
        await Assert.ThrowsAsync<BusinessException>(() => new WordleService(context, Clock()).GetAsync(Guid.NewGuid(), default));
    }
}

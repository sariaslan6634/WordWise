using Microsoft.EntityFrameworkCore;
using WordWise.Application.Features.Clips.Queries.GetClipsByWord;
using WordWise.Application.Features.Clips.Services;
using WordWise.Domain.Entities;
using WordWise.Domain.Enums;
using WordWise.Infrastructure.Persistence.Context;
using Xunit;

namespace WordWise.Tests;

public class WordClipTests
{
    private static WordWiseDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<WordWiseDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static VideoClip Clip(string text, string video = "video000001", bool published = true, bool rejected = false) =>
        new() { YoutubeId = video, StartSec = 1, EndSec = 4, Text = text, IsPublished = published, IsRejected = rejected, QcStatus = ClipQcStatus.Passed };

    [Fact]
    public void Forms_include_regular_and_irregular_inflections()
    {
        Assert.Contains("went", WordClipMatcher.FormsOf("go"));
        Assert.Contains("gone", WordClipMatcher.FormsOf("go"));
        Assert.Contains("goes", WordClipMatcher.FormsOf("go"));
        Assert.Contains("going", WordClipMatcher.FormsOf("go"));
        Assert.Contains("studies", WordClipMatcher.FormsOf("study"));
        Assert.Contains("studied", WordClipMatcher.FormsOf("study"));
        Assert.Contains("making", WordClipMatcher.FormsOf("make"));
        Assert.Contains("stopped", WordClipMatcher.FormsOf("stop"));
        Assert.Contains("children", WordClipMatcher.FormsOf("child"));
        Assert.Equal(new[] { "ice cream" }, WordClipMatcher.FormsOf("Ice Cream")); // ifadeler yalnızca kendisi
        Assert.Empty(WordClipMatcher.FormsOf("  "));
    }

    [Theory]
    [InlineData("I can't do anything about it.", "anything", "anything")]
    [InlineData("Anything is possible!", "anything", "Anything")]
    [InlineData("We went home early.", "go", "went")]
    [InlineData("She is going to the market.", "go", "going")]
    [InlineData("He studies every night.", "study", "studies")]
    [InlineData("That's a good idea.", "go", null)]        // "good" içinde "go" yok sayılır
    [InlineData("Together we are strong.", "go", null)]
    [InlineData("Nothing here.", "anything", null)]
    public void Match_is_whole_word_only(string sentence, string word, string? expected) =>
        Assert.Equal(expected, WordClipMatcher.FindMatch(sentence, WordClipMatcher.FormsOf(word)));

    [Fact]
    public async Task Returns_only_published_clips_that_contain_the_word_or_its_forms()
    {
        await using var context = CreateContext();
        context.VideoClips.AddRange(
            Clip("Is there anything else you need?", "videoaaaaa1"),
            Clip("I can't do anything without you.", "videobbbbb1"),
            Clip("Anything goes at this party.", "videoccccc1", published: false),     // yayında değil
            Clip("You can have anything you like.", "videoddddd1", rejected: true),    // reddedilmiş
            Clip("Nothing matters to me now.", "videoeeeee1"),                          // kelime yok
            Clip("We went to the beach yesterday.", "videofffff1"));
        await context.SaveChangesAsync();
        var handler = new GetClipsByWordQueryHandler(context);

        var anything = await handler.Handle(new GetClipsByWordQuery(Guid.NewGuid(), "anything"), default);
        Assert.Equal(2, anything.Count);
        Assert.All(anything, c => Assert.Equal("anything", c.MatchedWord));

        var go = await handler.Handle(new GetClipsByWordQuery(Guid.NewGuid(), "go"), default);
        var clip = Assert.Single(go);
        Assert.Equal("went", clip.MatchedWord); // düzensiz biçim
    }

    [Fact]
    public async Task Prefers_different_videos_respects_count_and_flags_saved_clips()
    {
        await using var context = CreateContext();
        var me = Guid.NewGuid();
        var sameVideo = Enumerable.Range(0, 5).Select(i => Clip($"I really want anything number {i} today.", "videosame001")).ToList();
        var otherA = Clip("Do you want anything to drink right now?", "videoother01");
        var otherB = Clip("Anything can happen when you try your best.", "videoother02");
        context.VideoClips.AddRange(sameVideo);
        context.VideoClips.AddRange(otherA, otherB);
        await context.SaveChangesAsync();
        context.UserClips.Add(new UserClip { UserId = me, ClipId = otherA.Id });
        await context.SaveChangesAsync();
        var handler = new GetClipsByWordQueryHandler(context);

        var three = await handler.Handle(new GetClipsByWordQuery(me, "anything", 3), default);

        Assert.Equal(3, three.Count);
        Assert.Equal(3, three.Select(c => c.YoutubeId).Distinct().Count()); // her videodan bir tane
        Assert.True(three.Single(c => c.Id == otherA.Id).IsSaved);
        Assert.False(three.Single(c => c.Id == otherB.Id).IsSaved);

        var one = await handler.Handle(new GetClipsByWordQuery(me, "anything", 1), default);
        Assert.Single(one);
    }

    [Fact]
    public async Task Blank_word_returns_nothing_and_count_is_capped()
    {
        await using var context = CreateContext();
        context.VideoClips.AddRange(Enumerable.Range(0, 30).Select(i => Clip($"There is anything number {i} here for you.", $"video{i:D7}")));
        await context.SaveChangesAsync();
        var handler = new GetClipsByWordQueryHandler(context);

        Assert.Empty(await handler.Handle(new GetClipsByWordQuery(Guid.NewGuid(), "  "), default));
        Assert.Equal(GetClipsByWordQuery.MaxCount, (await handler.Handle(new GetClipsByWordQuery(Guid.NewGuid(), "anything", 500), default)).Count);
    }
}

using Microsoft.EntityFrameworkCore;
using WordWise.Application.Common.Exceptions;
using WordWise.Application.Common.Interfaces;
using Microsoft.Extensions.Options;
using WordWise.Application.Common.Settings;
using WordWise.Application.Features.Clips.Commands.GenerateClips;
using WordWise.Application.Features.Clips.Models;
using WordWise.Application.Features.Clips.Queries.GetClipsFromVideo;
using WordWise.Application.Features.Clips.Services;
using WordWise.Infrastructure.Persistence.Context;
using Xunit;

namespace WordWise.Tests;

public class ClipsFromVideoTests
{
    private static WordWiseDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<WordWiseDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private sealed class FakeCaptions : ICaptionService
    {
        public Task<CaptionTrack?> GetCaptionsAsync(string youtubeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<CaptionTrack?>(new CaptionTrack("en", false, new List<CaptionLine>
            {
                new(10, 3, "Daddy is the best cook in the world."),
                new(40, 3, "I really think that we should leave now."),
                new(75, 3, "It was the beginning of a long journey."),
            }));
    }

    private sealed class FakeDetails(int durationSec = 180) : IVideoDetailsService
    {
        public Task<VideoDetails?> GetVideoDetailsAsync(string youtubeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<VideoDetails?>(new VideoDetails(youtubeId, "A clean lesson", "Nothing special", "Channel",
                new List<string> { "english" }, durationSec, "hd", true, "public", false));
    }

    [Fact]
    public async Task Invalid_link_is_rejected()
    {
        await using var context = CreateContext();
        var handler = new GetClipsFromVideoQueryHandler(context, new ClipGenerator(context, new FakeCaptions(), new FakeDetails()));

        await Assert.ThrowsAsync<BusinessException>(() => handler.Handle(new GetClipsFromVideoQuery(Guid.NewGuid(), "not a link"), default));
    }

    [Fact]
    public async Task Clips_are_generated_unpublished_and_reused_on_the_next_request()
    {
        await using var context = CreateContext();
        var handler = new GetClipsFromVideoQueryHandler(context, new ClipGenerator(context, new FakeCaptions(), new FakeDetails()));
        var user = Guid.NewGuid();

        var first = await handler.Handle(new GetClipsFromVideoQuery(user, "https://www.youtube.com/watch?v=goodvideo01"), default);

        Assert.NotEmpty(first);
        Assert.All(first, c => Assert.Equal("goodvideo01", c.YoutubeId));
        Assert.All(await context.VideoClips.ToListAsync(), c => Assert.False(c.IsPublished)); // başkalarına gösterilmez

        var second = await handler.Handle(new GetClipsFromVideoQuery(Guid.NewGuid(), "https://youtu.be/goodvideo01"), default);
        Assert.Equal(first.Select(c => c.Id).OrderBy(x => x), second.Select(c => c.Id).OrderBy(x => x)); // yeniden üretilmez
    }

    [Fact]
    public async Task Whole_video_mode_rejects_videos_longer_than_an_hour_before_fetching_captions()
    {
        await using var context = CreateContext();
        var handler = new GetClipsFromVideoQueryHandler(context, new ClipGenerator(context, new FakeCaptions(), new FakeDetails(durationSec: 7200)));

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            handler.Handle(new GetClipsFromVideoQuery(Guid.NewGuid(), "https://youtu.be/longvideo001", GetClipsFromVideoQuery.AllMode), default));
        Assert.Contains("60 dakika", error.Message);
        Assert.Empty(await context.VideoClips.ToListAsync());
    }

    [Fact]
    public async Task Auto_mode_returns_at_most_five_clips_but_whole_video_mode_returns_all()
    {
        await using var context = CreateContext();
        var handler = new GetClipsFromVideoQueryHandler(context, new ClipGenerator(context, new FakeCaptions(), new FakeDetails(durationSec: 600)));
        var url = "https://www.youtube.com/watch?v=goodvideo01";

        var auto = await handler.Handle(new GetClipsFromVideoQuery(Guid.NewGuid(), url), default);
        Assert.InRange(auto.Count, 1, GetClipsFromVideoQuery.AutoClipCount);

        var all = await handler.Handle(new GetClipsFromVideoQuery(Guid.NewGuid(), url, GetClipsFromVideoQuery.AllMode), default);
        Assert.True(all.Count >= auto.Count);
        Assert.Equal(all.OrderBy(c => c.StartSec).Select(c => c.Id), all.Select(c => c.Id)); // başlangıca göre sıralı
    }

    private sealed class ManyCaptions : ICaptionService
    {
        private static readonly string[] Sentences =
        {
            "Daddy is the best cook in the world.", "I really think that we should leave now.", "It was the beginning of a long journey.",
            "Nobody told me about the surprise party tonight.", "We could walk along the river after lunch.", "She finally decided to call her old friend.",
            "The weather was much colder than we expected.", "Please remember to bring your umbrella tomorrow.", "They have lived in this small town for years.",
            "My brother always forgets where he parks.", "Could you tell me how to get to the station?", "He wanted to learn how to play the guitar.",
            "The children were laughing in the garden yesterday.", "I have never seen such a beautiful sunset before.", "We missed the last train because of the rain.",
            "Anything is possible if you work hard enough.", "Our teacher gave us a lot of homework again.", "She cooked dinner while he washed the dishes.",
        };

        public Task<CaptionTrack?> GetCaptionsAsync(string youtubeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<CaptionTrack?>(new CaptionTrack("en", false,
                Sentences.Select((text, i) => new CaptionLine(10 + i * 12, 4, text)).ToList()));
    }

    [Fact]
    public async Task Admin_generate_takes_every_usable_sentence_not_just_five_or_six()
    {
        await using var context = CreateContext();
        var generator = new ClipGenerator(context, new ManyCaptions(), new FakeDetails(durationSec: 600));
        var handler = new GenerateClipsFromVideoCommandHandler(generator, Options.Create(new AutoDiscoverySettings()));

        var clips = await handler.Handle(new GenerateClipsFromVideoCommand("https://www.youtube.com/watch?v=goodvideo01"), default);

        Assert.True(clips.Count > new ClipSelectorOptions().MaxClips, $"{clips.Count} klip çıktı; varsayılan sınırı ({new ClipSelectorOptions().MaxClips}) aşmalıydı.");
        Assert.All(await context.VideoClips.ToListAsync(), c => Assert.False(c.IsPublished)); // admin onayı bekler
    }

    [Fact]
    public async Task Admin_generate_respects_the_max_video_length_setting()
    {
        await using var context = CreateContext();
        var generator = new ClipGenerator(context, new ManyCaptions(), new FakeDetails(durationSec: 7200));
        var handler = new GenerateClipsFromVideoCommandHandler(generator, Options.Create(new AutoDiscoverySettings { MaxVideoMinutes = 60 }));

        await Assert.ThrowsAsync<BusinessException>(() => handler.Handle(new GenerateClipsFromVideoCommand("goodvideo01"), default));
        Assert.Empty(await context.VideoClips.ToListAsync());
    }
}

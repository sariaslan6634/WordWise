using Microsoft.EntityFrameworkCore;
using WordWise.Application.Common.Exceptions;
using WordWise.Application.Common.Interfaces;
using WordWise.Application.Features.Clips.Commands.CheckLanguage;
using WordWise.Application.Features.Clips.Models;
using WordWise.Application.Features.Clips.Services;
using WordWise.Application.Features.Tickets.Commands.MarkNotificationsRead;
using WordWise.Domain.Entities;
using WordWise.Infrastructure.Persistence.Context;
using WordWise.Infrastructure.Services;
using Xunit;

namespace WordWise.Tests;

public class LanguageGuardTests
{
    private static VideoDetails Details(string title = "A clean lesson", string? description = "Nothing special", string? audio = null, string? def = null) =>
        new("abcdefghijk", title, description, "Channel", new List<string>(), 180, "hd", true, "public", false, null, audio, def);

    private static CaptionTrack Track(string text, string language = "en", string? spoken = null, bool maybeTranslated = false) =>
        new(language, false, new List<CaptionLine> { new(1, 3, text) }, null, spoken, maybeTranslated);

    private const string English = "I really think that we should leave now because it is getting late and they are waiting for us.";
    private const string Filipino = "Hindi ko alam kung ano ang gusto mo pero ako ay naman po sa inyo kasi mahal kita at ang mga bata ay nandito na.";

    [Theory]
    [InlineData("en", true)] [InlineData("en-US", true)] [InlineData("en-orig", true)] [InlineData("EN", true)]
    [InlineData("tl", false)] [InlineData("fil", false)] [InlineData("es", false)] [InlineData("", false)] [InlineData(null, false)]
    public void English_codes(string? code, bool expected) => Assert.Equal(expected, LanguageGuard.IsEnglishCode(code));

    [Fact]
    public void English_video_passes_and_unknown_language_is_not_blocked()
    {
        Assert.True(LanguageGuard.Check(Details(), Track(English)).IsEnglish);
        Assert.True(LanguageGuard.CheckMetadata(Details()).IsEnglish);
        Assert.True(LanguageGuard.Check(Details(), Track("Hi there")).IsEnglish); // kısa metin: karar verilemez, engellenmez
    }

    [Fact]
    public void Youtube_audio_language_other_than_english_is_rejected_even_with_english_captions()
    {
        var verdict = LanguageGuard.Check(Details(audio: "tl"), Track(English));
        Assert.False(verdict.IsEnglish);
        Assert.Contains("Filipince", verdict.Reason);
    }

    [Fact]
    public void Asr_language_reveals_that_english_captions_are_a_translation()
    {
        Assert.False(LanguageGuard.Check(Details(), Track(English, spoken: "fil")).IsEnglish);
        Assert.False(LanguageGuard.Check(Details(), Track(English, spoken: "es")).IsEnglish);
        Assert.True(LanguageGuard.Check(Details(), Track(English, spoken: "en")).IsEnglish);
    }

    [Fact]
    public void Confirmed_english_audio_wins_over_noisy_text()
    {
        Assert.True(LanguageGuard.Check(Details(audio: "en-US", title: Filipino), Track(English)).IsEnglish);
    }

    [Fact]
    public void Foreign_title_or_caption_text_is_rejected_when_the_spoken_language_is_unknown()
    {
        Assert.False(LanguageGuard.Check(Details(title: "Ang Probinsyano", description: Filipino), Track(English)).IsEnglish);
        Assert.False(LanguageGuard.Check(Details(), Track(Filipino)).IsEnglish);
        Assert.False(LanguageGuard.Check(Details(), Track(English, language: "tl")).IsEnglish);
    }

    [Fact]
    public void Default_language_is_used_only_when_the_spoken_language_is_unknown()
    {
        Assert.False(LanguageGuard.Check(Details(def: "es"), Track(English)).IsEnglish);
        Assert.True(LanguageGuard.Check(Details(def: "es", audio: "en"), Track(English)).IsEnglish);
    }

    [Fact]
    public void Possibly_translated_auto_captions_are_rejected_unless_the_language_is_confirmed()
    {
        Assert.False(LanguageGuard.Check(Details(), Track(English, maybeTranslated: true)).IsEnglish);
        Assert.True(LanguageGuard.Check(Details(def: "en"), Track(English, maybeTranslated: true)).IsEnglish);
        Assert.True(LanguageGuard.Check(Details(audio: "en"), Track(English, maybeTranslated: true)).IsEnglish);
    }

    [Theory]
    [InlineData("Hindi ko alam kung ano ang gusto mo pero ako ay naman po sa inyo kasi mahal kita at ang mga bata ay nandito na.", "Filipince")]
    [InlineData("No sé qué quieres pero yo estoy muy bien con todo lo que tengo porque es para mí y para los niños en la casa.", "İspanyolca")]
    [InlineData("Eu não sei o que você quer mas isso é muito bom para nós e as crianças estão aqui também com um amigo.", "Portekizce")]
    [InlineData("Saya tidak tahu apa yang kamu mau tapi ini untuk kita dan dia akan datang dengan teman yang baik juga.", "Endonezce")]
    public void Foreign_text_is_recognised(string text, string language) => Assert.Equal(language, LanguageGuard.GuessForeignLanguage(text));

    [Fact]
    public void Non_latin_scripts_and_plain_english_are_classified_correctly()
    {
        Assert.Equal("farklı bir alfabede", LanguageGuard.GuessForeignLanguage("यह एक बहुत अच्छा वीडियो है जो आपको पसंद आएगा हमारे साथ"));
        Assert.Null(LanguageGuard.GuessForeignLanguage(English));
        Assert.Null(LanguageGuard.GuessForeignLanguage("Don't go there, we know what they are doing to the people in the city, and I can't stay."));
    }

    // ---- altyazı ayrıştırıcı ----

    [Fact]
    public void Spoken_language_is_read_from_the_asr_track_not_from_the_english_one()
    {
        var html = "x \"captionTracks\":[{\"baseUrl\":\"https://a/en\",\"languageCode\":\"en\",\"kind\":\"\"},{\"baseUrl\":\"https://a/tl\",\"languageCode\":\"tl\",\"kind\":\"asr\"}] y";
        Assert.Equal("tl", CaptionParser.ExtractSpokenLanguage(html));
        Assert.Null(CaptionParser.ExtractSpokenLanguage("\"captionTracks\":[{\"baseUrl\":\"https://a/en\",\"languageCode\":\"en\"}]"));
        Assert.Null(CaptionParser.ExtractSpokenLanguage("no captions here"));
    }

    [Fact]
    public void Ytdlp_json_gives_the_spoken_language()
    {
        Assert.Equal("tl", CaptionParser.SpokenLanguageFromYtDlpJson("{\"language\":\"tl\",\"automatic_captions\":{\"en\":[]}}"));
        Assert.Equal("fil", CaptionParser.SpokenLanguageFromYtDlpJson("{\"automatic_captions\":{\"en\":[],\"fil-orig\":[]}}"));
        Assert.Equal("en", CaptionParser.SpokenLanguageFromYtDlpJson("{\"automatic_captions\":{\"en-orig\":[],\"en\":[]}}"));
        Assert.Null(CaptionParser.SpokenLanguageFromYtDlpJson("{\"automatic_captions\":{\"en\":[]}}"));
        Assert.Null(CaptionParser.SpokenLanguageFromYtDlpJson("not json"));
    }

    // ---- klip üretimi ----

    private sealed class FakeCaptions(CaptionTrack track) : ICaptionService
    {
        public Task<CaptionTrack?> GetCaptionsAsync(string youtubeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<CaptionTrack?>(track);
    }

    private sealed class FakeDetails(VideoDetails details) : IVideoDetailsService
    {
        public Task<VideoDetails?> GetVideoDetailsAsync(string youtubeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<VideoDetails?>(details);
    }

    private static WordWiseDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<WordWiseDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static CaptionTrack GoodTrack(string? spoken = null) => new("en", false, new List<CaptionLine>
    {
        new(10, 3, "Daddy is the best cook in the world."),
        new(40, 3, "I really think that we should leave now."),
        new(75, 3, "It was the beginning of a long journey."),
    }, null, spoken);

    [Fact]
    public async Task Generator_refuses_videos_that_are_not_spoken_in_english_and_saves_no_clips()
    {
        await using var context = CreateContext();
        var generator = new ClipGenerator(context, new FakeCaptions(GoodTrack(spoken: "fil")), new FakeDetails(Details()));

        var error = await Assert.ThrowsAsync<BusinessException>(() => generator.GenerateAsync("abcdefghijk", null, default));
        Assert.Contains("Filipince", error.Message);
        Assert.Empty(await context.VideoClips.ToListAsync());
    }

    [Fact]
    public async Task Generator_checks_metadata_before_downloading_captions_in_whole_video_mode()
    {
        await using var context = CreateContext();
        var generator = new ClipGenerator(context, new FakeCaptions(GoodTrack()), new FakeDetails(Details(audio: "es")));

        await Assert.ThrowsAsync<BusinessException>(() => generator.GenerateAsync("abcdefghijk", null, default, maxVideoSeconds: 3600));
        Assert.Empty(await context.VideoClips.ToListAsync());
    }

    [Fact]
    public async Task Generator_still_creates_clips_for_english_videos()
    {
        await using var context = CreateContext();
        var generator = new ClipGenerator(context, new FakeCaptions(GoodTrack(spoken: "en")), new FakeDetails(Details(audio: "en-US")));

        Assert.NotEmpty(await generator.GenerateAsync("abcdefghijk", null, default));
    }

    // ---- bildirimler ----

    [Fact]
    public async Task Marking_one_notification_read_leaves_the_others_unread()
    {
        await using var context = CreateContext();
        var me = Guid.NewGuid();
        var first = new UserNotification { UserId = me, Type = "TicketResolved", Title = "t1", Message = "m1" };
        var second = new UserNotification { UserId = me, Type = "TicketResolved", Title = "t2", Message = "m2" };
        var foreign = new UserNotification { UserId = Guid.NewGuid(), Type = "TicketResolved", Title = "t3", Message = "m3" };
        context.UserNotifications.AddRange(first, second, foreign);
        await context.SaveChangesAsync();

        var handler = new MarkNotificationsReadCommandHandler(context);
        await handler.Handle(new MarkNotificationsReadCommand(me, first.Id), default);
        Assert.True((await context.UserNotifications.FindAsync(first.Id))!.IsRead);
        Assert.False((await context.UserNotifications.FindAsync(second.Id))!.IsRead);

        await handler.Handle(new MarkNotificationsReadCommand(me, foreign.Id), default); // başkasının bildirimi okunmaz
        Assert.False((await context.UserNotifications.FindAsync(foreign.Id))!.IsRead);
    }

    // ---- "Kontrol et" butonu: mevcut klipleri 50'şer video tarama ----

    private sealed class PerVideoDetails(Dictionary<string, VideoDetails> map) : IVideoDetailsService
    {
        public Task<VideoDetails?> GetVideoDetailsAsync(string youtubeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(map.TryGetValue(youtubeId, out var d) ? d : null);
    }

    private static VideoClip Clip(string id, bool published = true) =>
        new() { YoutubeId = id, StartSec = 1, EndSec = 4, Text = "Daddy is the best cook.", IsPublished = published };

    private static string Id(int i) => $"vid{i:D8}"; // 11 karakter

    [Fact]
    public async Task Check_deactivates_only_non_english_videos_and_marks_everything_it_scanned()
    {
        await using var context = CreateContext();
        context.VideoClips.AddRange(Clip("englishvid1"), Clip("filipinovi1"), Clip("filipinovi1"));
        await context.SaveChangesAsync();
        var details = new PerVideoDetails(new()
        {
            ["englishvid1"] = Details(audio: "en") with { YoutubeId = "englishvid1" },
            ["filipinovi1"] = Details(audio: "tl") with { YoutubeId = "filipinovi1" },
        });
        var handler = new CheckClipLanguagesCommandHandler(context, details);

        var result = await handler.Handle(new CheckClipLanguagesCommand(), default);

        Assert.Equal(2, result.CheckedVideos);
        Assert.Equal(1, result.FlaggedVideos);
        Assert.Equal(2, result.ClipsDeactivated);
        Assert.Equal(0, result.RemainingVideos);
        Assert.Equal("filipinovi1", result.Flagged[0].YoutubeId);
        var clips = await context.VideoClips.ToListAsync();
        Assert.All(clips.Where(c => c.YoutubeId == "filipinovi1"), c => Assert.True(c.IsRejected && !c.IsPublished));
        Assert.All(clips.Where(c => c.YoutubeId == "englishvid1"), c => Assert.True(c.IsPublished && !c.IsRejected));
        Assert.All(clips, c => Assert.NotNull(c.LanguageCheckedAt));
    }

    [Fact]
    public async Task Each_click_scans_the_next_50_videos_and_never_rescans_checked_ones()
    {
        await using var context = CreateContext();
        var map = new Dictionary<string, VideoDetails>();
        for (var i = 0; i < 120; i++)
        {
            context.VideoClips.Add(Clip(Id(i)));
            map[Id(i)] = Details(audio: "en") with { YoutubeId = Id(i) };
        }
        await context.SaveChangesAsync();
        var handler = new CheckClipLanguagesCommandHandler(context, new PerVideoDetails(map));
        var status = new GetLanguageCheckStatusQueryHandler(context);

        Assert.Equal(120, (await status.Handle(new GetLanguageCheckStatusQuery(), default)).PendingVideos);

        var first = await handler.Handle(new CheckClipLanguagesCommand(), default);
        Assert.Equal(50, first.CheckedVideos);
        Assert.Equal(70, first.RemainingVideos);
        var firstIds = (await context.VideoClips.Where(c => c.LanguageCheckedAt != null).Select(c => c.YoutubeId).ToListAsync()).ToHashSet();
        Assert.Equal(50, firstIds.Count);

        var second = await handler.Handle(new CheckClipLanguagesCommand(), default);
        Assert.Equal(50, second.CheckedVideos);
        Assert.Equal(20, second.RemainingVideos);
        var secondIds = (await context.VideoClips.Where(c => c.LanguageCheckedAt != null).Select(c => c.YoutubeId).ToListAsync()).ToHashSet();
        Assert.Equal(100, secondIds.Count);
        Assert.True(firstIds.IsSubsetOf(secondIds));

        var third = await handler.Handle(new CheckClipLanguagesCommand(), default);
        Assert.Equal(20, third.CheckedVideos);
        Assert.Equal(0, third.RemainingVideos);
        Assert.Equal(0, (await status.Handle(new GetLanguageCheckStatusQuery(), default)).PendingVideos); // buton pasif

        var empty = await handler.Handle(new CheckClipLanguagesCommand(), default);
        Assert.Equal(0, empty.CheckedVideos);
    }

    [Fact]
    public async Task Only_newly_added_clips_are_scanned_after_a_finished_check()
    {
        await using var context = CreateContext();
        context.VideoClips.Add(Clip("oldvideo001"));
        await context.SaveChangesAsync();
        var map = new Dictionary<string, VideoDetails>
        {
            ["oldvideo001"] = Details(audio: "en") with { YoutubeId = "oldvideo001" },
            ["newvideo001"] = Details(audio: "es") with { YoutubeId = "newvideo001" },
        };
        var handler = new CheckClipLanguagesCommandHandler(context, new PerVideoDetails(map));
        await handler.Handle(new CheckClipLanguagesCommand(), default);

        context.VideoClips.Add(Clip("newvideo001"));
        await context.SaveChangesAsync();
        var status = await new GetLanguageCheckStatusQueryHandler(context).Handle(new GetLanguageCheckStatusQuery(), default);
        Assert.Equal(1, status.PendingVideos); // sadece yeni eklenen

        var result = await handler.Handle(new CheckClipLanguagesCommand(), default);
        Assert.Equal(1, result.CheckedVideos);
        Assert.Equal("newvideo001", result.Flagged.Single().YoutubeId);
    }

    [Fact]
    public async Task Rejected_clips_are_skipped_and_an_unreachable_youtube_marks_nothing()
    {
        await using var context = CreateContext();
        var rejected = Clip("rejectedvid", published: false);
        rejected.IsRejected = true;
        context.VideoClips.AddRange(rejected, Clip("unreachable1"));
        await context.SaveChangesAsync();
        var handler = new CheckClipLanguagesCommandHandler(context, new PerVideoDetails(new())); // hiçbir videoya ulaşılamıyor

        await Assert.ThrowsAsync<BusinessException>(() => handler.Handle(new CheckClipLanguagesCommand(), default));

        var status = await new GetLanguageCheckStatusQueryHandler(context).Handle(new GetLanguageCheckStatusQuery(), default);
        Assert.Equal(1, status.PendingVideos); // reddedilen sayılmaz, ulaşılamayan işaretlenmedi
        Assert.All(await context.VideoClips.ToListAsync(), c => Assert.Null(c.LanguageCheckedAt));
    }

    [Fact]
    public async Task Videos_that_cannot_be_verified_are_marked_so_they_do_not_block_the_queue()
    {
        await using var context = CreateContext();
        context.VideoClips.AddRange(Clip("deletedvid01"), Clip("englishvid1"));
        await context.SaveChangesAsync();
        var map = new Dictionary<string, VideoDetails> { ["englishvid1"] = Details(audio: "en") with { YoutubeId = "englishvid1" } };
        var handler = new CheckClipLanguagesCommandHandler(context, new PerVideoDetails(map));

        var result = await handler.Handle(new CheckClipLanguagesCommand(), default);

        Assert.Equal(1, result.UnverifiedVideos);
        Assert.Equal(0, result.RemainingVideos);
        Assert.All(await context.VideoClips.ToListAsync(), c => Assert.False(c.IsRejected)); // doğrulanamayan pasife alınmaz
    }

    [Fact]
    public async Task Clips_generated_by_the_generator_are_already_marked_as_checked()
    {
        await using var context = CreateContext();
        var generator = new ClipGenerator(context, new FakeCaptions(GoodTrack(spoken: "en")), new FakeDetails(Details(audio: "en")));
        await generator.GenerateAsync("abcdefghijk", null, default);

        Assert.All(await context.VideoClips.ToListAsync(), c => Assert.NotNull(c.LanguageCheckedAt));
    }
}

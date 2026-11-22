using Microsoft.EntityFrameworkCore;
using WordWise.Application.Common.Exceptions;
using WordWise.Application.Features.Clips.Commands.ReportClip;
using WordWise.Application.Features.Tickets.Commands.MarkNotificationsRead;
using WordWise.Application.Features.Tickets.Commands.ResolveClipTickets;
using WordWise.Application.Features.Tickets.Dtos;
using WordWise.Application.Features.Tickets.Queries.GetClipTicketDetail;
using WordWise.Application.Features.Tickets.Queries.GetClipTickets;
using WordWise.Application.Features.Tickets.Queries.GetMyNotifications;
using WordWise.Domain.Entities;
using WordWise.Domain.Enums;
using WordWise.Infrastructure.Persistence.Context;
using Xunit;

namespace WordWise.Tests;

public class TicketTests
{
    private static WordWiseDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<WordWiseDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static VideoClip Clip(string text = "Daddy is the best cook.") => new()
    {
        YoutubeId = "abcdefghijk",
        StartSec = 1,
        EndSec = 4,
        Text = text,
        QcStatus = ClipQcStatus.Passed,
        IsPublished = true,
    };

    private static async Task Report(WordWiseDbContext context, Guid user, Guid clip, string? note = null, string reason = "Quality") =>
        await new ReportClipCommandHandler(context).Handle(new ReportClipCommand(user, clip, reason, note), default);

    [Fact]
    public async Task Tickets_are_grouped_per_video_and_the_most_reported_comes_first()
    {
        await using var context = CreateContext();
        var few = Clip("Few reports here.");
        var many = Clip("Many reports here.");
        context.VideoClips.AddRange(few, many);
        await context.SaveChangesAsync();

        await Report(context, Guid.NewGuid(), few.Id);
        await Report(context, Guid.NewGuid(), many.Id, reason: "CaptionSync");
        await Report(context, Guid.NewGuid(), many.Id, reason: "CaptionSync");
        await Report(context, Guid.NewGuid(), many.Id, reason: "Other");

        var page = await new GetClipTicketsQueryHandler(context).Handle(new GetClipTicketsQuery(), default);

        Assert.Equal(2, page.TotalCount);
        Assert.Equal(many.Id, page.Items[0].ClipId);
        Assert.Equal(3, page.Items[0].ReportCount);
        Assert.Equal(2, page.Items[0].ReasonCounts["CaptionSync"]);
        Assert.Equal(1, page.Items[0].ReasonCounts["Other"]);
        Assert.Equal(1, page.Items[1].ReportCount);
        Assert.True(page.Items[0].IsActive);
    }

    [Fact]
    public async Task Tickets_are_paged()
    {
        await using var context = CreateContext();
        for (var i = 0; i < 3; i++)
        {
            var clip = Clip($"Clip number {i}.");
            context.VideoClips.Add(clip);
            await context.SaveChangesAsync();
            await Report(context, Guid.NewGuid(), clip.Id);
        }

        var second = await new GetClipTicketsQueryHandler(context).Handle(new GetClipTicketsQuery("open", 2, 2), default);

        Assert.Equal(3, second.TotalCount);
        Assert.Single(second.Items);
        Assert.Equal(2, second.TotalPages);
    }

    [Fact]
    public async Task Detail_lists_only_reports_with_notes_and_counts_all_reports()
    {
        await using var context = CreateContext();
        var clip = Clip();
        context.VideoClips.Add(clip);
        await context.SaveChangesAsync();

        await Report(context, Guid.NewGuid(), clip.Id, note: "Sound is off");
        await Report(context, Guid.NewGuid(), clip.Id, note: "   ");
        await Report(context, Guid.NewGuid(), clip.Id);

        var detail = await new GetClipTicketDetailQueryHandler(context).Handle(new GetClipTicketDetailQuery(clip.Id), default);

        Assert.Equal(3, detail.ReportCount);
        var note = Assert.Single(detail.Notes);
        Assert.Equal("Sound is off", note.Note);
        Assert.StartsWith("T-", note.TicketNo);
    }

    [Fact]
    public async Task Removing_takes_the_video_off_air_closes_tickets_and_notifies_every_reporter()
    {
        await using var context = CreateContext();
        var clip = Clip();
        context.VideoClips.Add(clip);
        await context.SaveChangesAsync();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        await Report(context, first, clip.Id);
        await Report(context, second, clip.Id);

        var closed = await new ResolveClipTicketsCommandHandler(context).Handle(new ResolveClipTicketsCommand(clip.Id, "Remove"), default);

        Assert.Equal(2, closed);
        var saved = await context.VideoClips.SingleAsync();
        Assert.True(saved.IsRejected);
        Assert.False(saved.IsPublished);
        Assert.All(context.ClipReports, r => { Assert.Equal("Resolved", r.Status); Assert.Equal("Removed", r.Resolution); });

        var notifications = await context.UserNotifications.ToListAsync();
        Assert.Equal(2, notifications.Count);
        var report = await context.ClipReports.FirstAsync(r => r.UserId == first);
        var mine = notifications.Single(n => n.UserId == first);
        Assert.Contains(TicketCode.From(report.Id), mine.Message);
        Assert.Contains("teşekkürler", mine.Message, StringComparison.OrdinalIgnoreCase);

        var open = await new GetClipTicketsQueryHandler(context).Handle(new GetClipTicketsQuery(), default);
        Assert.Empty(open.Items);
        var resolved = await new GetClipTicketsQueryHandler(context).Handle(new GetClipTicketsQuery("resolved"), default);
        Assert.Equal(2, Assert.Single(resolved.Items).ReportCount);
        Assert.False(resolved.Items[0].IsActive);
    }

    [Fact]
    public async Task Keeping_leaves_the_video_published_and_sends_no_notification()
    {
        await using var context = CreateContext();
        var clip = Clip();
        context.VideoClips.Add(clip);
        await context.SaveChangesAsync();
        await Report(context, Guid.NewGuid(), clip.Id);

        await new ResolveClipTicketsCommandHandler(context).Handle(new ResolveClipTicketsCommand(clip.Id, "Keep"), default);

        var saved = await context.VideoClips.SingleAsync();
        Assert.False(saved.IsRejected);
        Assert.True(saved.IsPublished);
        Assert.Equal("Kept", (await context.ClipReports.SingleAsync()).Resolution);
        Assert.Empty(context.UserNotifications);
    }

    [Fact]
    public async Task Resolve_rejects_unknown_action_and_unknown_clip()
    {
        await using var context = CreateContext();
        var clip = Clip();
        context.VideoClips.Add(clip);
        await context.SaveChangesAsync();
        var handler = new ResolveClipTicketsCommandHandler(context);

        await Assert.ThrowsAsync<BusinessException>(() => handler.Handle(new ResolveClipTicketsCommand(clip.Id, "Explode"), default));
        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new ResolveClipTicketsCommand(Guid.NewGuid(), "Keep"), default));
    }

    [Fact]
    public async Task Reporting_again_after_a_decision_reopens_the_ticket()
    {
        await using var context = CreateContext();
        var clip = Clip();
        context.VideoClips.Add(clip);
        await context.SaveChangesAsync();
        var user = Guid.NewGuid();
        await Report(context, user, clip.Id);
        await new ResolveClipTicketsCommandHandler(context).Handle(new ResolveClipTicketsCommand(clip.Id, "Keep"), default);

        await Report(context, user, clip.Id, note: "Still broken");

        var report = await context.ClipReports.SingleAsync();
        Assert.Equal("Open", report.Status);
        Assert.Null(report.Resolution);
        Assert.Null(report.ResolvedAt);
    }

    [Fact]
    public async Task Notifications_are_per_user_and_can_be_marked_read()
    {
        await using var context = CreateContext();
        var me = Guid.NewGuid();
        context.UserNotifications.AddRange(
            new UserNotification { UserId = me, Type = "TicketResolved", Title = "t", Message = "m" },
            new UserNotification { UserId = Guid.NewGuid(), Type = "TicketResolved", Title = "t", Message = "other" });
        await context.SaveChangesAsync();

        var mine = await new GetMyNotificationsQueryHandler(context).Handle(new GetMyNotificationsQuery(me), default);
        Assert.False(Assert.Single(mine).IsRead);

        await new MarkNotificationsReadCommandHandler(context).Handle(new MarkNotificationsReadCommand(me), default);

        Assert.True((await new GetMyNotificationsQueryHandler(context).Handle(new GetMyNotificationsQuery(me), default)).Single().IsRead);
        Assert.False((await context.UserNotifications.SingleAsync(n => n.Message == "other")).IsRead);
    }
}

using Microsoft.EntityFrameworkCore;
using WordWise.Application.Features.Admin.Queries.GetDashboardStats;
using WordWise.Domain.Entities;
using WordWise.Domain.Enums;
using WordWise.Infrastructure.Persistence.Context;
using Xunit;

namespace WordWise.Tests;

public class DashboardClipStatsTests
{
    private static WordWiseDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<WordWiseDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static VideoClip Clip(string text, bool published, bool rejected = false) => new()
    {
        YoutubeId = "abcdefghijk",
        Text = text,
        QcStatus = ClipQcStatus.Passed,
        IsPublished = published,
        IsRejected = rejected,
    };

    [Fact]
    public async Task Dashboard_counts_published_and_pending_clips_open_reports_and_top_saved_clips()
    {
        await using var context = CreateContext();
        var popular = Clip("Most saved clip.", published: true);
        var other = Clip("Less saved clip.", published: true);
        var pending = Clip("Waiting for approval.", published: false);
        var rejected = Clip("Rejected clip.", published: false, rejected: true);
        context.VideoClips.AddRange(popular, other, pending, rejected);
        context.UserClips.AddRange(
            new UserClip { UserId = Guid.NewGuid(), ClipId = popular.Id },
            new UserClip { UserId = Guid.NewGuid(), ClipId = popular.Id },
            new UserClip { UserId = Guid.NewGuid(), ClipId = other.Id },
            new UserClip { UserId = Guid.NewGuid(), ClipId = rejected.Id });
        context.ClipReports.AddRange(
            new ClipReport { ClipId = popular.Id, UserId = Guid.NewGuid(), Reason = ClipReportReason.Quality },
            new ClipReport { ClipId = other.Id, UserId = Guid.NewGuid(), Reason = ClipReportReason.Other, Status = "Resolved" });
        await context.SaveChangesAsync();

        var stats = await new GetDashboardStatsQueryHandler(context).Handle(new GetDashboardStatsQuery(), default);

        Assert.Equal(2, stats.PublishedClipCount);
        Assert.Equal(1, stats.PendingClipCount);
        Assert.Equal(1, stats.OpenReportCount);
        Assert.Equal(1, stats.NewReportsLast24Hours);
        Assert.Equal(2, stats.TopSavedClips.Count); // reddedilen klip listeye girmez
        Assert.Equal(popular.Id, stats.TopSavedClips[0].ClipId);
        Assert.Equal(2, stats.TopSavedClips[0].SaveCount);
    }
}

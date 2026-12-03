using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WordWise.Application.Common.Interfaces;
using WordWise.Application.Common.Settings;
using WordWise.Application.Features.Clips.Models;
using WordWise.Application.Features.Clips.Services;
using WordWise.Domain.Entities;
using WordWise.Infrastructure.Persistence.Context;
using Xunit;

namespace WordWise.Tests;

public class DiscoveryCategoriesTests
{
    private static WordWiseDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<WordWiseDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public void All_six_requested_categories_exist_and_every_query_is_unique()
    {
        var labels = DiscoveryCategories.All.Select(c => c.Label).ToList();
        Assert.Equal(new[] { "Film ve diziler", "Belgeseller", "YouTube videoları", "Podcast ve konuşmalar", "Çizgi filmler", "Müzik videoları" }, labels);
        Assert.All(DiscoveryCategories.All, c => Assert.NotEmpty(c.Queries));
        var queries = DiscoveryCategories.AllQueries.ToList();
        Assert.Equal(queries.Count, queries.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal("short", DiscoveryCategories.All.Single(c => c.Key == "music").VideoDuration); // müzik videoları 4 dk'dan kısa
    }

    [Fact]
    public void Resolve_uses_custom_queries_only_when_given_otherwise_enabled_categories_or_all()
    {
        var custom = DiscoveryCategories.Resolve(new[] { " my own query ", "" }, new[] { "movies" });
        Assert.Equal(DiscoveryCategories.CustomKey, Assert.Single(custom).Key);
        Assert.Equal(new[] { "my own query" }, custom[0].Queries);

        Assert.Equal(6, DiscoveryCategories.Resolve(new List<string>(), new List<string>()).Count);
        Assert.Equal(new[] { "movies", "documentary" }, DiscoveryCategories.Resolve(null, new[] { "MOVIES", "documentary" }).Select(c => c.Key));
        Assert.Equal(6, DiscoveryCategories.Resolve(null, new[] { "nonsense" }).Count); // hiçbiri tanınmıyorsa hepsi
    }

    [Fact]
    public void Plan_starts_with_the_least_covered_categories_and_never_repeats_a_query()
    {
        // Müzik hiç taranmamış, diğerleri çok taranmış → ilk sorgu müzikten.
        var recent = DiscoveryCategories.All.Where(c => c.Key != "music").SelectMany(c => c.Queries).ToList();
        for (var seed = 0; seed < 20; seed++)
        {
            var plan = DiscoveryCategories.Plan(DiscoveryCategories.All, recent, 4, new Random(seed));
            Assert.Equal(4, plan.Count);
            Assert.Equal("music", plan[0].Category.Key);
            Assert.Equal(4, plan.Select(p => p.Category.Key).Distinct().Count()); // ilk turda her kategoriden bir sorgu
            Assert.Equal(plan.Count, plan.Select(p => p.Query).Distinct().Count());
        }
    }

    [Fact]
    public void Plan_with_many_requested_queries_returns_each_query_once_at_most()
    {
        var plan = DiscoveryCategories.Plan(DiscoveryCategories.All, Array.Empty<string>(), 100, new Random(1));
        Assert.Equal(DiscoveryCategories.AllQueries.Count(), plan.Count);
        Assert.Empty(DiscoveryCategories.Plan(Array.Empty<DiscoveryCategory>(), Array.Empty<string>(), 4, new Random(1)));
    }

    private sealed class CapturingDiscovery : IVideoDiscoveryService
    {
        public List<(string Query, string Duration)> Calls { get; } = new();

        public Task<List<DiscoveredVideoInfo>> SearchAsync(string query, int maxResults, string videoDuration, CancellationToken cancellationToken = default)
        {
            Calls.Add((query, videoDuration));
            return Task.FromResult(new List<DiscoveredVideoInfo>());
        }
    }

    [Fact]
    public async Task Runner_searches_the_least_covered_category_first_with_its_own_duration_filter()
    {
        await using var context = CreateContext();
        foreach (var query in DiscoveryCategories.All.Where(c => c.Key != "music").SelectMany(c => c.Queries))
            context.DiscoveredVideos.Add(new DiscoveredVideo { YoutubeId = Guid.NewGuid().ToString("N")[..11], Title = "t", SearchQuery = query });
        await context.SaveChangesAsync();

        var discovery = new CapturingDiscovery();
        var runner = new ClipDiscoveryRunner(context, discovery, new ClipGenerator(context, null!, null!),
            Options.Create(new AutoDiscoverySettings { VideoDuration = "medium" }), NullLogger<ClipDiscoveryRunner>.Instance);

        var result = await runner.RunOnceAsync(default);

        var music = DiscoveryCategories.All.Single(c => c.Key == "music");
        Assert.Equal(4, discovery.Calls.Count); // hiç yeni video çıkmadığı için 4 sorgu denendi
        Assert.Contains(discovery.Calls[0].Query, music.Queries);
        Assert.Equal("short", discovery.Calls[0].Duration);
        Assert.All(discovery.Calls.Skip(1), call => Assert.Equal("medium", call.Duration));
        Assert.Contains("Müzik videoları: ", result.Query);
    }

    [Fact]
    public async Task Runner_uses_only_the_enabled_categories()
    {
        await using var context = CreateContext();
        var discovery = new CapturingDiscovery();
        var runner = new ClipDiscoveryRunner(context, discovery, new ClipGenerator(context, null!, null!),
            Options.Create(new AutoDiscoverySettings { Categories = new List<string> { "documentary" } }), NullLogger<ClipDiscoveryRunner>.Instance);

        await runner.RunOnceAsync(default);

        var documentary = DiscoveryCategories.All.Single(c => c.Key == "documentary");
        Assert.NotEmpty(discovery.Calls);
        Assert.All(discovery.Calls, call => Assert.Contains(call.Query, documentary.Queries));
    }
}

using Microsoft.EntityFrameworkCore;
using WordWise.Application.Common.Interfaces;
using WordWise.Application.Features.WordAudio;
using WordWise.Application.Features.Words.Queries.GetRandomWords;
using WordWise.Domain.Entities;
using WordWise.Infrastructure.Persistence.Context;
using Xunit;

namespace WordWise.Tests;

public class WordHuntTests
{
    private sealed class NoAudio : IWordAudioService
    {
        public IReadOnlyList<string> GetAccents(string word) => new[] { "us" };
        public WordAudioEntry? Find(string word, string accent) => null;
    }

    private sealed class FakeCache : ICacheService
    {
        private readonly Dictionary<string, object> _items = new();
        public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default) where T : class =>
            Task.FromResult(_items.TryGetValue(key, out var value) ? value as T : null);
        public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default) where T : class
        { _items[key] = value; return Task.CompletedTask; }
        public Task RemoveAsync(string key, CancellationToken cancellationToken = default) { _items.Remove(key); return Task.CompletedTask; }
        public Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default) { _items.Clear(); return Task.CompletedTask; }
        public async Task<T?> GetOrSetAsync<T>(string key, Func<Task<T>> factory, TimeSpan? expiration = null, CancellationToken cancellationToken = default) where T : class
        {
            if (_items.TryGetValue(key, out var existing)) return (T)existing;
            var created = await factory();
            _items[key] = created;
            return created;
        }
    }

    private static GetRandomWordsQueryHandler Handler(WordWiseDbContext context) => new(context, new NoAudio(), new FakeCache());

    private static WordWiseDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<WordWiseDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private const string TurkishSenses = "[{\"partOfSpeech\":\"noun\",\"meanings\":[{\"definition\":\"a fruit\",\"example\":\"An apple a day.\"}],\"turkish\":[\"elma\",\"meyve\"]}]";
    private const string EmptyTurkishSenses = "[{\"partOfSpeech\":\"noun\",\"meanings\":[{\"definition\":\"a thing\",\"example\":null}],\"turkish\":[]}]";

    private static Word MakeWord(string text, string? senses = null, bool published = true) => new()
    {
        Text = text,
        Definition = "a definition for " + text,
        PartOfSpeech = "noun",
        SensesJson = senses,
        IsPublished = published,
        IsApproved = true,
    };

    [Fact]
    public async Task Random_words_prefer_turkish_skip_saved_and_unpublished_words()
    {
        await using var context = CreateContext();
        var turkish = Enumerable.Range(1, 5).Select(i => MakeWord("turk" + i, TurkishSenses)).ToList();
        var plain = Enumerable.Range(1, 5).Select(i => MakeWord("plain" + i, i % 2 == 0 ? EmptyTurkishSenses : null)).ToList();
        var savedWord = MakeWord("savedword", TurkishSenses);
        var hidden = MakeWord("hiddenword", TurkishSenses, published: false);
        var phrase = MakeWord("two words", TurkishSenses);
        context.Words.AddRange(turkish.Concat(plain).Append(savedWord).Append(hidden).Append(phrase));
        var userId = Guid.NewGuid();
        context.UserWords.Add(new UserWord { UserId = userId, WordId = savedWord.Id });
        await context.SaveChangesAsync();

        var result = await Handler(context).Handle(new GetRandomWordsQuery(userId, 6), default);

        Assert.Equal(6, result.Count);
        Assert.Equal(6, result.Select(r => r.WordId).Distinct().Count());
        Assert.DoesNotContain(result, r => r.Text is "savedword" or "hiddenword" or "two words");
        Assert.Equal(5, result.Count(r => r.Text.StartsWith("turk"))); // Türkçesi olanlar seçilir
        Assert.All(result.Take(5), r => Assert.StartsWith("turk", r.Text)); // ve listenin başında gelir
        Assert.All(result.Where(r => r.Text.StartsWith("turk")), r =>
        {
            Assert.Equal(new[] { "elma", "meyve" }, r.Turkish);
            Assert.Equal("An apple a day.", r.Example);
            Assert.Equal(new[] { "us" }, r.AudioAccents);
        });
        Assert.Single(result, r => r.Turkish.Count == 0); // eksik kalan, Türkçesiz kelimeyle tamamlanır
    }

    [Fact]
    public async Task Random_words_respect_the_count_and_work_with_an_empty_pool()
    {
        await using var context = CreateContext();
        var handler = Handler(context);
        Assert.Empty(await handler.Handle(new GetRandomWordsQuery(Guid.NewGuid(), 5), default));

        context.Words.AddRange(Enumerable.Range(1, 8).Select(i => MakeWord("word" + i)));
        await context.SaveChangesAsync();
        var fresh = Handler(context); // havuzlar önbellekte tutulduğu için yeni kelimeler yeni bir önbellekle görünür
        Assert.Equal(3, (await fresh.Handle(new GetRandomWordsQuery(Guid.NewGuid(), 3), default)).Count);
        Assert.Equal(8, (await fresh.Handle(new GetRandomWordsQuery(Guid.NewGuid(), 99), default)).Count); // en çok 30, havuz 8
    }
}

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

        var result = await new GetRandomWordsQueryHandler(context, new NoAudio()).Handle(new GetRandomWordsQuery(userId, 6), default);

        Assert.Equal(6, result.Count);
        Assert.Equal(6, result.Select(r => r.WordId).Distinct().Count());
        Assert.DoesNotContain(result, r => r.Text is "savedword" or "hiddenword" or "two words");
        Assert.Equal(5, result.Count(r => r.Text.StartsWith("turk"))); // Türkçesi olanlar önce seçilir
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
        var handler = new GetRandomWordsQueryHandler(context, new NoAudio());
        Assert.Empty(await handler.Handle(new GetRandomWordsQuery(Guid.NewGuid(), 5), default));

        context.Words.AddRange(Enumerable.Range(1, 8).Select(i => MakeWord("word" + i)));
        await context.SaveChangesAsync();
        Assert.Equal(3, (await handler.Handle(new GetRandomWordsQuery(Guid.NewGuid(), 3), default)).Count);
        Assert.Equal(8, (await handler.Handle(new GetRandomWordsQuery(Guid.NewGuid(), 99), default)).Count); // en çok 30, havuz 8
    }
}

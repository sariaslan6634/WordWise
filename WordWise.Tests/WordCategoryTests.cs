using Microsoft.EntityFrameworkCore;
using WordWise.Application.Features.Words.Queries.GetWordCategories;
using WordWise.Domain.Entities;
using WordWise.Infrastructure.Persistence.Context;
using Xunit;

namespace WordWise.Tests;

public class WordCategoryTests
{
    private static WordWiseDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<WordWiseDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static Word Word(string text, string? category, bool deleted = false) => new()
    {
        Text = text,
        Definition = "d",
        Category = category,
        IsApproved = true,
        IsPublished = true,
        IsDeleted = deleted,
    };

    [Fact]
    public async Task Categories_are_counted_most_common_first_and_ignore_deleted_words()
    {
        await using var context = CreateContext();
        context.Words.AddRange(
            Word("like", "General"), Word("get", "General"), Word("go", "General"),
            Word("araban", "Biochemistry"), Word("arabanase", "Biochemistry"),
            Word("legacy", null), Word("blank", ""),
            Word("gone", "General", deleted: true));
        await context.SaveChangesAsync();

        var result = await new GetWordCategoriesQueryHandler(context).Handle(new GetWordCategoriesQuery(), default);

        Assert.Equal(new[] { "General", "Biochemistry", "(none)" }, result.Select(x => x.Name));
        Assert.Equal(new[] { 3, 2, 2 }, result.Select(x => x.Count));
    }
}

using WordWise.Application.Features.Words;
using Xunit;

namespace WordWise.Tests;

public class ContractionsTests
{
    [Theory]
    [InlineData("I'd", "would", "I would / I had")]
    [InlineData("i’d", "would", "I would / I had")]
    [InlineData("we'll", "will", "we will")]
    [InlineData("she'll", "will", "she will")]
    [InlineData("I'll", "will", "I will")]
    [InlineData("you're", "be", "you are")]
    [InlineData("they've", "have", "they have")]
    [InlineData("I'm", "be", "I am")]
    [InlineData("he's", "be", "he is / he has")]
    [InlineData("don't", "do", "do not")]
    [InlineData("can't", "can", "cannot")]
    [InlineData("won't", "will", "will not")]
    [InlineData("let's", "let", "let us")]
    public void Expands_contractions_to_the_helper_verb_and_full_form(string clicked, string lookup, string expansion)
    {
        var info = ContractionsFind(clicked);

        Assert.NotNull(info);
        Assert.Equal(lookup, info!.LookupWord);
        Assert.Equal(expansion, info.Expansion);
    }

    [Theory]
    [InlineData("John's")]    // iyelik, kısaltma değil
    [InlineData("it")]
    [InlineData("id")]
    [InlineData("well")]
    [InlineData("I's")]
    public void Ignores_possessives_and_plain_words(string clicked) => Assert.Null(ContractionsFind(clicked));

    [Fact]
    public void Id_description_explains_would_versus_had()
    {
        var info = ContractionsFind("I'd")!;

        Assert.Contains("would", info.Description);
        Assert.Contains("had", info.Description);
    }

    [Theory]
    [InlineData("I'd", "i")]
    [InlineData("we'll", "we")]
    [InlineData("she'll", "she")]
    public void Dictionary_candidates_never_try_the_apostrophe_less_word_first(string clicked, string head)
    {
        var candidates = WordForms.Candidates(clicked);

        Assert.True(candidates.IndexOf(head) < candidates.IndexOf(clicked.ToLowerInvariant().Replace("'", "").Replace("’", "")));
    }

    private static ContractionInfo? ContractionsFind(string clicked) => Contractions.Find(clicked);
}

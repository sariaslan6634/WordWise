using WordWise.Application.Features.Words;
using Xunit;

namespace WordWise.Tests;

public class IrregularFormsTests
{
    [Theory]
    [InlineData("went", "go", "Past")]
    [InlineData("gone", "go", "Participle")]
    [InlineData("Went.", "go", "Past")]
    [InlineData("made", "make", "PastAndParticiple")]
    [InlineData("was", "be", "Past")]
    [InlineData("were", "be", "Past")]
    [InlineData("been", "be", "Participle")]
    [InlineData("ate", "eat", "Past")]
    [InlineData("eaten", "eat", "Participle")]
    [InlineData("children", "child", "Plural")]
    [InlineData("better", "good", "Comparative")]
    [InlineData("worst", "bad", "Superlative")]
    [InlineData("is", "be", "Present")]
    [InlineData("has", "have", "Present")]
    public void Finds_the_base_word_of_irregular_forms(string clicked, string expectedBase, string expectedKind)
    {
        var form = IrregularForms.Find(clicked);

        Assert.NotNull(form);
        Assert.Equal(expectedBase, form!.Base);
        Assert.Equal(expectedKind, form.Kind);
    }

    [Fact]
    public void Describes_the_three_forms_in_turkish()
    {
        var went = IrregularForms.Find("went")!;
        Assert.Equal("go – went – gone", went.Summary);
        Assert.Contains("2. hali", went.Description);

        var gone = IrregularForms.Find("gone")!;
        Assert.Contains("3. hali", gone.Description);

        Assert.Contains("2. ve 3. hali", IrregularForms.Find("made")!.Description);
        Assert.Equal("be – was/were – been", IrregularForms.Find("were")!.Summary);
    }

    [Theory]
    [InlineData("go")]
    [InlineData("child")]
    [InlineData("put")]   // geçmişi ve ortacı aynı: ana sözcükle aynı biçim, özel bir not gerekmez
    [InlineData("table")]
    [InlineData("")]
    public void Returns_null_for_base_words_and_regular_words(string clicked)
    {
        Assert.Null(IrregularForms.Find(clicked));
    }

    [Fact]
    public void Every_table_line_is_well_formed_and_forms_are_unique_lowercase()
    {
        foreach (var word in new[] { "went", "children", "better", "saw", "left", "found", "lay", "does" })
        {
            var form = IrregularForms.Find(word);
            Assert.NotNull(form);
            Assert.Equal(word, form!.Form);
            Assert.NotEqual(form.Form, form.Base);
            Assert.False(string.IsNullOrWhiteSpace(form.Description));
        }
    }
}

using WordWise.WiktionaryImporter;
using Xunit;

namespace WordWise.Tests;

public class WiktionaryParserTests
{
    private const string Good =
        """{"word": "serendipity", "lang_code": "en", "lang": "English", "pos": "noun", "sounds": [{"tags": ["US"]}, {"ipa": "/ˌsɛɹ.ənˈdɪp.ɪ.ti/"}], "senses": [{"glosses": ["The occurrence of events by chance in a happy way."], "examples": [{"text": "It was pure serendipity that we met."}, {"text": "A long old quotation text here.", "type": "quotation"}], "synonyms": [{"word": "luck"}]}], "antonyms": [{"word": "misfortune"}]}""";

    [Fact]
    public void Parses_english_entry_with_definition_ipa_examples_and_related_words()
    {
        var w = WiktionaryParser.Parse(Good);

        Assert.NotNull(w);
        Assert.Equal("serendipity", w!.Text);
        Assert.Equal("noun", w.PartOfSpeech);
        Assert.Equal("/ˌsɛɹ.ənˈdɪp.ɪ.ti/", w.Ipa);
        Assert.Contains("by chance", w.Definition);
        Assert.Contains("pure serendipity", w.ExamplesJson);
        Assert.DoesNotContain("quotation", w.ExamplesJson);
        Assert.Contains("luck", w.SynonymsJson);
        Assert.Contains("misfortune", w.AntonymsJson);
    }

    [Theory]
    [InlineData("""{"word": "chat", "lang_code": "fr", "pos": "noun", "senses": [{"glosses": ["cat"]}]}""")]
    [InlineData("""{"word": "London", "lang_code": "en", "pos": "name", "senses": [{"glosses": ["A city."]}]}""")]
    [InlineData("""{"word": "NASA", "lang_code": "en", "pos": "noun", "senses": [{"glosses": ["An agency."]}]}""")]
    [InlineData("""{"word": "ice cream", "lang_code": "en", "pos": "noun", "senses": [{"glosses": ["A frozen dessert."]}]}""")]
    [InlineData("""{"word": "dogs", "lang_code": "en", "pos": "noun", "senses": [{"glosses": ["plural of dog"], "form_of": [{"word": "dog"}]}]}""")]
    [InlineData("""{"word": "thou", "lang_code": "en", "pos": "pron", "senses": [{"glosses": ["You."], "tags": ["archaic"]}]}""")]
    [InlineData("""{"word": "colour", "lang_code": "en", "pos": "noun", "senses": [{"glosses": ["Alternative spelling of color."]}]}""")]
    [InlineData("not json {\"lang_code\": \"en\"")]
    public void Skips_non_english_names_phrases_inflections_and_obsolete_entries(string line)
    {
        Assert.Null(WiktionaryParser.Parse(line));
    }

    [Fact]
    public void Uses_most_specific_gloss_and_skips_unusable_first_sense()
    {
        var line = """{"word": "run", "lang_code": "en", "pos": "verb", "senses": [{"glosses": ["Obsolete spelling."]}, {"glosses": ["To move", "To move quickly on foot."]}]}""";

        var w = WiktionaryParser.Parse(line);

        Assert.Equal("To move quickly on foot.", w!.Definition);
        Assert.Equal("verb", w.PartOfSpeech);
    }
}

public class SenseAndPruneTests
{
    private const string LikeVerb =
        """{"word": "like", "lang_code": "en", "pos": "verb", "senses": [{"glosses": ["To enjoy; to be fond of."], "examples": [{"text": "I like pizza a lot."}]}, {"glosses": ["Plural of liken."], "form_of": [{"word": "liken"}]}, {"glosses": ["To want."], "examples": [{"text": "Would you like some tea?", "type": "quotation"}]}], "translations": [{"lang_code": "tr", "lang": "Turkish", "word": "sevmek"}, {"lang_code": "de", "word": "mögen"}, {"lang_code": "tr", "word": "hoşlanmak"}, {"lang_code": "tr", "word": "sevmek"}]}""";

    private const string LikePrep =
        """{"word": "like", "lang_code": "en", "pos": "prep", "senses": [{"glosses": ["Similar to; resembling."], "examples": [{"text": "He runs like the wind."}]}], "translations": [{"lang_code": "tr", "word": "gibi"}]}""";

    [Fact]
    public void ParseSenseEntry_reads_all_usable_meanings_and_turkish_translations()
    {
        var entry = WiktionaryParser.ParseSenseEntry(LikeVerb);

        Assert.NotNull(entry);
        Assert.Equal("like", entry!.Text);
        Assert.Equal("verb", entry.PartOfSpeech);
        Assert.Equal(2, entry.Meanings.Count); // "Plural of liken" elenir
        Assert.Equal("I like pizza a lot.", entry.Meanings[0].Example);
        Assert.Null(entry.Meanings[1].Example); // alıntı örnek alınmaz
        Assert.Equal(new[] { "sevmek", "hoşlanmak" }, entry.Turkish);
    }

    [Theory]
    [InlineData("""{"word": "chat", "lang_code": "fr", "pos": "noun", "senses": [{"glosses": ["cat"]}]}""")]
    [InlineData("""{"word": "London", "lang_code": "en", "pos": "name", "senses": [{"glosses": ["A city."]}]}""")]
    [InlineData("""{"word": "dogs", "lang_code": "en", "pos": "noun", "senses": [{"glosses": ["plural of dog"], "form_of": [{"word": "dog"}]}]}""")]
    public void ParseSenseEntry_skips_the_same_entries_as_Parse(string line)
    {
        Assert.Null(WiktionaryParser.ParseSenseEntry(line));
    }

    [Fact]
    public void SenseBuilder_groups_entries_by_part_of_speech_in_file_order()
    {
        var json = SenseBuilder.Build(new[]
        {
            WiktionaryParser.ParseSenseEntry(LikeVerb)!,
            WiktionaryParser.ParseSenseEntry(LikePrep)!,
        });

        Assert.NotNull(json);
        Assert.True(json!.IndexOf("\"partOfSpeech\":\"verb\"") < json.IndexOf("\"partOfSpeech\":\"prep\""));
        Assert.Contains("\"turkish\":[\"sevmek\",\"hoşlanmak\"]", json);
        Assert.Contains("\"turkish\":[\"gibi\"]", json);
        Assert.DoesNotContain("\"example\":null", json);
        Assert.Null(SenseBuilder.Build(Array.Empty<SenseEntry>()));
    }

    [Fact]
    public void SenseBuilder_merges_entries_of_the_same_part_of_speech_without_duplicates()
    {
        var entry = WiktionaryParser.ParseSenseEntry(LikeVerb)!;

        var json = SenseBuilder.Build(new[] { entry, entry })!;

        Assert.Equal(1, System.Text.RegularExpressions.Regex.Matches(json, "\"partOfSpeech\"").Count);
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Matches(json, "To enjoy").Count);
    }

    [Fact]
    public void Prune_plan_keeps_listed_and_protected_words_and_removes_the_rest()
    {
        var common = (Guid.NewGuid(), "table");
        var rare = (Guid.NewGuid(), "araba");
        var rareButSaved = (Guid.NewGuid(), "zyzzyva");
        var keep = new HashSet<string> { "table" };
        var protectedIds = new HashSet<Guid> { rareButSaved.Item1 };

        var plan = WordPruner.MakePlan(new[] { common, rare, rareButSaved }, keep, protectedIds);

        Assert.Equal(3, plan.Total);
        Assert.Equal(1, plan.Kept);
        Assert.Equal(1, plan.Protected);
        Assert.Equal(rare, Assert.Single(plan.Remove));
    }
}

public class ForeignWordRemovalTests
{
    [Fact]
    public void Remove_plan_removes_only_listed_words_that_are_not_protected()
    {
        var araba = (Guid.NewGuid(), "araba");
        var table = (Guid.NewGuid(), "table");
        var savedForeign = (Guid.NewGuid(), "gemutlich");

        var plan = WordPruner.MakeRemovePlan(
            new[] { araba, table, savedForeign },
            new HashSet<string> { "araba", "gemutlich" },
            new HashSet<Guid> { savedForeign.Item1 });

        Assert.Equal(3, plan.Total);
        Assert.Equal(1, plan.Kept);       // table
        Assert.Equal(1, plan.Protected);  // kullanıcı defterindeki / videolu
        Assert.Equal(araba, Assert.Single(plan.Remove));
    }
}

public class TopicCategoryTests
{
    private const string Araban =
        """{"word": "araban", "lang_code": "en", "pos": "noun", "senses": [{"glosses": ["A polysaccharide composed of arabinose units."], "topics": ["biochemistry"]}]}""";

    private const string Cell =
        """{"word": "cell", "lang_code": "en", "pos": "noun", "senses": [{"glosses": ["A small room."]}, {"glosses": ["The basic unit of life."], "topics": ["biology"]}]}""";

    private const string Tagged =
        """{"word": "suture", "lang_code": "en", "pos": "noun", "senses": [{"glosses": ["A stitch closing a wound."], "tags": ["medicine", "transitive", "informal"]}]}""";

    [Fact]
    public void Single_technical_sense_gives_the_turkish_topic_category()
    {
        var entry = WiktionaryParser.ParseTopicEntry(Araban)!;

        Assert.Equal(new string?[] { "biochemistry" }, entry.SenseTopics);
        Assert.Equal("Biochemistry", TopicCategories.Decide(new[] { entry }));
    }

    [Fact]
    public void Word_with_a_general_sense_stays_general()
    {
        var entry = WiktionaryParser.ParseTopicEntry(Cell)!;

        Assert.Equal(2, entry.SenseTopics.Count);
        Assert.Equal(TopicCategories.General, TopicCategories.Decide(new[] { entry }));
    }

    [Fact]
    public void Only_known_topic_names_count_from_tags()
    {
        var entry = WiktionaryParser.ParseTopicEntry(Tagged)!;

        Assert.Equal(new string?[] { "medicine" }, entry.SenseTopics); // transitive / informal konu değildir
        Assert.Equal("Medicine", TopicCategories.Decide(new[] { entry }));
    }

    [Fact]
    public void Entries_of_several_parts_of_speech_are_decided_together()
    {
        var noun = new TopicEntry("x", new List<string?> { "law" });
        var verb = new TopicEntry("x", new List<string?> { "law", null });

        Assert.Equal("Law", TopicCategories.Decide(new[] { noun, verb })); // 2 / 3 anlam hukuk
        Assert.Equal(TopicCategories.General, TopicCategories.Decide(Array.Empty<TopicEntry>()));
    }

    [Fact]
    public void Unknown_topics_keep_their_capitalised_english_name()
    {
        Assert.Equal("Heraldryx", TopicCategories.LabelOf("heraldryx"));
        Assert.Equal("History", TopicCategories.LabelOf("history"));
    }

    [Theory]
    [InlineData("""{"word": "chat", "lang_code": "fr", "pos": "noun", "senses": [{"glosses": ["cat"]}]}""")]
    [InlineData("""{"word": "dogs", "lang_code": "en", "pos": "noun", "senses": [{"glosses": ["plural of dog"], "form_of": [{"word": "dog"}]}]}""")]
    public void ParseTopicEntry_skips_non_english_and_inflection_entries(string line) =>
        Assert.Null(WiktionaryParser.ParseTopicEntry(line));
}

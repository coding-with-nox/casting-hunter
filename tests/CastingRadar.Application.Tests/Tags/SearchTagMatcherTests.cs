using CastingRadar.Application.Tags;
using CastingRadar.Domain.Enums;

namespace CastingRadar.Application.Tests.Tags;

public class SearchTagMatcherTests
{
    private static SearchTagMatcher M(params (TagMode, string)[] tags) =>
        new(tags.Select(t => new TagTerm(t.Item1, t.Item2)));

    [Fact]
    public void No_rules_includes_everything()
    {
        var r = M().Evaluate("qualsiasi", "testo");
        Assert.True(r.Included);
        Assert.Null(r.ExcludedReason);
        Assert.Empty(r.MatchedTags);
    }

    [Fact]
    public void Blank_and_star_only_terms_are_ignored()
    {
        var m = M((TagMode.Exclude, "  "), (TagMode.Exclude, "*"), (TagMode.Include, ""));
        Assert.False(m.HasRules);
        Assert.True(m.Evaluate("x", "y").Included);
    }

    [Theory]
    [InlineData("Audizione STAGE estivo", "stage")]
    [InlineData("audizione stage", "STAGE")]
    [InlineData("Città di Perù", "citta")]
    [InlineData("Citta di peru", "città")]
    [InlineData("CAFFÈ teatro", "caffe")]
    public void Exclude_is_case_and_accent_insensitive(string title, string term)
    {
        var r = M((TagMode.Exclude, term)).Evaluate(title, null);
        Assert.False(r.Included);
        Assert.Equal($"contiene: {term}", r.ExcludedReason);
    }

    [Theory]
    [InlineData("attrice cercasi", "attri*", true)]
    [InlineData("attrici e attori", "attri*", true)]
    [InlineData("attore", "attri*", false)]
    [InlineData("contrattrice", "attri*", false)] // il prefisso parte da inizio parola
    [InlineData("stagecoach", "stage", false)]     // parola intera
    [InlineData("stage.", "stage", true)]          // punteggiatura = confine
    [InlineData("(stage)", "stage", true)]
    [InlineData("pre-stage", "stage", true)]       // il trattino e' confine
    [InlineData("stages", "stage", false)]
    [InlineData("stages", "stage*", true)]
    [InlineData("stage2", "stage", false)]         // cifre = caratteri di parola
    public void Whole_word_and_trailing_star_prefix(string text, string term, bool hit)
    {
        var r = M((TagMode.Exclude, term)).Evaluate(text, null);
        Assert.Equal(!hit, r.Included);
    }

    [Fact]
    public void Text_is_title_plus_description()
    {
        var m = M((TagMode.Exclude, "volontari"));
        Assert.False(m.Evaluate("Audizione", "per volontari").Included);
        Assert.False(m.Evaluate("volontari", null).Included);
        Assert.True(m.Evaluate("Audizione", null).Included);
    }

    [Fact]
    public void Title_and_description_do_not_glue_into_one_word()
    {
        // "stage" + "ario" non devono fondersi in "stageario".
        Assert.True(M((TagMode.Exclude, "stageario")).Evaluate("stage", "ario").Included);
    }

    [Fact]
    public void Regex_metacharacters_in_terms_are_literal()
    {
        var m = M((TagMode.Exclude, "c++"));
        Assert.True(m.Evaluate("cccc", null).Included);
        Assert.False(m.Evaluate("sviluppatore c++ senior", null).Included);
    }

    [Fact]
    public void Exclude_wins_over_include_and_lists_distinct_terms()
    {
        var r = M((TagMode.Include, "attore"), (TagMode.Exclude, "stage"), (TagMode.Exclude, "volon*"))
            .Evaluate("Attore per stage", "volontari");
        Assert.False(r.Included);
        Assert.Equal("contiene: stage, volon*", r.ExcludedReason);
        Assert.Equal(["attore"], r.MatchedTags);
    }

    [Fact]
    public void Missing_require_excludes_with_reason()
    {
        var m = M((TagMode.Require, "roma"), (TagMode.Require, "pagato"));
        var r = m.Evaluate("Casting a Roma", "non retribuito");
        Assert.False(r.Included);
        Assert.Equal("manca: pagato", r.ExcludedReason);
        Assert.Equal(["roma"], r.MatchedTags);
    }

    [Fact]
    public void All_requires_present_includes_and_reports_matches()
    {
        var r = M((TagMode.Require, "roma"), (TagMode.Require, "pagato"))
            .Evaluate("Casting a Roma", "compenso pagato");
        Assert.True(r.Included);
        Assert.Null(r.ExcludedReason);
        Assert.Equal(["roma", "pagato"], r.MatchedTags);
    }

    [Fact]
    public void Include_present_requires_at_least_one_hit()
    {
        var m = M((TagMode.Include, "teatro"), (TagMode.Include, "film"));
        Assert.False(m.Evaluate("Spot TV", "").Included);
        Assert.NotNull(m.Evaluate("Spot TV", "").ExcludedReason);

        var ok = m.Evaluate("Nuovo Film", "");
        Assert.True(ok.Included);
        Assert.Equal(["film"], ok.MatchedTags);
    }

    [Fact]
    public void Only_exclude_rules_do_not_filter_other_items()
    {
        var m = M((TagMode.Exclude, "stage"));
        var r = m.Evaluate("Audizione teatro", "");
        Assert.True(r.Included);
        Assert.Empty(r.MatchedTags);
    }

    [Fact]
    public void Matched_tags_are_distinct()
    {
        var r = M((TagMode.Include, "film"), (TagMode.Include, "film")).Evaluate("film film", null);
        Assert.Equal(["film"], r.MatchedTags);
    }

    [Fact]
    public void Null_title_and_description_are_safe()
    {
        Assert.True(M((TagMode.Exclude, "x")).Evaluate(null, null).Included);
        Assert.False(M((TagMode.Require, "x")).Evaluate(null, null).Included);
    }

    // ---- Ex casi golden 195-202 ("-exclusion"): la verifica dell'esclusione vive ora qui. ----

    [Theory]
    [InlineData("195", "Audizione attore stage estivo", "", "stage")]
    [InlineData("196", "Audizione attore STAGE estivo", "", "stage")]
    [InlineData("197", "Audizione attore", "per volontari", "volontari")]
    [InlineData("201", "Fornitura software", "", "software")]
    public void Former_golden_exclusions_with_exact_words_still_exclude(string id, string title, string body, string term)
    {
        Assert.False(M((TagMode.Exclude, term)).Evaluate(title, body).Included, id);
    }

    [Fact]
    public void Former_golden_198_unrelated_word_does_not_exclude()
    {
        Assert.True(M((TagMode.Exclude, "tirocinio")).Evaluate("Audizione attore", "per volontari").Included);
    }

    [Theory]
    [InlineData("199", "Audizione attore", "per volontari", new[] { "tirocinio", "volon" })]
    [InlineData("200", "Casting attrice tirocinante", "", new[] { "tirocin" })]
    public void Former_golden_substring_words_no_longer_match_without_star(string id, string title, string body, string[] terms)
    {
        // Il vecchio match era a sottostringa; ora serve il '*' finale (la migrazione lo aggiunge).
        Assert.True(M(terms.Select(t => (TagMode.Exclude, t)).ToArray()).Evaluate(title, body).Included, id);
    }

    [Theory]
    [InlineData("199", "Audizione attore", "per volontari", new[] { "tirocinio*", "volon*" })]
    [InlineData("200", "Casting attrice tirocinante", "", new[] { "tirocin*" })]
    public void Former_golden_substring_words_exclude_with_migrated_star(string id, string title, string body, string[] terms)
    {
        Assert.False(M(terms.Select(t => (TagMode.Exclude, t)).ToArray()).Evaluate(title, body).Included, id);
    }

    [Fact]
    public void Former_golden_202_multiword_phrase_tolerates_any_whitespace()
    {
        // Il titolo era "Audizione   attore\n\nstage": spazi multipli e a-capo separano le parole della frase.
        var spaced = "Audizione   attore\n\nstage";
        Assert.False(M((TagMode.Exclude, "attore stage")).Evaluate(spaced, "").Included);
        Assert.False(M((TagMode.Exclude, "attore stage*")).Evaluate(spaced, "").Included);
        Assert.False(M((TagMode.Exclude, "attore   stage")).Evaluate(spaced, "").Included);
        // Con spazio singolo la frase corrisponde.
        Assert.False(M((TagMode.Exclude, "attore stage")).Evaluate("Audizione attore stage", "").Included);
        // Due tag separati coprono il caso.
        Assert.False(M((TagMode.Exclude, "stage")).Evaluate(spaced, "").Included);
    }
}

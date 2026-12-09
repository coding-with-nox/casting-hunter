using CastingRadar.Application.Connectors;

namespace CastingRadar.Application.Tests.Connectors;

public class LeadKeyTests
{
    [Theory]
    [InlineData("01234567890", "01234567890")]
    [InlineData("  01234567890  ", "01234567890")]
    [InlineData("RSSMRA80A01H501U", "RSSMRA80A01H501U")]
    [InlineData("rssmra80a01h501u", "RSSMRA80A01H501U")]
    [InlineData("  rssmra80a01h501u\t", "RSSMRA80A01H501U")]
    public void NormalizeCodiceFiscale_valid_formats(string input, string expected) =>
        Assert.Equal(expected, LeadKey.NormalizeCodiceFiscale(input));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0123456789")]        // 10 cifre
    [InlineData("012345678901")]      // 12 cifre
    [InlineData("0123456789A")]       // 11 ma non tutte cifre
    [InlineData("RSSMRA80A01H501")]   // 15
    [InlineData("RSSMRA80A01H501UX")] // 17
    [InlineData("RSSMRA80A01H501-")]  // 16 con carattere non alfanumerico
    [InlineData("RSS MRA80A01H501U")] // spazio interno
    public void NormalizeCodiceFiscale_invalid_formats_return_null(string? input) =>
        Assert.Null(LeadKey.NormalizeCodiceFiscale(input));

    [Fact]
    public void NormalizeCodiceFiscale_does_not_validate_checksum() =>
        Assert.Equal("AAAAAAAAAAAAAAAA", LeadKey.NormalizeCodiceFiscale("aaaaaaaaaaaaaaaa"));

    [Theory]
    [InlineData("RSSMRA80A01H501U", true)]
    [InlineData("rssmra80a01h501u", true)]
    [InlineData("01234567890", false)]   // 11 cifre = persona giuridica
    [InlineData("12345", false)]         // formato errato: non e' dichiarabile persona fisica
    [InlineData(null, false)]
    [InlineData("", false)]
    public void IsNaturalPerson_only_for_16_chars(string? cf, bool expected) =>
        Assert.Equal(expected, LeadKey.IsNaturalPerson(cf));

    [Theory]
    [InlineData("Teatro Metastasio", "teatro metastasio")]
    [InlineData("  TEATRO   dell'Opera ", "teatro dell opera")]
    [InlineData("Società Cooperativa a r.l.", "societa cooperativa a r l")]
    [InlineData("Città di Perugia", "citta di perugia")]
    [InlineData("Ente--Lirico/Sinfonico!!", "ente lirico sinfonico")]
    [InlineData("Fondazione 2000", "fondazione 2000")]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData("---", "")]
    public void Normalize_casefold_no_diacritics_no_punctuation(string? input, string expected) =>
        Assert.Equal(expected, LeadKey.Normalize(input));

    [Fact]
    public void Normalize_has_no_leading_or_trailing_space() =>
        Assert.Equal("a b", LeadKey.Normalize("...  A . B  ..."));

    [Fact]
    public void NameKey_combines_normalized_name_and_city()
    {
        Assert.Equal("teatro regio|torino", LeadKey.NameKey("Teatro  Regio", "TORINO"));
        Assert.Equal("teatro regio|", LeadKey.NameKey("Teatro Regio", null));
        Assert.Equal("|", LeadKey.NameKey(null, null));
    }

    [Fact]
    public void NameKey_is_equal_for_equivalent_spellings() =>
        Assert.Equal(LeadKey.NameKey("Teatro dell'Opera", "Roma"), LeadKey.NameKey("TEATRO DELL OPERA", "roma"));

    [Fact]
    public void For_prefers_codice_fiscale()
    {
        Assert.Equal("cf:01234567890", LeadKey.For("Qualsiasi", "Roma", " 01234567890 "));
        Assert.Equal("cf:RSSMRA80A01H501U", LeadKey.For("Mario", "Roma", "rssmra80a01h501u"));
    }

    [Fact]
    public void For_falls_back_to_name_key_when_cf_missing_or_malformed()
    {
        Assert.Equal("name:teatro regio|torino", LeadKey.For("Teatro Regio", "Torino", null));
        Assert.Equal("name:teatro regio|torino", LeadKey.For("Teatro Regio", "Torino", "123"));
    }

    [Fact]
    public void For_candidate_uses_same_rules()
    {
        var c = new LeadCandidate("Teatro Regio", "01234567890", "Torino", "TO", "Piemonte", null);
        Assert.Equal("cf:01234567890", LeadKey.For(c));
        Assert.Equal("name:teatro regio|torino", LeadKey.For(c with { CodiceFiscale = null }));
    }
}

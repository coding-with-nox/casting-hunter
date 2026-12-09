using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CastingRadar.Infrastructure.Tests.Crm;

namespace CastingRadar.Infrastructure.Tests.Connectors.PageMonitor;

public class CallRicorrentiApiTests : IClassFixture<CrmApiFactory>
{
    private readonly HttpClient _http;

    public CallRicorrentiApiTests(CrmApiFactory factory) => _http = factory.CreateClient();

    private async Task<JsonElement> GetJson(string url)
    {
        var res = await _http.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    private async Task<List<string>> Names(string query)
    {
        var arr = await GetJson("/api/calls-ricorrenti" + query);
        return arr.EnumerateArray().Select(c => c.GetProperty("name").GetString()!).ToList();
    }

    [Fact]
    public async Task List_ReturnsSeeded22_AllToVerify()
    {
        var arr = await GetJson("/api/calls-ricorrenti");
        Assert.Equal(22, arr.GetArrayLength());
        foreach (var c in arr.EnumerateArray())
        {
            Assert.Equal("DaVerificare", c.GetProperty("reliability").GetString());
            Assert.Equal(JsonValueKind.Null, c.GetProperty("verifiedAt").ValueKind);
            Assert.False(c.GetProperty("hasUnreviewedChange").GetBoolean());
        }
    }

    [Fact]
    public async Task Filter_Month_HandlesWrappingWindowsAndExcludesUnknown()
    {
        var jan = await Names("?mese=1");
        Assert.Equal(["Culture Moves Europe"], jan); // ott->apr copre gennaio; le altre no

        var march = await Names("?mese=3");
        Assert.Contains("Inventaria — Festa del Teatro Off", march);
        Assert.Contains("Culture Moves Europe", march);
        Assert.DoesNotContain("Torino Fringe", march); // "estate->ott": mesi non determinabili
    }

    [Fact]
    public async Task Filter_Category_Prog_Ric()
    {
        var contributo = await Names("?cat=contributo");
        Assert.Contains("Autunno Fiorentino — periferie", contributo); // "rassegna/contributo"
        Assert.Contains("Boarding Pass Plus", contributo);

        var lemani = await Names("?prog=lemani");
        Assert.Equal(["Direction Under 30", "In-Box prosa"], lemani.Order().ToList());

        var both = await Names("?prog=penelope,lemani");
        Assert.Equal(5, both.Count);

        var triennale = await Names("?ric=triennale");
        Assert.Equal(3, triennale.Count);

        Assert.Equal(["In-Box prosa"], await Names("?ric=alterni"));
    }

    [Fact]
    public async Task Filter_Text_And_ChangesOnly()
    {
        Assert.Equal(["FringeMI", "Torino Fringe"], (await Names("?q=fringe&prog=entrambi")).Order().ToList());
        Assert.Empty(await Names("?cambi=true"));
    }

    [Theory]
    [InlineData("?mese=13")]
    [InlineData("?prog=xyz")]
    [InlineData("?ric=mai")]
    public async Task InvalidFilters_AreBadRequest(string query)
    {
        var res = await _http.GetAsync("/api/calls-ricorrenti" + query);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Detail_ExposesLinkedSourceAndOriginalTexts()
    {
        var all = await GetJson("/api/calls-ricorrenti");
        var id = all.EnumerateArray().First(c => c.GetProperty("name").GetString() == "Direction Under 30").GetProperty("id").GetInt32();

        var c = await GetJson($"/api/calls-ricorrenti/{id}");

        Assert.Equal("mar-apr (stima)", c.GetProperty("apertureText").GetString());
        Assert.True(c.GetProperty("isEstimate").GetBoolean());
        Assert.Equal("LeMani", c.GetProperty("targetProject").GetString());
        Assert.Equal("Le mani (under 30)", c.GetProperty("targetNote").GetString());
        Assert.NotEqual(JsonValueKind.Null, c.GetProperty("dataSourceId").ValueKind);

        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/calls-ricorrenti/999999")).StatusCode);
    }

}

public class CallRicorrentiApiUpdateTests : IClassFixture<CrmApiFactory>
{
    private readonly HttpClient _http;

    public CallRicorrentiApiUpdateTests(CrmApiFactory factory) => _http = factory.CreateClient();

    private async Task<JsonElement> GetJson(string url)
    {
        var res = await _http.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    [Fact]
    public async Task Update_ChangesOnlyProvidedFields()
    {
        var all = await GetJson("/api/calls-ricorrenti");
        var id = all.EnumerateArray().First(c => c.GetProperty("name").GetString() == "Prato Estate").GetProperty("id").GetInt32();

        var res = await _http.PutAsJsonAsync($"/api/calls-ricorrenti/{id}", new
        {
            apertureText = "apr→mag", notes = "verificato sul sito", reliability = "Verificato",
            verifiedAt = "2026-12-09T10:00:00Z",
        });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var c = await GetJson($"/api/calls-ricorrenti/{id}");
        Assert.Equal("apr→mag", c.GetProperty("apertureText").GetString());
        Assert.Equal("verificato sul sito", c.GetProperty("notes").GetString());
        Assert.Equal("Verificato", c.GetProperty("reliability").GetString());
        Assert.NotEqual(JsonValueKind.Null, c.GetProperty("verifiedAt").ValueKind);
        Assert.Equal("Prato Estate", c.GetProperty("name").GetString());

        // campi null = invariati
        await _http.PutAsJsonAsync($"/api/calls-ricorrenti/{id}", new { notes = "solo note" });
        var c2 = await GetJson($"/api/calls-ricorrenti/{id}");
        Assert.Equal("solo note", c2.GetProperty("notes").GetString());
        Assert.Equal("apr→mag", c2.GetProperty("apertureText").GetString());
        Assert.Equal("Verificato", c2.GetProperty("reliability").GetString());
    }

    [Fact]
    public async Task Update_Validation()
    {
        var all = await GetJson("/api/calls-ricorrenti");
        var id = all[0].GetProperty("id").GetInt32();

        var blank = await _http.PutAsJsonAsync($"/api/calls-ricorrenti/{id}", new { apertureText = "  " });
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);

        var missing = await _http.PutAsJsonAsync("/api/calls-ricorrenti/999999", new { notes = "x" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Persistence;
using CastingRadar.Infrastructure.Tests.Crm;
using Microsoft.Extensions.DependencyInjection;

namespace CastingRadar.Infrastructure.Tests.Tags;

/// <summary>Endpoint /api/tags, filtro in lettura di /api/castings e /api/bandi e alias /api/bandi/exclusions (SQLite temporaneo, nessuna rete).</summary>
public sealed class SearchTagsApiTests(CrmApiFactory factory) : IClassFixture<CrmApiFactory>
{
    private readonly HttpClient _http = factory.CreateClient();

    private static object Tag(string scope, string mode, string? term) => new { scope, mode, term };

    private async Task<int> CreateTagAsync(string scope, string mode, string term)
    {
        var res = await _http.PostAsJsonAsync("/api/tags", Tag(scope, mode, term));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private async Task DeleteTagAsync(int id) => Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"/api/tags/{id}")).StatusCode);

    private async Task SeedAsync(params object[] entities)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CastingRadarDbContext>();
        db.AddRange(entities);
        await db.SaveChangesAsync();
    }

    private static CastingCall Casting(string title, string desc = "") =>
        CastingCall.Create(title, desc, $"https://example.invalid/{Guid.NewGuid():N}", "TagTest", CastingType.Film, SourceRegion.Italy);

    private static Bando Bando(string title, string body = "") =>
        Domain.Entities.Bando.Create(title, "Ente", "Teatro", "TagTest", $"https://example.invalid/{Guid.NewGuid():N}", body, true, 0.9m, "Pubblicato");

    // ---------------------------------------------------------------- /api/tags

    [Fact]
    public async Task Post_creates_normalized_tag_get_filters_by_scope_and_delete_removes_it()
    {
        var res = await _http.PostAsJsonAsync("/api/tags", Tag("Casting", "Include", "  TeatRo* "));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        var id = body.GetProperty("id").GetInt32();
        Assert.Equal("teatro*", body.GetProperty("term").GetString());
        Assert.Equal($"/api/tags/{id}", res.Headers.Location!.ToString());

        var casting = await _http.GetFromJsonAsync<JsonElement>("/api/tags?scope=Casting");
        Assert.Contains(casting.EnumerateArray(), t => t.GetProperty("id").GetInt32() == id);
        var bandi = await _http.GetFromJsonAsync<JsonElement>("/api/tags?scope=Bandi");
        Assert.DoesNotContain(bandi.EnumerateArray(), t => t.GetProperty("id").GetInt32() == id);
        var all = await _http.GetFromJsonAsync<JsonElement>("/api/tags");
        Assert.Contains(all.EnumerateArray(), t => t.GetProperty("id").GetInt32() == id);

        await DeleteTagAsync(id);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.DeleteAsync($"/api/tags/{id}")).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("*")]
    [InlineData("a*b")]
    [InlineData("*abc")]
    [InlineData("a**")]
    public async Task Post_rejects_invalid_terms_with_400(string? term)
    {
        var res = await _http.PostAsJsonAsync("/api/tags", Tag("Casting", "Exclude", term));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Post_length_limit_is_60_inclusive()
    {
        var ok = await _http.PostAsJsonAsync("/api/tags", Tag("Casting", "Exclude", new string('q', 60)));
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        await DeleteTagAsync((await ok.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32());

        var tooLong = await _http.PostAsJsonAsync("/api/tags", Tag("Casting", "Exclude", new string('q', 61)));
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    [Fact]
    public async Task Post_duplicate_is_409_but_same_term_in_other_scope_or_mode_is_allowed()
    {
        var a = await CreateTagAsync("Casting", "Exclude", "dup-term");
        var dup = await _http.PostAsJsonAsync("/api/tags", Tag("Casting", "Exclude", "DUP-TERM "));
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);

        var b = await CreateTagAsync("Bandi", "Exclude", "dup-term");
        var c = await CreateTagAsync("Casting", "Include", "dup-term");
        foreach (var id in new[] { a, b, c }) await DeleteTagAsync(id);
    }

    [Fact]
    public async Task Delete_unknown_id_is_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _http.DeleteAsync("/api/tags/987654")).StatusCode);
    }

    // ---------------------------------------------------------------- /api/castings

    [Fact]
    public async Task Castings_hide_excluded_by_default_and_expose_reason_and_count_header()
    {
        await SeedAsync(Casting("Zorblax film audizione"), Casting("Zorblax stage estivo"), Casting("Altro annuncio", "zorblax per volontari"));
        var tag = await CreateTagAsync("Casting", "Exclude", "stage");
        try
        {
            var res = await _http.GetAsync("/api/castings");
            var items = (await res.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToList();
            Assert.True(int.Parse(res.Headers.GetValues("X-Excluded-Count").Single()) >= 1);
            Assert.Contains(items, i => i.GetProperty("title").GetString() == "Zorblax film audizione");
            Assert.DoesNotContain(items, i => i.GetProperty("title").GetString() == "Zorblax stage estivo");
            Assert.All(items, i => Assert.Equal(JsonValueKind.Null, i.GetProperty("excludedReason").ValueKind));

            var all = await _http.GetAsync("/api/castings?showExcluded=true");
            var allItems = (await all.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToList();
            Assert.Equal(res.Headers.GetValues("X-Excluded-Count").Single(), all.Headers.GetValues("X-Excluded-Count").Single());
            var excluded = Assert.Single(allItems, i => i.GetProperty("title").GetString() == "Zorblax stage estivo");
            Assert.Equal("contiene: stage", excluded.GetProperty("excludedReason").GetString());
            Assert.True(allItems.Count > items.Count);
        }
        finally { await DeleteTagAsync(tag); }
    }

    [Fact]
    public async Task Castings_include_tag_reports_matched_tags_and_hides_non_matching()
    {
        await SeedAsync(Casting("Quuxlandia cortometraggio"), Casting("Qualcosa di diverso"));
        var tag = await CreateTagAsync("Casting", "Include", "quuxlandia");
        try
        {
            var items = (await _http.GetFromJsonAsync<JsonElement>("/api/castings")).EnumerateArray().ToList();
            var hit = Assert.Single(items);
            Assert.Equal("Quuxlandia cortometraggio", hit.GetProperty("title").GetString());
            Assert.Equal(["quuxlandia"], hit.GetProperty("matchedTags").EnumerateArray().Select(x => x.GetString()!).ToArray());
        }
        finally { await DeleteTagAsync(tag); }
    }

    [Fact]
    public async Task Castings_ignore_bandi_scoped_tags()
    {
        await SeedAsync(Casting("Wibblewobble provino"));
        var tag = await CreateTagAsync("Bandi", "Exclude", "wibblewobble");
        try
        {
            var items = (await _http.GetFromJsonAsync<JsonElement>("/api/castings")).EnumerateArray().ToList();
            Assert.Contains(items, i => i.GetProperty("title").GetString() == "Wibblewobble provino");
        }
        finally { await DeleteTagAsync(tag); }
    }

    // ---------------------------------------------------------------- /api/bandi

    [Fact]
    public async Task Bandi_hide_excluded_by_default_expose_reason_and_count_header()
    {
        await SeedAsync(Bando("Frobnicate avviso audizione"), Bando("Frobnicate stage", "per volontari"));
        var tag = await CreateTagAsync("Bandi", "Exclude", "volontari");
        try
        {
            var res = await _http.GetAsync("/api/bandi");
            var items = (await res.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToList();
            Assert.True(int.Parse(res.Headers.GetValues("X-Excluded-Count").Single()) >= 1);
            Assert.Contains(items, i => i.GetProperty("title").GetString() == "Frobnicate avviso audizione");
            Assert.DoesNotContain(items, i => i.GetProperty("title").GetString() == "Frobnicate stage");

            var all = (await _http.GetFromJsonAsync<JsonElement>("/api/bandi?showExcluded=true")).EnumerateArray().ToList();
            var ex = Assert.Single(all, i => i.GetProperty("title").GetString() == "Frobnicate stage");
            Assert.Equal("contiene: volontari", ex.GetProperty("excludedReason").GetString());
        }
        finally { await DeleteTagAsync(tag); }
    }

    [Fact]
    public async Task Bandi_applyExclusions_false_no_longer_disables_tags()
    {
        await SeedAsync(Bando("Gnorf tirocinio estivo"));
        var tag = await CreateTagAsync("Bandi", "Exclude", "gnorf");
        try
        {
            var items = (await _http.GetFromJsonAsync<JsonElement>("/api/bandi?applyExclusions=false")).EnumerateArray().ToList();
            Assert.DoesNotContain(items, i => i.GetProperty("title").GetString() == "Gnorf tirocinio estivo");
        }
        finally { await DeleteTagAsync(tag); }
    }

    // ---------------------------------------------------------------- alias /api/bandi/exclusions

    [Fact]
    public async Task Exclusions_alias_reads_and_writes_bandi_exclude_tags()
    {
        var created = await _http.PostAsJsonAsync("/api/bandi/exclusions", new { word = " Plugh* " });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("plugh*", (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("word").GetString());

        var tags = await _http.GetFromJsonAsync<JsonElement>("/api/tags?scope=Bandi");
        var tag = Assert.Single(tags.EnumerateArray(), t => t.GetProperty("term").GetString() == "plugh*");
        Assert.Equal("Exclude", tag.GetProperty("mode").GetString());

        var list = await _http.GetFromJsonAsync<JsonElement>("/api/bandi/exclusions");
        Assert.Contains(list.EnumerateArray(), e => e.GetProperty("word").GetString() == "plugh*");

        Assert.Equal(HttpStatusCode.Conflict, (await _http.PostAsJsonAsync("/api/bandi/exclusions", new { word = "plugh*" })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync("/api/bandi/exclusions/plugh*")).StatusCode);
        var after = await _http.GetFromJsonAsync<JsonElement>("/api/tags?scope=Bandi");
        Assert.DoesNotContain(after.EnumerateArray(), t => t.GetProperty("term").GetString() == "plugh*");
    }

    [Fact]
    public async Task Exclusions_alias_list_only_contains_exclude_mode_of_bandi_scope()
    {
        var inc = await CreateTagAsync("Bandi", "Include", "xyzzy-inc");
        var cas = await CreateTagAsync("Casting", "Exclude", "xyzzy-cas");
        try
        {
            var list = (await _http.GetFromJsonAsync<JsonElement>("/api/bandi/exclusions")).EnumerateArray()
                .Select(e => e.GetProperty("word").GetString()).ToList();
            Assert.DoesNotContain("xyzzy-inc", list);
            Assert.DoesNotContain("xyzzy-cas", list);
        }
        finally { await DeleteTagAsync(inc); await DeleteTagAsync(cas); }
    }

    [Theory]
    [InlineData("")]
    [InlineData("a*b")]
    [InlineData("*")]
    public async Task Exclusions_alias_rejects_invalid_words(string word)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _http.PostAsJsonAsync("/api/bandi/exclusions", new { word })).StatusCode);
    }
}

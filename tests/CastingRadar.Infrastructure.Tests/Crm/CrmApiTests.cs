using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CastingRadar.Infrastructure.Tests.Crm;

public class CrmApiTests : IClassFixture<CrmApiFactory>
{
    private readonly HttpClient _http;

    public CrmApiTests(CrmApiFactory factory) => _http = factory.CreateClient();

    private async Task<JsonElement> GetJson(string url)
    {
        var res = await _http.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    private Task<JsonElement> AllOrgs(string query = "") => GetJson($"/api/crm/organizations?pageSize=200{query}");

    [Fact]
    public async Task Seed_ProductionsAndCampaigns()
    {
        Assert.Equal(2, (await GetJson("/api/crm/productions")).GetArrayLength());
        Assert.Equal(2, (await GetJson("/api/crm/campaigns")).GetArrayLength());
    }

    [Fact]
    public async Task Seed_FifteenUnverifiedOrganizationsWithoutEmailOrPhone()
    {
        var page = await AllOrgs();
        Assert.Equal(15, page.GetProperty("total").GetInt32());
        foreach (var o in page.GetProperty("items").EnumerateArray())
        {
            Assert.Equal("DaVerificare", o.GetProperty("reliability").GetString());
            var detail = await GetJson($"/api/crm/organizations/{o.GetProperty("id").GetGuid()}");
            var org = detail.GetProperty("organization");
            Assert.True(org.GetProperty("email").ValueKind == JsonValueKind.Null);
            Assert.True(org.GetProperty("phone").ValueKind == JsonValueKind.Null);
        }
    }

    [Fact]
    public async Task Meta_Has12Stages()
    {
        var meta = await GetJson("/api/crm/meta");
        Assert.Equal(12, meta.GetProperty("stages").GetArrayLength());
    }

    [Fact]
    public async Task Activities_InvalidDue_Returns400()
    {
        var res = await _http.GetAsync("/api/crm/activities?due=foo");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Activities_ValidDue_Returns200()
    {
        Assert.Equal(HttpStatusCode.OK, (await _http.GetAsync("/api/crm/activities?due=overdue")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _http.GetAsync("/api/crm/activities?due=week")).StatusCode);
    }

    [Fact]
    public async Task Organizations_FilterByCampaignAndReliability()
    {
        var campaigns = await GetJson("/api/crm/campaigns");
        var all = await AllOrgs();
        var total = all.GetProperty("total").GetInt32();

        // Somma delle organizzazioni per campagna non supera il totale per ogni campagna, e ogni risultato appartiene alla campagna.
        foreach (var c in campaigns.EnumerateArray())
        {
            var cid = c.GetProperty("id").GetGuid();
            var filtered = await AllOrgs($"&campaignId={cid}");
            Assert.True(filtered.GetProperty("total").GetInt32() <= total);
            foreach (var o in filtered.GetProperty("items").EnumerateArray())
                Assert.Contains(o.GetProperty("campaignIds").EnumerateArray(), x => x.GetGuid() == cid);
        }

        Assert.Equal(total, (await AllOrgs("&reliability=DaVerificare")).GetProperty("total").GetInt32());
        Assert.Equal(0, (await AllOrgs("&reliability=Verificato")).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Opportunity_Create_Duplicate_Returns409_AndStagePersoRules()
    {
        var campaignId = (await GetJson("/api/crm/campaigns"))[0].GetProperty("id").GetGuid();
        var orgId = (await AllOrgs()).GetProperty("items")[0].GetProperty("id").GetGuid();
        var body = new { campaignId, organizationId = orgId, priority = "Alta", probability = 50, expectedValue = 1000, expectedCosts = 300 };

        var created = await _http.PostAsJsonAsync("/api/crm/opportunities", body);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var detail = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement;
        var opp = detail.GetProperty("opportunity");
        var id = opp.GetProperty("id").GetGuid();
        Assert.Equal("DaQualificare", opp.GetProperty("stage").GetString());
        Assert.Equal(700m, opp.GetProperty("expectedMargin").GetDecimal());

        var dup = await _http.PostAsJsonAsync("/api/crm/opportunities", body);
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);

        var noReason = await _http.PostAsJsonAsync($"/api/crm/opportunities/{id}/stage", new { stage = "Perso" });
        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);

        var ok = await _http.PostAsJsonAsync($"/api/crm/opportunities/{id}/stage", new { stage = "DaContattare", note = "via" });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var history = JsonDocument.Parse(await ok.Content.ReadAsStringAsync()).RootElement.GetProperty("stageHistory");
        Assert.Equal(2, history.GetArrayLength());

        var lost = await _http.PostAsJsonAsync($"/api/crm/opportunities/{id}/stage", new { stage = "Perso", lossReason = "Budget insufficiente" });
        Assert.Equal(HttpStatusCode.OK, lost.StatusCode);
    }
}

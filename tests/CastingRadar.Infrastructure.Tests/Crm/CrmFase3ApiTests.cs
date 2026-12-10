using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CastingRadar.Application.Crm;
using Microsoft.Extensions.DependencyInjection;

namespace CastingRadar.Infrastructure.Tests.Crm;

public class CrmFase3ApiTests : IClassFixture<CrmFase2Factory>
{
    private readonly CrmFase2Factory _f;
    private readonly HttpClient _http;

    public CrmFase3ApiTests(CrmFase2Factory f) { _f = f; _http = f.CreateClient(); }

    private static JsonElement Parse(string s) => JsonDocument.Parse(s).RootElement.Clone();

    private async Task<JsonElement> Get(string url, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var res = await _http.GetAsync(url);
        Assert.Equal(expected, res.StatusCode);
        return Parse(await res.Content.ReadAsStringAsync());
    }

    private async Task<(HttpStatusCode Code, JsonElement Body)> Send(HttpMethod m, string url, object? body = null)
    {
        var req = new HttpRequestMessage(m, url);
        if (body is not null) req.Content = JsonContent.Create(body);
        var res = await _http.SendAsync(req);
        var text = await res.Content.ReadAsStringAsync();
        return (res.StatusCode, text.Length == 0 ? default : Parse(text));
    }

    private async Task<Guid> NewOrganization(string name, string? reliability = null)
    {
        var (code, body) = await Send(HttpMethod.Post, "/api/crm/organizations", new { name });
        Assert.Equal(HttpStatusCode.Created, code);
        var id = body.GetProperty("id").GetGuid();
        if (reliability is not null)
        {
            var (pc, _) = await Send(HttpMethod.Put, $"/api/crm/organizations/{id}", new { name, reliability });
            Assert.Equal(HttpStatusCode.OK, pc);
        }
        return id;
    }

    private async Task<Guid> NewOpportunity(Guid org)
    {
        var camp = (await Get("/api/crm/campaigns"))[0].GetProperty("id").GetGuid();
        var (code, body) = await Send(HttpMethod.Post, "/api/crm/opportunities", new { campaignId = camp, organizationId = org });
        Assert.Equal(HttpStatusCode.Created, code);
        return body.GetProperty("opportunity").GetProperty("id").GetGuid();
    }

    // -- Filtro affidabilita' -----------------------------------------------------

    [Fact]
    public async Task Opportunities_FilterByReliability()
    {
        var verified = await NewOpportunity(await NewOrganization("Teatro Verificato F3", "Verificato"));
        var unknown = await NewOpportunity(await NewOrganization("Teatro Da Verificare F3"));

        var ids = (await Get("/api/crm/opportunities?reliability=Verificato")).EnumerateArray()
            .Select(o => o.GetProperty("id").GetGuid()).ToList();
        Assert.Contains(verified, ids);
        Assert.DoesNotContain(unknown, ids);

        var all = (await Get("/api/crm/opportunities?reliability=DaVerificare")).EnumerateArray().ToList();
        Assert.All(all, o => Assert.Equal("DaVerificare", o.GetProperty("organizationReliability").GetString()));
        Assert.Contains(all, o => o.GetProperty("id").GetGuid() == unknown);

        await Get("/api/crm/opportunities?reliability=NonAggiornato");
        await Get("/api/crm/opportunities?reliability=boh", HttpStatusCode.BadRequest);
    }

    // -- Impostazioni Distribuzione -----------------------------------------------

    [Fact]
    public async Task DistributionSettings_FallbackThenPersisted_AndValidated()
    {
        var s = await Get("/api/crm/settings/distribuzione");
        var fu = s.GetProperty("followUp");
        Assert.Equal("0 8 * * 1", fu.GetProperty("cron").GetString());
        Assert.Equal("Europe/Rome", fu.GetProperty("timeZone").GetString());
        Assert.Equal(7, fu.GetProperty("firstReminderDays").GetInt32());
        Assert.Equal(14, fu.GetProperty("secondReminderDays").GetInt32());
        Assert.True(s.GetProperty("lossReasons").GetArrayLength() > 0);

        object Body(string cron = "0 9 * * 2", int first = 5, int second = 10, string[]? reasons = null, string tz = "Europe/Rome") => new
        {
            followUp = new { enabled = true, cron, timeZone = tz, firstReminderDays = first, secondReminderDays = second },
            lossReasons = reasons ?? ["Non interessato", "Altro"],
        };

        foreach (var bad in new[]
        {
            Body(cron: "non-un-cron"), Body(first: 0), Body(second: 5), Body(second: 3, first: 5),
            Body(reasons: ["A", "a"]), Body(reasons: ["A", " "]), Body(tz: "Mars/Olympus"),
        })
        {
            var (c, b) = await Send(HttpMethod.Put, "/api/crm/settings/distribuzione", bad);
            Assert.Equal(HttpStatusCode.BadRequest, c);
            Assert.True(b.TryGetProperty("error", out _));
        }

        var (ok, saved) = await Send(HttpMethod.Put, "/api/crm/settings/distribuzione", Body());
        Assert.Equal(HttpStatusCode.OK, ok);
        Assert.Equal("0 9 * * 2", saved.GetProperty("followUp").GetProperty("cron").GetString());
        var again = await Get("/api/crm/settings/distribuzione");
        Assert.Equal(10, again.GetProperty("followUp").GetProperty("secondReminderDays").GetInt32());
        Assert.Equal(2, again.GetProperty("lossReasons").GetArrayLength());
    }

    [Fact]
    public async Task LossReason_MustBeInConfiguredList()
    {
        var opp = await NewOpportunity(await NewOrganization("Teatro Perso F3"));
        var (bad, err) = await Send(HttpMethod.Post, $"/api/crm/opportunities/{opp}/stage",
            new { stage = "Perso", lossReason = "Motivo inventato" });
        Assert.Equal(HttpStatusCode.BadRequest, bad);
        Assert.Contains("non ammesso", err.GetProperty("error").GetString());

        // Lista personalizzata: ha la precedenza e il confronto ignora le maiuscole.
        await Send(HttpMethod.Put, "/api/crm/settings/distribuzione", new
        {
            followUp = new { enabled = true, cron = "0 8 * * 1", timeZone = "Europe/Rome", firstReminderDays = 7, secondReminderDays = 14 },
            lossReasons = new[] { "Motivo personalizzato" },
        });
        var (ok, body) = await Send(HttpMethod.Post, $"/api/crm/opportunities/{opp}/stage",
            new { stage = "Perso", lossReason = "motivo PERSONALIZZATO" });
        Assert.Equal(HttpStatusCode.OK, ok);
        Assert.Equal("Motivo personalizzato", body.GetProperty("opportunity").GetProperty("lossReason").GetString());
    }

    // -- Prossimo passo -------------------------------------------------------------

    [Fact]
    public async Task NextStep_UsesBusinessDays_AndHolidays()
    {
        // Lun 30 mar 2026 (Pasqua 5 apr, Pasquetta 6 apr): +5 giorni lavorativi = lun 7 apr 2026 con Pasquetta esclusa? 31,1,2,3 = 4, poi 7 = 5.
        var r = await Get("/api/crm/next-step?step=FollowUp1&from=2026-03-30");
        Assert.Equal("2026-04-07", r.GetProperty("suggestedDate").GetString());
        Assert.Equal("2026-04-07", r.GetProperty("windowStart").GetString());
        Assert.Equal("2026-04-09", r.GetProperty("windowEnd").GetString());
        Assert.Equal(5, r.GetProperty("minBusinessDays").GetInt32());
        Assert.Equal(7, r.GetProperty("maxBusinessDays").GetInt32());

        var two = await Get("/api/crm/next-step?step=followup2&from=2026-12-21");
        Assert.Equal("FollowUp2", two.GetProperty("step").GetString());
        await Get("/api/crm/next-step?step=boh", HttpStatusCode.BadRequest);
        await Get("/api/crm/next-step?step=FollowUp1&from=1999-01-01", HttpStatusCode.BadRequest);
        await Get("/api/crm/next-step?step=FollowUp1&from=2099-01-01", HttpStatusCode.BadRequest);
        await Get("/api/crm/next-step", HttpStatusCode.BadRequest);
    }

    // -- Repliche: chiusura e consuntivo ----------------------------------------------

    [Fact]
    public async Task Replica_Complete_SetsSvolta_WithOptionalActuals()
    {
        var opp = await NewOpportunity(await NewOrganization("Teatro Repliche F3"));
        var (_, eng) = await Send(HttpMethod.Post, $"/api/crm/opportunities/{opp}/engagements", new { title = "Stagione F3" });
        var engId = eng.GetProperty("id").GetGuid();
        var start = new DateTime(2031, 5, 10, 19, 0, 0, DateTimeKind.Utc);
        var (_, r1) = await Send(HttpMethod.Post, $"/api/crm/engagements/{engId}/replicas", new { startsAt = start });
        var (_, r2) = await Send(HttpMethod.Post, $"/api/crm/engagements/{engId}/replicas", new { startsAt = start.AddDays(1) });
        Assert.Equal(JsonValueKind.Null, r1.GetProperty("attendance").ValueKind);
        Assert.Equal(JsonValueKind.Null, r1.GetProperty("revenue").ValueKind);
        var rep1 = r1.GetProperty("id").GetGuid();
        var rep2 = r2.GetProperty("id").GetGuid();

        // Consuntivo prima della chiusura: rifiutato.
        var (early, _) = await Send(HttpMethod.Put, $"/api/crm/engagements/{engId}/replicas/{rep1}/actuals", new { attendance = 10 });
        Assert.Equal(HttpStatusCode.BadRequest, early);
        var (neg, _) = await Send(HttpMethod.Post, $"/api/crm/engagements/{engId}/replicas/{rep1}/complete", new { attendance = -1 });
        Assert.Equal(HttpStatusCode.BadRequest, neg);
        foreach (var big in new object[]
        {
            new { attendance = 10_000_001 }, new { revenue = 10_000_000_000_000_000m }, new { notes = new string('x', 2001) },
        })
        {
            var (bc, bb) = await Send(HttpMethod.Post, $"/api/crm/engagements/{engId}/replicas/{rep1}/complete", big);
            Assert.Equal(HttpStatusCode.BadRequest, bc);
            Assert.True(bb.TryGetProperty("error", out _));
        }

        // Chiusura senza alcun dato: Svolta, consuntivo vuoto (nessun default).
        var (c1, done1) = await Send(HttpMethod.Post, $"/api/crm/engagements/{engId}/replicas/{rep1}/complete");
        Assert.Equal(HttpStatusCode.OK, c1);
        var rep = done1.GetProperty("replica");
        Assert.Equal("Svolta", rep.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, rep.GetProperty("attendance").ValueKind);
        Assert.Equal(JsonValueKind.Null, rep.GetProperty("revenue").ValueKind);
        Assert.NotEqual("Svolta", done1.GetProperty("engagement").GetProperty("status").GetString());

        // Compilazione del consuntivo e chiusura dell'ultima replica: l'ingaggio diventa Svolto.
        var (u, upd) = await Send(HttpMethod.Put, $"/api/crm/engagements/{engId}/replicas/{rep1}/actuals",
            new { attendance = 120, revenue = 1500.5m, notes = "Sala piena" });
        Assert.Equal(HttpStatusCode.OK, u);
        Assert.Equal(120, upd.GetProperty("attendance").GetInt32());
        Assert.Equal(1500.5m, upd.GetProperty("revenue").GetDecimal());
        var (c2, done2) = await Send(HttpMethod.Post, $"/api/crm/engagements/{engId}/replicas/{rep2}/complete", new { attendance = 80 });
        Assert.Equal(HttpStatusCode.OK, c2);
        Assert.Equal("Svolta", done2.GetProperty("engagement").GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, done2.GetProperty("replica").GetProperty("revenue").ValueKind);
    }

    // -- Materiali: versioni, approvazione, visibilita' ---------------------------------

    [Fact]
    public async Task Materials_Versions_Approval_Visibility()
    {
        var opp = await NewOpportunity(await NewOrganization("Teatro Materiali F3"));
        var (c, m) = await Send(HttpMethod.Post, $"/api/crm/opportunities/{opp}/materials",
            new { title = "Dossier", url = "https://example.org/dossier-v1", kind = "Documento" });
        Assert.Equal(HttpStatusCode.Created, c);
        Assert.Equal("Interno", m.GetProperty("visibility").GetString());
        Assert.Equal(JsonValueKind.Null, m.GetProperty("approvedVersionId").ValueKind);
        var id = m.GetProperty("id").GetGuid();
        Assert.Equal(1, m.GetProperty("versions")[0].GetProperty("number").GetInt32());

        var (vc, v2) = await Send(HttpMethod.Post, $"/api/crm/materials/{id}/versions", new { url = "https://example.org/dossier-v2", notes = "rev" });
        Assert.Equal(HttpStatusCode.Created, vc);
        Assert.Equal(2, v2.GetProperty("versions")[0].GetProperty("number").GetInt32());
        Assert.Equal("https://example.org/dossier-v2", v2.GetProperty("url").GetString());
        var (bad, _) = await Send(HttpMethod.Post, $"/api/crm/materials/{id}/versions", new { url = "ftp://example.org/x" });
        Assert.Equal(HttpStatusCode.BadRequest, bad);

        var v1Id = v2.GetProperty("versions")[1].GetProperty("id").GetGuid();
        var (ac, approved) = await Send(HttpMethod.Post, $"/api/crm/materials/{id}/versions/{v1Id}/approve");
        Assert.Equal(HttpStatusCode.OK, ac);
        Assert.Equal(1, approved.GetProperty("approvedVersion").GetInt32());
        Assert.True(approved.GetProperty("versions")[1].GetProperty("isApproved").GetBoolean());

        // La versione approvata non si elimina.
        var (del, _) = await Send(HttpMethod.Delete, $"/api/crm/materials/{id}/versions/{v1Id}");
        Assert.Equal(HttpStatusCode.BadRequest, del);

        // Visibilita': il filtro la rispetta.
        Assert.Equal(0, (await Get($"/api/crm/opportunities/{opp}/materials?visibility=Condivisibile")).GetArrayLength());
        var (pc, put) = await Send(HttpMethod.Put, $"/api/crm/materials/{id}",
            new { title = "Dossier", url = "https://example.org/dossier-v2", visibility = "Condivisibile" });
        Assert.Equal(HttpStatusCode.OK, pc);
        Assert.Equal("Condivisibile", put.GetProperty("visibility").GetString());
        Assert.Equal(1, (await Get($"/api/crm/opportunities/{opp}/materials?visibility=Condivisibile&approved=true")).GetArrayLength());
        await Get($"/api/crm/opportunities/{opp}/materials?visibility=x", HttpStatusCode.BadRequest);

        var (nc, none) = await Send(HttpMethod.Delete, $"/api/crm/materials/{id}/approval");
        Assert.Equal(HttpStatusCode.OK, nc);
        Assert.Equal(JsonValueKind.Null, none.GetProperty("approvedVersionId").ValueKind);
    }

    // -- Follow-up: promemoria a 7 e 14 giorni ---------------------------------------

    [Fact]
    public async Task FollowUpEngine_Reminders_AtConfiguredDays_AreIdempotent_AndRespectEnabled()
    {
        var opp = await NewOpportunity(await NewOrganization("Teatro Promemoria F3"));
        var (code, _) = await Send(HttpMethod.Post, $"/api/crm/opportunities/{opp}/stage", new { stage = "InAttesaDiRisposta" });
        Assert.Equal(HttpStatusCode.OK, code);

        var clock = new MutableClock(DateTimeOffset.UtcNow);
        async Task<int> Run(int addDays)
        {
            clock.Now = DateTimeOffset.UtcNow.AddDays(addDays);
            using var scope = _f.Services.CreateScope();
            var engine = ActivatorUtilities.CreateInstance<FollowUpEngine>(scope.ServiceProvider, clock);
            return await engine.RunAsync(default);
        }

        // Reset della configurazione ai valori di default (7/14) e job abilitato.
        await Send(HttpMethod.Put, "/api/crm/settings/distribuzione", new
        {
            followUp = new { enabled = true, cron = "0 8 * * 1", timeZone = "Europe/Rome", firstReminderDays = 7, secondReminderDays = 14 },
            lossReasons = new[] { "Altro" },
        });

        Assert.Equal(0, await Run(3));
        Assert.Equal(1, await Run(8));
        Assert.Equal(0, await Run(9));
        Assert.Equal(1, await Run(15));
        Assert.Equal(0, await Run(16));

        var titles = (await Get($"/api/crm/opportunities/{opp}/activities")).EnumerateArray()
            .Where(a => a.GetProperty("isSuggested").GetBoolean()).Select(a => a.GetProperty("title").GetString()!).ToList();
        Assert.Contains(titles, t => t.Contains("da 7 giorni"));
        Assert.Contains(titles, t => t.StartsWith("Secondo promemoria") && t.Contains("14 giorni"));

        // Disabilitato: nessun suggerimento.
        await Send(HttpMethod.Put, "/api/crm/settings/distribuzione", new
        {
            followUp = new { enabled = false, cron = "0 8 * * 1", timeZone = "Europe/Rome", firstReminderDays = 1, secondReminderDays = 2 },
            lossReasons = new[] { "Altro" },
        });
        Assert.Equal(0, await Run(40));
    }

    private sealed class MutableClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}

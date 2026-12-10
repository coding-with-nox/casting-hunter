using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CastingRadar.Application.Interfaces;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Tests.Crm;
using Microsoft.Extensions.DependencyInjection;

namespace CastingRadar.Infrastructure.Tests.Api.Sources;

internal static class SourcesApiSupport
{
    /// <summary>Crea una fonte "page-monitor" (connettore registrato) con nome univoco e restituisce l'id.</summary>
    public static async Task<int> CreateSourceAsync(
        CrmApiFactory factory, Action<DataSource>? customize = null, string connectorType = "page-monitor",
        ScheduleMode mode = ScheduleMode.Manual, int? interval = null, bool enabled = true,
        DataSourceKind kind = DataSourceKind.PageMonitor)
    {
        using var scope = factory.Services.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IDataSourceRepository>();
        var s = DataSource.Create($"Test {Guid.NewGuid():N}", kind, connectorType, "https://example.org/bandi",
            isEnabled: enabled, scheduleMode: mode, intervalMinutes: interval);
        customize?.Invoke(s);
        await repo.AddAsync(s);
        return s.Id;
    }

    public static async Task<T> WithScopeAsync<T>(CrmApiFactory factory, Func<IServiceProvider, Task<T>> action)
    {
        using var scope = factory.Services.CreateScope();
        return await action(scope.ServiceProvider);
    }

    public static async Task<JsonElement> JsonOf(HttpResponseMessage res) =>
        JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.Clone();

    public static StringContent Body(object o) =>
        new(JsonSerializer.Serialize(o), System.Text.Encoding.UTF8, "application/json");
}

public class SourcesApiTests : IClassFixture<CrmApiFactory>
{
    private readonly CrmApiFactory _factory;
    private readonly HttpClient _http;

    public SourcesApiTests(CrmApiFactory factory)
    {
        _factory = factory;
        _http = factory.CreateClient();
    }

    private Task<int> Create(Action<DataSource>? customize = null, string connectorType = "page-monitor",
        ScheduleMode mode = ScheduleMode.Manual, int? interval = null, bool enabled = true, DataSourceKind kind = DataSourceKind.PageMonitor) =>
        SourcesApiSupport.CreateSourceAsync(_factory, customize, connectorType, mode, interval, enabled, kind);

    private static Task<JsonElement> Json(HttpResponseMessage r) => SourcesApiSupport.JsonOf(r);

    // ---- GET /api/sources ----

    [Fact]
    public async Task List_ReturnsSeededAndCreatedSources_WithContractFields()
    {
        var id = await Create();

        var res = await _http.GetAsync("/api/sources");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var arr = await Json(res);
        Assert.True(arr.GetArrayLength() > 1);
        var mine = arr.EnumerateArray().Single(e => e.GetProperty("id").GetInt32() == id);
        Assert.Equal("PageMonitor", mine.GetProperty("kind").GetString());
        Assert.Equal("page-monitor", mine.GetProperty("connectorType").GetString());
        Assert.Equal("NeverRun", mine.GetProperty("health").GetString());
        Assert.Equal("Respect", mine.GetProperty("robotsPolicy").GetString());
        Assert.Equal("Honest", mine.GetProperty("userAgentPolicy").GetString());
        Assert.Equal(JsonValueKind.Null, mine.GetProperty("lastRun").ValueKind);
        Assert.Equal(JsonValueKind.Null, mine.GetProperty("optionsJson").ValueKind);   // solo nel dettaglio
        Assert.False(mine.GetProperty("isRunning").GetBoolean());
        Assert.Equal(0, mine.GetProperty("pendingPageChanges").GetInt32());
    }

    [Fact]
    public async Task List_FilterByKind()
    {
        var id = await Create(kind: DataSourceKind.PageMonitor);

        var arr = await Json(await _http.GetAsync("/api/sources?kind=pagemonitor"));

        Assert.All(arr.EnumerateArray(), e => Assert.Equal("PageMonitor", e.GetProperty("kind").GetString()));
        Assert.Contains(arr.EnumerateArray(), e => e.GetProperty("id").GetInt32() == id);
    }

    [Fact]
    public async Task List_FilterByEnabled()
    {
        var off = await Create(enabled: false);

        var disabled = await Json(await _http.GetAsync("/api/sources?enabled=false"));
        var enabled = await Json(await _http.GetAsync("/api/sources?enabled=true"));

        Assert.All(disabled.EnumerateArray(), e => Assert.False(e.GetProperty("isEnabled").GetBoolean()));
        Assert.Contains(disabled.EnumerateArray(), e => e.GetProperty("id").GetInt32() == off);
        Assert.DoesNotContain(enabled.EnumerateArray(), e => e.GetProperty("id").GetInt32() == off);
    }

    [Fact]
    public async Task List_FilterByHealthStatus()
    {
        var off = await Create(enabled: false);
        var never = await Create();

        var disabled = await Json(await _http.GetAsync("/api/sources?status=Disabled"));
        var neverRun = await Json(await _http.GetAsync("/api/sources?status=neverrun"));

        Assert.All(disabled.EnumerateArray(), e => Assert.Equal("Disabled", e.GetProperty("health").GetString()));
        Assert.Contains(disabled.EnumerateArray(), e => e.GetProperty("id").GetInt32() == off);
        Assert.Contains(neverRun.EnumerateArray(), e => e.GetProperty("id").GetInt32() == never);
        Assert.DoesNotContain(neverRun.EnumerateArray(), e => e.GetProperty("id").GetInt32() == off);
    }

    [Theory]
    [InlineData("?kind=xyz")]
    [InlineData("?status=boh")]
    public async Task List_InvalidFilter_Is400(string query)
    {
        var res = await _http.GetAsync("/api/sources" + query);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.True((await Json(res)).TryGetProperty("message", out _));
    }

    // ---- GET /api/sources/health ----

    [Fact]
    public async Task Health_ListsEverySource_WithEvaluatedHealth()
    {
        var failing = await Create(s =>
        {
            for (var i = 0; i < 3; i++)
                s.RecordRunResult(RunStatus.Error, RunTrigger.Schedule, 0, 0, 0, 5, "HTTP 500", DateTime.UtcNow);
        });
        var blocked = await Create(s => s.RecordRunResult(RunStatus.Blocked, RunTrigger.Schedule, 0, 0, 0, 5, "robots", DateTime.UtcNow));
        var ok = await Create(s => s.RecordRunResult(RunStatus.Success, RunTrigger.Schedule, 1, 1, 1, 5, null, DateTime.UtcNow));

        var res = await _http.GetAsync("/api/sources/health");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var arr = (await Json(res)).EnumerateArray().ToList();
        string HealthOf(int id) => arr.Single(e => e.GetProperty("id").GetInt32() == id).GetProperty("health").GetString()!;
        Assert.Equal("Failing", HealthOf(failing));
        Assert.Equal("Blocked", HealthOf(blocked));
        Assert.Equal("Ok", HealthOf(ok));
        var f = arr.Single(e => e.GetProperty("id").GetInt32() == failing);
        Assert.Equal(3, f.GetProperty("consecutiveFailures").GetInt32());
        Assert.Equal(0, f.GetProperty("pendingPageChanges").GetInt32());
    }

    // ---- GET /api/sources/{id} ----

    [Fact]
    public async Task Detail_ReturnsOptionsAndNotes()
    {
        var id = await Create(s => { s.SetOptionsJson("""{"selector":"main"}"""); s.SetNotes("nota"); s.SetMinDelayMs(1500); });

        var res = await _http.GetAsync($"/api/sources/{id}");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var j = await Json(res);
        Assert.Equal("""{"selector":"main"}""", j.GetProperty("optionsJson").GetString());
        Assert.Equal("nota", j.GetProperty("notes").GetString());
        Assert.Equal(1500, j.GetProperty("minDelayMs").GetInt32());
        Assert.Equal("https://example.org/bandi", j.GetProperty("baseUrl").GetString());
        Assert.Equal("https://example.org/bandi", j.GetProperty("url").GetString());      // alias legacy
    }

    [Fact]
    public async Task Detail_LastRun_IsExposed()
    {
        var id = await Create(s => s.RecordRunResult(RunStatus.Partial, RunTrigger.Manual, 7, 5, 3, 1234, "Timeout", DateTime.UtcNow));

        var j = await Json(await _http.GetAsync($"/api/sources/{id}"));

        var last = j.GetProperty("lastRun");
        Assert.Equal("Partial", last.GetProperty("status").GetString());
        Assert.Equal("Manual", last.GetProperty("trigger").GetString());
        Assert.Equal(7, last.GetProperty("found").GetInt32());
        Assert.Equal(3, last.GetProperty("new").GetInt32());
        Assert.Equal("Timeout", last.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Detail_NotFound_Is404()
    {
        var res = await _http.GetAsync("/api/sources/999999");

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.True((await Json(res)).TryGetProperty("message", out _));
    }

    // ---- GET /api/sources/{id}/runs ----

    [Fact]
    public async Task Runs_NotFound_Is404() =>
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/sources/999999/runs")).StatusCode);

    [Fact]
    public async Task Runs_Empty_IsEmptyArray()
    {
        var id = await Create();

        var res = await _http.GetAsync($"/api/sources/{id}/runs");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(0, (await Json(res)).GetArrayLength());
    }

    [Fact]
    public async Task Runs_AreReturned_Newest_RespectingTake()
    {
        var id = await Create();
        await SourcesApiSupport.WithScopeAsync(_factory, async sp =>
        {
            var runs = sp.GetRequiredService<IDataSourceRunRepository>();
            for (var i = 0; i < 5; i++)
            {
                var r = DataSourceRun.Start(id, RunTrigger.Schedule, DateTime.UtcNow.AddMinutes(-60 + i));
                r.Finish(i == 4 ? RunStatus.Error : RunStatus.Success, DateTime.UtcNow.AddMinutes(-60 + i), i, i, i, 0, 0, i == 4 ? "HTTP 500" : null);
                await runs.AddAsync(r);
            }
            return 0;
        });

        var all = (await Json(await _http.GetAsync($"/api/sources/{id}/runs"))).EnumerateArray().ToList();
        var two = (await Json(await _http.GetAsync($"/api/sources/{id}/runs?take=2"))).EnumerateArray().ToList();
        var clampedLow = await Json(await _http.GetAsync($"/api/sources/{id}/runs?take=0"));
        var clampedHigh = await Json(await _http.GetAsync($"/api/sources/{id}/runs?take=1000"));

        Assert.Equal(5, all.Count);
        Assert.Equal("Error", all[0].GetProperty("status").GetString());     // il piu' recente per primo
        Assert.Equal("HTTP 500", all[0].GetProperty("error").GetString());
        Assert.Equal(2, two.Count);
        Assert.Equal(1, clampedLow.GetArrayLength());                         // take minimo 1
        Assert.Equal(5, clampedHigh.GetArrayLength());                        // massimo 50
    }

    // ---- POST /api/sources/{id}/run ----
    // Attenzione: "source-run" e' limitato a 10 richieste / 10 minuti per processo: questa classe ne usa 6.

    [Fact]
    public async Task Run_Accepted_SetsManualRequest_AndIsIdempotent()
    {
        var id = await Create(mode: ScheduleMode.Interval, interval: 60);

        var first = await _http.PostAsync($"/api/sources/{id}/run", null);
        var second = await _http.PostAsync($"/api/sources/{id}/run", null);

        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal($"/api/sources/{id}", first.Headers.Location!.OriginalString);
        var j1 = await Json(first);
        var j2 = await Json(second);
        Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
        Assert.True(j1.TryGetProperty("message", out _));
        Assert.Equal(j1.GetProperty("manualRunRequestedAt").GetDateTime(), j2.GetProperty("manualRunRequestedAt").GetDateTime());

        var detail = await Json(await _http.GetAsync($"/api/sources/{id}"));
        Assert.Equal(j1.GetProperty("manualRunRequestedAt").GetDateTime(), detail.GetProperty("manualRunRequestedAt").GetDateTime());
        // l'API non esegue mai il run: nessuno storico
        Assert.Equal(0, (await Json(await _http.GetAsync($"/api/sources/{id}/runs"))).GetArrayLength());
    }

    [Fact]
    public async Task Run_UnknownSource_Is404() =>
        Assert.Equal(HttpStatusCode.NotFound, (await _http.PostAsync("/api/sources/999999/run", null)).StatusCode);

    [Fact]
    public async Task Run_DisabledSource_Is409()
    {
        var id = await Create(enabled: false);

        var res = await _http.PostAsync($"/api/sources/{id}/run", null);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Contains("disattivata", (await Json(res)).GetProperty("message").GetString());
        Assert.Equal(JsonValueKind.Null, (await Json(await _http.GetAsync($"/api/sources/{id}"))).GetProperty("manualRunRequestedAt").ValueKind);
    }

    [Fact]
    public async Task Run_AlreadyRunning_Is409()
    {
        var id = await Create();
        var leased = await SourcesApiSupport.WithScopeAsync(_factory, sp =>
            sp.GetRequiredService<IDataSourceRepository>().TryAcquireLeaseAsync(id, "worker:1", DateTime.UtcNow, TimeSpan.FromMinutes(30)));
        Assert.True(leased);

        var res = await _http.PostAsync($"/api/sources/{id}/run", null);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Contains("in esecuzione", (await Json(res)).GetProperty("message").GetString());
        Assert.True((await Json(await _http.GetAsync($"/api/sources/{id}"))).GetProperty("isRunning").GetBoolean());
    }

    [Fact]
    public async Task Run_ConnectorNotRegistered_Is409()
    {
        var id = await Create(connectorType: "connettore-che-non-esiste");

        var res = await _http.PostAsync($"/api/sources/{id}/run", null);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Contains("Connettore non disponibile", (await Json(res)).GetProperty("message").GetString());
    }

    // ---- PUT /api/sources/{id} ----

    private Task<HttpResponseMessage> Put(int id, object body) => _http.PutAsync($"/api/sources/{id}", SourcesApiSupport.Body(body));

    private static async Task AssertInvalid(HttpResponseMessage res, params string[] fields)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, res.StatusCode);
        var j = await Json(res);
        Assert.Equal("Dati non validi", j.GetProperty("message").GetString());
        var errors = j.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order().ToArray();
        Assert.Equal(fields.Order().ToArray(), errors);
    }

    [Fact]
    public async Task Put_UnknownSource_Is404() =>
        Assert.Equal(HttpStatusCode.NotFound, (await Put(999999, new { isEnabled = false })).StatusCode);

    [Fact]
    public async Task Put_UpdatesEnabledAndBaseUrl()
    {
        var id = await Create();

        var res = await Put(id, new { isEnabled = false, baseUrl = "https://nuovo.example.org/pagina" });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var j = await Json(res);
        Assert.False(j.GetProperty("isEnabled").GetBoolean());
        Assert.Equal("https://nuovo.example.org/pagina", j.GetProperty("baseUrl").GetString());
        Assert.Equal("Disabled", j.GetProperty("health").GetString());
        Assert.Equal("Disabled", (await Json(await _http.GetAsync($"/api/sources/{id}"))).GetProperty("health").GetString());
    }

    [Fact]
    public async Task Put_EmptyBody_ChangesNothing()
    {
        var id = await Create(mode: ScheduleMode.Interval, interval: 120);

        var res = await Put(id, new { });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var j = await Json(res);
        Assert.Equal(120, j.GetProperty("intervalMinutes").GetInt32());
        Assert.True(j.GetProperty("isEnabled").GetBoolean());
        Assert.Equal(JsonValueKind.Null, j.GetProperty("nextRunAt").ValueKind);   // pianificazione non toccata
    }

    [Fact]
    public async Task Put_Interval_Reschedules()
    {
        var id = await Create();
        var before = DateTime.UtcNow;

        var res = await Put(id, new { scheduleMode = "Interval", intervalMinutes = 90 });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var j = await Json(res);
        Assert.Equal("Interval", j.GetProperty("scheduleMode").GetString());
        Assert.Equal(90, j.GetProperty("intervalMinutes").GetInt32());
        Assert.InRange(j.GetProperty("nextRunAt").GetDateTime(), before.AddMinutes(89), DateTime.UtcNow.AddMinutes(91));
    }

    [Fact]
    public async Task Put_Cron_Reschedules_ToTheNextOccurrence()
    {
        var id = await Create();

        var res = await Put(id, new { scheduleMode = "Cron", cronExpression = "0 3 * * *" });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var j = await Json(res);
        Assert.Equal("0 3 * * *", j.GetProperty("cronExpression").GetString());
        var next = j.GetProperty("nextRunAt").GetDateTime().ToUniversalTime();
        Assert.Equal(3, next.Hour);
        Assert.Equal(0, next.Minute);
        Assert.True(next > DateTime.UtcNow);
    }

    [Fact]
    public async Task Put_ManualMode_ClearsNextRun()
    {
        var id = await Create(mode: ScheduleMode.Interval, interval: 60, customize: s => s.SetNextRunAt(DateTime.UtcNow.AddMinutes(10)));

        var j = await Json(await Put(id, new { scheduleMode = "Manual" }));

        Assert.Equal("Manual", j.GetProperty("scheduleMode").GetString());
        Assert.Equal(JsonValueKind.Null, j.GetProperty("nextRunAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, j.GetProperty("intervalMinutes").ValueKind);
    }

    [Fact]
    public async Task Put_ValidPolicies_WithReasons_AreStored()
    {
        var id = await Create();

        var res = await Put(id, new
        {
            robotsPolicy = "Ignore", robotsExceptionReason = "Autorizzazione scritta del titolare",
            userAgentPolicy = "Browser", userAgentExceptionReason = "Il sito blocca gli UA non browser",
        });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var j = await Json(res);
        Assert.Equal("Ignore", j.GetProperty("robotsPolicy").GetString());
        Assert.Equal("Autorizzazione scritta del titolare", j.GetProperty("robotsExceptionReason").GetString());
        Assert.Equal("Browser", j.GetProperty("userAgentPolicy").GetString());
        Assert.Equal("Il sito blocca gli UA non browser", j.GetProperty("userAgentExceptionReason").GetString());
    }

    [Fact]
    public async Task Put_BackToRespect_ClearsTheExceptionReason()
    {
        var id = await Create(s => s.SetPolicies(RobotsPolicy.Ignore, "motivo", UserAgentPolicy.Honest, null));

        var j = await Json(await Put(id, new { robotsPolicy = "Respect" }));

        Assert.Equal("Respect", j.GetProperty("robotsPolicy").GetString());
        Assert.Equal(JsonValueKind.Null, j.GetProperty("robotsExceptionReason").ValueKind);
    }

    [Fact]
    public async Task Put_ValidOptions_AreStored_AndEmptyStringClearsThem()
    {
        var id = await Create();

        var set = await Json(await Put(id, new { optionsJson = """{"selector":"main"}""" }));
        var cleared = await Json(await Put(id, new { optionsJson = "" }));

        Assert.Equal("""{"selector":"main"}""", set.GetProperty("optionsJson").GetString());
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("optionsJson").ValueKind);
    }

    [Fact]
    public async Task Put_InvalidBaseUrl_Is422()
    {
        var id = await Create();
        await AssertInvalid(await Put(id, new { baseUrl = "non-un-url" }), "baseUrl");
        await AssertInvalid(await Put(id, new { baseUrl = "ftp://example.org/x" }), "baseUrl");
    }

    [Fact]
    public async Task Put_IntervalBelowMinimum_Is422()
    {
        var id = await Create();
        var res = await Put(id, new { scheduleMode = "Interval", intervalMinutes = 5 });

        await AssertInvalid(res, "intervalMinutes");
    }

    [Fact]
    public async Task Put_IntervalMode_WithoutInterval_Is422()
    {
        var id = await Create();   // modalita' Manual, nessun intervallo

        await AssertInvalid(await Put(id, new { scheduleMode = "Interval" }), "intervalMinutes");
    }

    [Fact]
    public async Task Put_InvalidCron_Is422()
    {
        var id = await Create();

        await AssertInvalid(await Put(id, new { scheduleMode = "Cron", cronExpression = "ogni tanto" }), "cronExpression");
        await AssertInvalid(await Put(id, new { scheduleMode = "Cron" }), "cronExpression");
    }

    [Fact]
    public async Task Put_RobotsIgnore_WithoutReason_Is422()
    {
        var id = await Create();

        await AssertInvalid(await Put(id, new { robotsPolicy = "Ignore" }), "robotsExceptionReason");
        await AssertInvalid(await Put(id, new { robotsPolicy = "Ignore", robotsExceptionReason = "   " }), "robotsExceptionReason");
    }

    [Fact]
    public async Task Put_UserAgentBrowser_WithoutReason_Is422()
    {
        var id = await Create();

        await AssertInvalid(await Put(id, new { userAgentPolicy = "Browser" }), "userAgentExceptionReason");
    }

    [Fact]
    public async Task Put_OptionsNotJson_Is422()
    {
        var id = await Create();

        await AssertInvalid(await Put(id, new { optionsJson = "{non json" }), "optionsJson");
    }

    [Fact]
    public async Task Put_OptionsRejectedByTheConnector_Is422_WithConnectorMessage()
    {
        var id = await Create();   // page-monitor: campi sconosciuti non ammessi

        var res = await Put(id, new { optionsJson = """{"campoInesistente":1}""" });

        await AssertInvalid(res, "optionsJson");
        Assert.Contains("Opzioni non valide", (await Json(res)).GetProperty("errors").GetProperty("optionsJson").GetString());
    }

    [Fact]
    public async Task Put_MultipleErrors_AreAllReported_AndNothingIsSaved()
    {
        var id = await Create();

        var res = await Put(id, new
        {
            isEnabled = false, baseUrl = "x", scheduleMode = "Interval", intervalMinutes = 1,
            robotsPolicy = "Ignore", userAgentPolicy = "Browser",
        });

        await AssertInvalid(res, "baseUrl", "intervalMinutes", "robotsExceptionReason", "userAgentExceptionReason");
        var j = await Json(await _http.GetAsync($"/api/sources/{id}"));
        Assert.True(j.GetProperty("isEnabled").GetBoolean());                    // nessun salvataggio parziale
        Assert.Equal("https://example.org/bandi", j.GetProperty("baseUrl").GetString());
    }

    [Fact]
    public async Task Put_OnlyDisabling_DoesNotRevalidateSchedule()
    {
        var id = await Create(mode: ScheduleMode.Interval, interval: 10);        // sotto il minimo, ma non toccato

        var res = await Put(id, new { isEnabled = false });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    // ---- page-changes ----

    private Task<int> AddPageChange(int sourceId, string url = "https://example.org/bandi") =>
        SourcesApiSupport.WithScopeAsync(_factory, async sp =>
        {
            var e = PageChangeEvent.Create(sourceId, url, "h1", "h2", DateTime.UtcNow, "Titolo pagina");
            await sp.GetRequiredService<IPageChangeEventRepository>().AddAsync(e);
            return e.Id;
        });

    [Fact]
    public async Task PageChanges_Global_ListsEvents_AndFiltersByReviewed()
    {
        var src = await Create();
        var open = await AddPageChange(src);
        var reviewed = await AddPageChange(src);
        Assert.Equal(HttpStatusCode.OK, (await _http.PutAsync($"/api/sources/page-changes/{reviewed}", SourcesApiSupport.Body(new { reviewed = true }))).StatusCode);

        var all = (await Json(await _http.GetAsync("/api/sources/page-changes"))).EnumerateArray().Select(e => e.GetProperty("id").GetInt32()).ToList();
        var pending = (await Json(await _http.GetAsync("/api/sources/page-changes?reviewed=false"))).EnumerateArray().Select(e => e.GetProperty("id").GetInt32()).ToList();
        var done = (await Json(await _http.GetAsync("/api/sources/page-changes?reviewed=true"))).EnumerateArray().Select(e => e.GetProperty("id").GetInt32()).ToList();

        Assert.Contains(open, all);
        Assert.Contains(reviewed, all);
        Assert.Contains(open, pending);
        Assert.DoesNotContain(reviewed, pending);
        Assert.Contains(reviewed, done);
        Assert.DoesNotContain(open, done);
    }

    [Fact]
    public async Task PageChanges_PerSource_AndNotFound()
    {
        var src = await Create();
        var other = await Create();
        var mine = await AddPageChange(src);
        await AddPageChange(other);

        var res = await _http.GetAsync($"/api/sources/{src}/page-changes");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var arr = (await Json(res)).EnumerateArray().ToList();
        var e = Assert.Single(arr);
        Assert.Equal(mine, e.GetProperty("id").GetInt32());
        Assert.Equal(src, e.GetProperty("dataSourceId").GetInt32());
        Assert.Equal("Titolo pagina", e.GetProperty("title").GetString());
        Assert.Equal(JsonValueKind.Null, e.GetProperty("reviewedAt").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/sources/999999/page-changes")).StatusCode);
    }

    [Fact]
    public async Task PageChanges_PendingCount_IsReflectedInSourceAndHealth()
    {
        var src = await Create();
        await AddPageChange(src);
        await AddPageChange(src);

        var detail = await Json(await _http.GetAsync($"/api/sources/{src}"));
        var health = (await Json(await _http.GetAsync("/api/sources/health"))).EnumerateArray().Single(e => e.GetProperty("id").GetInt32() == src);

        Assert.Equal(2, detail.GetProperty("pendingPageChanges").GetInt32());
        Assert.Equal(2, health.GetProperty("pendingPageChanges").GetInt32());
    }

    [Fact]
    public async Task PageChanges_Review_SetsAndClearsReviewedAt()
    {
        var src = await Create();
        var id = await AddPageChange(src);

        var on = await _http.PutAsync($"/api/sources/page-changes/{id}", SourcesApiSupport.Body(new { reviewed = true }));
        var off = await _http.PutAsync($"/api/sources/page-changes/{id}", SourcesApiSupport.Body(new { reviewed = false }));

        Assert.Equal(HttpStatusCode.OK, on.StatusCode);
        var jOn = await Json(on);
        Assert.NotEqual(JsonValueKind.Null, jOn.GetProperty("reviewedAt").ValueKind);
        Assert.False(string.IsNullOrEmpty(jOn.GetProperty("sourceName").GetString()));
        Assert.Equal(JsonValueKind.Null, (await Json(off)).GetProperty("reviewedAt").ValueKind);
    }

    [Fact]
    public async Task PageChanges_Review_Unknown_Is404()
    {
        var res = await _http.PutAsync("/api/sources/page-changes/999999", SourcesApiSupport.Body(new { reviewed = true }));

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }
}

/// <summary>Fixture separata: il limite "source-run" (10 ogni 10 minuti) e' per processo, quindi per factory.</summary>
public class SourcesRunRateLimitTests : IClassFixture<CrmApiFactory>
{
    private readonly CrmApiFactory _factory;

    public SourcesRunRateLimitTests(CrmApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Run_ExceedingTheLimit_Is429_WithReadableBody()
    {
        var http = _factory.CreateClient();
        var id = await SourcesApiSupport.CreateSourceAsync(_factory, mode: ScheduleMode.Interval, interval: 60);

        for (var i = 0; i < 10; i++)
        {
            var ok = await http.PostAsync($"/api/sources/{id}/run", null);
            Assert.Equal(HttpStatusCode.Accepted, ok.StatusCode);
        }
        var limited = await http.PostAsync($"/api/sources/{id}/run", null);

        Assert.Equal((HttpStatusCode)429, limited.StatusCode);
        var j = await SourcesApiSupport.JsonOf(limited);
        Assert.Contains("Troppe richieste", j.GetProperty("message").GetString());

        // il limite riguarda solo POST /run
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/sources")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"/api/sources/{id}")).StatusCode);
    }
}

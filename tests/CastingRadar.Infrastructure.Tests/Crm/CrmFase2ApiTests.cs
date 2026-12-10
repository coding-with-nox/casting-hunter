using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CastingRadar.Application.Crm;
using CastingRadar.Application.Interfaces;
using CastingRadar.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CastingRadar.Infrastructure.Tests.Crm;

/// <summary>Factory con un lettore IMAP finto (nessuna rete) e cartella chiavi Data Protection temporanea.</summary>
public sealed class CrmFase2Factory : Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"crm2-tests-{Guid.NewGuid():N}.db");
    private readonly string _keys = Path.Combine(Path.GetTempPath(), $"crm2-keys-{Guid.NewGuid():N}");
    public FakeMailbox Mailbox { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["UsePostgres"] = "false",
            ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}",
            ["Keycloak:Enabled"] = "false",
            ["DataProtection:KeysPath"] = _keys,
        }));
        builder.ConfigureServices(s =>
        {
            s.RemoveAll<IMailboxReader>();
            s.AddSingleton<IMailboxReader>(Mailbox);
            // Niente DNS nei test: *.example.org e' trattato come pubblico, il resto passa dalla guardia reale.
            s.RemoveAll<IImapHostGuard>();
            s.AddSingleton<IImapHostGuard, TestHostGuard>();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { File.Delete(_dbPath); Directory.Delete(_keys, true); } catch { /* best effort */ }
    }
}

public sealed class TestHostGuard : IImapHostGuard
{
    public Task<bool> IsAllowedAsync(string host, int port, CancellationToken ct) =>
        host.EndsWith(".example.org", StringComparison.OrdinalIgnoreCase)
            ? Task.FromResult(port is 143 or 993)
            : new CastingRadar.Infrastructure.Email.ImapHostGuard().IsAllowedAsync(host, port, ct);
}

public sealed class FakeMailbox : IMailboxReader
{
    public List<RawEmail> Inbox { get; } = [];
    public string? LastPasswordSeen { get; private set; }
    public string? LastHostSeen { get; private set; }

    public Task<IReadOnlyList<RawEmail>> FetchAsync(ImapConnectionInfo info, string folder, DateTime sinceUtc, int max,
        ISet<string> known, CancellationToken ct)
    {
        LastPasswordSeen = info.Password;
        return Task.FromResult<IReadOnlyList<RawEmail>>(Inbox.Where(m => !known.Contains(m.MessageId)).ToList());
    }

    public Task TestAsync(ImapConnectionInfo info, string folder, CancellationToken ct)
    {
        LastHostSeen = info.Host;
        LastPasswordSeen = info.Password;
        return Task.CompletedTask;
    }
}

public class CrmFase2ApiTests : IClassFixture<CrmFase2Factory>
{
    private readonly CrmFase2Factory _f;
    private readonly HttpClient _http;

    public CrmFase2ApiTests(CrmFase2Factory f) { _f = f; _http = f.CreateClient(); }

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

    private async Task<Guid> NewOrganization(string name, string? email = null, string? province = null, string? cf = null)
    {
        var (code, body) = await Send(HttpMethod.Post, "/api/crm/organizations",
            new { name, email, province, codiceFiscale = cf });
        Assert.Equal(HttpStatusCode.Created, code);
        return body.GetProperty("id").GetGuid();
    }

    private async Task<Guid> FirstCampaign() => (await Get("/api/crm/campaigns"))[0].GetProperty("id").GetGuid();

    private async Task<Guid> NewOpportunity(Guid org, object? extra = null)
    {
        var camp = await FirstCampaign();
        var (code, body) = await Send(HttpMethod.Post, "/api/crm/opportunities",
            new { campaignId = camp, organizationId = org, nextAction = (string?)null });
        Assert.Equal(HttpStatusCode.Created, code);
        return body.GetProperty("opportunity").GetProperty("id").GetGuid();
    }

    // -- Lacune Fase 1 ---------------------------------------------------------

    [Fact]
    public async Task Meta_StagesHaveKind()
    {
        var stages = (await Get("/api/crm/meta")).GetProperty("stages");
        string Kind(string k) => stages.EnumerateArray().First(s => s.GetProperty("key").GetString() == k).GetProperty("kind").GetString()!;
        Assert.Equal("won", Kind("Confermato"));
        Assert.Equal("lost", Kind("Perso"));
        Assert.Equal("open", Kind("Trattativa"));
    }

    [Fact]
    public async Task NextAction_BecomesActivity_AndShowsInTodo()
    {
        var org = await NewOrganization("Teatro Prossima Azione");
        var camp = await FirstCampaign();
        var due = DateTime.UtcNow.AddHours(-2);
        var (code, body) = await Send(HttpMethod.Post, "/api/crm/opportunities",
            new { campaignId = camp, organizationId = org, nextAction = "Richiamare", nextActionDate = due });
        Assert.Equal(HttpStatusCode.Created, code);
        var acts = body.GetProperty("activities");
        Assert.Equal(1, acts.GetArrayLength());
        Assert.True(acts[0].GetProperty("isNextAction").GetBoolean());

        var todo = await Get("/api/crm/todo");
        var titles = todo.GetProperty("overdue").EnumerateArray().Concat(todo.GetProperty("today").EnumerateArray())
            .Select(a => a.GetProperty("activity").GetProperty("title").GetString());
        Assert.Contains("Richiamare", titles);
    }

    [Fact]
    public async Task Conflicts_ReturnExistingIds()
    {
        var org = await NewOrganization("Teatro Duplicato", cf: "ABCDEF12G34H567I");
        var (c1, b1) = await Send(HttpMethod.Post, "/api/crm/organizations", new { name = "Altro", codiceFiscale = "abcdef12g34h567i" });
        Assert.Equal(HttpStatusCode.Conflict, c1);
        Assert.Equal(org, b1.GetProperty("organizationId").GetGuid());

        var opp = await NewOpportunity(org);
        var (c2, b2) = await Send(HttpMethod.Post, "/api/crm/opportunities",
            new { campaignId = await FirstCampaign(), organizationId = org });
        Assert.Equal(HttpStatusCode.Conflict, c2);
        Assert.Equal(opp, b2.GetProperty("opportunityId").GetGuid());
    }

    [Fact]
    public async Task Organizations_FilterByProvinceAndSort()
    {
        await NewOrganization("Zeta Teatro", province: "XZ");
        await NewOrganization("Alfa Teatro", province: "XZ");
        var page = await Get("/api/crm/organizations?province=xz&sort=name&dir=desc");
        var names = page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()).ToList();
        Assert.Equal(["Zeta Teatro", "Alfa Teatro"], names);
    }

    [Fact]
    public async Task OpportunityCards_CarryOrganizationReliability()
    {
        var org = await NewOrganization("Teatro Affidabilita");
        await NewOpportunity(org);
        var list = await Get("/api/crm/opportunities");
        Assert.All(list.EnumerateArray(), o => Assert.True(o.TryGetProperty("organizationReliability", out _)));
    }

    // -- Follow-up -------------------------------------------------------------

    [Fact]
    public async Task FollowUpEngine_CreatesSuggestedActivity_Once()
    {
        var org = await NewOrganization("Teatro Follow");
        var opp = await NewOpportunity(org);
        var (code, _) = await Send(HttpMethod.Post, $"/api/crm/opportunities/{opp}/stage", new { stage = "PrimoContattoEffettuato" });
        Assert.Equal(HttpStatusCode.OK, code);

        using var scope = _f.Services.CreateScope();
        var engine = scope.ServiceProvider.GetRequiredService<FollowUpEngine>();
        Assert.True(await engine.RunAsync(default) >= 1);
        Assert.Equal(0, await engine.RunAsync(default)); // idempotente

        var acts = (await Get($"/api/crm/opportunities/{opp}/activities")).EnumerateArray().ToList();
        var s = Assert.Single(acts, a => a.GetProperty("isSuggested").GetBoolean());
        Assert.Contains("Teatro Follow", s.GetProperty("title").GetString());

        var (ac, _) = await Send(HttpMethod.Post, $"/api/crm/opportunities/{opp}/activities/{s.GetProperty("id").GetGuid()}/accept");
        Assert.Equal(HttpStatusCode.OK, ac);
    }

    // -- Proposte, date, calendario, materiali ---------------------------------

    [Fact]
    public async Task Proposals_AreVersioned_WithoutDefaultAmount()
    {
        var opp = await NewOpportunity(await NewOrganization("Teatro Proposte"));
        var (c1, p1) = await Send(HttpMethod.Post, $"/api/crm/opportunities/{opp}/proposals", new { });
        var (c2, p2) = await Send(HttpMethod.Post, $"/api/crm/opportunities/{opp}/proposals", new { amount = 100.5m, status = "Inviata" });
        Assert.Equal(HttpStatusCode.Created, c1);
        Assert.Equal(HttpStatusCode.Created, c2);
        Assert.Equal(1, p1.GetProperty("version").GetInt32());
        Assert.Equal(JsonValueKind.Null, p1.GetProperty("amount").ValueKind);
        Assert.Equal(2, p2.GetProperty("version").GetInt32());
        Assert.NotEqual(JsonValueKind.Null, p2.GetProperty("sentAt").ValueKind);
        var (bad, _) = await Send(HttpMethod.Post, $"/api/crm/opportunities/{opp}/proposals", new { amount = -5 });
        Assert.Equal(HttpStatusCode.BadRequest, bad);
        Assert.Equal(2, (await Get($"/api/crm/opportunities/{opp}/proposals")).GetArrayLength());
    }

    [Fact]
    public async Task Calendar_ExportAndImport_DedupOnUid()
    {
        var opp = await NewOpportunity(await NewOrganization("Teatro Calendario"));
        var (ec, eng) = await Send(HttpMethod.Post, $"/api/crm/opportunities/{opp}/engagements", new { title = "Stagione" });
        Assert.Equal(HttpStatusCode.Created, ec);
        var engId = eng.GetProperty("id").GetGuid();
        var start = new DateTime(2031, 5, 10, 19, 0, 0, DateTimeKind.Utc);
        var (rc, rep) = await Send(HttpMethod.Post, $"/api/crm/engagements/{engId}/replicas",
            new { startsAt = start, endsAt = start.AddHours(2), location = "Sala grande" });
        Assert.Equal(HttpStatusCode.Created, rc);

        var cal = await Get("/api/crm/calendar?from=2031-05-01T00:00:00Z&to=2031-06-01T00:00:00Z&activities=false");
        Assert.Equal(1, cal.GetArrayLength());
        Assert.Equal("replica", cal[0].GetProperty("kind").GetString());

        var single = await _http.GetAsync($"/api/crm/engagements/{engId}/replicas/{rep.GetProperty("id").GetGuid()}/export.ics");
        Assert.Equal("text/calendar", single.Content.Headers.ContentType!.MediaType);
        var ics = await single.Content.ReadAsStringAsync();
        Assert.Contains("BEGIN:VEVENT", ics);
        Assert.Contains("DTSTART:20310510T190000Z", ics);

        var feed = await _http.GetStringAsync("/api/crm/calendar/export.ics?from=2031-01-01T00:00:00Z&to=2032-01-01T00:00:00Z");
        Assert.Contains("Sala grande", feed);

        // Import: un evento nuovo e uno gia' presente (stesso UID dell'export) -> dedup
        const string extra = "BEGIN:VEVENT\r\nUID:esterno-1\r\nDTSTART:20310601T180000Z\r\nSUMMARY:Data esterna\r\nEND:VEVENT\r\n";
        var file = ics.Replace("END:VCALENDAR", extra + "END:VCALENDAR");
        async Task<JsonElement> Import()
        {
            using var form = new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes(file)), "file", "cal.ics" } };
            var res = await _http.PostAsync($"/api/crm/calendar/import?opportunityId={opp}&title=Importate", form);
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            return Parse(await res.Content.ReadAsStringAsync());
        }
        var first = await Import();
        Assert.Equal(1, first.GetProperty("imported").GetInt32()); // solo l'evento esterno: la replica propria e' riconosciuta dal suo UID
        Assert.Equal(1, first.GetProperty("duplicates").GetInt32());
        var second = await Import();
        Assert.Equal(0, second.GetProperty("imported").GetInt32());
        Assert.Equal(2, second.GetProperty("duplicates").GetInt32());
    }

    [Fact]
    public async Task Materials_AcceptOnlyHttpLinks()
    {
        var prod = (await Get("/api/crm/productions"))[0].GetProperty("id").GetGuid();
        var (ok, m) = await Send(HttpMethod.Post, $"/api/crm/productions/{prod}/materials",
            new { title = "Trailer", url = "https://youtu.be/xyz", kind = "Video" });
        Assert.Equal(HttpStatusCode.Created, ok);
        var (bad, _) = await Send(HttpMethod.Post, $"/api/crm/productions/{prod}/materials", new { title = "x", url = "file:///c:/a" });
        Assert.Equal(HttpStatusCode.BadRequest, bad);
        Assert.Contains((await Get($"/api/crm/productions/{prod}/materials")).EnumerateArray(), x => x.GetProperty("id").GetGuid() == m.GetProperty("id").GetGuid());
        var (del, _) = await Send(HttpMethod.Delete, $"/api/crm/materials/{m.GetProperty("id").GetGuid()}");
        Assert.Equal(HttpStatusCode.NoContent, del);
    }

    // -- Email -----------------------------------------------------------------

    [Fact]
    public async Task ImapSettings_ChangingHostOrUser_WithoutPassword_Returns422()
    {
        await Send(HttpMethod.Put, "/api/crm/settings/imap", new
        {
            host = "imap.example.org", port = 993, security = "SslOnConnect", username = "me@example.org", password = "pw-1",
        });
        foreach (var body in new object[]
        {
            new { host = "altro.example.org", port = 993, security = "SslOnConnect", username = "me@example.org" },
            new { host = "imap.example.org", port = 143, security = "StartTls", username = "me@example.org" },
            new { host = "imap.example.org", port = 993, security = "SslOnConnect", username = "altro@example.org" },
        })
        {
            var (code, res) = await Send(HttpMethod.Put, "/api/crm/settings/imap", body);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, code);
            Assert.Equal("Reinserisci la password quando cambi server o utente",
                res.GetProperty("errors").GetProperty("password")[0].GetString());
        }
        // Stessi host/porta/utente senza password: ok. Con password nuova: ok anche se cambia l'host.
        var (same, _) = await Send(HttpMethod.Put, "/api/crm/settings/imap", new
        {
            host = "imap.example.org", port = 993, security = "SslOnConnect", username = "me@example.org", folder = "Altra",
        });
        Assert.Equal(HttpStatusCode.OK, same);
        var (changed, _) = await Send(HttpMethod.Put, "/api/crm/settings/imap", new
        {
            host = "altro.example.org", port = 993, security = "SslOnConnect", username = "me@example.org", password = "pw-2",
        });
        Assert.Equal(HttpStatusCode.OK, changed);
    }

    [Fact]
    public async Task ImapSettings_PasswordIsEncrypted_NeverReturned()
    {
        const string secret = "segretissima-pw-123";
        var (code, body) = await Send(HttpMethod.Put, "/api/crm/settings/imap", new
        {
            host = "imap.example.org", port = 993, security = "SslOnConnect", username = "me@example.org",
            password = secret, enabled = false, webmailUrlTemplate = "https://mail.example.org/#search/{messageId}",
        });
        Assert.Equal(HttpStatusCode.OK, code);
        Assert.True(body.GetProperty("hasPassword").GetBoolean());
        Assert.DoesNotContain(secret, body.GetRawText());
        Assert.DoesNotContain(secret, (await _http.GetStringAsync("/api/crm/settings/imap")));

        using (var scope = _f.Services.CreateScope())
        {
            var stored = await scope.ServiceProvider.GetRequiredService<CastingRadarDbContext>().ImapSettings
                .Select(s => s.ProtectedPassword).FirstAsync();
            Assert.NotNull(stored);
            Assert.DoesNotContain(secret, stored);
        }

        var (bad, _) = await Send(HttpMethod.Put, "/api/crm/settings/imap",
            new { host = "h", port = 143, security = "None", username = "u" });
        Assert.Equal(HttpStatusCode.BadRequest, bad);

        var (tc, test) = await Send(HttpMethod.Post, "/api/crm/settings/imap/test",
            new { host = "imap.example.org", username = "me@example.org" });
        Assert.Equal(HttpStatusCode.OK, tc);
        Assert.True(test.GetProperty("ok").GetBoolean());
        Assert.Equal(secret, _f.Mailbox.LastPasswordSeen); // password salvata decifrata solo per la connessione
    }

    [Fact]
    public async Task ImapTest_WithoutPassword_UsesSavedHost_IgnoresBodyHost()
    {
        await Send(HttpMethod.Put, "/api/crm/settings/imap", new
        {
            host = "imap.example.org", port = 993, security = "SslOnConnect", username = "me@example.org", password = "pw-salvata",
        });
        var (_, test) = await Send(HttpMethod.Post, "/api/crm/settings/imap/test",
            new { host = "attacker.example.org", port = 143, username = "x", security = "StartTls" });
        Assert.True(test.GetProperty("ok").GetBoolean());
        Assert.Equal("imap.example.org", _f.Mailbox.LastHostSeen);
        Assert.Equal("pw-salvata", _f.Mailbox.LastPasswordSeen);
    }

    [Theory]
    [InlineData("127.0.0.1", 993)]
    [InlineData("169.254.169.254", 143)]
    [InlineData("10.0.0.5", 993)]
    [InlineData("localhost", 993)]
    [InlineData("imap.example.org", 25)]
    public async Task ImapSettings_And_Test_RejectPrivateHostsAndBadPorts(string host, int port)
    {
        var (code, _) = await Send(HttpMethod.Put, "/api/crm/settings/imap",
            new { host, port, security = "SslOnConnect", username = "u" });
        Assert.Equal(HttpStatusCode.BadRequest, code);
        var (tc, test) = await Send(HttpMethod.Post, "/api/crm/settings/imap/test",
            new { host, port, username = "u", password = "pw" });
        Assert.Equal(HttpStatusCode.OK, tc);
        Assert.False(test.GetProperty("ok").GetBoolean());
    }

    [Fact]
    public async Task ImapHostGuard_Real_RejectsLoopbackPrivateAndOddPorts()
    {
        var g = new CastingRadar.Infrastructure.Email.ImapHostGuard();
        Assert.False(await g.IsAllowedAsync("127.0.0.1", 993, default));
        Assert.False(await g.IsAllowedAsync("192.168.1.10", 143, default));
        Assert.False(await g.IsAllowedAsync("169.254.169.254", 993, default));
        Assert.False(await g.IsAllowedAsync("::1", 993, default));
        Assert.False(await g.IsAllowedAsync("8.8.8.8", 25, default));
        Assert.True(await g.IsAllowedAsync("8.8.8.8", 993, default));
    }

    [Fact]
    public async Task MailKitReader_RefusesPrivateHost_BeforeConnecting()
    {
        var reader = new CastingRadar.Infrastructure.Email.MailKitMailboxReader();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            reader.TestAsync(new ImapConnectionInfo("127.0.0.1", 993, "SslOnConnect", "u", "p"), "INBOX", default));
    }

    [Fact]
    public void Csv_NeutralizesFormulasButKeepsNumbers()
    {
        Assert.Equal("'=1+1", Csv.Cell("=1+1"));
        Assert.Equal("'-$1+cmd", Csv.Cell("-$1+cmd"));
        Assert.Equal("'+(1)", Csv.Cell("+(1)"));
        Assert.Equal("'@SUM(1)", Csv.Cell("@SUM(1)"));
        Assert.Equal("-5.5", Csv.Cell("-5.5"));
    }

    [Fact]
    public void DataSource_OptionsJson_MasksSecrets()
    {
        var m = CastingRadar.Application.DTOs.SecretMask.MaskOptionsJson(
            "{\"apiKey\":\"abc\",\"nested\":{\"Token\":\"tok1\",\"x\":1},\"list\":[{\"password\":\"pw1\"}],\"url\":\"u\"}")!;
        Assert.DoesNotContain("abc", m);
        Assert.DoesNotContain("tok1", m);
        Assert.DoesNotContain("pw1", m);
        Assert.Contains("\"url\":\"u\"", m);
        Assert.Contains("***", m);
    }

    [Fact]
    public async Task EmailSync_LinksByAddressAndThread_AndBuildsWebmailUrl()
    {
        var org = await NewOrganization("Teatro Posta");
        var opp = await NewOpportunity(org);
        var (cc, contact) = await Send(HttpMethod.Post, "/api/crm/contacts",
            new { firstName = "Anna", lastName = "Rossi", organizationId = org, email = "Anna.Rossi@teatro-posta.example" });
        Assert.Equal(HttpStatusCode.Created, cc);
        var contactId = contact.GetProperty("id").GetGuid();
        await Send(HttpMethod.Put, $"/api/crm/opportunities/{opp}", new
        {
            campaignId = Guid.Empty, organizationId = org, contacts = new[] { new { contactId, role = (string?)null } },
        });

        await Send(HttpMethod.Put, "/api/crm/settings/imap", new
        {
            host = "imap.example.org", port = 993, security = "SslOnConnect", username = "me@example.org",
            password = "pw", enabled = true, webmailUrlTemplate = "https://mail.example.org/?q={messageId}",
        });
        var t0 = DateTime.UtcNow.AddHours(-3);
        _f.Mailbox.Inbox.Add(new RawEmail("m1@x", null, [], 1, "anna.rossi@teatro-posta.example", "Anna", ["me@example.org"],
            "Re: Proposta", t0, "Buongiorno"));
        _f.Mailbox.Inbox.Add(new RawEmail("m2@x", "m1@x", ["m1@x"], 2, "altra.persona@gmail.example", null, ["me@example.org"],
            "Re: Proposta", t0.AddHours(1), "Risposta nel thread"));
        _f.Mailbox.Inbox.Add(new RawEmail("m3@x", null, [], 3, "sconosciuto@nowhere.example", null, ["me@example.org"],
            "Spam", t0.AddHours(2), "ciao"));

        using (var scope = _f.Services.CreateScope())
        {
            var res = await scope.ServiceProvider.GetRequiredService<EmailSyncService>().SyncAsync(true, default);
            Assert.Null(res.Error);
            Assert.Equal(3, res.Imported);
            Assert.Equal(2, res.Linked);
        }

        var linked = await Get($"/api/crm/emails?opportunityId={opp}");
        Assert.Equal(2, linked.GetProperty("total").GetInt32());
        var first = linked.GetProperty("items").EnumerateArray().First(i => i.GetProperty("messageId").GetString() == "m1@x");
        Assert.Equal("Address", first.GetProperty("linkSource").GetString());
        Assert.Equal(contactId, first.GetProperty("contactId").GetGuid());
        Assert.Equal("https://mail.example.org/?q=m1%40x", first.GetProperty("webmailUrl").GetString());
        var thread = linked.GetProperty("items").EnumerateArray().First(i => i.GetProperty("messageId").GetString() == "m2@x");
        Assert.Equal("Thread", thread.GetProperty("linkSource").GetString());

        Assert.Equal(1, (await Get("/api/crm/emails?unlinked=true")).GetProperty("total").GetInt32());

        // una seconda sync non duplica
        using var scope2 = _f.Services.CreateScope();
        Assert.Equal(0, (await scope2.ServiceProvider.GetRequiredService<EmailSyncService>().SyncAsync(true, default)).Imported);
    }

    [Fact]
    public async Task EmailTemplate_RendersDraftOnly_AndListsMissingFields()
    {
        var org = await NewOrganization("Teatro Modello");
        var opp = await NewOpportunity(org);
        var (code, t) = await Send(HttpMethod.Post, "/api/crm/email-templates",
            new { name = "Primo contatto", subject = "Proposta per {organizzazione}", body = "Gentile {referente}, per {produzione}..." });
        Assert.Equal(HttpStatusCode.Created, code);
        var (rc, draft) = await Send(HttpMethod.Post, $"/api/crm/email-templates/{t.GetProperty("id").GetGuid()}/render",
            new { opportunityId = opp });
        Assert.Equal(HttpStatusCode.OK, rc);
        Assert.Equal("Proposta per Teatro Modello", draft.GetProperty("subject").GetString());
        Assert.Contains("[referente da completare]", draft.GetProperty("body").GetString());
        Assert.Contains("referente", draft.GetProperty("missingFields").EnumerateArray().Select(x => x.GetString()));
    }

    // -- Report ed export ------------------------------------------------------

    [Fact]
    public async Task Reports_ReturnStructure()
    {
        var opp = await NewOpportunity(await NewOrganization("Teatro Report"));
        await Send(HttpMethod.Post, $"/api/crm/opportunities/{opp}/stage", new { stage = "DaContattare" });

        var conv = await Get("/api/crm/reports/conversion");
        Assert.Equal(12, conv.GetProperty("stages").GetArrayLength());
        Assert.True(conv.GetProperty("campaigns").GetArrayLength() >= 1);
        Assert.Equal(12, (await Get("/api/crm/reports/times")).GetProperty("stages").GetArrayLength());
        var pipe = await Get("/api/crm/reports/pipeline");
        Assert.True(pipe.GetProperty("stages").GetArrayLength() > 0);
        Assert.True(pipe.TryGetProperty("openWeighted", out _));
    }

    [Theory]
    [InlineData("opportunities.csv", "Campagna;Organizzazione")]
    [InlineData("organizations.csv", "Nome;Categorie")]
    [InlineData("contacts.csv", "Nome;Cognome")]
    public async Task CsvExports_AreUtf8WithBom(string name, string headerPart)
    {
        var res = await _http.GetAsync($"/api/crm/export/{name}");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("text/csv", res.Content.Headers.ContentType!.MediaType);
        var bytes = await res.Content.ReadAsByteArrayAsync();
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        Assert.Contains(headerPart, Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public void Csv_NeutralizesFormulas()
    {
        Assert.Equal("'=SUM(A1)", Csv.Cell("=SUM(A1)"));
        Assert.Equal("-5", Csv.Cell("-5"));
        Assert.Equal("\"a;b\"", Csv.Cell("a;b"));
    }
}

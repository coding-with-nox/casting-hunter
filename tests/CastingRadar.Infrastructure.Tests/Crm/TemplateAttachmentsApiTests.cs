using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using MimeKit;

namespace CastingRadar.Infrastructure.Tests.Crm;

/// <summary>API reale su SQLite temporaneo con storage file in una cartella temporanea (nessuna rete).</summary>
public sealed class AttachmentsApiFactory : Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"att-tests-{Guid.NewGuid():N}.db");
    private readonly string _keys = Path.Combine(Path.GetTempPath(), $"att-keys-{Guid.NewGuid():N}");
    public string FilesPath { get; } = Path.Combine(Path.GetTempPath(), $"att-files-{Guid.NewGuid():N}");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["UsePostgres"] = "false",
            ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}",
            ["Keycloak:Enabled"] = "false",
            ["DataProtection:KeysPath"] = _keys,
            ["Storage:FilesPath"] = FilesPath,
        }));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { File.Delete(_dbPath); } catch { }
        try { Directory.Delete(_keys, true); } catch { }
        try { Directory.Delete(FilesPath, true); } catch { }
    }
}

public class TemplateAttachmentsApiTests : IClassFixture<AttachmentsApiFactory>
{
    private static readonly byte[] Pdf = [.. "%PDF-1.7\n"u8.ToArray(), 1, 2, 3, 4];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 9, 9];

    private readonly AttachmentsApiFactory _f;
    private readonly HttpClient _http;

    public TemplateAttachmentsApiTests(AttachmentsApiFactory f) { _f = f; _http = f.CreateClient(); }

    private static JsonElement Parse(string s) => JsonDocument.Parse(s).RootElement.Clone();

    private async Task<(HttpStatusCode Code, JsonElement Body)> Send(HttpMethod m, string url, object? body = null)
    {
        var req = new HttpRequestMessage(m, url);
        if (body is not null) req.Content = JsonContent.Create(body);
        var res = await _http.SendAsync(req);
        var text = await res.Content.ReadAsStringAsync();
        return (res.StatusCode, text.Length == 0 || !text.TrimStart().StartsWith('{') && !text.TrimStart().StartsWith('[') ? default : Parse(text));
    }

    private async Task<JsonElement> Ok(HttpMethod m, string url, object? body = null, HttpStatusCode? expected = null)
    {
        var (code, b) = await Send(m, url, body);
        Assert.Equal(expected ?? HttpStatusCode.OK, code);
        return b;
    }

    private async Task<(HttpStatusCode Code, JsonElement Body)> Upload(Guid mat, Guid ver, string fileName, string contentType,
        byte[] content, string field = "file")
    {
        using var form = new MultipartFormDataContent();
        var part = new ByteArrayContent(content);
        part.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        form.Add(part, field, fileName);
        var res = await _http.PutAsync($"/api/crm/materials/{mat}/versions/{ver}/file", form);
        var text = await res.Content.ReadAsStringAsync();
        return (res.StatusCode, text.StartsWith('{') ? Parse(text) : default);
    }

    private sealed record Scene(Guid Production, Guid Campaign, Guid Opportunity);

    private async Task<Scene> NewScene(string tag)
    {
        var status = (await Ok(HttpMethod.Get, "/api/crm/productions"))[0].GetProperty("status").GetString();
        var prod = (await Ok(HttpMethod.Post, "/api/crm/productions", new { title = "Prod " + tag, status }, HttpStatusCode.Created))
            .GetProperty("id").GetGuid();
        var campStatus = (await Ok(HttpMethod.Get, "/api/crm/campaigns"))[0].GetProperty("status").GetString();
        var camp = (await Ok(HttpMethod.Post, "/api/crm/campaigns",
            new { name = "Camp " + tag, productionId = prod, status = campStatus }, HttpStatusCode.Created)).GetProperty("id").GetGuid();
        var org = (await Ok(HttpMethod.Post, "/api/crm/organizations", new { name = "Org " + tag }, HttpStatusCode.Created))
            .GetProperty("id").GetGuid();
        var opp = (await Ok(HttpMethod.Post, "/api/crm/opportunities",
            new { campaignId = camp, organizationId = org, nextAction = (string?)null }, HttpStatusCode.Created))
            .GetProperty("opportunity").GetProperty("id").GetGuid();
        return new Scene(prod, camp, opp);
    }

    private sealed record Mat(Guid Id, Guid Version);

    private async Task<Mat> NewMaterial(string scope, Guid owner, string title, string kind = "Documento",
        string visibility = "Condivisibile", string? url = null)
    {
        var b = await Ok(HttpMethod.Post, $"/api/crm/{scope}/{owner}/materials", new { title, url, kind, visibility },
            HttpStatusCode.Created);
        return new Mat(b.GetProperty("id").GetGuid(), b.GetProperty("versions")[0].GetProperty("id").GetGuid());
    }

    private Task Approve(Mat m) => Ok(HttpMethod.Post, $"/api/crm/materials/{m.Id}/versions/{m.Version}/approve");

    private async Task<Guid> NewTemplate(string body, params string[] kinds) =>
        (await Ok(HttpMethod.Post, "/api/crm/email-templates",
            new { name = "T" + Guid.NewGuid().ToString("N")[..6], subject = "Per {organizzazione}", body, attachmentKinds = kinds },
            HttpStatusCode.Created)).GetProperty("id").GetGuid();

    private int StoredFileCount() => Directory.Exists(_f.FilesPath) ? Directory.GetFiles(_f.FilesPath).Length : 0;

    // -- File endpoints ------------------------------------------------------------

    [Fact]
    public async Task File_upload_download_delete_lifecycle()
    {
        var s = await NewScene("life");
        var m = await NewMaterial("productions", s.Production, "Locandina", url: "https://example.org/loc");
        var before = StoredFileCount();

        var (code, v) = await Upload(m.Id, m.Version, "../../Locandina finale.pdf", "application/pdf", Pdf);
        Assert.Equal(HttpStatusCode.OK, code);
        var file = v.GetProperty("file");
        Assert.Equal("Locandina finale.pdf", file.GetProperty("fileName").GetString());
        Assert.Equal("application/pdf", file.GetProperty("contentType").GetString());
        Assert.Equal(Pdf.Length, file.GetProperty("sizeBytes").GetInt64());
        Assert.DoesNotContain("storageKey", v.GetRawText(), StringComparison.OrdinalIgnoreCase);

        // sul disco: solo un file con nome GUID, mai il nome originale
        Assert.Equal(before + 1, StoredFileCount());
        Assert.All(Directory.GetFiles(_f.FilesPath), p => Assert.True(Guid.TryParseExact(Path.GetFileName(p), "N", out _)));

        var res = await _http.GetAsync($"/api/crm/materials/{m.Id}/versions/{m.Version}/file");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("application/pdf", res.Content.Headers.ContentType!.MediaType);
        Assert.Equal("nosniff", res.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("Locandina finale.pdf", res.Content.Headers.ContentDisposition!.ToString().Replace("\"", "")
            .Replace("filename*=UTF-8''", "").Replace("%20", " "));
        Assert.Equal(Pdf, await res.Content.ReadAsByteArrayAsync());

        // sostituzione: il file vecchio viene cancellato dallo storage
        var (code2, v2) = await Upload(m.Id, m.Version, "foto.png", "image/png", Png);
        Assert.Equal(HttpStatusCode.OK, code2);
        Assert.Equal("image/png", v2.GetProperty("file").GetProperty("contentType").GetString());
        Assert.Equal(before + 1, StoredFileCount());

        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"/api/crm/materials/{m.Id}/versions/{m.Version}/file")).StatusCode);
        Assert.Equal(before, StoredFileCount());
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync($"/api/crm/materials/{m.Id}/versions/{m.Version}/file")).StatusCode);
    }

    [Fact]
    public async Task Upload_validation_returns_400_and_stores_nothing()
    {
        var s = await NewScene("val");
        var m = await NewMaterial("productions", s.Production, "Doc", url: "https://example.org/d");
        var before = StoredFileCount();

        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(m.Id, m.Version, "a.exe", "application/octet-stream", Pdf)).Code);
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(m.Id, m.Version, "a.pdf", "application/pdf", Png)).Code); // magic bytes
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(m.Id, m.Version, "a.pdf", "image/png", Pdf)).Code); // content-type
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(m.Id, m.Version, "a.pdf", "application/pdf", [])).Code); // vuoto
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(m.Id, m.Version, "a.pdf", "application/pdf", Pdf, field: "altro")).Code);
        var tooBig = new byte[15 * 1024 * 1024 + 1];
        Pdf.CopyTo(tooBig, 0);
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(m.Id, m.Version, "a.pdf", "application/pdf", tooBig)).Code);

        var json = await _http.PutAsJsonAsync($"/api/crm/materials/{m.Id}/versions/{m.Version}/file", new { x = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, json.StatusCode);
        Assert.Equal(before, StoredFileCount());
    }

    [Fact]
    public async Task Unknown_material_or_version_returns_404()
    {
        var s = await NewScene("404");
        var m = await NewMaterial("productions", s.Production, "Doc", url: "https://example.org/d");
        Assert.Equal(HttpStatusCode.NotFound, (await Upload(Guid.NewGuid(), Guid.NewGuid(), "a.pdf", "application/pdf", Pdf)).Code);
        Assert.Equal(HttpStatusCode.NotFound, (await Upload(m.Id, Guid.NewGuid(), "a.pdf", "application/pdf", Pdf)).Code);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync($"/api/crm/materials/{m.Id}/versions/{Guid.NewGuid()}/file")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.DeleteAsync($"/api/crm/materials/{m.Id}/versions/{Guid.NewGuid()}/file")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.DeleteAsync($"/api/crm/materials/{Guid.NewGuid()}/versions/{m.Version}/file")).StatusCode);
        // versione senza file: GET 404
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync($"/api/crm/materials/{m.Id}/versions/{m.Version}/file")).StatusCode);
    }

    [Fact]
    public async Task Removing_the_file_from_a_version_without_link_returns_400_and_keeps_the_file()
    {
        var s = await NewScene("nolink");
        var m = await NewMaterial("productions", s.Production, "Solo file");
        Assert.Equal(HttpStatusCode.OK, (await Upload(m.Id, m.Version, "a.pdf", "application/pdf", Pdf)).Code);

        Assert.Equal(HttpStatusCode.BadRequest, (await _http.DeleteAsync($"/api/crm/materials/{m.Id}/versions/{m.Version}/file")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _http.GetAsync($"/api/crm/materials/{m.Id}/versions/{m.Version}/file")).StatusCode);

        // anche togliere il link (PUT url vuoto) e' rifiutato se resterebbe vuota... qui ha il file, quindi ammesso
        var upd = await _http.PutAsJsonAsync($"/api/crm/materials/{m.Id}", new { title = "Solo file", url = "", kind = "Documento" });
        Assert.Equal(HttpStatusCode.OK, upd.StatusCode);
    }

    [Fact]
    public async Task Material_update_removing_link_without_file_returns_400()
    {
        var s = await NewScene("updlink");
        var m = await NewMaterial("productions", s.Production, "Doc", url: "https://example.org/d");
        var upd = await _http.PutAsJsonAsync($"/api/crm/materials/{m.Id}", new { title = "Doc", url = "", kind = "Documento" });
        Assert.Equal(HttpStatusCode.BadRequest, upd.StatusCode);
    }

    [Fact]
    public async Task Approving_an_empty_version_returns_400()
    {
        var s = await NewScene("appr");
        var m = await NewMaterial("productions", s.Production, "Vuoto");
        var (code, _) = await Send(HttpMethod.Post, $"/api/crm/materials/{m.Id}/versions/{m.Version}/approve");
        Assert.Equal(HttpStatusCode.BadRequest, code);
    }

    [Fact]
    public async Task Deleting_a_material_removes_its_files_from_storage()
    {
        var s = await NewScene("delmat");
        var m = await NewMaterial("productions", s.Production, "Doc", url: "https://example.org/d");
        var before = StoredFileCount();
        await Upload(m.Id, m.Version, "a.pdf", "application/pdf", Pdf);
        Assert.Equal(before + 1, StoredFileCount());
        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"/api/crm/materials/{m.Id}")).StatusCode);
        Assert.Equal(before, StoredFileCount());
    }

    // -- Template attachmentKinds --------------------------------------------------

    [Fact]
    public async Task Template_attachmentKinds_create_update_and_unchanged_when_omitted()
    {
        var created = await Ok(HttpMethod.Post, "/api/crm/email-templates",
            new { name = "K", subject = "s", body = "b", attachmentKinds = new[] { "Documento", "Video", "Video" } }, HttpStatusCode.Created);
        Assert.Equal(["Documento", "Video"], created.GetProperty("attachmentKinds").EnumerateArray().Select(x => x.GetString()));
        var id = created.GetProperty("id").GetGuid();

        var omitted = await Ok(HttpMethod.Put, $"/api/crm/email-templates/{id}", new { name = "K2", subject = "s", body = "b" });
        Assert.Equal(2, omitted.GetProperty("attachmentKinds").GetArrayLength());

        var changed = await Ok(HttpMethod.Put, $"/api/crm/email-templates/{id}",
            new { name = "K2", subject = "s", body = "b", attachmentKinds = new[] { "Immagine" } });
        Assert.Equal(["Immagine"], changed.GetProperty("attachmentKinds").EnumerateArray().Select(x => x.GetString()));

        var cleared = await Ok(HttpMethod.Put, $"/api/crm/email-templates/{id}",
            new { name = "K2", subject = "s", body = "b", attachmentKinds = Array.Empty<string>() });
        Assert.Equal(0, cleared.GetProperty("attachmentKinds").GetArrayLength());

        var list = await Ok(HttpMethod.Get, "/api/crm/email-templates");
        Assert.Contains(list.EnumerateArray(), t => t.GetProperty("id").GetGuid() == id && t.TryGetProperty("attachmentKinds", out _));
    }

    [Fact]
    public async Task Template_without_attachmentKinds_defaults_to_empty_and_invalid_kind_is_400()
    {
        var created = await Ok(HttpMethod.Post, "/api/crm/email-templates", new { name = "N", subject = "s", body = "b" },
            HttpStatusCode.Created);
        Assert.Equal(0, created.GetProperty("attachmentKinds").GetArrayLength());
        var (bad, _) = await Send(HttpMethod.Post, "/api/crm/email-templates",
            new { name = "N", subject = "s", body = "b", attachmentKinds = new[] { "Inesistente" } });
        Assert.Equal(HttpStatusCode.BadRequest, bad);
    }

    // -- Render --------------------------------------------------------------------

    [Fact]
    public async Task Render_lists_production_and_opportunity_shared_approved_materials_with_warnings()
    {
        var s = await NewScene("render");
        var other = await NewScene("render-other");

        var prodLink = await NewMaterial("productions", s.Production, "B Trailer", url: "https://example.org/trailer");
        var oppFile = await NewMaterial("opportunities", s.Opportunity, "A Locandina");
        await Upload(oppFile.Id, oppFile.Version, "loc.pdf", "application/pdf", Pdf);
        var unapproved = await NewMaterial("productions", s.Production, "Non approvato", url: "https://example.org/n");
        var internalMat = await NewMaterial("productions", s.Production, "Interno", visibility: "Interno", url: "https://example.org/i");
        var wrongKind = await NewMaterial("productions", s.Production, "Video", kind: "Video", url: "https://example.org/v");
        var foreign = await NewMaterial("productions", other.Production, "Di altra produzione", url: "https://example.org/f");
        foreach (var m in new[] { prodLink, oppFile, internalMat, wrongKind, foreign }) await Approve(m);

        var tpl = await NewTemplate("Ciao\n{{materiali}}\nGrazie", "Documento");
        var d = await Ok(HttpMethod.Post, $"/api/crm/email-templates/{tpl}/render", new { opportunityId = s.Opportunity });

        var mats = d.GetProperty("materials").EnumerateArray().ToList();
        Assert.Equal(["A Locandina", "B Trailer"], mats.Select(x => x.GetProperty("title").GetString()));
        Assert.Equal(JsonValueKind.Null, mats[0].GetProperty("url").ValueKind);
        Assert.Equal("loc.pdf", mats[0].GetProperty("file").GetProperty("fileName").GetString());
        Assert.Equal("https://example.org/trailer", mats[1].GetProperty("url").GetString());
        Assert.Equal(JsonValueKind.Null, mats[1].GetProperty("file").ValueKind);

        Assert.Equal(["«Non approvato»: nessuna versione approvata"], d.GetProperty("warnings").EnumerateArray().Select(x => x.GetString()));
        var body = d.GetProperty("body").GetString();
        Assert.Equal("Ciao\n- A Locandina (in allegato)\n- B Trailer: https://example.org/trailer/\nGrazie".Replace("trailer/", "trailer"), body!.Replace("trailer/", "trailer"));
        _ = unapproved;
    }

    [Fact]
    public async Task Render_without_attachment_kinds_has_no_materials_and_unknown_template_or_opportunity_is_404()
    {
        var s = await NewScene("render2");
        var m = await NewMaterial("productions", s.Production, "Doc", url: "https://example.org/d");
        await Approve(m);
        var tpl = await NewTemplate("Corpo");
        var d = await Ok(HttpMethod.Post, $"/api/crm/email-templates/{tpl}/render", new { opportunityId = s.Opportunity });
        Assert.Equal(0, d.GetProperty("materials").GetArrayLength());
        Assert.Equal("Corpo", d.GetProperty("body").GetString());

        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, $"/api/crm/email-templates/{Guid.NewGuid()}/render",
            new { opportunityId = s.Opportunity })).Code);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, $"/api/crm/email-templates/{tpl}/render",
            new { opportunityId = Guid.NewGuid() })).Code);
    }

    // -- EML -----------------------------------------------------------------------

    private async Task<(HttpResponseMessage Res, MimeMessage? Msg)> Eml(Guid tpl, object body)
    {
        var res = await _http.PostAsJsonAsync($"/api/crm/email-templates/{tpl}/eml", body);
        if (res.StatusCode != HttpStatusCode.OK) return (res, null);
        await using var s = await res.Content.ReadAsStreamAsync();
        return (res, await MimeMessage.LoadAsync(s));
    }

    [Fact]
    public async Task Eml_is_a_draft_with_attachments_original_names_and_body()
    {
        var s = await NewScene("eml");
        var file = await NewMaterial("productions", s.Production, "Locandina");
        await Upload(file.Id, file.Version, "Locandina 2026.pdf", "application/pdf", Pdf);
        await Approve(file);
        var link = await NewMaterial("opportunities", s.Opportunity, "Video", kind: "Documento", url: "https://example.org/video");
        await Approve(link);
        var tpl = await NewTemplate("Salve\n{{materiali}}", "Documento");

        var (res, msg) = await Eml(tpl, new { opportunityId = s.Opportunity });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("message/rfc822", res.Content.Headers.ContentType!.MediaType);
        Assert.NotNull(msg);
        Assert.Equal("1", msg!.Headers["X-Unsent"]);
        Assert.Equal("Per Org eml", msg.Subject);
        Assert.Null(msg.MessageId);
        Assert.Contains("- Locandina (in allegato)", msg.TextBody);
        Assert.Contains("- Video: https://example.org/video", msg.TextBody);
        var att = Assert.Single(msg.Attachments.OfType<MimePart>());
        Assert.Equal("Locandina 2026.pdf", att.FileName);
        using var ms = new MemoryStream();
        att.Content.DecodeTo(ms);
        Assert.Equal(Pdf, ms.ToArray());
        Assert.Empty(msg.From); // IMAP non configurato: nessun mittente
    }

    [Fact]
    public async Task Eml_materialIds_selects_a_subset_and_rejects_non_candidates()
    {
        var s = await NewScene("emlsel");
        var a = await NewMaterial("productions", s.Production, "A");
        await Upload(a.Id, a.Version, "a.pdf", "application/pdf", Pdf);
        await Approve(a);
        var b = await NewMaterial("productions", s.Production, "B");
        await Upload(b.Id, b.Version, "b.png", "image/png", Png);
        await Approve(b);
        var interno = await NewMaterial("productions", s.Production, "Interno", visibility: "Interno", url: "https://example.org/i");
        await Approve(interno);
        var tpl = await NewTemplate("x", "Documento");

        var (res, msg) = await Eml(tpl, new { opportunityId = s.Opportunity, materialIds = new[] { b.Id } });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("b.png", Assert.Single(msg!.Attachments.OfType<MimePart>()).FileName);

        var (none, msg2) = await Eml(tpl, new { opportunityId = s.Opportunity, materialIds = Array.Empty<Guid>() });
        Assert.Equal(HttpStatusCode.OK, none.StatusCode);
        Assert.Empty(msg2!.Attachments);

        Assert.Equal(HttpStatusCode.BadRequest, (await Eml(tpl, new { opportunityId = s.Opportunity, materialIds = new[] { interno.Id } })).Res.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Eml(tpl, new { opportunityId = s.Opportunity, materialIds = new[] { Guid.NewGuid() } })).Res.StatusCode);
    }

    [Fact]
    public async Task Eml_over_20_MB_of_attachments_returns_422()
    {
        var s = await NewScene("emlbig");
        var big = new byte[11 * 1024 * 1024];
        Pdf.CopyTo(big, 0);
        foreach (var n in new[] { "A", "B" })
        {
            var m = await NewMaterial("productions", s.Production, n);
            Assert.Equal(HttpStatusCode.OK, (await Upload(m.Id, m.Version, n + ".pdf", "application/pdf", big)).Code);
            await Approve(m);
        }
        var tpl = await NewTemplate("x", "Documento");
        var (res, _) = await Eml(tpl, new { opportunityId = s.Opportunity });
        Assert.Equal((HttpStatusCode)422, res.StatusCode);
    }

    [Fact]
    public async Task Eml_unknown_template_or_opportunity_returns_404()
    {
        var s = await NewScene("eml404");
        var tpl = await NewTemplate("x");
        Assert.Equal(HttpStatusCode.NotFound, (await Eml(Guid.NewGuid(), new { opportunityId = s.Opportunity })).Res.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Eml(tpl, new { opportunityId = Guid.NewGuid() })).Res.StatusCode);
    }
}

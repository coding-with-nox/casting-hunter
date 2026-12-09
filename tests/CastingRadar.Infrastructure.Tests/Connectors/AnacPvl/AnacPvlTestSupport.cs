using System.Text.Json;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.AnacPvl;
using Microsoft.Extensions.Logging.Abstractions;

namespace CastingRadar.Infrastructure.Tests.Connectors.AnacPvl;

/// <summary>IPoliteFetcher finto locale (nessuna rete). Registra le richieste; risponde tramite un handler.</summary>
internal sealed class FakeFetcher(Func<Uri, FetchResponse> handler) : IPoliteFetcher
{
    public List<Uri> Requests { get; } = [];

    public Task<FetchResponse> GetAsync(Uri url, FetchOptions? options = null, CancellationToken ct = default)
    {
        Requests.Add(url);
        return Task.FromResult(handler(url));
    }

    public Task<FetchResponse> SendAsync(HttpRequestMessage request, FetchOptions? options = null, CancellationToken ct = default) =>
        throw new NotSupportedException();

    public Task<Stream> OpenReadAsync(Uri url, FetchOptions? options = null, CancellationToken ct = default) =>
        throw new NotSupportedException();

    public Task<string> DownloadToTempFileAsync(Uri url, long maxBytes, CancellationToken ct = default) =>
        throw new NotSupportedException();

    public static FetchResponse Json(string body, int status = 200) =>
        new(status, body, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Content-Type"] = "application/json" });

    public static FetchResponse Status(int status) =>
        new(status, null, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
}

internal sealed class FixedClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

internal static class AnacPvlTestSupport
{
    public static readonly DateTimeOffset Now = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    public static string Fixture(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CastingRadar.slnx"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir!.FullName, "tests", "CastingRadar.Infrastructure.Tests", "Connectors", "AnacPvl", "Fixtures", name));
    }

    public static string TokenOf(Uri url)
    {
        var q = System.Web.HttpUtility.ParseQueryString(url.Query);
        return q["tokenPaginazione"] ?? "";
    }

    public static ConnectorContext Ctx(
        AnacPvlConnector connector, IPoliteFetcher http, string? optionsJson = null,
        DateTime? since = null, RunTrigger trigger = RunTrigger.Manual)
    {
        var seed = connector.Seeds[0];
        var info = DataSourceInfo.FromEntity(seed.ToEntity(connector.ConnectorType)) with
        {
            Id = 1,
            OptionsJson = optionsJson ?? seed.OptionsJson,
        };
        return new ConnectorContext(info, http, new FixedClock(Now), since, null, trigger, NullLogger.Instance);
    }

    /// <summary>Opzioni di default del seed con PageSize adatto ai fixture (2 pagine da 5 + 2).</summary>
    public const string FixtureOptions =
        """{"pageSize":5,"defaultDestinatario":"Compagnia","emitLeads":true,"scoringProfile":"opportunity"}""";

    public static async Task<List<ConnectorItem>> Drain(AnacPvlConnector c, ConnectorContext ctx)
    {
        var list = new List<ConnectorItem>();
        await foreach (var i in c.FetchAsync(ctx, CancellationToken.None)) list.Add(i);
        return list;
    }

    /// <summary>
    /// Avviso minimale SINTETICO (non catturato da ANAC) per i casi limite: forma identica a quella reale osservata.
    /// </summary>
    public static string Notice(
        string id = "11111111-1111-1111-1111-111111111111", string tipologia = "BANDI", string? titolo = "Titolo sintetico",
        string? descrizione = "Descrizione sintetica", string? cf = "00000000000", string denominazione = "ENTE SINTETICO",
        string? luogoNuts = "Firenze", string? luogoIstat = "FIRENZE", bool oscurato = false, string? scadenza = "2026-12-31T10:00:00.000+00:00")
    {
        string J(string? s) => s is null ? "null" : JsonSerializer.Serialize(s);
        var cfField = cf is null ? "" : $"\"codice_fiscale\":{J(cf)},";
        var luogo = (luogoNuts is null ? "" : $",\"luogo_nuts\":{J(luogoNuts)}") + (luogoIstat is null ? "" : $",\"luogo_istat\":{J(luogoIstat)}");
        var oscuratoJson = oscurato ? "true" : "false";
        var den = J(denominazione);
        var tip = J(tipologia);
        var scad = J(scadenza);
        var tit = J(titolo);
        var desc = J(descrizione);
        var idj = J(id);
        return $$$"""
            {"codiceScheda":"P1_16","tipologia":{{{tip}}},"dataPubblicazione":"2026-12-01T07:00:00.000+00:00","dataScadenza":{{{scad}}},
             "templates":[{"lingua":"it","template":{"metadata":{"link_eform_ted":null,"titolo":{{{tit}}},"descrizione":{{{desc}}} },
              "sections":[{"name":"SEZ. A - Committente","fields":{"soggetti_sa":[{ {{{cfField}}} "denominazione_amministrazione":{{{den}}} }]}},
                          {"name":"SEZ. C - Oggetto","items":[{"tipo_oggetto":"lotto","cig":"ZZ00000000","descrizione":"Lotto sintetico","cpv":"Servizi artistici"{{{luogo}}} }]}]}}],
             "idAvviso":{{{idj}}},"oscurato":{{{oscuratoJson}}},"tipo":"avviso"}
            """;
    }

    public static string Page(IEnumerable<string> notices, int? count = null, string? lastToken = "T-LAST")
    {
        var list = notices.ToList();
        var token = lastToken is null ? "null" : "\"" + lastToken + "\"";
        return "{\"content\":[" + string.Join(",", list) + "],\"count\":" + (count ?? list.Count) + ".0,"
            + "\"firstPaginationToken\":\"T-FIRST\",\"lastPaginationToken\":" + token + "}";
    }
}

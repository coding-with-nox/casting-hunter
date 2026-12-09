using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Authentication;
using System.Text;
using System.Text.Json;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.Incentivi;

/// <summary>
/// WP6: incentivi (OpenData_Incentivi, MIMIT - Incentivi Italia; design §6.6). Verifica 2026-12-09: il certificato TLS di
/// <c>www.incentivi.gov.it</c> e' scaduto (SEC_E_CERT_EXPIRED), mentre il catalogo dati.gov.it indica come host del
/// dataset <c>www.incentivitalia.gov.it</c>, con certificato valido. Il file e' completo a ogni run (CSV ~20 MB, 6196 righe,
/// 50 colonne; JSON equivalente): il connettore lo legge in streaming e tiene solo gli incentivi pertinenti
/// (ATECO 90.xx o settore Cultura, regione, chiusura futura). La validazione TLS non viene MAI aggirata: un errore di
/// certificato e' <see cref="ConnectorException"/>(Tls), non ritentato; la fonte resta abilitata e riprende da sola.
/// </summary>
public sealed class IncentiviGovConnector : IDataSourceConnector
{
    public const string Type = "incentivi-gov";
    public const string SourceName = "Incentivi Italia (OpenData Incentivi)";
    public const string DefaultUrl = "https://www.incentivitalia.gov.it/open-data/incentivi/OpenData_Incentivi.csv";
    private const int MaxBodyChars = 6000;
    private const int MaxTitleChars = 400;
    private const int MaxRegioniInLocation = 3;

    public string ConnectorType => Type;
    public DataSourceKind Kind => DataSourceKind.Bando;
    public ConnectorOutputs Outputs => ConnectorOutputs.Bando;

    public IReadOnlyList<DataSourceSeed> Seeds { get; } =
    [
        new DataSourceSeed(
            Name: SourceName,
            Kind: DataSourceKind.Bando,
            BaseUrl: DefaultUrl,
            ScheduleMode: ScheduleMode.Interval,
            IntervalMinutes: 10080,
            OptionsJson: """
                {"format":"csv","atecoPrefixes":["90"],"settori":["Cultura"],"maxListedSettori":6,"maxListedAteco":60,"includeWithoutDeadline":true}
                """.Trim(),
            LicenseName: "CC BY 4.0",
            LicenseUrl: "https://creativecommons.org/licenses/by/4.0/",
            LicenseNotes: "Licenza dichiarata dal catalogo dati.gov.it per il dataset 'Open Data Incentivi' (MIMIT). Attribuzione: Ministero delle Imprese e del Made in Italy - Incentivi Italia.",
            RobotsPolicy: RobotsPolicy.Respect,
            UserAgentPolicy: UserAgentPolicy.Honest,
            Region: SourceRegion.Italy,
            Regione: null,
            Category: "Incentivi",
            Priority: 100,
            IsOfficial: true,
            IsEnabled: true,
            MinDelayMs: null,
            Notes: "Verifica 2026-12-09: robots.txt di www.incentivitalia.gov.it risponde 200 senza Disallow su /open-data/; file aggiornato ogni giorno (Last-Modified). "
                + "L'host storico www.incentivi.gov.it ha il certificato TLS scaduto: la validazione non e' mai disattivata (errore TLS = fallimento senza retry), "
                + "l'URL usato e' quello del catalogo dati.gov.it (incentivitalia.gov.it, certificato valido). "
                + "Destinatario dedotto da Tipologia_Soggetto (euristica da verificare); date e importi da riverificare sulla fonte primaria (Link_istituzionale).")
    ];

    public void ValidateOptions(string? optionsJson)
    {
        var o = ConnectorOptions.Parse<IncentiviGovOptions>(optionsJson);
        ConnectorOptions.Require(o.Format is "csv" or "json", "Opzione 'format' deve essere 'csv' o 'json'");
        ConnectorOptions.Require(o.MaxBytes is > 0 and <= 500L * 1024 * 1024, "Opzione 'maxBytes' fuori intervallo (1 - 500 MiB)");
        ConnectorOptions.RequireRange("maxItems", o.MaxItems, 1, 100_000);
        ConnectorOptions.RequireRange("maxListedSettori", o.MaxListedSettori, 1, 100);
        ConnectorOptions.RequireRange("maxListedAteco", o.MaxListedAteco, 1, 10_000);
        ConnectorOptions.Require(o.AtecoPrefixes.Concat(o.Settori).Concat(o.Regioni).All(v => !string.IsNullOrWhiteSpace(v)),
            "Opzioni 'atecoPrefixes', 'settori' e 'regioni' non ammettono valori vuoti");
        ConnectorOptions.Require(o.AtecoPrefixes.All(p => p.All(c => char.IsAsciiDigit(c) || c == '.')),
            "Opzione 'atecoPrefixes': solo cifre e punti");
    }

    public async IAsyncEnumerable<ConnectorItem> FetchAsync(ConnectorContext ctx, [EnumeratorCancellation] CancellationToken ct)
    {
        ValidateOptions(ctx.Source.OptionsJson);
        var o = ctx.GetOptions<IncentiviGovOptions>();
        var url = new Uri(string.IsNullOrWhiteSpace(ctx.Source.BaseUrl) ? DefaultUrl : ctx.Source.BaseUrl!);
        var today = ctx.Clock.GetUtcNow().UtcDateTime.Date;

        Stream stream;
        try
        {
            stream = await ctx.Http.OpenReadAsync(url,
                new FetchOptions { Accept = o.Format == "json" ? "application/json" : "text/csv", MaxResponseBytes = o.MaxBytes }, ct);
        }
        catch (AuthenticationException ex)
        {
            // Difesa: il fetcher reale traduce gia' l'errore; qui nessun retry e nessuna alternativa (mai bypass del certificato).
            throw new ConnectorException(ConnectorFailureKind.Tls, "Certificato TLS non valido", ex);
        }

        await using var _ = stream;
        var rows = o.Format == "json" ? IncentiviGovParser.ReadJsonAsync(stream, ct) : IncentiviGovParser.ReadCsvAsync(stream, ct);

        var read = 0;
        var untitled = 0;
        var emitted = 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var e = rows.GetAsyncEnumerator(ct);
        try
        {
            while (true)
            {
                IncentivoRow row;
                try
                {
                    if (!await e.MoveNextAsync()) break;
                    row = e.Current;
                }
                catch (InvalidDataException ex)
                {
                    throw new ConnectorException(ConnectorFailureKind.Parse, $"Incentivi: CSV non valido: {ex.Message}", ex);
                }
                catch (JsonException ex)
                {
                    throw new ConnectorException(ConnectorFailureKind.Parse, $"Incentivi: JSON non valido: {ex.Message}", ex);
                }

                read++;
                if (row.ExternalId is null || row.Title is null) { untitled++; continue; }
                if (!Matches(row, o, today)) continue;
                if (!seen.Add(row.ExternalId)) continue;
                if (Map(row, o) is not { } candidate) { untitled++; continue; }

                yield return candidate;
                if (++emitted >= o.MaxItems) yield break;
            }
        }
        finally
        {
            await e.DisposeAsync();
        }

        if (read > 0 && untitled == read)
            throw new ConnectorException(ConnectorFailureKind.Parse, $"Incentivi: schema non riconosciuto ({read} righe senza identificativo o titolo)");
    }

    /// <summary>ATECO mirato o settore mirato; regione; chiusura non passata.</summary>
    internal static bool Matches(IncentivoRow r, IncentiviGovOptions o, DateTime todayUtc)
    {
        var deadline = IncentiviGovParser.ParseDate(r.Get("Data_chiusura"));
        if (deadline is null ? !o.IncludeWithoutDeadline : deadline.Value.Date < todayUtc) return false;

        var ateco = r.AtecoCodes();
        var atecoOk = o.AtecoPrefixes.Count > 0 && ateco.Count <= o.MaxListedAteco
            && ateco.Any(c => o.AtecoPrefixes.Any(p => IncentiviGovParser.AtecoMatches(c, p)));
        var settori = r.List("Settore_Attivita");
        var settoreOk = o.Settori.Count > 0 && settori.Count <= o.MaxListedSettori
            && settori.Any(s => o.Settori.Contains(s, StringComparer.OrdinalIgnoreCase));
        if (!atecoOk && !settoreOk) return false;

        if (o.Regioni.Count > 0)
        {
            var regioni = r.List("Regioni");
            if (regioni.Count > 0 && !regioni.Any(g => o.Regioni.Contains(g, StringComparer.OrdinalIgnoreCase))) return false;
        }
        return true;
    }

    internal static BandoCandidate? Map(IncentivoRow r, IncentiviGovOptions o)
    {
        var title = r.Title!;
        // Senza URL istituzionale valido non c'e' una pagina di riferimento (e la dedup per URL collasserebbe righe diverse).
        if (r.Get("Link_istituzionale") is not { } link || !Uri.TryCreate(link, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            return null;

        var regioni = r.List("Regioni");
        var applicationUrl = r.Get("Link_piattaforma_domande") is { } a && Uri.TryCreate(a, UriKind.Absolute, out var au) && au.Scheme is "http" or "https" ? a : null;

        return new BandoCandidate(
            Title: Truncate(HtmlText.Decode(title), MaxTitleChars),
            SourceUrl: uri.AbsoluteUri,
            BodyText: BuildBody(r, regioni),
            ExternalId: r.ExternalId,
            IssuerName: r.Get("Soggetto_Concedente"),
            ApplicationUrl: applicationUrl,
            // La data di pubblicazione non e' nel dataset: si usa la data di apertura dichiarata.
            PublishedAt: IncentiviGovParser.ParseDate(r.Get("Data_apertura")),
            Deadline: IncentiviGovParser.ParseDate(r.Get("Data_chiusura")),
            Location: regioni.Count is > 0 and <= MaxRegioniInLocation ? string.Join(", ", regioni) : null,
            Destinatario: DestinatarioFrom(r.List("Tipologia_Soggetto")) ?? o.DefaultDestinatario,
            Discipline: null,
            Role: null,
            IssuerType: "Ente concedente");
    }

    /// <summary>
    /// Euristica (da verificare, Q2): destinatario univoco solo se tutte le tipologie classificabili convergono.
    /// Imprese, consorzi, reti, cooperative/non profit = Compagnia; professionisti = Artista; enti pubblici e
    /// universita' = Ente. "Cittadino", istituti finanziari e tipologie ignote non classificano.
    /// </summary>
    internal static Destinatario? DestinatarioFrom(IReadOnlyList<string> tipologie)
    {
        var set = new HashSet<Destinatario>();
        foreach (var t in tipologie)
        {
            if (t.StartsWith("Impresa", StringComparison.OrdinalIgnoreCase) || t.StartsWith("Consorzio", StringComparison.OrdinalIgnoreCase)
                || t.StartsWith("Rete d'impresa", StringComparison.OrdinalIgnoreCase) || t.StartsWith("Cooperative", StringComparison.OrdinalIgnoreCase))
                set.Add(Destinatario.Compagnia);
            else if (t.StartsWith("Professionista", StringComparison.OrdinalIgnoreCase) || t.StartsWith("Associazione fra professionisti", StringComparison.OrdinalIgnoreCase))
                set.Add(Destinatario.Artista);
            else if (t.StartsWith("Ente Pubblico", StringComparison.OrdinalIgnoreCase) || t.StartsWith("Universit", StringComparison.OrdinalIgnoreCase))
                set.Add(Destinatario.Ente);
        }
        return set.Count == 1 ? set.First() : null;
    }

    private static string BuildBody(IncentivoRow r, IReadOnlyList<string> regioni)
    {
        var sb = new StringBuilder();
        if (r.Get("Descrizione") is { } d) sb.AppendLine(HtmlText.Collapse(d));
        if (r.Get("Soggetto_Concedente") is { } s) sb.AppendLine($"Soggetto concedente: {s}");
        if (r.List("Tipologia_Soggetto") is { Count: > 0 } t) sb.AppendLine("Beneficiari: " + string.Join(", ", t));
        if (r.List("Forma_agevolazione").Distinct(StringComparer.OrdinalIgnoreCase).ToList() is { Count: > 0 } f)
            sb.AppendLine("Forma di agevolazione: " + string.Join(", ", f));
        if (regioni.Count > 0) sb.AppendLine("Regioni: " + (regioni.Count > 6 ? $"{regioni.Count} regioni" : string.Join(", ", regioni)));
        if (IncentiviGovParser.ParseAmount(r.Get("Stanziamento_incentivo")) is { } st)
            sb.AppendLine($"Stanziamento: {st.ToString("0.##", CultureInfo.InvariantCulture)} EUR");
        var min = IncentiviGovParser.ParseAmount(r.Get("Agevolazione_Concedibile_Min"));
        var max = IncentiviGovParser.ParseAmount(r.Get("Agevolazione_Concedibile_Max"));
        if (min is not null || max is not null)
            sb.AppendLine($"Agevolazione concedibile: {Fmt(min)} - {Fmt(max)} EUR");
        if (r.Get("Note_di_apertura_chiusura") is { } n) sb.AppendLine("Note su apertura/chiusura: " + HtmlText.Collapse(n));
        return Truncate(sb.ToString().TrimEnd(), MaxBodyChars);

        static string Fmt(decimal? v) => v is { } x ? x.ToString("0.##", CultureInfo.InvariantCulture) : "n.d.";
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..(max - 1)].TrimEnd() + "…";
}

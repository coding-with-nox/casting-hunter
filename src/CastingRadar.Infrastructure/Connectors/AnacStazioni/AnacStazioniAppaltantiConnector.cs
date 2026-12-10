using System.Runtime.CompilerServices;
using System.Text.Json;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Enums;
using CastingRadar.Infrastructure.Connectors.AnacBulk;
using CastingRadar.Infrastructure.Connectors.Common;
using Microsoft.Extensions.Logging;

namespace CastingRadar.Infrastructure.Connectors.AnacStazioni;

/// <summary>
/// WP3: anagrafica ANAC delle stazioni appaltanti (design §6.3), dataset CKAN <c>stazioni-appaltanti</c>.
/// Verificato il 2026-12-09: <c>package_show</c> risponde (CC-BY-SA-4.0, frequenza ANNUAL); la risorsa CSV e' uno zip di
/// 3,1 MB con un CSV di 12,9 MB, 48.040 righe, header <c>codice_fiscale;partita_iva;denominazione;codice_ausa;
/// natura_giuridica_*;provincia_*;citta_*;indirizzo_odonimo;cap;...;stato;data_inizio;data_fine</c>.
/// L'URL della risorsa e' risolto da CKAN (<see cref="CkanApi.ResolveResourceUrlAsync"/>), non cablato.
/// Un <see cref="LeadCandidate"/> per stazione, senza contatti. CF normalizzato (11 cifre); CF di 16 caratteri (persona
/// fisica, 361 righe) scartato (Q9); CF di altro formato (es. 14 caratteri, 1.282 righe) = riga senza CF valido:
/// chiave nome+comune (<see cref="LeadKey"/>). Il placeholder "N.A." e' trattato come campo assente.
/// </summary>
public sealed class AnacStazioniAppaltantiConnector : IDataSourceConnector
{
    public const string Type = "anac-stazioni-appaltanti";
    public const string SourceName = "ANAC - Anagrafica stazioni appaltanti";
    private const string BaseUrl = "https://dati.anticorruzione.it/opendata/dataset/stazioni-appaltanti";
    private static readonly string[] RequiredColumns = ["codice_fiscale", "denominazione"];
    private static readonly JsonSerializerOptions StateJsonOptions = new(JsonSerializerDefaults.Web);

    public string ConnectorType => Type;
    public DataSourceKind Kind => DataSourceKind.Lead;
    public ConnectorOutputs Outputs => ConnectorOutputs.Lead;

    public IReadOnlyList<DataSourceSeed> Seeds { get; } =
    [
        new DataSourceSeed(
            Name: SourceName,
            Kind: DataSourceKind.Lead,
            BaseUrl: BaseUrl,
            ScheduleMode: ScheduleMode.Interval,
            // Dataset annuale (ultimo aggiornamento osservato 2026-12-03): ogni 30 giorni, il sink fonde per CF.
            IntervalMinutes: 43200,
            OptionsJson: """
                {"ckanApiBase":"https://dati.anticorruzione.it/opendata/api/3/action","datasetId":"stazioni-appaltanti","resourceFormat":"CSV","includiCessate":false}
                """.Trim(),
            LicenseName: "CC BY-SA 4.0",
            LicenseUrl: "https://creativecommons.org/licenses/by-sa/4.0/",
            LicenseNotes: "Dati BDNCP di ANAC (dati.anticorruzione.it): attribuzione ad ANAC, condivisione allo stesso modo.",
            RobotsPolicy: RobotsPolicy.Respect,
            UserAgentPolicy: UserAgentPolicy.Honest,
            Region: SourceRegion.Italy,
            Regione: null,
            Category: "P3",
            Priority: 120,
            IsOfficial: true,
            // ~45.000 enti attivi (scuole, uffici giudiziari, ...): abilitare solo dopo aver impostato province/naturaGiuridicaCodici.
            IsEnabled: false,
            MinDelayMs: null,
            Notes: "Verifica 2026-12-09: robots.txt dell'host 404 (nessuna restrizione); package_show, download dello zip e "
                + "UA 'CastingRadar/1.0' => 200. Il file ha 48.040 stazioni (45.202 ATTIVO), nessuna riga senza CF. "
                + "Disabilitata di default: popolerebbe il CRM con enti irrilevanti (Q7); abilitare dopo aver impostato un filtro. "
                + "Regione non presente nel file: provincia_nome e citta_nome si'.")
    ];

    public void ValidateOptions(string? optionsJson)
    {
        var o = ConnectorOptions.Parse<AnacStazioniAppaltantiOptions>(optionsJson);
        ConnectorOptions.Require(Uri.TryCreate(o.CkanApiBase, UriKind.Absolute, out var u) && u.Scheme is "http" or "https",
            "Opzione 'ckanApiBase' non valida (URL assoluto http/https)");
        ConnectorOptions.Require(!string.IsNullOrWhiteSpace(o.DatasetId), "Opzione 'datasetId' obbligatoria");
        ConnectorOptions.Require(!string.IsNullOrWhiteSpace(o.ResourceFormat), "Opzione 'resourceFormat' obbligatoria");
        ConnectorOptions.Require(o.Province.All(s => !string.IsNullOrWhiteSpace(s)), "Opzione 'province' contiene valori vuoti");
        ConnectorOptions.Require(o.NaturaGiuridicaCodici.All(s => !string.IsNullOrWhiteSpace(s)), "Opzione 'naturaGiuridicaCodici' contiene valori vuoti");
        ConnectorOptions.Require(o.MaxDownloadBytes is > 0 and <= 2L * 1024 * 1024 * 1024, "Opzione 'maxDownloadBytes' fuori intervallo (1 B - 2 GB)");
        ConnectorOptions.Require(o.MaxUncompressedBytes is > 0 and <= 8L * 1024 * 1024 * 1024, "Opzione 'maxUncompressedBytes' fuori intervallo (1 B - 8 GB)");
    }

    /// <summary>
    /// package_show via CKAN (<see cref="CkanApi"/>), poi la risorsa del formato richiesto: il dataset reale ha anche
    /// una risorsa CSV di log ("stazioni-appaltanti_csv_logCsv"), quindi si escludono i nomi con "log" e si preferisce lo zip.
    /// </summary>
    internal static async Task<Uri> ResolveResourceAsync(IPoliteFetcher http, AnacStazioniAppaltantiOptions o, CancellationToken ct)
    {
        var pkg = await new CkanApi(http).PackageShowAsync(new Uri(o.CkanApiBase), o.DatasetId, ct);
        var candidates = pkg.Resources
            .Where(r => string.Equals(r.Format, o.ResourceFormat, StringComparison.OrdinalIgnoreCase))
            .Where(r => !(r.Name?.Contains("log", StringComparison.OrdinalIgnoreCase) ?? false))
            .Select(r => Uri.TryCreate(r.Url, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" ? u : null)
            .OfType<Uri>()
            .ToList();
        return candidates.FirstOrDefault(u => u.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            ?? candidates.FirstOrDefault()
            ?? throw new ConnectorException(ConnectorFailureKind.Parse,
                $"Dataset '{o.DatasetId}': nessuna risorsa {o.ResourceFormat} con URL valido");
    }

    public async IAsyncEnumerable<ConnectorItem> FetchAsync(ConnectorContext ctx, [EnumeratorCancellation] CancellationToken ct)
    {
        ValidateOptions(ctx.Source.OptionsJson);
        var o = ctx.GetOptions<AnacStazioniAppaltantiOptions>();

        var resource = await ResolveResourceAsync(ctx.Http, o, ct);

        var path = await ctx.Http.DownloadToTempFileAsync(resource, o.MaxDownloadBytes, ct);

        var provinces = new HashSet<string>(o.Province.Select(p => p.Trim()), StringComparer.OrdinalIgnoreCase);
        var nature = new HashSet<string>(o.NaturaGiuridicaCodici.Select(p => p.Trim()), StringComparer.OrdinalIgnoreCase);
        var seenKeys = new HashSet<string>(StringComparer.Ordinal);
        long rows = 0, emitted = 0, naturalPersons = 0, filtered = 0, duplicates = 0;
        var checkedHeader = false;

        try
        {
            await foreach (var r in AnacZipCsv.ReadAsync(path, o.MaxUncompressedBytes, ct))
            {
                if (!checkedHeader)
                {
                    AnacZipCsv.RequireColumns(r, "stazioni-appaltanti", RequiredColumns);
                    checkedHeader = true;
                }
                rows++;

                if (!o.IncludiCessate && r["stato"] is { } stato && !stato.Equals("ATTIVO", StringComparison.OrdinalIgnoreCase)) { filtered++; continue; }
                if (provinces.Count > 0 && !(r["provincia_nome"] is { } prov && provinces.Contains(prov.Trim()))) { filtered++; continue; }
                if (nature.Count > 0 && !(r["natura_giuridica_codice"] is { } nat && nature.Contains(nat.Trim()))) { filtered++; continue; }

                var denominazione = AnacZipCsv.Clean(r["denominazione"]);
                if (denominazione is null) { filtered++; continue; }

                var rawCf = r["codice_fiscale"];
                // Q9: persona fisica (16 caratteri) scartata salvo opzione esplicita.
                if (!o.AllowNaturalPersons && LeadKey.IsNaturalPerson(rawCf)) { naturalPersons++; continue; }

                var comune = AnacZipCsv.Title(r["citta_nome"]);
                var cf = LeadKey.NormalizeCodiceFiscale(rawCf);
                if (!seenKeys.Add(LeadKey.For(denominazione, comune, cf))) { duplicates++; continue; }

                emitted++;
                yield return new LeadCandidate(
                    Denominazione: denominazione,
                    CodiceFiscale: cf,
                    Comune: comune,
                    Provincia: AnacZipCsv.Title(r["provincia_nome"]),
                    Regione: null,
                    SourceUrl: BaseUrl,
                    Tipologia: "Stazione appaltante",
                    ExternalId: AnacZipCsv.Clean(r["codice_ausa"]),
                    OriginRef: AnacZipCsv.Clean(r["codice_ausa"]) is { } ausa ? $"anac-sa:{ausa}" : "anac-sa",
                    Signals: null);
            }
        }
        finally
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        ctx.Logger.LogInformation(
            "ANAC stazioni: {Rows} righe, {Emitted} enti emessi, {Natural} persone fisiche scartate, {Filtered} escluse dai filtri, {Dup} duplicati",
            rows, emitted, naturalPersons, filtered, duplicates);
        yield return new ConnectorCheckpoint(JsonSerializer.Serialize(
            new { resource = resource.AbsoluteUri, rows, emitted, naturalPersonsSkipped = naturalPersons }, StateJsonOptions));
    }
}

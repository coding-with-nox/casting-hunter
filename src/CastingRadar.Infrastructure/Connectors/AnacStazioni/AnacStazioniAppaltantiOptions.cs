using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.AnacStazioni;

/// <summary>Opzioni di <c>anac-stazioni-appaltanti</c> (DataSource.OptionsJson, camelCase). Membri sconosciuti rifiutati.</summary>
public sealed class AnacStazioniAppaltantiOptions : ConnectorOptions
{
    /// <summary>Radice dell'action API CKAN dell'host ANAC.</summary>
    public string CkanApiBase { get; set; } = "https://dati.anticorruzione.it/opendata/api/3/action";

    /// <summary>Dataset CKAN (package_show).</summary>
    public string DatasetId { get; set; } = "stazioni-appaltanti";

    /// <summary>Formato della risorsa da scaricare (la risorsa CSV e' uno zip con un solo file CSV).</summary>
    public string ResourceFormat { get; set; } = "CSV";

    /// <summary>
    /// Filtro opzionale su <c>provincia_nome</c> (uguaglianza, case-insensitive). Vuoto = tutta Italia (Q7).
    /// Il file conta ~48.000 enti (verifica 2026-12-09): valutare un filtro prima di alimentare il CRM.
    /// </summary>
    public List<string> Province { get; set; } = [];

    /// <summary>Filtro opzionale su <c>natura_giuridica_codice</c> (es. "15" = enti pubblici non economici). Vuoto = tutte.</summary>
    public List<string> NaturaGiuridicaCodici { get; set; } = [];

    /// <summary>false (default): le stazioni con <c>stato</c> diverso da ATTIVO (es. CESSATO) sono saltate.</summary>
    public bool IncludiCessate { get; set; }

    /// <summary>Tetto allo zip scaricato (~3 MB reali).</summary>
    public long MaxDownloadBytes { get; set; } = 100L * 1024 * 1024;

    /// <summary>Tetto al CSV decompresso (~13 MB reali), contato in lettura.</summary>
    public long MaxUncompressedBytes { get; set; } = 500L * 1024 * 1024;
}

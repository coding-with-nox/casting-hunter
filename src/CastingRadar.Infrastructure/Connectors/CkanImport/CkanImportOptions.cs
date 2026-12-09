using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.CkanImport;

/// <summary>
/// Mappa dalle colonne del CSV ai campi del lead. Il nome colonna e' quello dell'intestazione (case-insensitive).
/// Solo <see cref="Denominazione"/> e' obbligatoria.
/// </summary>
public sealed class CkanColumnMap
{
    public string? Denominazione { get; set; }
    public string? CodiceFiscale { get; set; }
    public string? Comune { get; set; }
    public string? Provincia { get; set; }
    public string? Regione { get; set; }
    public string? Tipologia { get; set; }
    public string? Sito { get; set; }
}

/// <summary>
/// Opzioni di <c>ckan-import</c> (DataSource.OptionsJson, camelCase). Una <c>DataSource</c> per dataset.
/// La risorsa e' indicata o direttamente (<see cref="ResourceUrl"/>) o risolta via CKAN (<see cref="ApiBase"/> +
/// <see cref="DatasetId"/> + formato/nome). Membri sconosciuti rifiutati.
/// </summary>
public sealed class CkanImportOptions : ConnectorOptions
{
    /// <summary>Radice dell'action API, es. <c>https://www.dati.gov.it/opendata/api/3/action</c>.</summary>
    public string? ApiBase { get; set; }
    public string? DatasetId { get; set; }
    /// <summary>URL diretto della risorsa: salta la chiamata a package_show.</summary>
    public string? ResourceUrl { get; set; }
    public string ResourceFormat { get; set; } = "CSV";
    /// <summary>Sottostringa (case-insensitive) del nome della risorsa; la prima risorsa corrispondente vince.</summary>
    public string? ResourceName { get; set; }

    /// <summary>Un carattere; null = rilevamento automatico tra ; , tab |.</summary>
    public string? Separator { get; set; }
    /// <summary>"auto" (default: UTF-8 rigoroso, poi windows-1252), "utf-8", "iso-8859-1", "windows-1252".</summary>
    public string Encoding { get; set; } = "auto";

    public CkanColumnMap ColumnMap { get; set; } = new();
    public string? DefaultRegione { get; set; }
    public string? DefaultTipologia { get; set; }

    /// <summary>Tetto di righe lette per run (default 20000, massimo 200000).</summary>
    public int? MaxRows { get; set; }
}

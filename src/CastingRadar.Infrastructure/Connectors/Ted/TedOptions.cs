using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.Ted;

/// <summary>Opzioni di <c>ted-v3</c> (DataSource.OptionsJson, camelCase). Membri sconosciuti rifiutati.</summary>
public sealed class TedOptions : ConnectorOptions
{
    /// <summary>
    /// CPV della query esperta (decisione Q7): codici esatti o prefissi con '*'. Attenzione: "923*" comprende anche
    /// servizi non artistici (es. 92332000 servizi di spiaggia, 92331000 giostre): il filtro di pertinenza e' dello scoring.
    /// </summary>
    public List<string> Cpv { get; set; } = ["92312000", "923*", "79952000"];

    /// <summary>
    /// Luogo di esecuzione: codice paese (ITA) o NUTS, anche prefisso con '*'. Verificato 2026-12-09: "IT*" combacia sia
    /// con ITA sia con i NUTS (ITI44, ...). Default tutta Italia (Q7).
    /// </summary>
    public List<string> PlaceOfPerformance { get; set; } = ["IT*"];

    /// <summary>Giorni sottratti a SinceUtc: la dedup assorbe i doppioni.</summary>
    public int OverlapDays { get; set; } = 3;

    /// <summary>Finestra del primo run (SinceUtc null).</summary>
    public int InitialLookbackDays { get; set; } = 90;

    /// <summary>Parametro <c>limit</c> dell'API (massimo 250, verificato).</summary>
    public int PageSize { get; set; } = 100;

    /// <summary>
    /// Prefissi di <c>notice-type</c> che diventano Bando (avvisi di gara aperti: cn-standard, cn-social, cn-desg,
    /// pin-cfc-*...). Gli altri (can-* = aggiudicazioni, veat, qu-sy, ...) producono solo lead con emitLeads.
    /// </summary>
    public List<string> BandoNoticeTypePrefixes { get; set; } = ["cn-", "pin-cfc-"];

    /// <summary>Lingue preferite (codici TED a 3 lettere minuscole) per titoli e descrizioni, in ordine.</summary>
    public List<string> Languages { get; set; } = ["ita", "eng"];
}

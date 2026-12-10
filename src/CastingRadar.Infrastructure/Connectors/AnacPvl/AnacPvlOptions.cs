using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.AnacPvl;

/// <summary>
/// Opzioni di <c>anac-pvl</c> (DataSource.OptionsJson, camelCase). Membri sconosciuti rifiutati.
/// </summary>
public sealed class AnacPvlOptions : ConnectorOptions
{
    /// <summary>
    /// Filtri CPV (decisione Q7). Accetta codici esatti o prefissi con '*' (es. "923*"); l'API li combina in OR
    /// quando sono separati da virgola (verificato 2026-12-09).
    /// </summary>
    public List<string> Cpv { get; set; } = ["92312000", "923*", "79952000"];

    /// <summary>
    /// Filtro opzionale lato client: l'avviso passa se uno dei valori e' contenuto (case-insensitive) in
    /// <c>luogo_nuts</c> o <c>luogo_istat</c>. Nei dati reali questi campi sono NOMI (provincia/comune), non codici NUTS:
    /// il vecchio <c>nutsPrefix</c> del design non e' applicabile. Vuoto = tutta Italia (Q7).
    /// </summary>
    public List<string> LuogoContains { get; set; } = [];

    /// <summary>Giorni sottratti a SinceUtc per la finestra incrementale (la dedup assorbe i doppioni).</summary>
    public int OverlapDays { get; set; } = 2;

    /// <summary>Finestra del primo run (SinceUtc null).</summary>
    public int InitialLookbackDays { get; set; } = 90;

    public int PageSize { get; set; } = 50;

    /// <summary>
    /// Tipologie PVL che diventano Bando (opportunita' aperte). Le altre (RISULTATI, MODIFICHE_CONTRATTUALI, ...)
    /// producono solo lead, se <see cref="ConnectorOptions.EmitLeads"/>.
    /// </summary>
    public List<string> BandoTipologie { get; set; } =
        ["BANDI", "AVVISI_DI_PRE-INFORMAZIONE_INDITTIVI", "INDAGINI_DI_MERCATO_SOTTO_SOGLIA", "INDAGINI_DI_MERCATO_PARI_O_SOPRA_SOGLIA"];
}

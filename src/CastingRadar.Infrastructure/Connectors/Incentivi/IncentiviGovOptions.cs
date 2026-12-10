using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.Incentivi;

/// <summary>Opzioni di <c>incentivi-gov</c> (DataSource.OptionsJson, camelCase). Membri sconosciuti rifiutati.</summary>
public sealed class IncentiviGovOptions : ConnectorOptions
{
    /// <summary>"csv" (default) oppure "json": stessi campi, stesso contenuto (verificato 2026-12-09, 6196 righe).</summary>
    public string Format { get; set; } = "csv";

    /// <summary>Tetto di byte scaricati (il CSV reale pesa circa 20 MB, il JSON circa 30 MB).</summary>
    public long MaxBytes { get; set; } = 100L * 1024 * 1024;

    /// <summary>Tetto di incentivi emessi per run.</summary>
    public int MaxItems { get; set; } = 2000;

    /// <summary>
    /// Filtro regione (nomi come nel dataset, es. "Toscana"). Vuoto = tutta Italia (Q7). Un incentivo passa se una delle
    /// sue regioni e' nel filtro o se non dichiara regioni.
    /// </summary>
    public List<string> Regioni { get; set; } = [];

    /// <summary>Prefissi ATECO (cifre, con o senza punti: "90" = 90, 90.0x, 90.1...). Vuoto = filtro ATECO non applicato.</summary>
    public List<string> AtecoPrefixes { get; set; } = ["90"];

    /// <summary>Settori del dataset (colonna Settore_Attivita) che qualificano un incentivo: "Cultura".</summary>
    public List<string> Settori { get; set; } = ["Cultura"];

    /// <summary>
    /// Un incentivo che elenca piu' di N settori e' "per tutti" (nel dataset 1230 righe elencano tutti e 21 i settori):
    /// il match sul settore vale solo se l'elenco e' mirato.
    /// </summary>
    public int MaxListedSettori { get; set; } = 6;

    /// <summary>Come <see cref="MaxListedSettori"/> per i codici ATECO (elenchi lunghi = misura generalista).</summary>
    public int MaxListedAteco { get; set; } = 60;

    /// <summary>Incentivi senza Data_chiusura (sportello aperto / da definire): inclusi per default, la scadenza resta null.</summary>
    public bool IncludeWithoutDeadline { get; set; } = true;
}

using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.AnacBulk;

/// <summary>Opzioni di <c>anac-bulk-cig</c> (DataSource.OptionsJson, camelCase). Membri sconosciuti rifiutati.</summary>
public sealed class AnacBulkOptions : ConnectorOptions
{
    /// <summary>
    /// Filtri CPV (Q7): codici esatti a 8 cifre o prefissi con '*' (es. "923*"). Il confronto usa le prime 8 cifre di
    /// <c>cod_cpv</c> (il file riporta anche la cifra di controllo, es. "92312000-1").
    /// </summary>
    public List<string> Cpv { get; set; } = ["92312000", "923*", "79952000"];

    /// <summary>Filtro opzionale su <c>sezione_regionale</c> (contiene, case-insensitive, es. "LAZIO"). Vuoto = tutta Italia (Q7).</summary>
    public List<string> SezioniRegionali { get; set; } = [];

    /// <summary>Filtro opzionale su <c>provincia</c> (uguaglianza, case-insensitive; e' il luogo della gara). Vuoto = tutte.</summary>
    public List<string> Province { get; set; } = [];

    /// <summary>Tetto ai segnali (uno per CIG) per ente; si tengono i piu' recenti.</summary>
    public int MaxSignalsPerEnte { get; set; } = 20;

    /// <summary>File mensili elaborati per run (arretrato recuperato a scaglioni).</summary>
    public int MaxMonthsPerRun { get; set; } = 3;

    /// <summary>Mesi indietro (rispetto al mese corrente) da cui partire al primo run, senza checkpoint e senza fromMonth.</summary>
    public int InitialLookbackMonths { get; set; } = 2;

    /// <summary>"yyyy-MM": primo mese da elaborare al primo run (backfill). Ignorato se esiste un checkpoint piu' recente.</summary>
    public string? FromMonth { get; set; }

    /// <summary>Tetto allo zip scaricato (~20 MB reali a gennaio 2025).</summary>
    public long MaxDownloadBytes { get; set; } = 250L * 1024 * 1024;

    /// <summary>Tetto al CSV decompresso (~92 MB reali), contato in lettura.</summary>
    public long MaxUncompressedBytes { get; set; } = 1024L * 1024 * 1024;
}

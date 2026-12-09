using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.EuSedia;

/// <summary>Opzioni di <c>eu-sedia</c> (DataSource.OptionsJson). Tutti i campi hanno un default.</summary>
public sealed class EuSediaOptions : ConnectorOptions
{
    /// <summary>Chiave pubblica del portale (non un segreto).</summary>
    public string ApiKey { get; set; } = "SEDIA";
    public int PageSize { get; set; } = 50;
    /// <summary>Tetto di sicurezza alle pagine lette per run (MaxPages del base, se minore, ha la precedenza).</summary>
    public int MaxPagesPerRun { get; set; } = 20;
    /// <summary>Tipi di scheda (1 = topic, 2 e 8 = call).</summary>
    public string[] Types { get; set; } = ["1", "2", "8"];
    /// <summary>Codici di stato richiesti; il loro significato non e' interpretato.</summary>
    public string[] Statuses { get; set; } = ["31094501", "31094502"];
    /// <summary>43251814 = Creative Europe (verificato 2026-12-09: risultati CREA-CULT e CREA-MEDIA).</summary>
    public string[] FrameworkProgrammes { get; set; } = ["43251814"];
    public string[] Languages { get; set; } = ["en"];
}

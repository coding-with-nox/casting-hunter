using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.OpenCoesione;

/// <summary>Opzioni di <c>opencoesione</c> (DataSource.OptionsJson, camelCase). Membri sconosciuti rifiutati.</summary>
public sealed class OpenCoesioneOptions : ConnectorOptions
{
    /// <summary>Slug del tema (verificato 2026-12-09: <c>cultura-e-turismo</c>).</summary>
    public string Tema { get; set; } = "cultura-e-turismo";

    /// <summary>
    /// Slug del territorio (verificato 2026-12-09: <c>toscana-regione</c>; per un comune <c>firenze-comune</c>).
    /// Vuoto = tutta Italia.
    /// </summary>
    public string? Territorio { get; set; } = "toscana-regione";

    /// <summary>
    /// Ruoli dei soggetti che diventano lead. L'ente beneficiario compare spesso come "Attuatore" (verificato sui dati reali);
    /// "Programmatore" e' l'amministrazione che finanzia e non e' un lead.
    /// </summary>
    public List<string> Roles { get; set; } = ["Beneficiario", "Attuatore"];
}

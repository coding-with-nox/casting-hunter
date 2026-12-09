namespace CastingRadar.Application.Crm;

/// <summary>Configurazione del modulo CRM (sezione "Crm" di appsettings): niente liste hardcoded nel codice.</summary>
public class CrmOptions
{
    public const string SectionName = "Crm";

    public List<CrmLabel> Stages { get; set; } = [];
    public List<CrmLabel> Priorities { get; set; } = [];
    public List<CrmLabel> ActivityTypes { get; set; } = [];
    public List<CrmLabel> ActivityStatuses { get; set; } = [];
    public List<CrmLabel> Reliabilities { get; set; } = [];
    public List<string> ProductionStatuses { get; set; } = [];
    public List<string> CampaignStatuses { get; set; } = [];
    public List<string> LeadSources { get; set; } = [];
    /// <summary>Chiave = Id campagna (oppure "*" come valore di riserva); valore = categorie ammesse.</summary>
    public Dictionary<string, List<string>> CategoriesByCampaign { get; set; } = [];
}

/// <summary>Voce di elenco: Key = valore enum (o stringa) salvato, Label = testo da mostrare.</summary>
public record CrmLabel(string Key, string Label)
{
    public CrmLabel() : this("", "") { }
}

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
    /// <summary>Fuso orario per "oggi" / "settimana" (id IANA o Windows). Se non valido si usa UTC.</summary>
    public string TimeZone { get; set; } = "Europe/Rome";
    /// <summary>Motivi di perdita ammessi (valore di riserva: la lista persistita in Impostazioni > Distribuzione ha la precedenza).</summary>
    public List<string> LossReasons { get; set; } =
    [
        "Non interessato", "Nessuna risposta dopo i follow-up", "Calendario pieno", "Budget insufficiente",
        "Spazio non adatto", "Altro",
    ];
    public NextStepOptions NextStep { get; set; } = new();
    public FollowUpOptions FollowUp { get; set; } = new();
    public EmailOptions Email { get; set; } = new();
}

/// <summary>Voce di elenco: Key = valore enum (o stringa) salvato, Label = testo da mostrare, Kind = open|won|lost (solo fasi).</summary>
public record CrmLabel(string Key, string Label, string? Kind = null)
{
    public CrmLabel() : this("", "", null) { }
}

/// <summary>Offset in giorni lavorativi per la data del prossimo passo (spec Fase 2, 4.1/4.3): finestra min-max per passo.</summary>
public class NextStepOptions
{
    public Dictionary<string, BusinessDayWindow> Steps { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["FollowUp1"] = new() { Min = 5, Max = 7 },
        ["FollowUp2"] = new() { Min = 7, Max = 10 },
    };
}

public class BusinessDayWindow
{
    public int Min { get; set; }
    public int Max { get; set; }
}

/// <summary>Regole di follow-up applicate dal Worker. Creano solo attivita' suggerite: non inviano mai email.</summary>
public class FollowUpOptions
{
    public bool Enabled { get; set; } = true;
    /// <summary>Obsoleto: il job non e' piu' continuo, vedi <see cref="Cron"/>. Mantenuto per compatibilita' della configurazione.</summary>
    public int PollMinutes { get; set; } = 30;
    /// <summary>Quando gira il job (cron standard a 5 campi): default ogni lunedi' alle 08:00.</summary>
    public string Cron { get; set; } = "0 8 * * 1";
    public string TimeZone { get; set; } = "Europe/Rome";
    /// <summary>Giorni senza risposta dopo i quali si suggerisce il primo sollecito.</summary>
    public int FirstReminderDays { get; set; } = 7;
    /// <summary>Giorni senza risposta dopo i quali si suggerisce il secondo promemoria.</summary>
    public int SecondReminderDays { get; set; } = 14;
    public List<FollowUpRule> Rules { get; set; } = [];
}

public class FollowUpRule
{
    /// <summary>Identificatore stabile (entra nella chiave di idempotenza).</summary>
    public string Key { get; set; } = "";
    /// <summary>StageChange (al cambio fase). I solleciti "senza risposta" usano FirstReminderDays/SecondReminderDays.</summary>
    public string Trigger { get; set; } = "StageChange";
    /// <summary>Fase che attiva la regola (StageChange: fase di arrivo; NoResponse: fase di attesa).</summary>
    public string Stage { get; set; } = "";
    /// <summary>NoResponse: giorni di attesa prima del suggerimento.</summary>
    public int AfterDays { get; set; } = 7;
    /// <summary>Scadenza dell'attivita' suggerita: giorni da quando la regola scatta.</summary>
    public int DueInDays { get; set; } = 0;
    public string ActivityType { get; set; } = "FollowUp";
    /// <summary>Titolo; segnaposto: {organizzazione}.</summary>
    public string Title { get; set; } = "";
}

public class EmailOptions
{
    public bool SyncEnabled { get; set; } = true;
    public int PollMinutes { get; set; } = 10;
    /// <summary>Massimo di messaggi importati per ciclo.</summary>
    public int MaxMessagesPerSync { get; set; } = 200;
    /// <summary>Giorni di storico importati alla prima sincronizzazione.</summary>
    public int InitialDays { get; set; } = 30;
}

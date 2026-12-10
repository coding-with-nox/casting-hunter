using CastingRadar.Domain.Enums;

namespace CastingRadar.Domain.Entities;

/// <summary>
/// Fonte dati unificata: sostituisce <c>Source</c> (casting) e <c>BandoSource</c> (bandi).
/// <see cref="Name"/> e' immutabile: e' il riferimento denormalizzato usato da Bando.SourceName,
/// CastingCall.SourceName e TeatroContact.TeatroName.
/// </summary>
public class DataSource
{
    public const int MaxErrorLength = 200;

    public int Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public DataSourceKind Kind { get; private set; }
    /// <summary>Chiave del connettore (IDataSourceConnector.ConnectorType): legacy-bando, legacy-casting, ...</summary>
    public string ConnectorType { get; private set; } = string.Empty;
    public string? Notes { get; private set; }

    // Origine
    public string? BaseUrl { get; private set; }
    public SourceRegion Region { get; private set; }
    /// <summary>Testo libero (Toscana, Lazio, EU, International, ...). Usato da TeatroEndpoints.</summary>
    public string? Regione { get; private set; }
    /// <summary>"P1 - ...", "P2 - ...", "P3 - ...".</summary>
    public string? Category { get; private set; }
    public int Priority { get; private set; } = 100;
    public bool IsOfficial { get; private set; }

    // Schedulazione
    public bool IsEnabled { get; private set; } = true;
    public ScheduleMode ScheduleMode { get; private set; } = ScheduleMode.Manual;
    public int? IntervalMinutes { get; private set; }
    public string? CronExpression { get; private set; }
    public DateTime? NextRunAt { get; private set; }
    /// <summary>Impostato dall'API, consumato dal Worker.</summary>
    public DateTime? ManualRunRequestedAt { get; private set; }

    // Conformita'
    public string? LicenseName { get; private set; }
    public string? LicenseUrl { get; private set; }
    public string? LicenseNotes { get; private set; }
    public RobotsPolicy RobotsPolicy { get; private set; } = RobotsPolicy.Respect;
    public string? RobotsExceptionReason { get; private set; }
    public UserAgentPolicy UserAgentPolicy { get; private set; } = UserAgentPolicy.Honest;
    public string? UserAgentExceptionReason { get; private set; }
    public int? MinDelayMs { get; private set; }

    // Configurazione e checkpoint
    public string? OptionsJson { get; private set; }
    public string? StateJson { get; private set; }

    // Stato ultimo run
    public DateTime? LastRunAt { get; private set; }
    public DateTime? LastSuccessAt { get; private set; }
    public RunStatus LastRunStatus { get; private set; } = RunStatus.Never;
    public RunTrigger? LastRunTrigger { get; private set; }
    public int LastRunFound { get; private set; }
    public int LastRunEligible { get; private set; }
    public int LastRunNew { get; private set; }
    public int? LastRunDurationMs { get; private set; }
    public string? LastRunError { get; private set; }
    public int ConsecutiveFailures { get; private set; }

    // Lease anti-sovrapposizione
    public DateTime? RunningSince { get; private set; }
    public string? RunningBy { get; private set; }

    // Audit
    public bool IsBuiltIn { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    protected DataSource() { }

    public static DataSource Create(
        string name,
        DataSourceKind kind,
        string connectorType,
        string? baseUrl = null,
        SourceRegion region = SourceRegion.Italy,
        string? regione = null,
        string? category = null,
        int priority = 100,
        bool isOfficial = false,
        bool isEnabled = true,
        bool isBuiltIn = false,
        ScheduleMode scheduleMode = ScheduleMode.Manual,
        int? intervalMinutes = null,
        string? notes = null,
        DateTime? now = null)
    {
        var s = new DataSource();
        s.Initialize(name, kind, connectorType, baseUrl, region, regione, category, priority, isOfficial,
            isEnabled, isBuiltIn, scheduleMode, intervalMinutes, notes, now);
        return s;
    }

    /// <summary>Inizializzazione condivisa con gli shim legacy (che sono sottotipi).</summary>
    protected void Initialize(
        string name, DataSourceKind kind, string connectorType, string? baseUrl, SourceRegion region,
        string? regione, string? category, int priority, bool isOfficial, bool isEnabled, bool isBuiltIn,
        ScheduleMode scheduleMode, int? intervalMinutes, string? notes, DateTime? now)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainValidationException("Nome fonte obbligatorio");
        if (string.IsNullOrWhiteSpace(connectorType)) throw new DomainValidationException("ConnectorType obbligatorio");
        var ts = now ?? DateTime.UtcNow;
        Name = name.Trim();
        Kind = kind;
        ConnectorType = connectorType.Trim();
        BaseUrl = baseUrl;
        Region = region;
        Regione = regione;
        Category = category;
        Priority = priority;
        IsOfficial = isOfficial;
        IsEnabled = isEnabled;
        IsBuiltIn = isBuiltIn;
        Notes = notes;
        CreatedAt = ts;
        UpdatedAt = ts;
        SetSchedule(scheduleMode, intervalMinutes, null);
    }

    /// <summary>Compat (design §2.5): equivale a <c>Source.Create</c> (casting legacy).</summary>
    public static DataSource CreateCasting(string name, SourceRegion region, string? url = null, bool isEnabled = true, bool isBuiltIn = false)
    {
        var s = new DataSource();
        s.InitCasting(name, region, url, isEnabled, isBuiltIn);
        return s;
    }

    protected void InitCasting(string name, SourceRegion region, string? url, bool isEnabled, bool isBuiltIn)
    {
        Initialize(name, DataSourceKind.Casting, LegacyConnectorTypes.Casting, url, region, null, null, 100, false,
            isEnabled, isBuiltIn, ScheduleMode.Interval, 360, null, null);
        WithLegacyPolicies();
    }

    /// <summary>Compat (design §2.5): equivale a <c>BandoSource.Create</c> (bandi legacy).</summary>
    public static DataSource CreateBando(
        string name, string category, string baseUrl, int priority,
        bool isOfficial = true, bool isEnabled = true, string? regione = null)
    {
        var s = new DataSource();
        s.InitBando(name, category, baseUrl, priority, isOfficial, isEnabled, regione);
        return s;
    }

    protected void InitBando(string name, string category, string baseUrl, int priority, bool isOfficial, bool isEnabled, string? regione)
    {
        // Frequenze legacy (Q4): P1 giornaliera, P2/P3 settimanale.
        Initialize(name, DataSourceKind.Bando, LegacyConnectorTypes.Bando, baseUrl,
            regione switch { "EU" => SourceRegion.Europe, "International" => SourceRegion.International, _ => SourceRegion.Italy },
            regione, category, priority, isOfficial, isEnabled, false, ScheduleMode.Interval,
            category.Contains("P1", StringComparison.Ordinal) ? 1440 : 10080, null, null);
        WithLegacyPolicies();
    }

    /// <summary>Politiche transitorie delle fonti legacy (Q3): robots in sola segnalazione e UA browser fisso.</summary>
    public DataSource WithLegacyPolicies()
    {
        RobotsPolicy = RobotsPolicy.ReportOnly;
        UserAgentPolicy = UserAgentPolicy.Browser;
        UserAgentExceptionReason = "Legacy: UA browser pre-esistente, da riesaminare per fonte";
        return this;
    }

    // ---- Configurazione ----

    public void SetEnabled(bool enabled) { IsEnabled = enabled; Touch(); }
    public void SetBaseUrl(string? url) { BaseUrl = url; Touch(); }
    public void SetRegion(SourceRegion region) { Region = region; Touch(); }
    public void SetRegione(string? regione) { Regione = regione; Touch(); }
    public void SetNotes(string? notes) { Notes = notes; Touch(); }
    public void SetOptionsJson(string? json) { OptionsJson = json; Touch(); }
    public void SetMinDelayMs(int? ms) { MinDelayMs = ms; Touch(); }
    public void SetBuiltIn(bool value) { IsBuiltIn = value; Touch(); }

    public void SetLicense(string? name, string? url, string? notes)
    {
        LicenseName = name; LicenseUrl = url; LicenseNotes = notes; Touch();
    }

    public void SetSchedule(ScheduleMode mode, int? intervalMinutes, string? cronExpression)
    {
        if (mode == ScheduleMode.Interval && intervalMinutes is null or <= 0)
            throw new DomainValidationException("IntervalMinutes obbligatorio (> 0) con ScheduleMode=Interval");
        if (mode == ScheduleMode.Cron && string.IsNullOrWhiteSpace(cronExpression))
            throw new DomainValidationException("CronExpression obbligatoria con ScheduleMode=Cron");
        ScheduleMode = mode;
        IntervalMinutes = mode == ScheduleMode.Interval ? intervalMinutes : null;
        CronExpression = mode == ScheduleMode.Cron ? cronExpression : null;
        Touch();
    }

    /// <summary>Le eccezioni alle regole di rispetto richiedono un motivo tracciato (Ignore robots, UA Browser).</summary>
    public void SetPolicies(
        RobotsPolicy robots, string? robotsReason,
        UserAgentPolicy userAgent, string? userAgentReason)
    {
        if (robots == RobotsPolicy.Ignore && string.IsNullOrWhiteSpace(robotsReason))
            throw new DomainValidationException("Motivo obbligatorio per RobotsPolicy=Ignore");
        if (userAgent == UserAgentPolicy.Browser && string.IsNullOrWhiteSpace(userAgentReason))
            throw new DomainValidationException("Motivo obbligatorio per UserAgentPolicy=Browser");
        RobotsPolicy = robots;
        RobotsExceptionReason = robots == RobotsPolicy.Ignore ? robotsReason : null;
        UserAgentPolicy = userAgent;
        UserAgentExceptionReason = userAgent == UserAgentPolicy.Browser ? userAgentReason : null;
        Touch();
    }

    // ---- Run ----

    public void SetNextRunAt(DateTime? next) { NextRunAt = NormalizeUtc(next); }
    public void RequestManualRun(DateTime now) { ManualRunRequestedAt = now; }
    public void ClearManualRunRequest() { ManualRunRequestedAt = null; }
    public void SetState(string? stateJson) { StateJson = stateJson; }

    /// <summary>Chiude un run: aggiorna ultimo stato, contatore fallimenti e rilascia il lease.</summary>
    public void RecordRunResult(
        RunStatus status, RunTrigger trigger, int found, int eligible, int newCount,
        int? durationMs, string? error, DateTime now)
    {
        LastRunAt = now;
        LastRunStatus = status;
        LastRunTrigger = trigger;
        LastRunFound = found;
        LastRunEligible = eligible;
        LastRunNew = newCount;
        LastRunDurationMs = durationMs;
        LastRunError = Truncate(error);
        if (status is RunStatus.Success or RunStatus.Partial)
        {
            LastSuccessAt = now;
            ConsecutiveFailures = 0;
        }
        else if (status is RunStatus.Error or RunStatus.Blocked)
        {
            ConsecutiveFailures++;
        }
        RunningSince = null;
        RunningBy = null;
        UpdatedAt = now;
    }

    // ---- Compat legacy (design §2.5); spariscono con WP-L1/WP-L2 ----

    [Obsolete("Usare BaseUrl")]
    public string? Url => BaseUrl;
    [Obsolete("Usare LastSuccessAt")]
    public DateTime? LastScrapedAt => LastSuccessAt;
    [Obsolete("Usare ConsecutiveFailures")]
    public int ErrorCount => ConsecutiveFailures;

    // Compat
    public void SetUrl(string url) => SetBaseUrl(url);

    public void RecordSuccess()
    {
        var now = DateTime.UtcNow;
        LastRunAt = now; LastSuccessAt = now; LastRunStatus = RunStatus.Success;
        LastRunError = null; ConsecutiveFailures = 0; UpdatedAt = now;
    }

    public void RecordError()
    {
        var now = DateTime.UtcNow;
        LastRunAt = now; LastRunStatus = RunStatus.Error; ConsecutiveFailures++; UpdatedAt = now;
    }

    public void RecordRun(int found, int eligible, int newCount, string? error = null)
    {
        var now = DateTime.UtcNow;
        LastRunAt = now; LastRunFound = found; LastRunEligible = eligible; LastRunNew = newCount;
        LastRunError = Truncate(error); UpdatedAt = now;
        if (error is null) { LastSuccessAt = now; LastRunStatus = RunStatus.Success; ConsecutiveFailures = 0; }
        else { LastRunStatus = RunStatus.Error; ConsecutiveFailures++; }
    }

    private void Touch() => UpdatedAt = DateTime.UtcNow;

    private static string? Truncate(string? s) =>
        s is { Length: > MaxErrorLength } ? s[..MaxErrorLength] : s;

    private static DateTime? NormalizeUtc(DateTime? v) =>
        v is { Kind: not DateTimeKind.Utc } d ? DateTime.SpecifyKind(d, DateTimeKind.Utc) : v;
}

/// <summary>Chiavi dei due connettori adattatore (design §4.1).</summary>
public static class LegacyConnectorTypes
{
    public const string Bando = "legacy-bando";
    public const string Casting = "legacy-casting";
}

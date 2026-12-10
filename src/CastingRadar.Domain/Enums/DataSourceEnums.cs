using System.Text.Json.Serialization;

namespace CastingRadar.Domain.Enums;

// Enum del livello connettori (docs/analysis/connectors-design.md §2.1). Tutti salvati come stringa.

/// <summary>Output primario di una fonte dati.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DataSourceKind { Casting, Bando, Lead, PageMonitor }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ScheduleMode { Manual, Interval, Cron }

/// <summary>ReportOnly = transitorio legacy (registra le violazioni, non blocca). Ignore richiede un motivo.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RobotsPolicy { Respect, ReportOnly, Ignore }

/// <summary>Browser = UA browser fisso (eccezione documentata, richiede un motivo).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum UserAgentPolicy { Honest, Browser }

/// <summary>Blocked = robots.txt; Skipped = lease gia' occupato.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RunStatus { Never, Running, Success, Partial, Error, Blocked, Skipped }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RunTrigger { Schedule, Manual, Startup }

/// <summary>A chi e' rivolto un bando (design §7). null = non classificato.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum Destinatario { Artista, Compagnia, Ente }

/// <summary>Salute calcolata di una fonte (valutata da DataSourceHealthEvaluator, non persistita).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SourceHealth { Ok, Stale, Failing, Blocked, Disabled, NeverRun }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum Ricorrenza { Annuale, AnniAlterni, Triennale, NonDefinita }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ProgettoTarget { Penelope, LeMani, Entrambi, NonSpecificato }

// Tipi del contratto API "fonti dati" (specchio di CastingRadar.Application/DTOs/DataSourceDtos.cs).
// Enum serializzati come stringa (camelCase sulle proprietà, valori PascalCase).

export type SourceKind = 'Casting' | 'Bando' | 'Lead' | 'PageMonitor';
export type SourceHealth = 'Ok' | 'Stale' | 'Failing' | 'Blocked' | 'Disabled' | 'NeverRun';
export type RunStatus = 'Never' | 'Running' | 'Success' | 'Partial' | 'Error' | 'Blocked' | 'Skipped';
export type RunTrigger = 'Schedule' | 'Manual' | 'Startup';
export type ScheduleMode = 'Manual' | 'Interval' | 'Cron';
export type RobotsPolicy = 'Respect' | 'ReportOnly' | 'Ignore';
export type UserAgentPolicy = 'Honest' | 'Browser';
export type Recurrence = 'Annuale' | 'AnniAlterni' | 'Triennale' | 'NonDefinita';
export type TargetProject = 'Penelope' | 'LeMani' | 'Entrambi' | 'NonSpecificato';
export type CallReliability = 'DaVerificare' | 'Verificato' | 'NonAggiornato';

export interface DataSourceLicense { name?: string | null; url?: string | null; notes?: string | null }

export interface DataSourceLastRun {
  at: string;
  status: RunStatus;
  trigger?: RunTrigger | null;
  found: number;
  eligible: number;
  new: number;
  durationMs?: number | null;
  error?: string | null;
}

export interface DataSource {
  id: number;
  name: string;
  kind: SourceKind;
  connectorType: string;
  baseUrl?: string | null;
  region: string;
  regione?: string | null;
  category?: string | null;
  priority: number;
  isOfficial: boolean;
  isEnabled: boolean;
  scheduleMode: ScheduleMode;
  intervalMinutes?: number | null;
  cronExpression?: string | null;
  nextRunAt?: string | null;
  /** Richiesta di run manuale in coda (non ancora presa in carico dal Worker). */
  manualRunRequestedAt?: string | null;
  license: DataSourceLicense;
  robotsPolicy: RobotsPolicy;
  robotsExceptionReason?: string | null;
  userAgentPolicy: UserAgentPolicy;
  userAgentExceptionReason?: string | null;
  lastRun?: DataSourceLastRun | null;
  lastSuccessAt?: string | null;
  consecutiveFailures: number;
  isRunning: boolean;
  isBuiltIn: boolean;
  health: SourceHealth;
  hasCustomScraper: boolean;
  pendingPageChanges: number;
  callRicorrenteId?: number | null;
  // Solo dettaglio (GET /api/sources/{id}); assenti nella lista
  optionsJson?: string | null;
  notes?: string | null;
  minDelayMs?: number | null;
}

export interface DataSourceRun {
  id: number;
  startedAt: string;
  finishedAt?: string | null;
  trigger: RunTrigger;
  status: RunStatus;
  found: number;
  eligible: number;
  new: number;
  merged: number;
  skipped: number;
  error?: string | null;
  durationMs?: number | null;
}

export interface PageChangeEvent {
  id: number;
  dataSourceId: number;
  sourceName: string;
  url: string;
  title?: string | null;
  detectedAt: string;
  reviewedAt?: string | null;
}

export interface CallRicorrente {
  id: number;
  name: string;
  category: string;
  apertureText: string;
  apertureFromMonth?: number | null;
  apertureToMonth?: number | null;
  recurrence: Recurrence;
  isEstimate: boolean;
  url?: string | null;
  targetProject: TargetProject;
  targetNote?: string | null;
  dataSourceId?: number | null;
  lastCheckedAt?: string | null;
  lastChangeDetectedAt?: string | null;
  hasUnreviewedChange: boolean;
  verifiedAt?: string | null;
  reliability: CallReliability;
  notes?: string | null;
  origin?: string | null;
}

/** Body di PUT /api/sources/{id}: campi omessi = invariati. */
export interface UpdateDataSourceRequest {
  isEnabled?: boolean;
  baseUrl?: string;
  scheduleMode?: ScheduleMode;
  intervalMinutes?: number;
  /** 5 campi, UTC; usata con scheduleMode 'Cron'. */
  cronExpression?: string;
  optionsJson?: string;
  robotsPolicy?: RobotsPolicy;
  robotsExceptionReason?: string;
  userAgentPolicy?: UserAgentPolicy;
  userAgentExceptionReason?: string;
}

/** Body di PUT /api/calls-ricorrenti/{id}. */
export interface UpdateCallRicorrenteRequest {
  apertureText?: string;
  notes?: string;
  reliability?: CallReliability;
  /** ISO 8601. */
  verifiedAt?: string;
}

export interface SourcesQuery { kind?: SourceKind; enabled?: boolean; status?: SourceHealth }

/** Voce di GET /api/sources/health. */
export interface DataSourceHealth {
  id: number;
  name: string;
  kind: SourceKind;
  health: SourceHealth;
  lastSuccessAt?: string | null;
  consecutiveFailures: number;
  pendingPageChanges: number;
}

/** Risposta 202 di POST /api/sources/{id}/run. */
export interface RunRequested { message: string; manualRunRequestedAt: string }

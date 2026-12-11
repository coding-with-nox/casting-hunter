// Contratto API CRM (fonte: src/CastingRadar.Application/DTOs/CrmDtos.cs). Enum come stringhe, date ISO 8601 UTC.

export type StageKey =
  | 'DaQualificare' | 'DaContattare' | 'PrimoContattoEffettuato' | 'InAttesaDiRisposta' | 'RispostaRicevuta'
  | 'ApprofondimentoRichiesto' | 'Trattativa' | 'PropostaInviata' | 'Confermato' | 'Perso'
  | 'DaRicontattareInFuturo' | 'Sospeso';
export type PriorityKey = 'Alta' | 'Media' | 'Bassa';
export type ReliabilityKey = 'DaVerificare' | 'Verificato' | 'NonAggiornato';
export type ActivityStatusKey = 'DaFare' | 'InCorso' | 'Completata' | 'Annullata';
export type ActivityTypeKey =
  | 'RicercaInterlocutore' | 'VerificaDati' | 'EmailIniziale' | 'Telefonata' | 'MessaggioSocial' | 'FollowUp'
  | 'InvioDossier' | 'InvioTrailerVideo' | 'Incontro' | 'Sopralluogo' | 'InvioPropostaEconomica' | 'Negoziazione'
  | 'CandidaturaBando' | 'ConfermaData' | 'PromozioneEvento' | 'ConsuntivoPostEvento' | 'Altro';

export interface CrmLabel<K extends string = string> { key: K; label: string }
export type StageKindKey = 'open' | 'won' | 'lost';
export interface StageMeta extends CrmLabel<StageKey> { kind: StageKindKey }

export interface CrmMeta {
  stages: StageMeta[];
  priorities: CrmLabel<PriorityKey>[];
  activityTypes: CrmLabel<ActivityTypeKey>[];
  activityStatuses: CrmLabel<ActivityStatusKey>[];
  reliabilities: CrmLabel<ReliabilityKey>[];
  productionStatuses: string[];
  campaignStatuses: string[];
  leadSources: string[];
  categoriesByCampaign: Record<string, string[]>;
}

export interface Campaign {
  id: string; name: string; productionId: string; productionTitle: string | null; territory: string | null;
  strategy: string | null; manager: string | null; objectives: string | null; status: string;
  createdAt: string; updatedAt: string;
}

export interface Paged<T> { items: T[]; total: number; page: number; pageSize: number }

export interface OrganizationSummary {
  id: string; name: string; categories: string[]; city: string | null; province: string | null; region: string | null;
  reliability: ReliabilityKey; verifiedAt: string | null; campaignIds: string[];
}

export interface Organization {
  id: string; name: string; categories: string[]; address: string | null; postalCode: string | null; city: string | null;
  province: string | null; region: string | null; country: string | null; website: string | null; email: string | null;
  phone: string | null; capacity: number | null; spacesAndTech: string | null; programming: string | null;
  codiceFiscale: string | null; sourceUrl: string | null; sourceText: string | null; verifiedAt: string | null;
  reliability: ReliabilityKey; notes: string | null; teatroContactName: string | null; campaignIds: string[];
  createdAt: string; updatedAt: string;
}

export interface OrganizationRequest {
  name: string; categories?: string[]; address?: string | null; postalCode?: string | null; city?: string | null;
  province?: string | null; region?: string | null; country?: string | null; website?: string | null;
  email?: string | null; phone?: string | null; capacity?: number | null; spacesAndTech?: string | null;
  programming?: string | null; codiceFiscale?: string | null; sourceUrl?: string | null; sourceText?: string | null;
  verifiedAt?: string | null; reliability?: ReliabilityKey; notes?: string | null; campaignIds?: string[];
}

export interface Contact {
  id: string; firstName: string; lastName: string; role: string | null; organizationId: string; email: string | null;
  phone: string | null; sourceText: string | null; notes: string | null; createdAt: string; updatedAt: string;
}

export interface ContactRequest {
  firstName: string; lastName: string; organizationId: string; role?: string | null; email?: string | null;
  phone?: string | null; sourceText?: string | null; notes?: string | null;
}

export interface OpportunitySummary {
  id: string; campaignId: string; campaignName: string; organizationId: string; organizationName: string;
  stage: StageKey; priority: PriorityKey; probability: number | null; expectedValue: number | null;
  expectedMargin: number | null; lastContactDate: string | null; nextAction: string | null; nextActionDate: string | null;
  organizationReliability: ReliabilityKey;
}

export interface OrganizationDetail { organization: Organization; contacts: Contact[]; opportunities: OpportunitySummary[] }

export interface Opportunity {
  id: string; campaignId: string; campaignName: string; organizationId: string; organizationName: string;
  stage: StageKey; priority: PriorityKey; probability: number | null; expectedValue: number | null;
  expectedCosts: number | null; expectedMargin: number | null; firstContactDate: string | null;
  lastContactDate: string | null; nextAction: string | null; nextActionDate: string | null; lossReason: string | null;
  leadSource: string | null; notes: string | null; createdAt: string; updatedAt: string;
}

export interface StageChange {
  id: string; changedAt: string; ownerId: string | null; fromStage: StageKey | null; toStage: StageKey; note: string | null;
}

export interface OpportunityContact { contactId: string; role: string | null; contact: Contact | null }

export interface Activity {
  id: string; opportunityId: string; type: ActivityTypeKey; title: string; activityAt: string | null;
  dueAt: string | null; status: ActivityStatusKey; outcome: string | null; notes: string | null;
  createdAt: string; updatedAt: string; isNextAction: boolean; isSuggested: boolean;
}

export interface ActivityOverview {
  activity: Activity; campaignId: string; campaignName: string; organizationId: string; organizationName: string;
}

export interface OpportunityDetail {
  opportunity: Opportunity; stageHistory: StageChange[]; contacts: OpportunityContact[]; activities: Activity[];
}

export interface OpportunityRequest {
  campaignId: string; organizationId: string; priority?: PriorityKey; probability?: number | null;
  expectedValue?: number | null; expectedCosts?: number | null; firstContactDate?: string | null;
  lastContactDate?: string | null; nextAction?: string | null; nextActionDate?: string | null;
  leadSource?: string | null; notes?: string | null; contacts?: { contactId: string; role?: string | null }[];
}

export interface ChangeStageRequest { stage: StageKey; note?: string | null; lossReason?: string | null }

export interface ActivityRequest {
  type: ActivityTypeKey; title: string; activityAt?: string | null; dueAt?: string | null;
  status?: ActivityStatusKey; outcome?: string | null; notes?: string | null;
}

export interface OrganizationQuery {
  campaignId?: string; category?: string; region?: string; province?: string; reliability?: ReliabilityKey; q?: string;
  sort?: OrganizationSort; dir?: 'asc' | 'desc'; page?: number; pageSize?: number;
}
export type OrganizationSort = 'name' | 'city' | 'province' | 'region' | 'reliability' | 'updated';

export interface Todo { overdue: ActivityOverview[]; today: ActivityOverview[]; week: ActivityOverview[] }

export type ProposalStatusKey = 'Bozza' | 'Inviata' | 'Accettata' | 'Rifiutata' | 'Sostituita';
export interface Proposal {
  id: string; opportunityId: string; version: number; amount: number | null; currency: string; status: ProposalStatusKey;
  terms: string | null; sentAt: string | null; validUntil: string | null; notes: string | null; createdAt: string; updatedAt: string;
}
export interface ProposalRequest {
  amount?: number | null; status?: ProposalStatusKey; terms?: string | null; sentAt?: string | null;
  validUntil?: string | null; notes?: string | null; currency?: string | null;
}

export type EngagementStatusKey = 'Ipotesi' | 'Opzionata' | 'Confermata' | 'Svolta' | 'Annullata';
export interface Replica {
  id: string; engagementId: string; startsAt: string; endsAt: string | null; location: string | null; notes: string | null;
  status: EngagementStatusKey; icsUid: string | null;
  /** Consuntivo: null finche' non compilato. */
  attendance: number | null; revenue: number | null; actualsNotes: string | null; actualsRecordedAt: string | null;
}
export interface ReplicaActualsRequest { attendance?: number | null; revenue?: number | null; notes?: string | null }
export interface ReplicaCompleteResult { replica: Replica; engagement: Engagement }
export interface Engagement {
  id: string; opportunityId: string; title: string; venue: string | null; status: EngagementStatusKey; notes: string | null;
  replicas: Replica[]; createdAt: string; updatedAt: string;
}
export interface EngagementRequest { title: string; venue?: string | null; status?: EngagementStatusKey; notes?: string | null }
export interface ReplicaRequest {
  startsAt: string; endsAt?: string | null; location?: string | null; notes?: string | null; status?: EngagementStatusKey;
}
export interface CalendarEvent {
  kind: 'replica' | 'activity'; id: string; title: string; start: string; end: string | null; location: string | null;
  replicaStatus: EngagementStatusKey | null; activityStatus: ActivityStatusKey | null; opportunityId: string;
  engagementId: string | null; organizationName: string; campaignName: string;
}
export interface IcsImportResult {
  engagementId: string; imported: number; duplicates: number; skipped: number; recurring: number; warnings: string[];
}

export type MaterialKindKey = 'Video' | 'Audio' | 'Documento' | 'Immagine' | 'Altro';
export interface Material {
  id: string; productionId: string | null; opportunityId: string | null; title: string; url: string | null; kind: MaterialKindKey;
  notes: string | null; createdAt: string; updatedAt: string;
  visibility: MaterialVisibility; approvedVersionId: string | null; approvedVersion: number | null; approvedAt: string | null;
  versions: MaterialVersion[];
}
export type MaterialVisibility = 'Interno' | 'Condivisibile';
export interface MaterialFile { fileName: string; contentType: string; sizeBytes: number }
export interface MaterialVersion { id: string; number: number; url: string | null; notes: string | null; isApproved: boolean; createdAt: string; file: MaterialFile | null }
export interface MaterialVersionRequest { url?: string | null; notes?: string | null }
export interface MaterialQuery { visibility?: MaterialVisibility; approved?: boolean }
export interface MaterialRequest { title: string; url?: string | null; kind?: MaterialKindKey; notes?: string | null; visibility?: MaterialVisibility }

export interface FollowUpSettings { enabled: boolean; cron: string; timeZone: string; firstReminderDays: number; secondReminderDays: number }
export interface DistributionSettings { followUp: FollowUpSettings; lossReasons: string[] }
export type NextStepKey = 'FollowUp1' | 'FollowUp2';
export interface NextStepSuggestion {
  step: NextStepKey; from: string; suggestedDate: string; windowStart: string; windowEnd: string; minBusinessDays: number; maxBusinessDays: number;
}

export type ImapSecurity = 'SslOnConnect' | 'StartTls';
export interface ImapSettings {
  host: string; port: number; security: ImapSecurity; username: string; hasPassword: boolean; folder: string;
  sentFolder: string | null; enabled: boolean; webmailUrlTemplate: string | null; lastSyncAt: string | null;
  lastError: string | null; syncPending: boolean;
}
export interface ImapSettingsRequest {
  host: string; port?: number; security?: ImapSecurity; username: string; password?: string | null; folder?: string;
  sentFolder?: string | null; enabled?: boolean; webmailUrlTemplate?: string | null;
}
export interface ImapTestResult { ok: boolean; error?: string | null }

export interface Email {
  id: string; messageId: string; threadKey: string; direction: 'In' | 'Out'; fromAddress: string; fromName: string | null;
  toAddresses: string; subject: string; sentAt: string; bodyText: string | null; opportunityId: string | null;
  contactId: string | null; linkSource: 'Thread' | 'Address' | 'Manual' | null; webmailUrl: string | null;
}
export interface EmailQuery { opportunityId?: string; contactId?: string; unlinked?: boolean; q?: string; page?: number; pageSize?: number }
export interface EmailTemplate { id: string; name: string; subject: string; body: string; stage: StageKey | null; createdAt: string; updatedAt: string; attachmentKinds: MaterialKindKey[] }
export interface EmailTemplateRequest { name: string; subject?: string | null; body: string; stage?: StageKey | null; attachmentKinds?: MaterialKindKey[] }
export interface RenderedMaterial {
  materialId: string; title: string; kind: MaterialKindKey; versionId: string; versionNumber: number;
  url: string | null; file: { fileName: string; sizeBytes: number } | null;
}
export interface EmailDraft {
  to: string; subject: string; body: string; missingFields: string[]; materials: RenderedMaterial[]; warnings: string[];
}
export interface EmlRequest { opportunityId: string; contactId?: string | null; materialIds?: string[] }

export interface ConversionReport {
  stages: { stage: StageKey; kind: StageKindKey; current: number; reached: number; conversionFromPrevious: number | null }[];
  campaigns: { campaignId: string; campaignName: string; total: number; open: number; won: number; lost: number; winRate: number | null }[];
}
export interface TimesReport {
  stages: { stage: StageKey; samples: number; avgDays: number | null }[];
  avgDaysToWin: number | null; winSamples: number; avgDaysToFirstResponse: number | null; responseSamples: number;
}
export interface PipelineReport {
  stages: { stage: StageKey; count: number; total: number; weighted: number; missingValue: number }[];
  openTotal: number; openWeighted: number; wonTotal: number; openWithoutValue: number; openWithoutProbability: number;
}
export interface ReportQuery { campaignId?: string; from?: string; to?: string }

/** Feed calendario .ics: l'URL segreto compare solo subito dopo la generazione. */
export interface CalendarFeed {
  enabled: boolean;
  url: string | null;
}

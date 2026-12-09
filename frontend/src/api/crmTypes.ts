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

export interface CrmMeta {
  stages: CrmLabel<StageKey>[];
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
  createdAt: string; updatedAt: string;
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
  campaignId?: string; category?: string; region?: string; reliability?: ReliabilityKey; q?: string;
  page?: number; pageSize?: number;
}

import { getAuthToken, refreshAuthToken } from '../auth/keycloak';
import { apiKeyHeaders, handleUnauthorized } from '../auth/apiKey';
import type {
  CalendarFeed, Activity, ActivityOverview, ActivityRequest, CalendarEvent, Campaign, ChangeStageRequest, Contact, ContactRequest,
  ConversionReport, CrmMeta, Email, EmailDraft, EmailQuery, EmailTemplate, EmlRequest, EmailTemplateRequest, Engagement,
  EngagementRequest, IcsImportResult, ImapSettings, ImapSettingsRequest, ImapTestResult, Material, MaterialRequest,
  OpportunityDetail, OpportunityRequest, OpportunitySummary, Organization, OrganizationDetail, OrganizationQuery,
  OrganizationRequest, OrganizationSummary, Paged, PipelineReport, PriorityKey, Proposal, ProposalRequest, Replica,
  DistributionSettings, MaterialQuery, MaterialVersion, MaterialVersionRequest, NextStepKey, NextStepSuggestion, ReliabilityKey, ReplicaActualsRequest, ReplicaCompleteResult, ReplicaRequest, ReportQuery, StageKey, TimesReport, Todo,
} from './crmTypes';
import type { TeatroContact } from './types';

const BASE = '/api/crm';

/** Errore HTTP con il messaggio `{ error }` del server e il corpo (es. `organizationId` nei 409). */
export class CrmApiError extends Error {
  readonly status: number;
  readonly body: Record<string, unknown> | null;
  constructor(status: number, message: string, body: Record<string, unknown> | null) {
    super(message);
    this.name = 'CrmApiError';
    this.status = status;
    this.body = body;
  }
}

async function call<T>(url: string, options?: RequestInit): Promise<T> {
  await refreshAuthToken();
  const token = getAuthToken();
  const res = await fetch(url, {
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...apiKeyHeaders(),
    },
    ...options,
  });
  if (res.status === 401) handleUnauthorized();
  const text = await res.text();
  const isJson = (res.headers.get('content-type') ?? '').includes('json');
  let body: unknown = null;
  if (text && isJson) {
    try { body = JSON.parse(text); } catch { body = null; }
  }
  if (!res.ok) {
    const obj = body && typeof body === 'object' ? (body as Record<string, unknown>) : null;
    const message = typeof obj?.error === 'string' ? obj.error : `${res.status} ${res.statusText}`.trim();
    throw new CrmApiError(res.status, message, obj);
  }
  if (!text) return undefined as T;
  if (!isJson) throw new CrmApiError(res.status, `Endpoint API non disponibile su ${url}`, null);
  return body as T;
}

/** Scarica un file (CSV, .ics) con l'autenticazione e lo salva col nome indicato. */
async function downloadFile(path: string, fallbackName: string, init?: { method?: string; json?: unknown }): Promise<void> {
  await refreshAuthToken();
  const token = getAuthToken();
  const res = await fetch(`${BASE}${path}`, { method: init?.method, body: init?.json !== undefined ? JSON.stringify(init.json) : undefined, headers: { ...(init?.json !== undefined ? { 'Content-Type': 'application/json' } : {}), ...(token ? { Authorization: `Bearer ${token}` } : {}), ...apiKeyHeaders() } });
  if (res.status === 401) handleUnauthorized();
  if (!res.ok) {
    let msg = `Download non riuscito (${res.status})`;
    try { const b = await res.json() as { error?: unknown }; if (typeof b.error === 'string') msg = b.error; } catch { /* corpo non JSON */ }
    throw new CrmApiError(res.status, msg, null);
  }
  const blob = await res.blob();
  const cd = res.headers.get('content-disposition') ?? '';
  const name = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(cd)?.[1];
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = name ? decodeURIComponent(name) : fallbackName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

async function uploadFile<T>(path: string, file: File, method: 'POST' | 'PUT' = 'POST'): Promise<T> {
  await refreshAuthToken();
  const token = getAuthToken();
  const form = new FormData();
  form.append('file', file);
  const res = await fetch(`${BASE}${path}`, { method, body: form, headers: { ...(token ? { Authorization: `Bearer ${token}` } : {}), ...apiKeyHeaders() } });
  if (res.status === 401) handleUnauthorized();
  const text = await res.text();
  let body: Record<string, unknown> | null = null;
  try { body = text ? JSON.parse(text) as Record<string, unknown> : null; } catch { body = null; }
  if (!res.ok) throw new CrmApiError(res.status, typeof body?.error === 'string' ? body.error : `${res.status} ${res.statusText}`.trim(), body);
  return body as T;
}

const request = <T>(path: string, options?: RequestInit) => call<T>(`${BASE}${path}`, options);
const json = (method: string, data: unknown): RequestInit => ({ method, body: JSON.stringify(data) });

function qs(params: Record<string, string | number | boolean | undefined | null>): string {
  const p = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) if (v !== undefined && v !== null && v !== '') p.set(k, String(v));
  const s = p.toString();
  return s ? `?${s}` : '';
}

export const crmApi = {
  getMeta: () => request<CrmMeta>('/meta'),
  getCampaigns: () => request<Campaign[]>('/campaigns'),

  searchOrganizations: (q: OrganizationQuery) => request<Paged<OrganizationSummary>>(`/organizations${qs({ ...q })}`),
  getOrganization: (id: string) => request<OrganizationDetail>(`/organizations/${id}`),
  createOrganization: (r: OrganizationRequest) => request<Organization>('/organizations', json('POST', r)),
  updateOrganization: (id: string, r: OrganizationRequest) => request<Organization>(`/organizations/${id}`, json('PUT', r)),
  importTeatro: (teatroName: string, campaignIds?: string[]) =>
    request<Organization>('/organizations/import-teatro', json('POST', { teatroName, campaignIds })),

  getContacts: (organizationId: string) => request<Contact[]>(`/contacts${qs({ organizationId })}`),
  createContact: (r: ContactRequest) => request<Contact>('/contacts', json('POST', r)),
  updateContact: (id: string, r: ContactRequest) => request<Contact>(`/contacts/${id}`, json('PUT', r)),
  deleteContact: (id: string) => request<void>(`/contacts/${id}`, { method: 'DELETE' }),

  getOpportunities: (f: { campaignId?: string; stage?: StageKey; priority?: PriorityKey; organizationId?: string; reliability?: ReliabilityKey } = {}) =>
    request<OpportunitySummary[]>(`/opportunities${qs({ ...f })}`),
  getOpportunity: (id: string) => request<OpportunityDetail>(`/opportunities/${id}`),
  createOpportunity: (r: OpportunityRequest) => request<OpportunityDetail>('/opportunities', json('POST', r)),
  updateOpportunity: (id: string, r: OpportunityRequest) => request<OpportunityDetail>(`/opportunities/${id}`, json('PUT', r)),
  changeStage: (id: string, r: ChangeStageRequest) => request<OpportunityDetail>(`/opportunities/${id}/stage`, json('POST', r)),

  createActivity: (opportunityId: string, r: ActivityRequest) =>
    request<Activity>(`/opportunities/${opportunityId}/activities`, json('POST', r)),
  updateActivity: (opportunityId: string, activityId: string, r: ActivityRequest) =>
    request<Activity>(`/opportunities/${opportunityId}/activities/${activityId}`, json('PUT', r)),
  getActivitiesDue: (due: 'overdue' | 'today' | 'week') => request<ActivityOverview[]>(`/activities${qs({ due })}`),
  getTodo: () => request<Todo>('/todo'),
  acceptActivity: (opportunityId: string, activityId: string) =>
    request<Activity>(`/opportunities/${opportunityId}/activities/${activityId}/accept`, { method: 'POST' }),

  getProposals: (oppId: string) => request<Proposal[]>(`/opportunities/${oppId}/proposals`),
  createProposal: (oppId: string, r: ProposalRequest) => request<Proposal>(`/opportunities/${oppId}/proposals`, json('POST', r)),
  updateProposal: (oppId: string, id: string, r: ProposalRequest) =>
    request<Proposal>(`/opportunities/${oppId}/proposals/${id}`, json('PUT', r)),

  getEngagements: (oppId: string) => request<Engagement[]>(`/opportunities/${oppId}/engagements`),
  createEngagement: (oppId: string, r: EngagementRequest) => request<Engagement>(`/opportunities/${oppId}/engagements`, json('POST', r)),
  updateEngagement: (id: string, r: EngagementRequest) => request<Engagement>(`/engagements/${id}`, json('PUT', r)),
  deleteEngagement: (id: string) => request<void>(`/engagements/${id}`, { method: 'DELETE' }),
  createReplica: (engId: string, r: ReplicaRequest) => request<Replica>(`/engagements/${engId}/replicas`, json('POST', r)),
  updateReplica: (engId: string, id: string, r: ReplicaRequest) => request<Replica>(`/engagements/${engId}/replicas/${id}`, json('PUT', r)),
  deleteReplica: (engId: string, id: string) => request<void>(`/engagements/${engId}/replicas/${id}`, { method: 'DELETE' }),
  downloadReplicaIcs: (engId: string, id: string) => downloadFile(`/engagements/${engId}/replicas/${id}/export.ics`, 'replica.ics'),
  getCalendar: (q: { from?: string; to?: string; activities?: boolean }) => request<CalendarEvent[]>(`/calendar${qs({ ...q })}`),
  downloadCalendarIcs: (q: { from?: string; to?: string } = {}) => downloadFile(`/calendar/export.ics${qs({ ...q })}`, 'calendario.ics'),
  importIcs: (file: File, q: { opportunityId: string; engagementId?: string; title?: string }) =>
    uploadFile<IcsImportResult>(`/calendar/import${qs({ ...q })}`, file),

  getMaterials: (scope: 'productions' | 'opportunities', id: string, f: MaterialQuery = {}) =>
    request<Material[]>(`/${scope}/${id}/materials${qs({ visibility: f.visibility, approved: f.approved ? 'true' : undefined })}`),
  createMaterialVersion: (id: string, r: MaterialVersionRequest) => request<Material>(`/materials/${id}/versions`, json('POST', r)),
  approveMaterialVersion: (id: string, versionId: string) => request<Material>(`/materials/${id}/versions/${versionId}/approve`, { method: 'POST' }),
  removeMaterialApproval: (id: string) => request<Material>(`/materials/${id}/approval`, { method: 'DELETE' }),
  deleteMaterialVersion: (id: string, versionId: string) => request<Material>(`/materials/${id}/versions/${versionId}`, { method: 'DELETE' }),

  uploadMaterialFile: (id: string, versionId: string, file: File) =>
    uploadFile<MaterialVersion>(`/materials/${id}/versions/${versionId}/file`, file, 'PUT'),
  removeMaterialFile: (id: string, versionId: string) => request<void>(`/materials/${id}/versions/${versionId}/file`, { method: 'DELETE' }),
  downloadMaterialFile: (id: string, versionId: string, fallbackName: string) => downloadFile(`/materials/${id}/versions/${versionId}/file`, fallbackName),

  getDistributionSettings: () => request<DistributionSettings>('/settings/distribuzione'),
  saveDistributionSettings: (r: DistributionSettings) => request<DistributionSettings>('/settings/distribuzione', json('PUT', r)),
  getNextStep: (step: NextStepKey, from?: string) => request<NextStepSuggestion>(`/next-step${qs({ step, from })}`),
  completeReplica: (engId: string, id: string, r: ReplicaActualsRequest) =>
    request<ReplicaCompleteResult>(`/engagements/${engId}/replicas/${id}/complete`, json('POST', r)),
  saveReplicaActuals: (engId: string, id: string, r: ReplicaActualsRequest) =>
    request<Replica>(`/engagements/${engId}/replicas/${id}/actuals`, json('PUT', r)),
  createMaterial: (scope: 'productions' | 'opportunities', id: string, r: MaterialRequest) =>
    request<Material>(`/${scope}/${id}/materials`, json('POST', r)),
  updateMaterial: (id: string, r: MaterialRequest) => request<Material>(`/materials/${id}`, json('PUT', r)),
  deleteMaterial: (id: string) => request<void>(`/materials/${id}`, { method: 'DELETE' }),

  getImapSettings: () => request<ImapSettings>('/settings/imap'),
  saveImapSettings: (r: ImapSettingsRequest) => request<ImapSettings>('/settings/imap', json('PUT', r)),
  testImap: (r: ImapSettingsRequest) => request<ImapTestResult>('/settings/imap/test', json('POST', r)),
  getCalendarFeed: () => request<CalendarFeed>('/settings/calendar-feed'),
  rotateCalendarFeed: () => request<CalendarFeed>('/settings/calendar-feed/rotate', { method: 'POST' }),
  disableCalendarFeed: () => request<void>('/settings/calendar-feed', { method: 'DELETE' }),
  syncEmails: () => request<ImapSettings>('/emails/sync', { method: 'POST' }),
  getEmails: (q: EmailQuery) => request<Paged<Email>>(`/emails${qs({ ...q })}`),
  getEmail: (id: string) => request<Email>(`/emails/${id}`),
  linkEmail: (id: string, r: { opportunityId?: string | null; contactId?: string | null }) =>
    request<Email>(`/emails/${id}/link`, json('PUT', r)),
  getEmailTemplates: () => request<EmailTemplate[]>('/email-templates'),
  createEmailTemplate: (r: EmailTemplateRequest) => request<EmailTemplate>('/email-templates', json('POST', r)),
  updateEmailTemplate: (id: string, r: EmailTemplateRequest) => request<EmailTemplate>(`/email-templates/${id}`, json('PUT', r)),
  deleteEmailTemplate: (id: string) => request<void>(`/email-templates/${id}`, { method: 'DELETE' }),
  renderEmailTemplate: (id: string, r: { opportunityId: string; contactId?: string | null }) =>
    request<EmailDraft>(`/email-templates/${id}/render`, json('POST', r)),
  downloadEmailEml: (id: string, r: EmlRequest) => downloadFile(`/email-templates/${id}/eml`, 'bozza.eml', { method: 'POST', json: r }),

  getConversionReport: (q: ReportQuery) => request<ConversionReport>(`/reports/conversion${qs({ ...q })}`),
  getTimesReport: (q: ReportQuery) => request<TimesReport>(`/reports/times${qs({ ...q })}`),
  getPipelineReport: (campaignId?: string) => request<PipelineReport>(`/reports/pipeline${qs({ campaignId })}`),
  downloadCsv: (kind: 'opportunities' | 'organizations' | 'contacts') => downloadFile(`/export/${kind}.csv`, `${kind}.csv`),

  /** Contatti teatri raccolti in Bandi (endpoint non-CRM) per l'importazione. */
  getTeatroContacts: () => call<TeatroContact[]>('/api/teatri/contatti'),
  getTeatroRegions: () => call<string[]>('/api/teatri/regioni'),
};


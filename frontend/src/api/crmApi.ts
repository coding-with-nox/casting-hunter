import { getAuthToken, refreshAuthToken } from '../auth/keycloak';
import type {
  Activity, ActivityOverview, ActivityRequest, Campaign, ChangeStageRequest, Contact, ContactRequest, CrmMeta,
  OpportunityDetail, OpportunityRequest, OpportunitySummary, Organization, OrganizationDetail,
  OrganizationQuery, OrganizationRequest, OrganizationSummary, Paged, PriorityKey, StageKey,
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
    },
    ...options,
  });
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

const request = <T>(path: string, options?: RequestInit) => call<T>(`${BASE}${path}`, options);
const json = (method: string, data: unknown): RequestInit => ({ method, body: JSON.stringify(data) });

function qs(params: Record<string, string | number | undefined | null>): string {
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

  getOpportunities: (f: { campaignId?: string; stage?: StageKey; priority?: PriorityKey; organizationId?: string } = {}) =>
    request<OpportunitySummary[]>(`/opportunities${qs({ ...f })}`),
  getOpportunity: (id: string) => request<OpportunityDetail>(`/opportunities/${id}`),
  createOpportunity: (r: OpportunityRequest) => request<OpportunityDetail>('/opportunities', json('POST', r)),
  updateOpportunity: (id: string, r: OpportunityRequest) => request<OpportunityDetail>(`/opportunities/${id}`, json('PUT', r)),
  changeStage: (id: string, r: ChangeStageRequest) => request<OpportunityDetail>(`/opportunities/${id}/stage`, json('POST', r)),

  createActivity: (opportunityId: string, r: ActivityRequest) =>
    request<Activity>(`/opportunities/${opportunityId}/activities`, json('POST', r)),
  updateActivity: (opportunityId: string, activityId: string, r: ActivityRequest) =>
    request<Activity>(`/opportunities/${opportunityId}/activities/${activityId}`, json('PUT', r)),
  getActivitiesDue: (due: 'overdue' | 'week') => request<ActivityOverview[]>(`/activities${qs({ due })}`),

  /** Contatti teatri raccolti in Bandi (endpoint non-CRM) per l'importazione. */
  getTeatroContacts: () => call<TeatroContact[]>('/api/teatri/contatti'),
  getTeatroRegions: () => call<string[]>('/api/teatri/regioni'),
};


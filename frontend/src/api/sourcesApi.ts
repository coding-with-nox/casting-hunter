import { getAuthToken, refreshAuthToken } from '../auth/keycloak';
import { apiKeyHeaders, handleUnauthorized } from '../auth/apiKey';
import type {
  CallRicorrente, DataSource, DataSourceHealth, DataSourceRun, PageChangeEvent, RunRequested, SourcesQuery, UpdateCallRicorrenteRequest, UpdateDataSourceRequest,
} from './sourcesTypes';

/** Errore HTTP con il messaggio `{ message }` / `{ error }` del server. */
export class SourcesApiError extends Error {
  readonly status: number;
  /** Errori di validazione per campo (422 `{ message, errors: { campo: testo } }`). */
  readonly fieldErrors: Record<string, string>;
  constructor(status: number, message: string, fieldErrors: Record<string, string> = {}) {
    super(message);
    this.name = 'SourcesApiError';
    this.status = status;
    this.fieldErrors = fieldErrors;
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
    const serverMessage = typeof obj?.message === 'string' ? obj.message : typeof obj?.error === 'string' ? obj.error : null;
    const rawErrors = obj?.errors && typeof obj.errors === 'object' ? (obj.errors as Record<string, unknown>) : {};
    const fieldErrors: Record<string, string> = {};
    for (const [k, v] of Object.entries(rawErrors)) if (typeof v === 'string') fieldErrors[k] = v;
    throw new SourcesApiError(res.status, serverMessage ?? `${res.status} ${res.statusText}`.trim(), fieldErrors);
  }
  if (!text) return undefined as T;
  if (!isJson) throw new SourcesApiError(res.status, `Endpoint API non disponibile su ${url}`);
  return body as T;
}

const json = (method: string, data: unknown): RequestInit => ({ method, body: JSON.stringify(data) });

function qs(params: Record<string, string | number | boolean | undefined>): string {
  const p = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) if (v !== undefined && v !== '') p.set(k, String(v));
  const s = p.toString();
  return s ? `?${s}` : '';
}

export interface SourcesApi {
  listSources: (q?: SourcesQuery) => Promise<DataSource[]>;
  getSource: (id: number) => Promise<DataSource>;
  getRuns: (id: number, take: number) => Promise<DataSourceRun[]>;
  /** 202 = richiesta accodata; 409 = disabilitata o già in esecuzione; 429 = rate limit. */
  requestRun: (id: number) => Promise<RunRequested | void>;
  getHealth: () => Promise<DataSourceHealth[]>;
  /** Restituisce il dettaglio aggiornato; 422 con `fieldErrors` se i dati non sono validi. */
  updateSource: (id: number, r: UpdateDataSourceRequest) => Promise<DataSource>;
  getPageChanges: (opts?: { reviewed?: boolean }) => Promise<PageChangeEvent[]>;
  getSourcePageChanges: (sourceId: number) => Promise<PageChangeEvent[]>;
  reviewPageChange: (id: number, reviewed: boolean) => Promise<void>;
  listCalls: () => Promise<CallRicorrente[]>;
  getCall: (id: number) => Promise<CallRicorrente>;
  updateCall: (id: number, r: UpdateCallRicorrenteRequest) => Promise<CallRicorrente>;
}

const realApi: SourcesApi = {
  listSources: q => call<DataSource[]>(`/api/sources${qs({ kind: q?.kind, enabled: q?.enabled, status: q?.status })}`),
  getSource: id => call<DataSource>(`/api/sources/${id}`),
  getRuns: (id, take) => call<DataSourceRun[]>(`/api/sources/${id}/runs${qs({ take })}`),
  requestRun: id => call<RunRequested>(`/api/sources/${id}/run`, { method: 'POST' }),
  getHealth: () => call<DataSourceHealth[]>('/api/sources/health'),
  updateSource: (id, r) => call<DataSource>(`/api/sources/${id}`, json('PUT', r)),
  getPageChanges: opts => call<PageChangeEvent[]>(`/api/sources/page-changes${qs({ reviewed: opts?.reviewed })}`),
  getSourcePageChanges: id => call<PageChangeEvent[]>(`/api/sources/${id}/page-changes`),
  reviewPageChange: (id, reviewed) => call<void>(`/api/sources/page-changes/${id}`, json('PUT', { reviewed })),
  listCalls: () => call<CallRicorrente[]>('/api/calls-ricorrenti'),
  getCall: id => call<CallRicorrente>(`/api/calls-ricorrenti/${id}`),
  updateCall: (id, r) => call<CallRicorrente>(`/api/calls-ricorrenti/${id}`, json('PUT', r)),
};

// Mock locale: solo in sviluppo (`VITE_SOURCES_MOCK=true npm run dev`). In produzione
// `import.meta.env.DEV` è false, il ramo viene eliminato e il file mock non entra nel bundle.
const mockApi: Promise<SourcesApi> | null =
  import.meta.env.DEV && import.meta.env.VITE_SOURCES_MOCK === 'true'
    ? import('./sourcesMock').then(m => m.mockSourcesApi)
    : null;

const pick = async (): Promise<SourcesApi> => (mockApi ? mockApi : realApi);

export const sourcesApi: SourcesApi = {
  listSources: async q => (await pick()).listSources(q),
  getSource: async id => (await pick()).getSource(id),
  getRuns: async (id, take) => (await pick()).getRuns(id, take),
  requestRun: async id => (await pick()).requestRun(id),
  getHealth: async () => (await pick()).getHealth(),
  updateSource: async (id, r) => (await pick()).updateSource(id, r),
  getPageChanges: async opts => (await pick()).getPageChanges(opts),
  getSourcePageChanges: async id => (await pick()).getSourcePageChanges(id),
  reviewPageChange: async (id, reviewed) => (await pick()).reviewPageChange(id, reviewed),
  listCalls: async () => (await pick()).listCalls(),
  getCall: async id => (await pick()).getCall(id),
  updateCall: async (id, r) => (await pick()).updateCall(id, r),
};

import { getAuthToken, refreshAuthToken } from '../auth/keycloak';
import type {
  CallRicorrente, DataSource, DataSourceRun, PageChangeEvent, SourcesQuery, UpdateCallRicorrenteRequest, UpdateDataSourceRequest,
} from './sourcesTypes';

/** Errore HTTP con il messaggio `{ message }` / `{ error }` del server. */
export class SourcesApiError extends Error {
  readonly status: number;
  constructor(status: number, message: string) {
    super(message);
    this.name = 'SourcesApiError';
    this.status = status;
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
    const serverMessage = typeof obj?.message === 'string' ? obj.message : typeof obj?.error === 'string' ? obj.error : null;
    throw new SourcesApiError(res.status, serverMessage ?? `${res.status} ${res.statusText}`.trim());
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
  requestRun: (id: number) => Promise<void>;
  updateSource: (id: number, r: UpdateDataSourceRequest) => Promise<void>;
  getPageChanges: (opts?: { reviewed?: boolean }) => Promise<PageChangeEvent[]>;
  getSourcePageChanges: (sourceId: number) => Promise<PageChangeEvent[]>;
  reviewPageChange: (id: number, reviewed: boolean) => Promise<void>;
  listCalls: () => Promise<CallRicorrente[]>;
  getCall: (id: number) => Promise<CallRicorrente>;
  updateCall: (id: number, r: UpdateCallRicorrenteRequest) => Promise<void>;
}

const realApi: SourcesApi = {
  listSources: q => call<DataSource[]>(`/api/sources${qs({ kind: q?.kind, enabled: q?.enabled })}`),
  getSource: id => call<DataSource>(`/api/sources/${id}`),
  getRuns: (id, take) => call<DataSourceRun[]>(`/api/sources/${id}/runs${qs({ take })}`),
  requestRun: id => call<void>(`/api/sources/${id}/run`, { method: 'POST' }),
  updateSource: (id, r) => call<void>(`/api/sources/${id}`, json('PUT', r)),
  getPageChanges: opts => call<PageChangeEvent[]>(`/api/sources/page-changes${qs({ reviewed: opts?.reviewed })}`),
  getSourcePageChanges: id => call<PageChangeEvent[]>(`/api/sources/${id}/page-changes`),
  reviewPageChange: (id, reviewed) => call<void>(`/api/sources/page-changes/${id}`, json('PUT', { reviewed })),
  listCalls: () => call<CallRicorrente[]>('/api/calls-ricorrenti'),
  getCall: id => call<CallRicorrente>(`/api/calls-ricorrenti/${id}`),
  updateCall: (id, r) => call<void>(`/api/calls-ricorrenti/${id}`, json('PUT', r)),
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
  updateSource: async (id, r) => (await pick()).updateSource(id, r),
  getPageChanges: async opts => (await pick()).getPageChanges(opts),
  getSourcePageChanges: async id => (await pick()).getSourcePageChanges(id),
  reviewPageChange: async (id, reviewed) => (await pick()).reviewPageChange(id, reviewed),
  listCalls: async () => (await pick()).listCalls(),
  getCall: async id => (await pick()).getCall(id),
  updateCall: async (id, r) => (await pick()).updateCall(id, r),
};

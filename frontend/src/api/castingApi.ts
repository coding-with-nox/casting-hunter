import type { BandiPlan, Bando, BandoKeywordExclusion, BandoScrapeResult, BandoSource, CastingCall, FilterState, SourceStatus, Stats, TeatroContact, TeatroScrapeResult, UserProfile } from './types';
import { getAuthToken, refreshAuthToken } from '../auth/keycloak';
import { apiKeyHeaders, handleUnauthorized } from '../auth/apiKey';

const BASE = '/api';

export class ApiError extends Error {
  status: number;
  constructor(status: number, statusText: string) {
    super(`${status} ${statusText}`);
    this.name = 'ApiError';
    this.status = status;
  }
}

export async function requestWithHeaders<T>(path: string, options?: RequestInit): Promise<{ data: T; headers: Headers }> {
  await refreshAuthToken();
  const token = getAuthToken();
  const res = await fetch(`${BASE}${path}`, {
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...apiKeyHeaders(),
    },
    ...options,
  });
  if (res.status === 401) handleUnauthorized();
  if (!res.ok) throw new ApiError(res.status, res.statusText);

  const contentType = res.headers.get('content-type') ?? '';
  const text = await res.text();
  if (!text) return { data: undefined as T, headers: res.headers };

  if (!contentType.includes('application/json')) {
    const preview = text.trim().slice(0, 80).toLowerCase();
    if (preview.startsWith('<!doctype') || preview.startsWith('<html') || preview.startsWith('<')) {
      throw new Error(`Endpoint API non disponibile su ${path}`);
    }

    throw new Error(`Risposta non JSON ricevuta da ${path}`);
  }

  return { data: JSON.parse(text) as T, headers: res.headers };
}

export async function request<T>(path: string, options?: RequestInit): Promise<T> {
  return (await requestWithHeaders<T>(path, options)).data;
}

function parseExcludedCount(headers: Headers): number {
  const n = Number.parseInt(headers.get('X-Excluded-Count') ?? '0', 10);
  return Number.isFinite(n) && n > 0 ? n : 0;
}

export const castingApi = {
  async getCastings(filter?: FilterState): Promise<CastingCall[]> {
    return (await castingApi.getCastingsPage(filter)).items;
  },

  /** Come getCastings, in più il numero di esclusi dai tag (header X-Excluded-Count). */
  async getCastingsPage(filter?: FilterState): Promise<{ items: CastingCall[]; excludedCount: number }> {
    const params = new URLSearchParams();
    if (filter?.keywords) params.set('keywords', filter.keywords);
    if (filter?.types?.length) params.set('types', filter.types.join(','));
    if (filter?.regions?.length) params.set('regions', filter.regions.join(','));
    if (filter?.onlyPaid) params.set('onlyPaid', 'true');
    if (filter?.gender) params.set('gender', filter.gender);
    if (filter?.showHidden) params.set('showHidden', 'true');
    if (filter?.showExcluded) params.set('showExcluded', 'true');
    const qs = params.toString();
    const { data, headers } = await requestWithHeaders<CastingCall[]>(`/castings${qs ? `?${qs}` : ''}`);
    return { items: data, excludedCount: parseExcludedCount(headers) };
  },

  getCasting(id: string): Promise<CastingCall> {
    return request<CastingCall>(`/castings/${id}`);
  },

  toggleFavorite(id: string): Promise<void> {
    return request<void>(`/castings/${id}/favorite`, { method: 'POST' });
  },

  markApplied(id: string): Promise<void> {
    return request<void>(`/castings/${id}/applied`, { method: 'POST' });
  },

  unmarkApplied(id: string): Promise<void> {
    return request<void>(`/castings/${id}/applied`, { method: 'DELETE' });
  },

  toggleHidden(id: string): Promise<void> {
    return request<void>(`/castings/${id}/hidden`, { method: 'POST' });
  },

  getSources(): Promise<SourceStatus[]> {
    return request<SourceStatus[]>('/sources?kind=Casting');
  },

  toggleSourceEnabled(name: string, enabled: boolean): Promise<void> {
    return request<void>(`/sources/${encodeURIComponent(name)}/enabled?enabled=${enabled}`, { method: 'PATCH' });
  },

  deleteSource(name: string): Promise<void> {
    return request<void>(`/sources/${encodeURIComponent(name)}`, { method: 'DELETE' });
  },

  updateSource(name: string, data: { url?: string; region?: string }): Promise<SourceStatus> {
    return request<SourceStatus>(`/sources/${encodeURIComponent(name)}`, {
      method: 'PUT',
      body: JSON.stringify(data),
    });
  },

  createSource(name: string, url: string, region: string): Promise<SourceStatus> {
    return request<SourceStatus>('/sources', {
      method: 'POST',
      body: JSON.stringify({ name, url, region }),
    });
  },

  scrapeAll(): Promise<{ totalFound: number; totalNew: number }> {
    return request('/sources/scrape-all', { method: 'POST' });
  },

  scrapeSource(name: string): Promise<{ totalFound: number; totalNew: number }> {
    return request(`/sources/${name}/scrape`, { method: 'POST' });
  },

  getProfile(): Promise<UserProfile> {
    return request<UserProfile>('/profile');
  },

  updateProfile(profile: Partial<UserProfile>): Promise<UserProfile> {
    return request<UserProfile>('/profile', {
      method: 'PUT',
      body: JSON.stringify(profile),
    });
  },

  getStats(): Promise<Stats> {
    return request<Stats>('/stats');
  },

  getBandiPlan(): Promise<BandiPlan> {
    return request<BandiPlan>('/bandi/plan');
  },

  async getBandi(userStatus?: string, showExcluded?: boolean): Promise<{ items: Bando[]; excludedCount: number }> {
    const params = new URLSearchParams();
    if (userStatus) params.set('userStatus', userStatus);
    if (showExcluded) params.set('showExcluded', 'true');
    const qs = params.toString();
    const { data, headers } = await requestWithHeaders<Bando[]>(`/bandi${qs ? `?${qs}` : ''}`);
    return { items: data, excludedCount: parseExcludedCount(headers) };
  },

  setBandoUserStatus(id: string, status: 'Considerato' | 'Escluso' | null): Promise<Bando> {
    return request<Bando>(`/bandi/${id}/user-status`, {
      method: 'PATCH',
      body: JSON.stringify({ status }),
    });
  },

  getBando(id: string): Promise<Bando> {
    return request<Bando>(`/bandi/${id}`);
  },

  getBandiSources(regione?: string): Promise<BandoSource[]> {
    const qs = regione ? `?regione=${encodeURIComponent(regione)}` : '';
    return request<BandoSource[]>(`/bandi/sources${qs}`);
  },

  toggleBandoSourceEnabled(name: string, enabled: boolean): Promise<void> {
    return request<void>(`/bandi/sources/${encodeURIComponent(name)}/enabled?enabled=${enabled}`, { method: 'PATCH' });
  },

  updateBandoSource(name: string, data: { baseUrl?: string; regione?: string }): Promise<BandoSource> {
    return request<BandoSource>(`/bandi/sources/${encodeURIComponent(name)}`, {
      method: 'PUT',
      body: JSON.stringify(data),
    });
  },

  deleteBandoSource(id: number): Promise<void> {
    return request<void>(`/bandi/sources/${id}`, { method: 'DELETE' });
  },

  createCuratedBandoSource(data: { name: string; baseUrl: string; priority?: number; isOfficial?: boolean; regione?: string }): Promise<BandoSource> {
    return request<BandoSource>('/bandi/sources/curated', {
      method: 'POST',
      body: JSON.stringify(data),
    });
  },

  scrapeBandiP1(): Promise<BandoScrapeResult> {
    return request<BandoScrapeResult>('/bandi/scrape-p1', { method: 'POST' });
  },

  scrapeBandiP2(): Promise<BandoScrapeResult> {
    return request<BandoScrapeResult>('/bandi/scrape-p2', { method: 'POST' });
  },

  scrapeBandiP3(): Promise<BandoScrapeResult> {
    return request<BandoScrapeResult>('/bandi/scrape-p3', { method: 'POST' });
  },

  getExclusions(): Promise<BandoKeywordExclusion[]> {
    return request<BandoKeywordExclusion[]>('/bandi/exclusions');
  },

  addExclusion(word: string): Promise<{ word: string }> {
    return request<{ word: string }>('/bandi/exclusions', {
      method: 'POST',
      body: JSON.stringify({ word }),
    });
  },

  deleteExclusion(word: string): Promise<void> {
    return request<void>(`/bandi/exclusions/${encodeURIComponent(word)}`, { method: 'DELETE' });
  },

  // ── Teatro contacts ──────────────────────────────────────────────────────
  getTeatroContacts(regione?: string): Promise<TeatroContact[]> {
    const qs = regione ? `?regione=${encodeURIComponent(regione)}` : '';
    return request<TeatroContact[]>(`/teatri/contatti${qs}`);
  },

  scrapeTeatroContacts(regione?: string): Promise<TeatroScrapeResult> {
    const qs = regione ? `?regione=${encodeURIComponent(regione)}` : '';
    return request<TeatroScrapeResult>(`/teatri/contatti/scrape${qs}`, { method: 'POST' });
  },

  updateTeatroContact(name: string, data: { website?: string; email?: string; phone?: string; address?: string; notes?: string }): Promise<TeatroContact> {
    return request<TeatroContact>(`/teatri/contatti/${encodeURIComponent(name)}`, {
      method: 'PUT',
      body: JSON.stringify(data),
    });
  },

  deleteTeatroContact(name: string): Promise<void> {
    return request<void>(`/teatri/contatti/${encodeURIComponent(name)}`, { method: 'DELETE' });
  },

  getTeatroRegioni(): Promise<string[]> {
    return request<string[]>('/teatri/regioni');
  },
};

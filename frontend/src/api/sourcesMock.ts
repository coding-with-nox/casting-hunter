// SOLO SVILUPPO: mock in memoria del contratto /api/sources e /api/calls-ricorrenti.
// Caricato da sourcesApi.ts solo con `VITE_SOURCES_MOCK=true` e `import.meta.env.DEV`;
// non entra nel bundle di produzione.
import { SourcesApiError, type SourcesApi } from './sourcesApi';
import type {
  CallRicorrente, DataSource, DataSourceRun, PageChangeEvent, RunStatus, SourceHealth, SourceKind,
} from './sourcesTypes';

const H = 3_600_000;
const iso = (offsetMs: number) => new Date(Date.now() + offsetMs).toISOString();
const delay = <T,>(v: T, ms = 250) => new Promise<T>(r => setTimeout(() => r(v), ms));

function src(
  id: number, name: string, kind: SourceKind, connectorType: string, health: SourceHealth, extra: Partial<DataSource> = {},
): DataSource {
  return {
    id, name, kind, connectorType, baseUrl: `https://example.org/${connectorType}`, region: 'Italy', regione: 'Italia', category: 'P1',
    priority: 10, isOfficial: true, isEnabled: health !== 'Disabled', scheduleMode: 'Interval', intervalMinutes: 720,
    nextRunAt: iso(4 * H), manualRunRequestedAt: null,
    license: { name: 'CC BY 4.0', url: 'https://creativecommons.org/licenses/by/4.0/', notes: `Dati: ${name}, CC BY 4.0` },
    robotsPolicy: 'Respect', robotsExceptionReason: null, userAgentPolicy: 'Honest', userAgentExceptionReason: null,
    lastRun: { at: iso(-2 * H), status: 'Success', trigger: 'Schedule', found: 12, eligible: 8, new: 3, durationMs: 42_000, error: null },
    lastSuccessAt: iso(-2 * H), consecutiveFailures: 0, isRunning: false, isBuiltIn: true, health, hasCustomScraper: false,
    pendingPageChanges: 0, callRicorrenteId: null, optionsJson: '{ "cpv": ["92312000"], "pageSize": 50 }', notes: null, minDelayMs: 1000,
    ...extra,
  };
}

let sources: DataSource[] = [
  src(1, 'ANAC PVL', 'Bando', 'anac-pvl', 'Ok', {
    userAgentPolicy: 'Browser', userAgentExceptionReason: 'Il portale ANAC rifiuta gli User-Agent non da browser (verificato a mano).',
  }),
  src(2, 'EU SEDIA', 'Bando', 'eu-sedia', 'Failing', {
    region: 'Europe', regione: 'Europa', consecutiveFailures: 3,
    lastRun: { at: iso(-26 * H), status: 'Error', trigger: 'Schedule', found: 0, eligible: 0, new: 0, durationMs: 12_000, error: 'HTTP 503 (Service Unavailable)' },
    lastSuccessAt: iso(-80 * H),
  }),
  src(3, 'Casting Italia', 'Casting', 'legacy-casting', 'Ok', {
    scheduleMode: 'Interval', intervalMinutes: 360, license: { name: null, url: null, notes: null }, robotsPolicy: 'ReportOnly',
    isOfficial: false,
  }),
  src(4, 'Regione Toscana - Bandi', 'PageMonitor', 'page-monitor', 'Stale', {
    regione: 'Toscana', intervalMinutes: 10_080, nextRunAt: iso(5 * 24 * H), pendingPageChanges: 2, callRicorrenteId: 1,
    license: { name: null, url: null, notes: null },
    lastRun: { at: iso(-9 * 24 * H), status: 'Success', trigger: 'Schedule', found: 1, eligible: 1, new: 0, durationMs: 1800, error: null },
    lastSuccessAt: iso(-9 * 24 * H),
  }),
  src(5, 'MiC - DG Spettacolo', 'PageMonitor', 'page-monitor', 'Ok', {
    intervalMinutes: 10_080, nextRunAt: iso(3 * 24 * H), pendingPageChanges: 1, callRicorrenteId: 2,
    license: { name: null, url: null, notes: null },
  }),
  src(6, 'incentivi.gov.it', 'Bando', 'incentivi-gov', 'Blocked', {
    robotsPolicy: 'Respect', lastRun: { at: iso(-5 * H), status: 'Blocked', trigger: 'Schedule', found: 0, eligible: 0, new: 0, durationMs: 300, error: 'Bloccata da robots.txt' },
  }),
  src(7, 'Giovanisì', 'Bando', 'giovanisi-wp', 'Disabled', { isEnabled: false, nextRunAt: null }),
  src(8, 'OpenCoesione', 'Lead', 'opencoesione', 'NeverRun', { lastRun: null, lastSuccessAt: null, intervalMinutes: 43_200, scheduleMode: 'Manual', nextRunAt: null }),
];

const runsBySource = new Map<number, DataSourceRun[]>();
function runsOf(id: number): DataSourceRun[] {
  let r = runsBySource.get(id);
  if (!r) {
    const statuses: RunStatus[] = ['Success', 'Success', 'Partial', 'Success', 'Error', 'Success'];
    r = Array.from({ length: 12 }, (_, i) => ({
      id: id * 100 + i, startedAt: iso(-(i + 1) * 12 * H), finishedAt: iso(-(i + 1) * 12 * H + 40_000),
      trigger: i % 5 === 3 ? 'Manual' : 'Schedule', status: statuses[i % statuses.length],
      found: 12 - i % 4, eligible: 8, new: i % 4, merged: 2, skipped: 3,
      error: statuses[i % statuses.length] === 'Error' ? 'HTTP 503 (Service Unavailable)' : null, durationMs: 42_000 - i * 1500,
    }));
    runsBySource.set(id, r);
  }
  return r;
}

let changes: PageChangeEvent[] = [
  { id: 1, dataSourceId: 4, sourceName: 'Regione Toscana - Bandi', url: 'https://www.regione.toscana.it/spettacolo', title: 'Bandi spettacolo', detectedAt: iso(-30 * H), reviewedAt: null },
  { id: 2, dataSourceId: 4, sourceName: 'Regione Toscana - Bandi', url: 'https://www.regione.toscana.it/spettacolo', title: null, detectedAt: iso(-8 * 24 * H), reviewedAt: null },
  { id: 3, dataSourceId: 5, sourceName: 'MiC - DG Spettacolo', url: 'https://spettacolo.cultura.gov.it/bandi', title: null, detectedAt: iso(-3 * 24 * H), reviewedAt: null },
  { id: 4, dataSourceId: 5, sourceName: 'MiC - DG Spettacolo', url: 'https://spettacolo.cultura.gov.it/bandi', title: null, detectedAt: iso(-40 * 24 * H), reviewedAt: iso(-39 * 24 * H) },
];

function syncPending() {
  sources = sources.map(s => (s.kind === 'PageMonitor'
    ? { ...s, pendingPageChanges: changes.filter(c => c.dataSourceId === s.id && !c.reviewedAt).length }
    : s));
}

let calls: CallRicorrente[] = [
  {
    id: 1, name: 'Contributi Regione Toscana', category: 'Contributo', apertureText: 'feb→mar', apertureFromMonth: 2, apertureToMonth: 3,
    recurrence: 'Annuale', isEstimate: true, url: 'https://www.regione.toscana.it/spettacolo', targetProject: 'Penelope', targetNote: 'Compagnie under 35',
    dataSourceId: 4, lastCheckedAt: iso(-9 * 24 * H), lastChangeDetectedAt: iso(-30 * H), hasUnreviewedChange: true, verifiedAt: null,
    reliability: 'DaVerificare', notes: null, origin: 'ricerca bandi 2026',
  },
  {
    id: 2, name: 'Residenze artistiche MiC', category: 'Residenza', apertureText: 'estate→ott', apertureFromMonth: 7, apertureToMonth: 10,
    recurrence: 'Annuale', isEstimate: true, url: 'https://spettacolo.cultura.gov.it/bandi', targetProject: 'Entrambi', targetNote: null,
    dataSourceId: 5, lastCheckedAt: iso(-3 * 24 * H), lastChangeDetectedAt: iso(-3 * 24 * H), hasUnreviewedChange: true, verifiedAt: null,
    reliability: 'DaVerificare', notes: null, origin: 'ricerca bandi 2026',
  },
  {
    id: 3, name: 'Premio Scenario', category: 'Premio', apertureText: 'primavera', apertureFromMonth: null, apertureToMonth: null,
    recurrence: 'AnniAlterni', isEstimate: true, url: 'https://www.scenario.example', targetProject: 'LeMani', targetNote: 'Teatro ragazzi',
    dataSourceId: null, lastCheckedAt: null, lastChangeDetectedAt: null, hasUnreviewedChange: false, verifiedAt: iso(-60 * 24 * H),
    reliability: 'Verificato', notes: 'Controllato sul sito ufficiale.', origin: 'ricerca bandi 2026',
  },
  {
    id: 4, name: 'Festival Mobilità Europa', category: 'Mobilità', apertureText: 'nov→gen', apertureFromMonth: 11, apertureToMonth: 1,
    recurrence: 'Annuale', isEstimate: true, url: null, targetProject: 'NonSpecificato', targetNote: null,
    dataSourceId: null, lastCheckedAt: null, lastChangeDetectedAt: null, hasUnreviewedChange: false, verifiedAt: iso(-400 * 24 * H),
    reliability: 'NonAggiornato', notes: null, origin: null,
  },
  {
    id: 5, name: 'Triennale Nazionale', category: 'Contributo', apertureText: 'triennale', apertureFromMonth: null, apertureToMonth: null,
    recurrence: 'Triennale', isEstimate: true, url: null, targetProject: 'Entrambi', targetNote: null,
    dataSourceId: null, lastCheckedAt: null, lastChangeDetectedAt: null, hasUnreviewedChange: false, verifiedAt: null,
    reliability: 'DaVerificare', notes: null, origin: null,
  },
];

const find = (id: number) => {
  const s = sources.find(x => x.id === id);
  if (!s) throw new SourcesApiError(404, 'Fonte non trovata');
  return s;
};
const patch = (id: number, p: Partial<DataSource>) => { sources = sources.map(s => (s.id === id ? { ...s, ...p } : s)); };

/** Simula il Worker: presa in carico dopo ~8 s, esecuzione ~10 s. */
function simulateRun(id: number) {
  setTimeout(() => patch(id, { manualRunRequestedAt: null, isRunning: true }), 8000);
  setTimeout(() => {
    const failed = id === 2;
    const at = new Date().toISOString();
    patch(id, {
      isRunning: false,
      lastRun: { at, status: failed ? 'Error' : 'Success', trigger: 'Manual', found: failed ? 0 : 18, eligible: 9, new: failed ? 0 : 5, durationMs: 10_000, error: failed ? 'HTTP 503 (Service Unavailable)' : null },
      health: failed ? 'Failing' : 'Ok', consecutiveFailures: failed ? 4 : 0,
    });
    runsBySource.set(id, [{
      id: Date.now(), startedAt: at, finishedAt: at, trigger: 'Manual', status: failed ? 'Error' : 'Success', found: failed ? 0 : 18, eligible: 9, new: failed ? 0 : 5,
      merged: 1, skipped: 2, error: failed ? 'HTTP 503 (Service Unavailable)' : null, durationMs: 10_000,
    }, ...runsOf(id)]);
  }, 18_000);
}

export const mockSourcesApi: SourcesApi = {
  listSources: async q => {
    syncPending();
    return delay(sources.filter(s => (!q?.kind || s.kind === q.kind) && (q?.enabled === undefined || s.isEnabled === q.enabled))
      .map(s => ({ ...s, optionsJson: null, notes: null, minDelayMs: null })));
  },
  getSource: async id => delay({ ...find(id) }),
  getRuns: async (id, take) => delay(runsOf(id).slice(0, take)),
  requestRun: async id => {
    const s = find(id);
    if (!s.isEnabled || s.isRunning || s.manualRunRequestedAt) throw new SourcesApiError(409, 'La fonte è disattivata o già in esecuzione.');
    patch(id, { manualRunRequestedAt: new Date().toISOString() });
    simulateRun(id);
    return delay(undefined);
  },
  updateSource: async (id, r) => {
    find(id);
    patch(id, {
      ...(r.isEnabled !== undefined ? { isEnabled: r.isEnabled, health: r.isEnabled ? 'Ok' : 'Disabled' } : {}),
      ...(r.scheduleMode ? { scheduleMode: r.scheduleMode } : {}),
      ...(r.intervalMinutes ? { intervalMinutes: r.intervalMinutes } : {}),
      ...(r.cronExpression ? { cronExpression: r.cronExpression } : {}),
    });
    return delay({ ...find(id) });
  },
  getPageChanges: async opts => {
    return delay(changes.filter(c => opts?.reviewed === undefined || (opts.reviewed ? !!c.reviewedAt : !c.reviewedAt)));
  },
  getSourcePageChanges: async id => delay(changes.filter(c => c.dataSourceId === id)),
  reviewPageChange: async (id, reviewed) => {
    changes = changes.map(c => (c.id === id ? { ...c, reviewedAt: reviewed ? new Date().toISOString() : null } : c));
    syncPending();
    calls = calls.map(c => (c.dataSourceId ? { ...c, hasUnreviewedChange: changes.some(e => e.dataSourceId === c.dataSourceId && !e.reviewedAt) } : c));
    return delay(undefined);
  },
  listCalls: async () => delay(calls.map(c => ({ ...c }))),
  getCall: async id => {
    const c = calls.find(x => x.id === id);
    if (!c) throw new SourcesApiError(404, 'Call non trovata');
    return delay({ ...c });
  },
  updateCall: async (id, r) => {
    calls = calls.map(c => (c.id === id ? {
      ...c,
      ...(r.apertureText !== undefined ? { apertureText: r.apertureText } : {}),
      ...(r.notes !== undefined ? { notes: r.notes } : {}),
      ...(r.reliability ? { reliability: r.reliability } : {}),
      ...(r.verifiedAt ? { verifiedAt: r.verifiedAt } : {}),
    } : c));
    const updated = calls.find(c => c.id === id);
    if (!updated) throw new SourcesApiError(404, 'Call non trovata');
    return delay({ ...updated });
  },
  getHealth: async () => delay(sources.map(s => ({
    id: s.id, name: s.name, kind: s.kind, health: s.health, lastSuccessAt: s.lastSuccessAt ?? null,
    consecutiveFailures: s.consecutiveFailures, pendingPageChanges: s.pendingPageChanges,
  }))),
};

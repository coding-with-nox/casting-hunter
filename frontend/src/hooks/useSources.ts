import { useCallback, useEffect, useRef, useState } from 'react';
import { sourcesApi, SourcesApiError } from '../api/sourcesApi';
import type { DataSource, PageChangeEvent } from '../api/sourcesTypes';
import { useToast } from '../components/ui/toast-context';
import { parseUtc } from '../lib/sources-format';

export type RunUiState = 'idle' | 'requesting' | 'queued' | 'running';

interface PendingRun { requestedAt: number; prevRunAt: string | null; name: string }

const POLL_FAST_MS = 5_000;
const POLL_SLOW_MS = 30_000;
const POLL_CAP_MS = 10 * 60_000;
/** Oltre questa attesa senza presa in carico mostriamo l'avviso "il programma potrebbe non essere attivo". */
export const QUEUE_STALL_MS = 3 * 60_000;

function errMessage(e: unknown): string {
  return e instanceof Error ? e.message : 'Operazione non riuscita';
}

/** Forza un re-render periodico (es. tempi relativi e avviso di coda ferma). */
export function useTick(ms: number, enabled = true) {
  const [, setN] = useState(0);
  useEffect(() => {
    if (!enabled) return;
    const t = setInterval(() => setN(n => n + 1), ms);
    return () => clearInterval(t);
  }, [ms, enabled]);
}

export function useSources() {
  const { toast } = useToast();
  const [sources, setSources] = useState<DataSource[] | null>(null);
  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [pending, setPendingState] = useState<Record<number, PendingRun>>({});
  const [requesting, setRequesting] = useState<ReadonlySet<number>>(new Set());
  const [announce, setAnnounce] = useState('');
  const pendingRef = useRef<Record<number, PendingRun>>({});
  const hasData = useRef(false);

  const setPending = useCallback((next: Record<number, PendingRun>) => {
    pendingRef.current = next;
    setPendingState(next);
  }, []);

  const finishRuns = useCallback((list: DataSource[]) => {
    const cur = pendingRef.current;
    const ids = Object.keys(cur).map(Number);
    if (ids.length === 0) return;
    const next = { ...cur };
    for (const id of ids) {
      const s = list.find(x => x.id === id);
      const p = cur[id];
      if (!s) { delete next[id]; continue; }
      const done = !s.isRunning && !s.manualRunRequestedAt && s.lastRun && s.lastRun.at !== p.prevRunAt;
      if (!done || !s.lastRun) continue;
      delete next[id];
      const r = s.lastRun;
      if (r.status === 'Success') {
        const msg = `«${p.name}»: ${r.new} nuovi su ${r.found} trovati`;
        toast({ tone: 'ok', title: msg }); setAnnounce(msg);
      } else if (r.status === 'Partial') {
        const msg = `«${p.name}»: completato con avvisi`;
        toast({ tone: 'warn', title: msg }); setAnnounce(msg);
      } else if (r.status === 'Error') {
        const msg = `«${p.name}»: errore${r.error ? ` — ${r.error}` : ''}`;
        toast({ tone: 'danger', title: msg }); setAnnounce(msg);
      } else if (r.status === 'Blocked') {
        const msg = `«${p.name}»: bloccata da robots.txt`;
        toast({ tone: 'warn', title: msg }); setAnnounce(msg);
      } else {
        const msg = `«${p.name}»: esecuzione saltata (già in corso)`;
        toast({ tone: 'info', title: msg }); setAnnounce(msg);
      }
    }
    setPending(next);
  }, [setPending, toast]);

  const load = useCallback(async (mode: 'initial' | 'silent' | 'manual' = 'silent') => {
    if (mode === 'manual') setRefreshing(true);
    try {
      const list = await sourcesApi.listSources();
      hasData.current = true;
      setSources(list);
      setError(null);
      finishRuns(list);
      if (mode === 'manual') setAnnounce('Elenco aggiornato');
    } catch (e) {
      // Il polling silenzioso non deve cancellare un elenco già visibile.
      if (mode !== 'silent' || !hasData.current) setError(errMessage(e));
    } finally {
      setLoading(false);
      if (mode === 'manual') setRefreshing(false);
    }
  }, [finishRuns]);

  useEffect(() => { void load('initial'); }, [load]);

  const retry = useCallback(() => { setLoading(true); setError(null); void load('initial'); }, [load]);
  const refresh = useCallback(() => load('manual'), [load]);

  // Polling: solo se c'è qualcosa da attendere e la pagina è visibile.
  const needsPolling = Object.keys(pending).length > 0 || (sources?.some(s => s.isRunning || !!s.manualRunRequestedAt) ?? false);
  useEffect(() => {
    if (!needsPolling) return;
    const startedAt = Date.now();
    let timer: ReturnType<typeof setTimeout>;
    const schedule = () => {
      const delay = Date.now() - startedAt > POLL_CAP_MS ? POLL_SLOW_MS : POLL_FAST_MS;
      timer = setTimeout(async () => {
        if (!document.hidden) await load('silent');
        schedule();
      }, delay);
    };
    const onVisible = () => { if (!document.hidden) void load('silent'); };
    document.addEventListener('visibilitychange', onVisible);
    schedule();
    return () => { clearTimeout(timer); document.removeEventListener('visibilitychange', onVisible); };
  }, [needsPolling, load]);

  const runNowRef = useRef<(id: number) => Promise<void>>(async () => {});

  const runNow = useCallback(async (id: number) => {
    const s = sources?.find(x => x.id === id);
    if (!s) return;
    setRequesting(prev => new Set(prev).add(id));
    try {
      await sourcesApi.requestRun(id);
      setPending({ ...pendingRef.current, [id]: { requestedAt: Date.now(), prevRunAt: s.lastRun?.at ?? null, name: s.name } });
      toast({ tone: 'info', title: `Richiesta inviata per «${s.name}»`, description: 'Il programma la avvierà tra pochi istanti.' });
      setAnnounce(`Richiesta inviata per «${s.name}»`);
      void load('silent');
    } catch (e) {
      const status = e instanceof SourcesApiError ? e.status : 0;
      if (status === 409) {
        toast({ tone: 'warn', title: 'Già in esecuzione o disattivata' });
        void load('silent');
      } else if (status === 429) {
        toast({ tone: 'warn', title: 'Troppe richieste ravvicinate', description: 'Riprova tra qualche minuto.' });
      } else {
        toast({ tone: 'danger', title: 'Richiesta non riuscita', description: errMessage(e), action: { label: 'Riprova', onClick: () => { void runNowRef.current(id); } } });
      }
    } finally {
      setRequesting(prev => { const n = new Set(prev); n.delete(id); return n; });
    }
  }, [sources, setPending, toast, load]);

  useEffect(() => { runNowRef.current = runNow; }, [runNow]);

  /** Attiva/disattiva con aggiornamento ottimistico e rollback. */
  const setEnabled = useCallback(async (id: number, enabled: boolean) => {
    const s = sources?.find(x => x.id === id);
    if (!s) return;
    setSources(prev => prev && prev.map(x => (x.id === id ? { ...x, isEnabled: enabled, health: enabled ? x.health : 'Disabled' } : x)));
    try {
      await sourcesApi.updateSource(id, { isEnabled: enabled });
      void load('silent');
      if (!enabled) {
        toast({
          tone: 'ok', title: `«${s.name}» disattivata`,
          action: {
            label: 'Annulla',
            onClick: () => {
              void sourcesApi.updateSource(id, { isEnabled: true })
                .then(() => load('silent'))
                .catch(e => toast({ tone: 'danger', title: 'Non riesco a riattivare la fonte', description: errMessage(e) }));
            },
          },
        });
      }
      setAnnounce(enabled ? `«${s.name}» attivata` : `«${s.name}» disattivata`);
    } catch (e) {
      void load('silent');
      toast({ tone: 'danger', title: enabled ? 'Attivazione non riuscita' : 'Disattivazione non riuscita', description: errMessage(e) });
      throw e;
    }
  }, [sources, load, toast]);

  const runState = useCallback((s: DataSource): RunUiState => {
    if (s.isRunning) return 'running';
    if (requesting.has(s.id)) return 'requesting';
    if (pending[s.id] || s.manualRunRequestedAt) return 'queued';
    return 'idle';
  }, [pending, requesting]);

  /** Istante (ms) in cui è stata chiesta l'esecuzione ancora in coda. */
  const queuedSince = useCallback((s: DataSource): number | null => {
    if (s.isRunning) return null;
    const p = pending[s.id];
    if (p) return p.requestedAt;
    return s.manualRunRequestedAt ? parseUtc(s.manualRunRequestedAt).getTime() : null;
  }, [pending]);

  return {
    sources, loading, refreshing, error, announce, setAnnounce, retry, refresh, reload: () => load('silent'),
    runNow, setEnabled, runState, queuedSince, hasQueued: needsPolling,
  };
}

/** Cambi pagina non rivisti (globali) con "segna come rivisto" ottimistico e annullabile. */
export function usePageChanges(onChanged: () => void, announce: (msg: string) => void) {
  const { toast } = useToast();
  const [events, setEvents] = useState<PageChangeEvent[] | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [version, setVersion] = useState(0);

  const load = useCallback(async () => {
    try {
      const list = await sourcesApi.getPageChanges({ reviewed: false });
      setEvents(list);
      setError(null);
    } catch (e) {
      setError(errMessage(e));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => { void load(); }, [load]);

  const retry = useCallback(() => { setLoading(true); setError(null); void load(); }, [load]);

  const review = useCallback(async (id: number) => {
    const ev = events?.find(e => e.id === id);
    const remaining = (events?.length ?? 1) - 1;
    setEvents(prev => prev && prev.filter(e => e.id !== id));
    try {
      await sourcesApi.reviewPageChange(id, true);
    } catch (e) {
      void load();
      toast({ tone: 'danger', title: 'Non riesco a segnare il cambio come rivisto', description: errMessage(e) });
      throw e;
    }
    setVersion(v => v + 1);
    onChanged();
    announce(`Cambio segnato come rivisto. Ne restano ${Math.max(remaining, 0)}`);
    toast({
      tone: 'ok', title: 'Cambio segnato come rivisto',
      action: {
        label: 'Annulla',
        onClick: () => {
          void sourcesApi.reviewPageChange(id, false)
            .then(() => { void load(); setVersion(v => v + 1); onChanged(); })
            .catch(e => toast({ tone: 'danger', title: 'Annullamento non riuscito', description: errMessage(e) }));
        },
      },
    });
    return ev;
  }, [events, load, onChanged, announce, toast]);

  return { events, loading, error, retry, review, version, reload: load };
}

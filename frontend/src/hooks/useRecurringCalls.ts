import { useCallback, useEffect, useState } from 'react';
import { sourcesApi } from '../api/sourcesApi';
import type { CallRicorrente, UpdateCallRicorrenteRequest } from '../api/sourcesTypes';
import { useToast } from '../components/ui/toast-context';

export function useRecurringCalls() {
  const { toast } = useToast();
  const [calls, setCalls] = useState<CallRicorrente[] | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      setCalls(await sourcesApi.listCalls());
      setError(null);
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Errore di caricamento');
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => { void load(); }, [load]);

  const retry = useCallback(() => { setLoading(true); setError(null); void load(); }, [load]);

  /** PUT e rilettura: l'API restituisce la call aggiornata, ma la lista è la fonte di verità. Lancia in caso di errore. */
  const update = useCallback(async (id: number, r: UpdateCallRicorrenteRequest) => {
    await sourcesApi.updateCall(id, r);
    await load();
  }, [load]);

  /** "Segna come rivisto" per la call: usa la stessa API degli eventi pagina della fonte monitorata. */
  const reviewChange = useCallback(async (call: CallRicorrente) => {
    if (!call.dataSourceId) return;
    try {
      const events = await sourcesApi.getSourcePageChanges(call.dataSourceId);
      await Promise.all(events.filter(e => !e.reviewedAt).map(e => sourcesApi.reviewPageChange(e.id, true)));
      await load();
      toast({ tone: 'ok', title: 'Cambio segnato come rivisto' });
    } catch (e) {
      toast({ tone: 'danger', title: 'Non riesco a segnare il cambio come rivisto', description: e instanceof Error ? e.message : undefined });
    }
  }, [load, toast]);

  return { calls, loading, error, retry, update, reviewChange };
}

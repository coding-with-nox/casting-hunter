import { useCallback, useEffect, useState } from 'react';

export interface ApiQueryState<T> {
  data: T | null;
  loading: boolean;
  error: string | null;
  errorStatus: number | null;
  reload: () => void;
}

/** Carica dati asincroni; rilegge quando cambia `key` o si chiama `reload`. Mantiene i dati precedenti durante il ricaricamento. */
export function useApiQuery<T>(fetcher: () => Promise<T>, key: string): ApiQueryState<T> {
  const [data, setData] = useState<T | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [errorStatus, setErrorStatus] = useState<number | null>(null);
  const [tick, setTick] = useState(0);
  const [prevKey, setPrevKey] = useState(`${key}#0`);

  const composite = `${key}#${tick}`;
  if (composite !== prevKey) {
    setPrevKey(composite);
    setLoading(true);
  }

  useEffect(() => {
    let active = true;
    fetcher().then(
      d => { if (active) { setData(d); setError(null); setErrorStatus(null); setLoading(false); } },
      (e: unknown) => {
        if (!active) return;
        setError(e instanceof Error ? e.message : 'Errore di caricamento');
        setErrorStatus(typeof (e as { status?: unknown })?.status === 'number' ? (e as { status: number }).status : null);
        setLoading(false);
      },
    );
    return () => { active = false; };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [composite]);

  const reload = useCallback(() => setTick(t => t + 1), []);
  return { data, loading, error, errorStatus, reload };
}

import { useCallback, useEffect, useState } from 'react';
import { tagsApi, type SearchTag, type TagMode, type TagScope } from '../api/tagsApi';

/** Tag di ricerca di una scheda, con aggiunta, rimozione ottimistica e ripristino. */
export function useSearchTags(scope: TagScope) {
  const [tags, setTags] = useState<SearchTag[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [tick, setTick] = useState(0);
  const [prevKey, setPrevKey] = useState(`${scope}#0`);

  const key = `${scope}#${tick}`;
  if (key !== prevKey) {
    setPrevKey(key);
    setLoading(true);
    setError(null);
  }

  useEffect(() => {
    let active = true;
    tagsApi.list(scope).then(
      data => { if (active) { setTags(data); setLoading(false); } },
      (e: unknown) => {
        if (!active) return;
        setError(e instanceof Error ? e.message : 'Errore di caricamento');
        setLoading(false);
      },
    );
    return () => { active = false; };
  }, [scope, tick]);

  const reload = useCallback(() => setTick(t => t + 1), []);

  /** Rigetta con ApiError (status) in caso di 400/409/altro. */
  const add = useCallback(async (mode: TagMode, term: string): Promise<SearchTag> => {
    const created = await tagsApi.create(scope, mode, term);
    setTags(prev => [...prev, created]);
    return created;
  }, [scope]);

  /** Rimozione ottimistica; in caso di errore ripristina e rilancia. */
  const remove = useCallback(async (tag: SearchTag): Promise<void> => {
    setTags(prev => prev.filter(t => t.id !== tag.id));
    try {
      await tagsApi.remove(tag.id);
    } catch (e) {
      // 404: già rimosso altrove, resta rimosso.
      if ((e as { status?: number })?.status !== 404) {
        setTags(prev => (prev.some(t => t.id === tag.id) ? prev : [...prev, tag]));
        throw e;
      }
    }
  }, []);

  return { tags, loading, error, reload, add, remove };
}

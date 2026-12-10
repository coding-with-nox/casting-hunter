import { useCallback } from 'react';
import { useSearchParams } from 'react-router';

/** Interruttore "Mostra esclusi" nella query string (?esclusi=1). */
export function useExcludedParam(): [boolean, (v: boolean) => void] {
  const [params, setParams] = useSearchParams();
  const value = params.get('esclusi') === '1';
  const set = useCallback((v: boolean) => {
    setParams(prev => {
      const next = new URLSearchParams(prev);
      if (v) next.set('esclusi', '1'); else next.delete('esclusi');
      return next;
    }, { replace: true });
  }, [setParams]);
  return [value, set];
}

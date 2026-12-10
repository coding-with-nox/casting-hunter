import { useCallback, useEffect, useState } from 'react';
import { castingApi } from '../api/castingApi';
import type { Bando, BandoKeywordExclusion, BandoSource, TeatroContact } from '../api/types';

/** Carica una sola volta bandi, fonti, esclusioni, contatti e regioni (5 fetch in parallelo). */
export function useBandiData(showExcluded = false) {
  const [excludedCount, setExcludedCount] = useState(0);
  const [bandi, setBandi] = useState<Bando[]>([]);
  const [sources, setSources] = useState<BandoSource[]>([]);
  const [exclusions, setExclusions] = useState<BandoKeywordExclusion[]>([]);
  const [contacts, setContacts] = useState<TeatroContact[]>([]);
  const [contattiRegioni, setContattiRegioni] = useState<string[]>([]);
  const [loading, setLoading] = useState(true);
  const [loaded, setLoaded] = useState(false);
  const [warnings, setWarnings] = useState<string[]>([]);

  const load = useCallback(async () => {
    setLoading(true);
    const nextWarnings: string[] = [];
    try {
      const [bandiResult, sourcesResult, exclusionsResult, contactsResult, regioniResult] = await Promise.allSettled([
        castingApi.getBandi(undefined, showExcluded),
        castingApi.getBandiSources(),
        castingApi.getExclusions(),
        castingApi.getTeatroContacts(),
        castingApi.getTeatroRegioni(),
      ]);
      setBandi(bandiResult.status === 'fulfilled' ? bandiResult.value.items : []);
      setExcludedCount(bandiResult.status === 'fulfilled' ? bandiResult.value.excludedCount : 0);
      if (bandiResult.status === 'rejected')
        nextWarnings.push(bandiResult.reason instanceof Error ? bandiResult.reason.message : 'Archivio bandi non disponibile');
      setSources(sourcesResult.status === 'fulfilled' ? sourcesResult.value : []);
      if (sourcesResult.status === 'rejected')
        nextWarnings.push(sourcesResult.reason instanceof Error ? sourcesResult.reason.message : 'Registry fonti non disponibile');
      setExclusions(exclusionsResult.status === 'fulfilled' ? exclusionsResult.value : []);
      setContacts(contactsResult.status === 'fulfilled' ? contactsResult.value : []);
      setContattiRegioni(regioniResult.status === 'fulfilled' ? regioniResult.value : []);
      setWarnings(nextWarnings);
    } finally {
      setLoading(false);
      setLoaded(true);
    }
  }, [showExcluded]);

  useEffect(() => { void load(); }, [load]);

  return {
    bandi, setBandi, excludedCount, sources, exclusions, setExclusions, contacts, setContacts,
    contattiRegioni, loading, loaded, warnings, setWarnings, load,
  };
}

export type BandiData = ReturnType<typeof useBandiData>;

import { useCallback, useEffect, useMemo, useState } from 'react';
import { useSearchParams } from 'react-router';
import { castingApi } from '../api/castingApi';
import type { Bando } from '../api/types';

interface Options {
  bandi: Bando[];
  setBandi: React.Dispatch<React.SetStateAction<Bando[]>>;
  setWarnings: (w: string[]) => void;
  /** Bandi attualmente visibili nella lista della pagina; null = nessuna lista (drawer chiuso). */
  visibleList: Bando[] | null;
  loading: boolean;
  onError?: (message: string) => void;
}

/** Dettaglio bando: lo stato di apertura vive nell'URL (`?bando=<id>`). */
export function useBandoDetail({ bandi, setBandi, setWarnings, visibleList, loading, onError }: Options) {
  const [searchParams, setSearchParams] = useSearchParams();
  const selectedId = searchParams.get('bando');

  const [detail, setDetail] = useState<Bando | null>(null);
  const [settledId, setSettledId] = useState<string | null>(null);

  const openDetail = useCallback((id: string) => {
    setSearchParams(prev => { const next = new URLSearchParams(prev); next.set('bando', id); return next; });
  }, [setSearchParams]);

  const closeDetail = useCallback(() => {
    setSearchParams(prev => { const next = new URLSearchParams(prev); next.delete('bando'); return next; }, { replace: true });
  }, [setSearchParams]);

  // Stesso comportamento di prima: se il bando esce dai filtri, il dettaglio si chiude.
  useEffect(() => {
    if (!selectedId || loading) return;
    if (visibleList === null || !visibleList.some(b => b.id === selectedId)) closeDetail();
  }, [selectedId, loading, visibleList, closeDetail]);

  // Dettaglio completo dal server; fallback sui dati della lista
  useEffect(() => {
    if (!selectedId) return;
    let active = true;
    const go = async () => {
      try {
        const d = await castingApi.getBando(selectedId);
        if (active) setDetail(d);
      } catch {
        /* resta il fallback della lista */
      } finally {
        if (active) setSettledId(selectedId);
      }
    };
    void go();
    return () => { active = false; };
  }, [selectedId]);

  const selectedBando = useMemo<Bando | null>(() => {
    if (!selectedId) return null;
    const fromList = bandi.find(b => b.id === selectedId) ?? null;
    if (detail?.id === selectedId) return fromList ? { ...detail, userStatus: fromList.userStatus } : detail;
    return fromList;
  }, [selectedId, bandi, detail]);

  const detailLoading = selectedId !== null && settledId !== selectedId;

  const handleSetUserStatus = useCallback(async (id: string, status: 'Considerato' | 'Escluso' | null): Promise<boolean> => {
    try {
      const updated = await castingApi.setBandoUserStatus(id, status);
      setBandi(prev => prev.map(b => (b.id === id ? { ...b, userStatus: updated.userStatus } : b)));
      return true;
    } catch (error) {
      const message = error instanceof Error ? error.message : 'Errore aggiornamento stato';
      setWarnings([message]);
      onError?.(message);
      return false;
    }
  }, [setBandi, setWarnings, onError]);

  return { selectedId, selectedBando, detailLoading, openDetail, closeDetail, handleSetUserStatus };
}

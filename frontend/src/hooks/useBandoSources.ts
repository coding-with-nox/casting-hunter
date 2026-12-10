import { useState } from 'react';
import { castingApi } from '../api/castingApi';
import type { BandoSource } from '../api/types';

export function useBandoSources(load: () => Promise<void>, setWarnings: (w: string[]) => void) {
  const [regioneFilter, setRegioneFilter] = useState('all');
  const [editingSource, setEditingSource] = useState<string | null>(null);
  const [editBaseUrl, setEditBaseUrl] = useState('');
  const [editRegione, setEditRegione] = useState('');
  const [savingSource, setSavingSource] = useState(false);
  const [curatedName, setCuratedName] = useState('');
  const [curatedBaseUrl, setCuratedBaseUrl] = useState('');
  const [curatedInternazionale, setCuratedInternazionale] = useState(false);
  const [savingCurated, setSavingCurated] = useState(false);

  const handleEditSource = (source: BandoSource) => {
    setEditingSource(source.name); setEditBaseUrl(source.baseUrl); setEditRegione(source.regione ?? '');
  };

  const handleSaveSource = async (name: string) => {
    setSavingSource(true);
    try {
      await castingApi.updateBandoSource(name, { baseUrl: editBaseUrl, regione: editRegione });
      setEditingSource(null); await load();
    } catch (error) {
      setWarnings([error instanceof Error ? error.message : 'Errore salvataggio fonte']);
    } finally { setSavingSource(false); }
  };

  /** Lancia in caso di errore (il ConfirmDialog lo mostra). */
  const deleteSource = async (source: BandoSource) => {
    if (!source.id) throw new Error('ID fonte mancante — ricarica la pagina');
    await castingApi.deleteBandoSource(source.id);
    await load();
  };

  const handleToggleBandoSource = async (name: string, enabled: boolean) => {
    try { await castingApi.toggleBandoSourceEnabled(name, enabled); await load(); }
    catch (error) { setWarnings([error instanceof Error ? error.message : 'Errore toggle fonte']); }
  };

  const handleCreateCuratedSource = async () => {
    if (!curatedName.trim() || !curatedBaseUrl.trim()) {
      setWarnings(['Nome e URL obbligatori']); return;
    }
    setSavingCurated(true); setWarnings([]);
    try {
      await castingApi.createCuratedBandoSource({
        name: curatedName.trim(), baseUrl: curatedBaseUrl.trim(), priority: 20, isOfficial: false,
        regione: curatedInternazionale ? 'International' : undefined,
      });
      setCuratedName(''); setCuratedBaseUrl(''); setCuratedInternazionale(false); await load();
    } catch (error) {
      setWarnings([error instanceof Error ? error.message : 'Registrazione fonte non disponibile']);
    } finally { setSavingCurated(false); }
  };

  return {
    regioneFilter, setRegioneFilter, editingSource, setEditingSource, editBaseUrl, setEditBaseUrl,
    editRegione, setEditRegione, savingSource, curatedName, setCuratedName, curatedBaseUrl, setCuratedBaseUrl,
    curatedInternazionale, setCuratedInternazionale, savingCurated,
    handleEditSource, handleSaveSource, deleteSource, handleToggleBandoSource, handleCreateCuratedSource,
  };
}

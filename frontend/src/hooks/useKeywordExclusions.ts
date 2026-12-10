import { useState } from 'react';
import { castingApi } from '../api/castingApi';
import type { BandoKeywordExclusion } from '../api/types';

export function useKeywordExclusions(
  load: () => Promise<void>,
  setExclusions: React.Dispatch<React.SetStateAction<BandoKeywordExclusion[]>>,
  setWarnings: (w: string[]) => void,
) {
  const [newExclusionWord, setNewExclusionWord] = useState('');
  const [savingExclusion, setSavingExclusion] = useState(false);

  const handleAddExclusion = async () => {
    const word = newExclusionWord.trim().toLowerCase();
    if (!word) return;
    setSavingExclusion(true); setWarnings([]);
    try {
      await castingApi.addExclusion(word);
      setNewExclusionWord(''); await load();
    } catch (error) {
      setWarnings([error instanceof Error ? error.message : 'Errore aggiunta parola']);
    } finally { setSavingExclusion(false); }
  };

  const handleDeleteExclusion = async (word: string) => {
    try {
      await castingApi.deleteExclusion(word);
      setExclusions(prev => prev.filter(e => e.word !== word));
    } catch (error) {
      setWarnings([error instanceof Error ? error.message : 'Errore rimozione parola']);
    }
  };

  return { newExclusionWord, setNewExclusionWord, savingExclusion, handleAddExclusion, handleDeleteExclusion };
}

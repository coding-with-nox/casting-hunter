import { useState } from 'react';
import { castingApi } from '../api/castingApi';
import type { TeatroContact, TeatroScrapeResult } from '../api/types';

export function useTeatroContacts(
  setContacts: React.Dispatch<React.SetStateAction<TeatroContact[]>>,
  setWarnings: (w: string[]) => void,
) {
  const [contattiRegione, setContattiRegione] = useState('all');
  const [scrapingContacts, setScrapingContacts] = useState(false);
  const [contactScrapeResult, setContactScrapeResult] = useState<TeatroScrapeResult | null>(null);
  const [editingContact, setEditingContact] = useState<string | null>(null);
  const [editContactData, setEditContactData] = useState({ website: '', email: '', phone: '', address: '', notes: '' });
  const [savingContact, setSavingContact] = useState(false);

  const handleScrapeContacts = async () => {
    setScrapingContacts(true); setWarnings([]); setContactScrapeResult(null);
    const regione = contattiRegione === 'all' ? undefined : contattiRegione;
    try {
      const result = await castingApi.scrapeTeatroContacts(regione);
      setContactScrapeResult(result);
      setContacts(await castingApi.getTeatroContacts());
    } catch (error) {
      setWarnings([error instanceof Error ? error.message : 'Errore scrape contatti']);
    } finally { setScrapingContacts(false); }
  };

  const handleEditContact = (c: TeatroContact) => {
    setEditingContact(c.teatroName);
    setEditContactData({ website: c.website ?? '', email: c.email ?? '', phone: c.phone ?? '', address: c.address ?? '', notes: c.notes ?? '' });
  };

  const handleSaveContact = async (name: string) => {
    setSavingContact(true);
    try {
      const updated = await castingApi.updateTeatroContact(name, editContactData);
      setContacts(prev => prev.map(c => (c.teatroName === name ? updated : c)));
      setEditingContact(null);
    } catch (error) {
      setWarnings([error instanceof Error ? error.message : 'Errore salvataggio contatto']);
    } finally { setSavingContact(false); }
  };

  return {
    contattiRegione, setContattiRegione, scrapingContacts, contactScrapeResult, editingContact, setEditingContact,
    editContactData, setEditContactData, savingContact, handleScrapeContacts, handleEditContact, handleSaveContact,
  };
}

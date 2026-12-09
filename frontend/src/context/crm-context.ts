import { createContext, useContext } from 'react';
import type { Campaign, CrmMeta } from '../api/crmTypes';

export interface CrmContextValue {
  meta: CrmMeta;
  campaigns: Campaign[];
  /** Id campagna del progetto selezionato; null = tutti i progetti. */
  projectCampaignIds: string[] | null;
  /** Incrementa a ogni modifica fatta fuori dalla pagina (es. dalla scheda trattativa): le pagine ricaricano. */
  version: number;
  invalidate: () => void;
  openOpportunity: (id: string, tab?: 'riepilogo' | 'attivita' | 'storico') => void;
  labelOf: (list: { key: string; label: string }[], key: string | null | undefined) => string;
  campaignName: (id: string) => string;
  /** Campagna di default per i nuovi elementi (prima del progetto selezionato). */
  defaultCampaignId: string | null;
}

export const CrmContext = createContext<CrmContextValue | null>(null);

export function useCrm(): CrmContextValue {
  const ctx = useContext(CrmContext);
  if (!ctx) throw new Error('useCrm fuori da CrmProvider');
  return ctx;
}

/** Ref dell'elemento che ha aperto la scheda trattativa, per restituirgli il focus alla chiusura. */
export const opportunityOpener: { current: HTMLElement | null } = { current: null };

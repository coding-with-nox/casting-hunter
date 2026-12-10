import { crmApi } from '../api/crmApi';
import type { Campaign, CrmMeta } from '../api/crmTypes';
import { useCrmQuery } from './useCrmQuery';

export interface CrmBoot { meta: CrmMeta; campaigns: Campaign[] }

/** Metadati (etichette) e campagne: caricati una volta per tutta l'area Distribuzione. */
export function useCrmBoot() {
  return useCrmQuery<CrmBoot>(async () => {
    const [meta, campaigns] = await Promise.all([crmApi.getMeta(), crmApi.getCampaigns()]);
    return { meta, campaigns };
  }, 'boot');
}

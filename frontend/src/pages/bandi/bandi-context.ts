import { useOutletContext } from 'react-router';
import type { Bando } from '../../api/types';
import type { BandiData } from '../../hooks/useBandiData';
import type { BandiFilters } from '../../hooks/useBandiFilters';
import type { useBandiScrape } from '../../hooks/useBandiScrape';
import type { useBandoDetail } from '../../hooks/useBandoDetail';
import type { useBandoSources } from '../../hooks/useBandoSources';
import type { useKeywordExclusions } from '../../hooks/useKeywordExclusions';
import type { useTeatroContacts } from '../../hooks/useTeatroContacts';

export interface BandiContextValue {
  data: BandiData;
  showExcluded: boolean;
  setShowExcluded: (v: boolean) => void;
  filters: BandiFilters;
  detail: ReturnType<typeof useBandoDetail>;
  scrape: ReturnType<typeof useBandiScrape>;
  sourcesApi: ReturnType<typeof useBandoSources>;
  contactsApi: ReturnType<typeof useTeatroContacts>;
  exclusionsApi: ReturnType<typeof useKeywordExclusions>;
  internationalBandi: Bando[];
  internationalSourceNames: Set<string>;
  curatedSourcesCount: number;
}

export function useBandi(): BandiContextValue {
  return useOutletContext<BandiContextValue>();
}

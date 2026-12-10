import { useState } from 'react';
import { castingApi } from '../api/castingApi';
import type { BandoScrapeResult } from '../api/types';

export type ScrapeScope = 'P1' | 'P2' | 'P3';

export function useBandiScrape(load: () => Promise<void>, setWarnings: (w: string[]) => void) {
  const [scraping, setScraping] = useState(false);
  const [scrapeResult, setScrapeResult] = useState<BandoScrapeResult | null>(null);
  const [scrapeScope, setScrapeScope] = useState<ScrapeScope | null>(null);

  const handleScrape = async (scope: ScrapeScope) => {
    setScraping(true); setWarnings([]); setScrapeScope(scope);
    try {
      const result = scope === 'P1' ? await castingApi.scrapeBandiP1()
        : scope === 'P2' ? await castingApi.scrapeBandiP2()
        : await castingApi.scrapeBandiP3();
      setScrapeResult(result);
      await load();
    } catch (error) {
      setScrapeResult(null);
      setWarnings([error instanceof Error ? error.message : `Scrape ${scope} non disponibile`]);
    } finally {
      setScraping(false);
    }
  };

  return { scraping, scrapeResult, scrapeScope, handleScrape };
}

import type { BandoScrapeResult } from '../../api/types';
import { KpiCard } from '../ui/KpiCard';

export function ScrapeResultSummary({ result, scope }: { result: BandoScrapeResult; scope: string | null }) {
  return (
    <ul className="grid grid-cols-2 gap-3 md:grid-cols-4" aria-label="Esito dell'ultimo scrape">
      <li><KpiCard label="Ambito" value={scope ?? '-'} /></li>
      <li><KpiCard label="Trovati" value={result.totalFound} /></li>
      <li><KpiCard label="Artistici" value={result.totalEligible} /></li>
      <li><KpiCard label="Nuovi" value={result.totalNew} tone="accent" /></li>
    </ul>
  );
}

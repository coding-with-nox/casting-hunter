import type { ScrapeScope } from '../../hooks/useBandiScrape';
import { Button } from '../ui/Button';

interface Props {
  scraping: boolean;
  scope: ScrapeScope | null;
  curatedCount: number;
  onScrape: (scope: ScrapeScope) => void;
}

export function ScrapeControls({ scraping, scope, curatedCount, onScrape }: Props) {
  return (
    <div className="flex flex-wrap gap-2">
      <Button variant="secondary" loading={scraping && scope === 'P1'} disabled={scraping && scope !== 'P1'} onClick={() => onScrape('P1')}>
        {scraping && scope === 'P1' ? 'P1 in corso…' : 'Scrape P1 · Fonti nazionali'}
      </Button>
      <Button variant="secondary" loading={scraping && scope === 'P2'} disabled={scraping && scope !== 'P2'} onClick={() => onScrape('P2')}>
        {scraping && scope === 'P2' ? 'P2 in corso…' : 'Scrape P2 · Teatri e fondazioni'}
      </Button>
      <Button
        variant="secondary"
        loading={scraping && scope === 'P3'}
        disabled={(scraping && scope !== 'P3') || curatedCount === 0}
        aria-describedby={curatedCount === 0 ? 'p3-hint' : undefined}
        onClick={() => onScrape('P3')}
      >
        {scraping && scope === 'P3' ? 'P3 in corso…' : `Scrape P3 · Curate (${curatedCount})`}
      </Button>
      {curatedCount === 0 && <span id="p3-hint" className="sr-only">Nessuna fonte curata registrata</span>}
    </div>
  );
}

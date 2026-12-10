import { useState } from 'react';
import { SearchX } from 'lucide-react';
import { BandiFilterBar } from '../../components/bandi/BandiFilterBar';
import { BandiFilterDrawer } from '../../components/bandi/BandiFilterDrawer';
import { BandiKpis } from '../../components/bandi/BandiKpis';
import { BandiList } from '../../components/bandi/BandiList';
import { ScrapeResultSummary } from '../../components/bandi/ScrapeResultSummary';
import { EmptyState } from '../../components/ui/EmptyState';
import { useBandi } from './bandi-context';

export function BandiArchivePage() {
  const { data, filters, detail, scrape } = useBandi();
  const [filtersOpen, setFiltersOpen] = useState(false);
  const initialLoading = !data.loaded;

  return (
    <div className="flex flex-col gap-5">
      <BandiKpis bandi={data.bandi} visible={filters.filteredBandi.length} loading={initialLoading} />
      {scrape.scrapeResult && <ScrapeResultSummary result={scrape.scrapeResult} scope={scrape.scrapeScope} />}
      <BandiFilterBar filters={filters} onOpenFilters={() => setFiltersOpen(true)} />
      <BandiFilterDrawer open={filtersOpen} onOpenChange={setFiltersOpen} filters={filters} resultCount={filters.filteredBandi.length} />

      <section aria-labelledby="archivio-bandi">
        <div className="mb-3 flex items-center justify-between">
          <h2 id="archivio-bandi" className="font-display text-h3 text-ink">Archivio bandi</h2>
          {!initialLoading && <p role="status" className="text-caption text-ink-muted">{filters.filteredBandi.length} risultati</p>}
        </div>
        <BandiList
          bandi={filters.filteredBandi}
          loading={initialLoading}
          selectedId={detail.selectedId}
          onOpen={detail.openDetail}
          empty={
            <EmptyState
              icon={SearchX}
              title="Nessun risultato"
              description="Cambia filtri o esegui uno scrape."
              primaryAction={filters.hasActiveFilters ? { label: 'Reimposta filtri', onClick: filters.reset } : undefined}
              secondaryAction={{ label: 'Vai alle impostazioni bandi', to: '/bandi/impostazioni' }}
            />
          }
        />
      </section>
    </div>
  );
}

import { useMemo, useState } from 'react';
import { Clapperboard, EyeOff, SearchX, SlidersHorizontal } from 'lucide-react';
import { castingApi } from '../api/castingApi';
import type { CastingCall } from '../api/types';
import { CastingCard } from '../components/CastingCard';
import { FilterPanel } from '../components/FilterPanel';
import { PageContainer } from '../components/shell/PageContainer';
import { PageHeader } from '../components/shell/PageHeader';
import { Alert } from '../components/ui/Alert';
import { Button } from '../components/ui/Button';
import { Drawer } from '../components/ui/Drawer';
import { EmptyState } from '../components/ui/EmptyState';
import { SearchField } from '../components/ui/SearchField';
import { Select } from '../components/ui/Select';
import { CastingCardSkeleton, LoadingRegion } from '../components/ui/Skeleton';
import { useToast } from '../components/ui/toast-context';
import { ExcludedToggle } from '../components/tags/ExcludedToggle';
import { useCastingCalls } from '../hooks/useCastingCalls';
import { useExcludedParam } from '../hooks/useExcludedParam';
import { isDefaultTypes, useFilters } from '../hooks/useFilters';

type SortKey = 'newest' | 'deadline' | 'source' | 'applied_last';

const SORT_OPTIONS: { key: SortKey; label: string }[] = [
  { key: 'newest',      label: 'Più recenti' },
  { key: 'deadline',    label: 'Scadenza' },
  { key: 'source',      label: 'Sorgente' },
  { key: 'applied_last', label: 'Non candidati prima' },
];

function sortCalls(calls: CastingCall[], sort: SortKey): CastingCall[] {
  const copy = [...calls];
  switch (sort) {
    case 'newest':
      return copy.sort((a, b) => new Date(b.scrapedAt).getTime() - new Date(a.scrapedAt).getTime());
    case 'deadline':
      return copy.sort((a, b) => {
        if (!a.deadline && !b.deadline) return 0;
        if (!a.deadline) return 1;
        if (!b.deadline) return -1;
        return new Date(a.deadline).getTime() - new Date(b.deadline).getTime();
      });
    case 'source':
      return copy.sort((a, b) => a.sourceName.localeCompare(b.sourceName));
    case 'applied_last':
      return copy.sort((a, b) => {
        if (a.isApplied === b.isApplied) return new Date(b.scrapedAt).getTime() - new Date(a.scrapedAt).getTime();
        return a.isApplied ? 1 : -1;
      });
  }
}

export function Dashboard() {
  const { filter, setKeywords, toggleType, toggleRegion, toggleShowHidden, reset } = useFilters();
  const [showExcluded, setShowExcluded] = useExcludedParam();
  const apiFilter = useMemo(() => ({ ...filter, showExcluded }), [filter, showExcluded]);
  const { calls, excludedCount, loading, error, refetch, toggleFavorite, markApplied, unmarkApplied, toggleHidden } = useCastingCalls(apiFilter);
  const [sort, setSort] = useState<SortKey>('newest');
  const [filtersOpen, setFiltersOpen] = useState(false);
  const [refreshing, setRefreshing] = useState(false);
  const { toast } = useToast();

  const sorted = useMemo(() => sortCalls(calls.filter(c => !c.isFavorite), sort), [calls, sort]);

  const types = filter.types ?? [];
  const regions = filter.regions ?? [];
  const activeFilters = (filter.keywords ? 1 : 0) + (isDefaultTypes(types) ? 0 : 1) + regions.length + (filter.showHidden ? 1 : 0);
  const initialLoading = loading && calls.length === 0;

  const handleRefreshNow = async () => {
    setRefreshing(true);
    try {
      const result = await castingApi.scrapeAll();
      await refetch();
      toast({ tone: 'ok', title: 'Fonti aggiornate', description: `${result.totalNew} nuovi casting` });
    } catch (e) {
      toast({ tone: 'danger', title: 'Aggiornamento non riuscito', description: e instanceof Error ? e.message : undefined });
    } finally {
      setRefreshing(false);
    }
  };

  const counter = initialLoading
    ? 'Caricamento…'
    : filter.showHidden ? `${sorted.length} nascosti` : `${sorted.length} casting`;

  const filterProps = {
    keywords: filter.keywords ?? '',
    selectedTypes: types,
    selectedRegions: regions,
    showHidden: filter.showHidden ?? false,
    onKeywordsChange: setKeywords,
    onToggleType: toggleType,
    onToggleRegion: toggleRegion,
    onToggleShowHidden: toggleShowHidden,
    onReset: reset,
  };

  return (
    <PageContainer>
      <PageHeader
        title="Casting"
        meta={<span role="status">{counter}</span>}
        actions={
          <div className="flex items-center gap-2">
            <label htmlFor="casting-sort" className="text-caption text-ink-muted max-sm:sr-only">Ordina per</label>
            <Select id="casting-sort" value={sort} onChange={e => setSort(e.target.value as SortKey)} wrapperClassName="min-w-44">
              {SORT_OPTIONS.map(o => <option key={o.key} value={o.key}>{o.label}</option>)}
            </Select>
          </div>
        }
      />

      <div className="mb-4 hidden md:block">
        <FilterPanel {...filterProps} layout="bar" />
      </div>
      <div className="mb-4 flex items-center gap-2 md:hidden">
        <SearchField value={filter.keywords ?? ''} onChange={setKeywords} label="Parole chiave" placeholder="Parole chiave…" className="flex-1" />
        <Button variant="secondary" leadingIcon={SlidersHorizontal} onClick={() => setFiltersOpen(true)} aria-label={`Filtri${activeFilters ? `, ${activeFilters} attivi` : ''}`}>
          Filtri{activeFilters > 0 && <span className="tabular-nums"> ({activeFilters})</span>}
        </Button>
      </div>
      <ExcludedToggle checked={showExcluded} onCheckedChange={setShowExcluded} excludedCount={excludedCount} scope="casting" className="mb-4" />
      <Drawer
        open={filtersOpen}
        onOpenChange={setFiltersOpen}
        side="bottom"
        title="Filtri"
        footer={
          <>
            <Button variant="primary" className="flex-1" onClick={() => setFiltersOpen(false)}>Mostra {sorted.length} risultati</Button>
            <Button variant="secondary" onClick={reset}>Reimposta</Button>
          </>
        }
      >
        <FilterPanel {...filterProps} layout="stack" />
      </Drawer>

      {error && (
        <Alert tone="danger" title="Non riesco a caricare i casting" action={{ label: 'Riprova', onClick: () => { void refetch(); } }} className="mb-4">
          {error}
        </Alert>
      )}

      {initialLoading ? (
        <LoadingRegion label="Caricamento casting…" className="grid grid-cols-[repeat(auto-fill,minmax(17rem,1fr))] gap-3 lg:gap-4">
          {Array.from({ length: 8 }).map((_, i) => <CastingCardSkeleton key={i} />)}
        </LoadingRegion>
      ) : sorted.length === 0 ? (
        error ? null : excludedCount > 0 && !showExcluded && !filter.showHidden ? (
          <EmptyState
            icon={EyeOff}
            variant="page"
            title="Nessun casting"
            description={`${excludedCount} sono nascosti dai tag.`}
            primaryAction={{ label: 'Mostra esclusi', onClick: () => setShowExcluded(true) }}
            secondaryAction={{ label: 'Gestisci tag', to: '/tag?scheda=casting' }}
          />
        ) : filter.showHidden ? (
          <EmptyState icon={EyeOff} variant="page" title="Nessun casting nascosto" description="I casting che scarti compaiono qui." />
        ) : (
          <EmptyState
            icon={activeFilters > 0 ? SearchX : Clapperboard}
            variant="page"
            title="Nessun casting trovato"
            description="Aggiorna le fonti o cambia i filtri."
            primaryAction={refreshing ? undefined : { label: 'Aggiorna ora', onClick: () => { void handleRefreshNow(); } }}
            secondaryAction={activeFilters > 0 ? { label: 'Reimposta filtri', onClick: reset } : undefined}
          />
        )
      ) : (
        <ul className="grid grid-cols-[repeat(auto-fill,minmax(17rem,1fr))] gap-3 lg:gap-4">
          {sorted.map(c => (
            <li key={c.id} className="min-w-0">
              <CastingCard
                casting={c}
                onToggleFavorite={toggleFavorite}
                onMarkApplied={markApplied}
                onUnmarkApplied={unmarkApplied}
                onToggleHidden={toggleHidden}
              />
            </li>
          ))}
        </ul>
      )}
    </PageContainer>
  );
}

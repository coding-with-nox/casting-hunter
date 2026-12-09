import { Star } from 'lucide-react';
import { CastingCard } from '../components/CastingCard';
import { PageContainer } from '../components/shell/PageContainer';
import { PageHeader } from '../components/shell/PageHeader';
import { Alert } from '../components/ui/Alert';
import { EmptyState } from '../components/ui/EmptyState';
import { CastingCardSkeleton, LoadingRegion } from '../components/ui/Skeleton';
import { useCastingCalls } from '../hooks/useCastingCalls';

export function Favorites() {
  const { calls, loading, error, refetch, toggleFavorite, markApplied, unmarkApplied, toggleHidden } = useCastingCalls();
  const favorites = calls.filter(c => c.isFavorite);
  const initialLoading = loading && calls.length === 0;

  return (
    <PageContainer>
      <PageHeader
        title="Preferiti"
        meta={initialLoading ? undefined : <span role="status">{favorites.length} casting nei preferiti</span>}
      />
      {error && (
        <Alert tone="danger" title="Non riesco a caricare i preferiti" action={{ label: 'Riprova', onClick: () => { void refetch(); } }} className="mb-4">
          {error}
        </Alert>
      )}
      {initialLoading ? (
        <LoadingRegion label="Caricamento preferiti…" className="grid grid-cols-[repeat(auto-fill,minmax(17rem,1fr))] gap-3 lg:gap-4">
          {Array.from({ length: 4 }).map((_, i) => <CastingCardSkeleton key={i} />)}
        </LoadingRegion>
      ) : favorites.length === 0 ? (
        error ? null : (
          <EmptyState
            icon={Star}
            variant="page"
            title="Nessun preferito ancora"
            description="Tocca la stella su un casting per salvarlo qui."
            primaryAction={{ label: 'Vai ai casting', to: '/casting' }}
          />
        )
      ) : (
        <ul className="grid grid-cols-[repeat(auto-fill,minmax(17rem,1fr))] gap-3 lg:gap-4">
          {favorites.map(c => (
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

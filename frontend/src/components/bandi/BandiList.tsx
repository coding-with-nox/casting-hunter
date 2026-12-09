import type { ReactNode } from 'react';
import type { Bando } from '../../api/types';
import { BandoListItemSkeleton, LoadingRegion } from '../ui/Skeleton';
import { BandoListItem } from './BandoListItem';

interface BandiListProps {
  bandi: Bando[];
  loading: boolean;
  selectedId: string | null;
  onOpen: (id: string) => void;
  empty: ReactNode;
  showInternationalBadge?: boolean;
  showConfidence?: boolean;
}

export function BandiList({ bandi, loading, selectedId, onOpen, empty, showInternationalBadge, showConfidence }: BandiListProps) {
  if (loading) {
    return (
      <LoadingRegion label="Caricamento bandi…" className="flex flex-col gap-3">
        {Array.from({ length: 5 }).map((_, i) => <BandoListItemSkeleton key={i} />)}
      </LoadingRegion>
    );
  }
  if (bandi.length === 0) return <>{empty}</>;
  return (
    <ul className="flex flex-col gap-3">
      {bandi.map(b => (
        <BandoListItem
          key={b.id}
          bando={b}
          selected={selectedId === b.id}
          onOpen={onOpen}
          showInternationalBadge={showInternationalBadge}
          showConfidence={showConfidence}
        />
      ))}
    </ul>
  );
}

import { useCallback, type ReactNode } from 'react';
import type { Bando } from '../../api/types';
import { useToast } from '../ui/toast-context';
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
  onSetUserStatus?: (id: string, status: 'Considerato' | 'Escluso' | null) => Promise<boolean>;
}

export function BandiList({ bandi, loading, selectedId, onOpen, empty, showInternationalBadge, showConfidence, onSetUserStatus }: BandiListProps) {
  const { toast } = useToast();
  const toggleExcluded = useCallback(async (b: Bando) => {
    if (!onSetUserStatus) return;
    const previous = b.userStatus ?? null;
    if (previous === 'Escluso') {
      await onSetUserStatus(b.id, null);
      return;
    }
    if (!(await onSetUserStatus(b.id, 'Escluso'))) return;
    toast({
      tone: 'info',
      title: 'Bando escluso',
      description: b.title,
      action: { label: 'Annulla', onClick: () => { void onSetUserStatus(b.id, previous); } },
    });
  }, [onSetUserStatus, toast]);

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
          onToggleExcluded={onSetUserStatus ? toggleExcluded : undefined}
        />
      ))}
    </ul>
  );
}

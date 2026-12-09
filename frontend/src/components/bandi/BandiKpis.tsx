import { Check, X } from 'lucide-react';
import type { Bando } from '../../api/types';
import { KpiCard } from '../ui/KpiCard';
import { KpiSkeleton } from '../ui/Skeleton';

export function BandiKpis({ bandi, visible, loading }: { bandi: Bando[]; visible: number; loading: boolean }) {
  if (loading) {
    return <div className="grid grid-cols-2 gap-3 md:grid-cols-4">{Array.from({ length: 4 }).map((_, i) => <KpiSkeleton key={i} />)}</div>;
  }
  return (
    <ul className="grid grid-cols-2 gap-3 md:grid-cols-4" aria-label="Riepilogo bandi">
      <li><KpiCard label="Archivio" value={bandi.length} /></li>
      <li><KpiCard label="Visibili" value={visible} /></li>
      <li><KpiCard label="Considerati" value={bandi.filter(b => b.userStatus === 'Considerato').length} icon={Check} tone="ok" /></li>
      <li><KpiCard label="Esclusi" value={bandi.filter(b => b.userStatus === 'Escluso').length} icon={X} tone="danger" /></li>
    </ul>
  );
}

import { useMemo } from 'react';
import { Globe } from 'lucide-react';
import { BandiList } from '../../components/bandi/BandiList';
import { Alert } from '../../components/ui/Alert';
import { EmptyState } from '../../components/ui/EmptyState';
import { KpiCard } from '../../components/ui/KpiCard';
import { KpiSkeleton } from '../../components/ui/Skeleton';
import { useBandi } from './bandi-context';

export function BandiInternationalPage() {
  const { data, detail, internationalBandi, internationalSourceNames } = useBandi();
  const initialLoading = !data.loaded;

  const sorted = useMemo(() => [...internationalBandi]
    .sort((a, b) => new Date(b.publishedAt ?? b.createdAt).getTime() - new Date(a.publishedAt ?? a.createdAt).getTime()),
  [internationalBandi]);

  return (
    <div className="flex flex-col gap-5">
      {initialLoading ? (
        <div className="grid grid-cols-2 gap-3 md:grid-cols-3">{Array.from({ length: 3 }).map((_, i) => <KpiSkeleton key={i} />)}</div>
      ) : (
        <ul className="grid grid-cols-2 gap-3 md:grid-cols-3" aria-label="Riepilogo bandi internazionali">
          <li><KpiCard label="Bandi internazionali" value={internationalBandi.length} /></li>
          <li><KpiCard label="Considerati" value={internationalBandi.filter(b => b.userStatus === 'Considerato').length} tone="ok" /></li>
          <li><KpiCard label="Fonti attive" value={internationalSourceNames.size} tone="accent" /></li>
        </ul>
      )}

      <Alert tone="info">I bandi internazionali sono pubblicati in lingua originale (inglese, francese, ecc.).</Alert>

      <section aria-labelledby="archivio-int">
        <div className="mb-3 flex items-center justify-between">
          <h2 id="archivio-int" className="font-display text-h3 text-ink">Archivio internazionale</h2>
          {!initialLoading && <p role="status" className="text-caption text-ink-muted">{internationalBandi.length} risultati</p>}
        </div>
        <BandiList
          bandi={sorted}
          loading={initialLoading}
          selectedId={detail.selectedId}
          onOpen={detail.openDetail}
          onSetUserStatus={detail.handleSetUserStatus}
          showInternationalBadge
          showConfidence={false}
          empty={
            <EmptyState
              icon={Globe}
              title="Nessun bando internazionale"
              description="Aggiungi una fonte internazionale in Bandi > Impostazioni (spunta “Fonte internazionale”), poi esegui lo scrape."
              primaryAction={{ label: 'Vai alle impostazioni bandi', to: '/bandi/impostazioni' }}
            />
          }
        />
      </section>
    </div>
  );
}

import { Outlet } from 'react-router';
import { Landmark } from 'lucide-react';
import { OpportunityDrawerHost } from '../../components/crm/OpportunityDrawer';
import { PageContainer } from '../../components/shell/PageContainer';
import { Alert } from '../../components/ui/Alert';
import { DetailSkeleton, LoadingRegion } from '../../components/ui/Skeleton';
import { CrmProvider } from '../../context/CrmProvider';
import { useCrmBoot } from '../../hooks/useCrmBoot';
import { EmptyState } from '../../components/ui/EmptyState';

/** Carica etichette (meta) e campagne una volta, poi monta le pagine e la scheda trattativa condivisa. */
export function DistribuzioneLayout() {
  const boot = useCrmBoot();

  if (boot.error && !boot.data) {
    return (
      <PageContainer>
        <Alert tone="danger" title="Non riesco a caricare la Distribuzione" action={{ label: 'Riprova', onClick: boot.reload }}>{boot.error}</Alert>
      </PageContainer>
    );
  }
  if (!boot.data) {
    return (
      <PageContainer>
        <LoadingRegion label="Caricamento della distribuzione…"><DetailSkeleton /></LoadingRegion>
      </PageContainer>
    );
  }
  if (boot.data.campaigns.length === 0) {
    return (
      <PageContainer>
        <EmptyState variant="page" icon={Landmark} title="Nessuna campagna configurata" description="Crea una produzione e una campagna per iniziare a usare la Distribuzione." />
      </PageContainer>
    );
  }
  return (
    <CrmProvider boot={boot.data}>
      <Outlet />
      <OpportunityDrawerHost />
    </CrmProvider>
  );
}

import { SearchX } from 'lucide-react';
import { PageContainer } from '../components/shell/PageContainer';
import { PageHeader } from '../components/shell/PageHeader';
import { EmptyState } from '../components/ui/EmptyState';

export function NotFoundPage() {
  return (
    <PageContainer>
      <PageHeader title="Pagina non trovata" />
      <EmptyState
        icon={SearchX}
        variant="page"
        title="Questa pagina non esiste"
        description="Controlla l'indirizzo o torna ai casting."
        primaryAction={{ label: 'Vai ai casting', to: '/casting' }}
      />
    </PageContainer>
  );
}

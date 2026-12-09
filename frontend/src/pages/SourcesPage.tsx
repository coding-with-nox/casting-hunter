import { ChevronRight, Database } from 'lucide-react';
import { Link } from 'react-router';
import { PlaceholderPage } from './PlaceholderPage';
import { Card, CardTitle } from '../components/ui/Card';

const LINKS = [
  { to: '/impostazioni', title: 'Fonti dei casting', text: 'Siti integrati e personalizzati, attivazione e URL.' },
  { to: '/bandi/impostazioni', title: 'Fonti dei bandi', text: 'Registry delle fonti, scrape P1/P2/P3 e parole escluse.' },
];

export function SourcesPage() {
  return (
    <PlaceholderPage
      title="Fonti dati"
      projectScoped={false}
      icon={Database}
      emptyTitle="La gestione centralizzata delle fonti sta per arrivare"
      description={() => 'Per ora le fonti si gestiscono in due punti. Presto le troverai tutte qui.'}
      features={[]}
      primaryAction={{ label: 'Fonti casting', to: '/impostazioni' }}
      secondaryAction={{ label: 'Fonti bandi', to: '/bandi/impostazioni' }}
      extra={
        <ul className="mt-5 grid grid-cols-1 gap-4 md:grid-cols-2">
          {LINKS.map(l => (
            <li key={l.to}>
              <Card interactive className="h-full">
                <CardTitle>
                  <Link to={l.to} className="flex items-center justify-between after:absolute after:inset-0">
                    {l.title}
                    <ChevronRight aria-hidden="true" className="size-5 text-ink-muted" />
                  </Link>
                </CardTitle>
                <p className="mt-1 text-body text-ink-muted">{l.text}</p>
              </Card>
            </li>
          ))}
        </ul>
      }
    />
  );
}

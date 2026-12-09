import { CalendarDays } from 'lucide-react';
import { PlaceholderPage } from '../PlaceholderPage';

export function CalendarPage() {
  return (
    <PlaceholderPage
      title="Calendario"
      icon={CalendarDays}
      emptyTitle="Il calendario sta per arrivare"
      description={p => `Date, repliche e scadenze di ${p} in una vista mensile.`}
      features={[
        'Vista mensile di date e repliche',
        'Scadenze di bandi e trattative',
        'Filtro per progetto',
      ]}
      primaryAction={{ label: 'Vai alla pipeline', to: '/distribuzione/pipeline' }}
    />
  );
}

import { CalendarDays, Columns3, Landmark, ListChecks } from 'lucide-react';
import { PlaceholderPage } from '../PlaceholderPage';

export function PipelinePage() {
  return (
    <PlaceholderPage
      title="Pipeline"
      icon={Columns3}
      emptyTitle="La pipeline sta per arrivare"
      description={p => `Qui seguirai ogni trattativa di ${p}, dal primo contatto alla data confermata.`}
      features={[
        'Colonne per fase: da qualificare, contatto, trattativa, confermata',
        'Promemoria di follow-up sulle trattative ferme',
        'Valore previsto e date confermate in un colpo d\'occhio',
      ]}
      primaryAction={{ label: 'Esplora i bandi', to: '/bandi' }}
      secondaryAction={{ label: 'Vai ai casting', to: '/casting' }}
    />
  );
}

export function OrganizationsPage() {
  return (
    <PlaceholderPage
      title="Organizzazioni"
      icon={Landmark}
      emptyTitle="L'anagrafica organizzazioni sta per arrivare"
      description={p => `Teatri, festival e circuiti con contatti e storico in un unico posto, pronti per ${p}.`}
      features={[
        'Scheda per ogni teatro, festival o circuito',
        'Contatti e storico delle interazioni',
        'Collegamento diretto alle trattative',
      ]}
      primaryAction={{ label: 'Vedi contatti teatri', to: '/bandi/contatti' }}
      secondaryAction={{ label: 'Vai alla pipeline', to: '/distribuzione/pipeline' }}
    />
  );
}

export function ActivitiesPage() {
  return (
    <PlaceholderPage
      title="Attività"
      icon={ListChecks}
      emptyTitle="Le attività stanno per arrivare"
      description={p => `Promemoria, follow-up e scadenze di ${p} in una lista unica, senza dimenticare nessuno.`}
      features={[
        'Promemoria con data e responsabile',
        'Follow-up collegati alle trattative',
        'Vista per scadenza',
      ]}
      primaryAction={{ label: 'Vai alla pipeline', to: '/distribuzione/pipeline' }}
    />
  );
}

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

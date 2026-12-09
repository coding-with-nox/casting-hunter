import { ChevronRight } from 'lucide-react';
import { Link } from 'react-router';
import { Card, CardTitle } from '../ui/Card';

const LINKS = [
  { to: '/bandi/impostazioni', title: 'Fonti dei bandi', text: 'Aggiungi o modifica fonti curate, scrape P1/P2/P3 e parole escluse.' },
  { to: '/impostazioni', title: 'Fonti dei casting', text: 'Siti integrati e personalizzati, attivazione e URL.' },
];

/** Aggiunta/eliminazione delle fonti restano nelle pagine esistenti: qui solo monitoraggio e pianificazione. */
export function ManualSourcesNote() {
  return (
    <section aria-labelledby="gestione-manuale">
      <h2 id="gestione-manuale" className="mb-2 font-display text-h3 text-ink">Gestione manuale delle fonti</h2>
      <ul className="grid grid-cols-1 gap-3 md:grid-cols-2">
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
    </section>
  );
}

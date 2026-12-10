import { Circle } from 'lucide-react';
import type { CallRicorrente } from '../../api/sourcesTypes';
import { cn } from '../../lib/cn';
import { hasMonths, MONTHS, MONTHS_SHORT, opensInMonth } from '../../lib/sources-format';

interface Props { calls: CallRicorrente[]; onOpen: (id: number) => void }

/** Periodo tipico di apertura per mese. Le aperture sono stime: la forma ● e il testo per screen reader non dipendono dal colore. */
export function OpeningMonthsMatrix({ calls, onOpen }: Props) {
  const withMonths = calls.filter(hasMonths);
  const without = calls.filter(c => !hasMonths(c));
  const current = new Date().getMonth() + 1;
  return (
    <div className="flex flex-col gap-4">
      <div role="region" aria-label="Periodo tipico di apertura per mese" tabIndex={0} className="overflow-x-auto rounded-lg border border-line bg-surface">
        <table className="w-full border-collapse text-body">
          <caption className="sr-only">Periodo tipico di apertura per mese (stime da verificare)</caption>
          <thead>
            <tr className="border-b border-line">
              <th scope="col" className="px-4 py-2 text-left text-overline text-ink-muted">CALL</th>
              {MONTHS_SHORT.map((m, i) => (
                <th key={m} scope="col" style={{ minWidth: 'var(--matrix-cell-w)' }} className={cn('px-1 py-2 text-center text-overline text-ink-muted', i + 1 === current && 'border-x border-accent')}>
                  <abbr title={MONTHS[i]} className="no-underline">{m}</abbr>
                  {i + 1 === current && <span className="sr-only"> (mese corrente)</span>}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {withMonths.map(c => (
              <tr key={c.id} className="border-b border-line last:border-0 hover:bg-hover">
                <th scope="row" className="px-4 py-2 text-left font-medium">
                  <button type="button" onClick={() => onOpen(c.id)} className="rounded-sm text-left hover:underline">{c.name}</button>
                  <span className="block text-caption font-normal text-ink-muted">{c.apertureText}</span>
                </th>
                {MONTHS_SHORT.map((m, i) => {
                  const active = opensInMonth(c, i + 1);
                  return (
                    <td key={m} className={cn('h-10 px-1 text-center', i + 1 === current && 'border-x border-accent')}>
                      {active && (
                        <>
                          <Circle aria-hidden="true" className="mx-auto size-3.5 fill-accent text-accent" />
                          <span className="sr-only">apertura tipica</span>
                        </>
                      )}
                    </td>
                  );
                })}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {without.length > 0 && (
        <section aria-labelledby="senza-periodo">
          <h2 id="senza-periodo" className="mb-1 text-h3 font-display text-ink">Senza periodo definito</h2>
          <ul className="text-body text-ink-muted">
            {without.map(c => (
              <li key={c.id}>
                <button type="button" onClick={() => onOpen(c.id)} className="rounded-sm text-ink hover:underline">{c.name}</button>
                {' · '}{c.apertureText}
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  );
}

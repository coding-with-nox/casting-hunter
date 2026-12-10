import { Link } from 'react-router';
import { Switch } from '../ui/Switch';
import { cn } from '../../lib/cn';

interface ExcludedToggleProps {
  checked: boolean;
  onCheckedChange: (v: boolean) => void;
  excludedCount: number;
  scope: 'casting' | 'bandi';
  className?: string;
}

/** Interruttore "Mostra esclusi" con contatore e link alla gestione dei tag. */
export function ExcludedToggle({ checked, onCheckedChange, excludedCount, scope, className }: ExcludedToggleProps) {
  // Con esclusi visibili e contatore a zero l'utente deve poter spegnere l'interruttore.
  const disabled = excludedCount === 0 && !checked;
  return (
    <div className={cn('flex flex-wrap items-center gap-x-3 gap-y-1', className)}>
      <span className="inline-flex items-center gap-2">
        <Switch checked={checked} onCheckedChange={onCheckedChange} label="Mostra esclusi" disabled={disabled} />
        <span aria-hidden="true" className="text-body text-ink">Mostra esclusi</span>
      </span>
      <span className="text-caption text-ink-muted">
        <span aria-live="polite">{excludedCount} esclusi dai tag</span>
        {' · '}
        <Link to={`/tag?scheda=${scope}`} className="text-accent-text underline-offset-2 hover:underline">Gestisci tag</Link>
      </span>
    </div>
  );
}

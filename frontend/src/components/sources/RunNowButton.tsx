import { Hourglass, LoaderCircle, Play } from 'lucide-react';
import type { RunUiState } from '../../hooks/useSources';
import { Button } from '../ui/Button';

interface RunNowButtonProps {
  sourceName: string;
  state: RunUiState;
  disabled?: boolean;
  onClick: () => void;
  size?: 'sm' | 'md';
  variant?: 'primary' | 'secondary';
  className?: string;
}

/** "Esegui ora": idle → richiesta → in coda → in esecuzione (lo stato arriva dal polling dell'elenco). */
export function RunNowButton({ sourceName, state, disabled, onClick, size = 'sm', variant = 'secondary', className }: RunNowButtonProps) {
  if (state === 'queued') {
    return <Button size={size} variant="secondary" disabled leadingIcon={Hourglass} aria-label={`${sourceName}: richiesta in coda`} className={className}>In coda</Button>;
  }
  if (state === 'running') {
    return <Button size={size} variant="secondary" disabled leadingIcon={LoaderCircle} aria-label={`${sourceName}: in esecuzione`} className={className}>In esecuzione</Button>;
  }
  if (state === 'requesting') {
    return <Button size={size} variant="secondary" loading aria-label={`Richiesta in corso: ${sourceName}`} className={className}>Richiesta…</Button>;
  }
  return (
    <Button size={size} variant={variant} leadingIcon={Play} disabled={disabled} onClick={onClick} aria-label={`Esegui ora: ${sourceName}`} className={className}>
      Esegui ora
    </Button>
  );
}

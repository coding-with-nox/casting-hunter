import { useState } from 'react';
import { RefreshCw } from 'lucide-react';
import { cn } from '../lib/cn';
import { Tooltip } from './ui/Tooltip';

interface Props {
  secondsLeft: number;
  totalSeconds: number;
  refreshing: boolean;
  onClick: () => void;
}

export function RefreshTimer({ secondsLeft, totalSeconds, refreshing, onClick }: Props) {
  const pct = totalSeconds > 0 ? ((totalSeconds - secondsLeft) / totalSeconds) * 100 : 0;
  const size = 32;
  const r = 13;
  const circ = 2 * Math.PI * r;
  const dash = circ * (1 - pct / 100);

  // Annuncia solo le transizioni di `refreshing` (aggiornamento stato durante il render).
  const [prevRefreshing, setPrevRefreshing] = useState(refreshing);
  const [message, setMessage] = useState('');
  if (prevRefreshing !== refreshing) {
    setPrevRefreshing(refreshing);
    setMessage(refreshing ? 'Aggiornamento in corso' : 'Aggiornamento completato');
  }

  const tip = refreshing
    ? 'Aggiornamento in corso…'
    : `Prossimo aggiornamento tra ${secondsLeft} s. Clic per aggiornare ora`;

  return (
    <>
      <Tooltip content={tip} side="bottom">
        <button
          type="button"
          onClick={() => { if (!refreshing) onClick(); }}
          aria-label="Aggiorna le fonti ora"
          aria-busy={refreshing || undefined}
          aria-disabled={refreshing || undefined}
          className="relative inline-flex size-9 shrink-0 items-center justify-center rounded-full hover:bg-hover pointer-coarse:size-10"
        >
          <svg aria-hidden="true" width={size} height={size} viewBox={`0 0 ${size} ${size}`} className="-rotate-90">
            <circle cx={size / 2} cy={size / 2} r={r} fill="none" className="stroke-line" strokeWidth="2" />
            <circle
              cx={size / 2} cy={size / 2} r={r} fill="none"
              className={cn(refreshing ? 'stroke-ink-muted' : 'stroke-gold', 'transition-[stroke-dashoffset] duration-[900ms] ease-linear motion-reduce:transition-none')}
              strokeWidth="2"
              strokeDasharray={circ}
              strokeDashoffset={dash}
              strokeLinecap="round"
            />
          </svg>
          <span aria-hidden="true" className="absolute flex items-center justify-center text-caption font-semibold tabular-nums text-gold-text">
            {refreshing
              ? <RefreshCw className="size-3.5 animate-spin text-ink-muted-strong motion-reduce:animate-none" />
              : secondsLeft > 99 ? '99+' : secondsLeft}
          </span>
        </button>
      </Tooltip>
      <span role="status" className="sr-only">{message}</span>
    </>
  );
}

import { CalendarClock } from 'lucide-react';
import { crmApi } from '../../api/crmApi';
import type { NextStepKey, NextStepSuggestion as Suggestion } from '../../api/crmTypes';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { Button } from '../ui/Button';

const STEPS: { key: NextStepKey; label: string }[] = [
  { key: 'FollowUp1', label: 'Primo follow-up' },
  { key: 'FollowUp2', label: 'Secondo follow-up' },
];
const fmt = (ymd: string, opts: Intl.DateTimeFormatOptions) => new Date(`${ymd}T12:00:00`).toLocaleDateString('it-IT', opts);

/** Suggerisce la data del prossimo passo in giorni lavorativi (festivita' escluse); la scelta resta all'utente. */
export function NextStepSuggestion({ onPick, selected, disabled }: { onPick: (yyyyMmDd: string) => void; selected?: string; disabled?: boolean }) {
  const q = useCrmQuery(() => Promise.all(STEPS.map(s => crmApi.getNextStep(s.key))), 'next-step');
  // Il suggerimento e' un aiuto: se non si carica il form resta usabile a mano.
  if (q.error && !q.data) return null;
  if (!q.data) return <p role="status" className="text-caption text-ink-muted">Calcolo delle date suggerite…</p>;
  return (
    <div role="group" aria-label="Date suggerite per il prossimo passo" className="flex flex-col gap-1.5 rounded-md border border-line bg-sunken p-2.5">
      <p className="flex items-center gap-1.5 text-caption font-medium text-ink-muted-strong">
        <CalendarClock aria-hidden="true" className="size-3.5" />Prossimo passo suggerito (giorni lavorativi)
      </p>
      <div className="flex flex-wrap gap-2">
        {q.data.map((s: Suggestion, i) => (
          <Button key={s.step} type="button" size="sm" variant={selected === s.suggestedDate ? 'primary' : 'secondary'} disabled={disabled}
            aria-pressed={selected === s.suggestedDate} onClick={() => onPick(s.suggestedDate)}
            aria-label={`${STEPS[i].label}: ${fmt(s.suggestedDate, { weekday: 'long', day: 'numeric', month: 'long' })}, tra ${s.minBusinessDays} e ${s.maxBusinessDays} giorni lavorativi`}>
            {STEPS[i].label} · {fmt(s.suggestedDate, { weekday: 'short', day: 'numeric', month: 'short' })}
          </Button>
        ))}
      </div>
      <p className="text-caption text-ink-muted-strong">
        {q.data.map((s, i) => `${STEPS[i].label}: ${s.minBusinessDays}–${s.maxBusinessDays} giorni lavorativi`).join(' · ')}
      </p>
    </div>
  );
}

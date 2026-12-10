import { useEffect, useRef } from 'react';
import { ArrowRight, Check, ChevronDown } from 'lucide-react';
import type { CrmLabel, StageKey } from '../../api/crmTypes';
import { cn } from '../../lib/cn';
import { isTailStage, splitStages, stageKind } from '../../lib/crm-stages';
import { Alert } from '../ui/Alert';
import { Button } from '../ui/Button';
import { MoveToStageMenu } from './MoveToStageMenu';

interface Props {
  stages: CrmLabel<StageKey>[];
  currentStage: StageKey;
  organizationName: string;
  daysInStage: number | null;
  lossReason: string | null;
  disabled?: boolean;
  onAdvance: (next: StageKey) => void;
  onChangeStage: (stage: StageKey) => void;
  onReopen: () => void;
}

const chevron = '[clip-path:polygon(0_0,calc(100%-10px)_0,100%_50%,calc(100%-10px)_100%,0_100%,10px_50%)]';

/** Barra fasi stile Dynamics: sola visualizzazione + "Avanza a…" / "Cambia fase" (nessuna fase cliccabile). */
export function StageBar({ stages, currentStage, organizationName, daysInStage, lossReason, disabled, onAdvance, onChangeStage, onReopen }: Props) {
  const { main } = splitStages(stages);
  const tail = isTailStage(currentStage);
  const idx = main.findIndex(s => s.key === currentStage);
  const next = !tail && idx >= 0 && idx < main.length - 1 ? main[idx + 1] : null;
  const currentLabel = stages.find(s => s.key === currentStage)?.label ?? currentStage;
  const kind = stageKind(currentStage);
  const listRef = useRef<HTMLOListElement>(null);

  useEffect(() => {
    listRef.current?.querySelector('[aria-current="step"]')?.scrollIntoView({
      block: 'nearest', inline: 'center',
      behavior: window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth',
    });
  }, [currentStage]);

  return (
    <div className="sticky top-0 z-(--z-sticky) border-b border-line bg-surface px-4 py-3 sm:px-5">
      {tail && (
        <Alert className="mb-3" tone={kind === 'lost' ? 'danger' : kind === 'later' ? 'warn' : 'info'}
          title={kind === 'lost' ? 'Trattativa persa' : kind === 'later' ? 'Da ricontattare in futuro' : 'Trattativa sospesa'}>
          {kind === 'lost' && lossReason ? `Motivo: ${lossReason}` : currentLabel}
        </Alert>
      )}

      <p className="text-caption text-ink-muted-strong sm:hidden">
        {tail ? currentLabel : `Fase ${idx + 1} di ${main.length} · ${currentLabel}`}
      </p>
      {!tail && idx >= 0 && (
        <div aria-hidden="true" className="mt-1 h-1.5 overflow-hidden rounded-full bg-sunken sm:hidden">
          <div className="h-full bg-accent" style={{ width: `${((idx + 1) / main.length) * 100}%` }} />
        </div>
      )}

      <ol ref={listRef} aria-label="Avanzamento della trattativa" className="hidden gap-0 overflow-x-auto pb-1 sm:flex">
        {main.map((s, i) => {
          const state = tail ? 'todo' : i < idx ? 'done' : i === idx ? 'current' : 'todo';
          return (
            <li
              key={s.key}
              aria-current={state === 'current' ? 'step' : undefined}
              className={cn(
                'flex h-9 shrink-0 items-center gap-1 whitespace-nowrap py-0 pl-4 pr-4 text-caption',
                i > 0 && '-ml-2.5', chevron,
                state === 'done' && 'bg-accent-soft text-accent-text',
                state === 'current' && 'bg-accent font-semibold text-accent-ink',
                state === 'todo' && 'bg-sunken text-ink-muted-strong',
              )}
            >
              {state === 'done' && <Check aria-hidden="true" className="size-3.5" />}
              <span className="tabular-nums">{i + 1}</span>
              <span>{s.label}</span>
              <span className="sr-only">{state === 'done' ? ', completata' : state === 'current' ? ', fase attuale' : ', da fare'}</span>
            </li>
          );
        })}
      </ol>

      <div className="mt-2 flex flex-wrap items-center justify-between gap-2">
        <p className="text-caption text-ink-muted">
          {tail ? currentLabel : `Fase ${idx + 1} di ${main.length}`}
          {daysInStage !== null && ` · in fase da ${daysInStage === 0 ? 'oggi' : daysInStage === 1 ? '1 giorno' : `${daysInStage} giorni`}`}
        </p>
        <div className="flex flex-wrap gap-2 max-sm:w-full max-sm:flex-col">
          {next && (
            <Button variant="primary" size="sm" trailingIcon={ArrowRight} disabled={disabled} onClick={() => onAdvance(next.key)}>
              Avanza a «{next.label}»
            </Button>
          )}
          {tail && <Button variant="primary" size="sm" disabled={disabled} onClick={onReopen}>Riapri trattativa</Button>}
          <MoveToStageMenu
            stages={stages} currentStage={currentStage} organizationName={organizationName} onSelect={onChangeStage}
            trigger={<Button variant="secondary" size="sm" trailingIcon={ChevronDown} disabled={disabled}>Cambia fase</Button>}
          />
        </div>
      </div>
    </div>
  );
}

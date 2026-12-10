import { useState } from 'react';
import { ChevronDown } from 'lucide-react';
import type { DataSourceRun, RunTrigger } from '../../api/sourcesTypes';
import { cn } from '../../lib/cn';
import { formatDuration, fullDateTime } from '../../lib/sources-format';
import { Button } from '../ui/Button';
import { RunStatusBadge } from './badges';

const TRIGGER_LABEL: Record<RunTrigger, string> = { Schedule: 'Pianificato', Manual: 'Manuale', Startup: "All'avvio" };

function summary(runs: DataSourceRun[]): string {
  const ok = runs.filter(r => r.status === 'Success').length;
  const partial = runs.filter(r => r.status === 'Partial').length;
  const err = runs.filter(r => r.status === 'Error').length;
  return `Ultimi ${runs.length} run: ${ok} riusciti, ${partial} parziali, ${err} in errore`;
}

function RunRow({ run }: { run: DataSourceRun }) {
  const [open, setOpen] = useState(false);
  const duration = formatDuration(run.durationMs);
  const brief = run.status === 'Error' || run.status === 'Blocked' ? run.error : `${run.new} nuovi`;
  return (
    <li className="border-b border-line last:border-0">
      <button
        type="button" aria-expanded={open} onClick={() => setOpen(o => !o)}
        className="flex w-full flex-wrap items-center gap-x-3 gap-y-1 rounded-md px-1 py-3 text-left hover:bg-hover"
      >
        <span className="min-w-0 flex-1">
          <time dateTime={run.startedAt} className="block text-body font-medium text-ink">{fullDateTime(run.startedAt)}</time>
          <span className="block text-caption text-ink-muted">{[duration, TRIGGER_LABEL[run.trigger]].filter(Boolean).join(' · ')}</span>
        </span>
        <RunStatusBadge value={run.status} size="sm" />
        {brief && <span className="max-w-48 truncate text-caption text-ink-muted-strong">{brief}</span>}
        <ChevronDown aria-hidden="true" className={cn('size-4 shrink-0 text-ink-muted transition-transform', open && 'rotate-180')} />
      </button>
      {open && (
        <dl className="grid grid-cols-2 gap-x-4 gap-y-1 px-1 pb-3 text-body sm:grid-cols-3">
          {([['Trovati', run.found], ['Idonei', run.eligible], ['Nuovi', run.new], ['Uniti', run.merged], ['Saltati', run.skipped]] as const).map(([l, v]) => (
            <div key={l}><dt className="text-caption text-ink-muted">{l}</dt><dd className="tabular-nums text-ink">{v}</dd></div>
          ))}
          {run.error && (
            <div className="col-span-full"><dt className="text-caption text-ink-muted">Errore</dt><dd className="break-words text-ink select-text">{run.error}</dd></div>
          )}
        </dl>
      )}
    </li>
  );
}

interface Props { runs: DataSourceRun[]; canLoadMore?: boolean; onLoadMore?: () => void }

export function RunHistoryList({ runs, canLoadMore, onLoadMore }: Props) {
  return (
    <div>
      <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
        <p className="text-body text-ink-muted-strong">{summary(runs)}</p>
        {canLoadMore && <Button variant="ghost" size="sm" onClick={onLoadMore}>Mostra più vecchi</Button>}
      </div>
      <ol>{runs.map(r => <RunRow key={r.id} run={r} />)}</ol>
    </div>
  );
}

import * as DropdownMenu from '@radix-ui/react-dropdown-menu';
import { Hourglass, MoreHorizontal } from 'lucide-react';
import type { ReactNode } from 'react';
import { Link } from 'react-router';
import type { DataSource } from '../../api/sourcesTypes';
import type { RunUiState } from '../../hooks/useSources';
import { QUEUE_STALL_MS } from '../../hooks/useSources';
import { KIND_LABEL, stalledMinutes as stalledMinutesOf } from '../../lib/sources-format';
import { Badge } from '../ui/Badge';
import { IconButton } from '../ui/IconButton';
import { menuContent, menuItem } from '../ui/menu-styles';
import { Switch } from '../ui/Switch';
import { Table, type Column, type SortState } from '../ui/Table';
import { LicenseCell, OfficialBadge, PageChangeFlag, PolicyBadges, RelTime, RunStatusBadge, SourceHealthBadge } from './badges';
import { RunNowButton } from './RunNowButton';

interface SourcesTableProps {
  items: DataSource[];
  loading?: boolean;
  error?: { message: string; onRetry: () => void };
  empty: ReactNode;
  sort: SortState;
  onSortChange: (s: SortState) => void;
  runState: (s: DataSource) => RunUiState;
  queuedSince: (s: DataSource) => number | null;
  onOpen: (id: number, tab?: 'panoramica' | 'run' | 'cambi') => void;
  onRunNow: (id: number) => void;
  onToggleEnabled: (id: number, enabled: boolean) => void;
  onEditSchedule: (id: number) => void;
}

function nextRunCell(s: DataSource) {
  if (!s.isEnabled) return <span className="text-ink-muted">Disattivata</span>;
  if (s.scheduleMode === 'Manual') return <span className="text-ink-muted">Solo manuale</span>;
  return s.nextRunAt ? <RelTime iso={s.nextRunAt} /> : <span className="text-ink-muted">Non pianificato</span>;
}

/** Causa breve del problema, leggibile senza aprire il dettaglio. */
function shortCause(s: DataSource): string | null {
  if (s.health === 'Blocked') return 'Bloccata da robots.txt';
  return s.lastRun?.status === 'Error' || s.lastRun?.status === 'Partial' ? s.lastRun.error ?? null : null;
}

export function SourcesTable({
  items, loading, error, empty, sort, onSortChange, runState, queuedSince, onOpen, onRunNow, onToggleEnabled, onEditSchedule,
}: SourcesTableProps) {
  const stalledMinutes = (s: DataSource): number | null => {
    return runState(s) === 'queued' ? stalledMinutesOf(queuedSince(s), QUEUE_STALL_MS) : null;
  };

  const columns: Column<DataSource>[] = [
    {
      id: 'name', header: 'Fonte', sortable: true, isRowHeader: true,
      cell: s => {
        const st = runState(s);
        return (
          <div className="flex flex-col items-start gap-1 py-2">
            <button type="button" onClick={() => onOpen(s.id)} className="rounded-sm text-left font-medium text-ink hover:underline">
              {s.name}
            </button>
            <p className="flex flex-wrap items-center gap-1.5 text-caption font-normal text-ink-muted">
              <span>{[KIND_LABEL[s.kind], s.regione].filter(Boolean).join(' · ')}</span>
              {s.isBuiltIn && <Badge tone="neutral" variant="outline">Integrata</Badge>}
              {s.isOfficial && <OfficialBadge />}
            </p>
            <div className="flex flex-col items-start gap-1 font-normal md:hidden">
              <SourceHealthBadge value={s.health} consecutiveFailures={s.consecutiveFailures} />
              {s.pendingPageChanges > 0 && <PageChangeFlag count={s.pendingPageChanges} onClick={() => onOpen(s.id, 'cambi')} />}
              <p className="text-caption text-ink-muted">
                Ultimo run {s.lastRun ? <RelTime iso={s.lastRun.at} /> : 'mai'} · prossimo {nextRunCell(s)}
              </p>
              {shortCause(s) && <p className="text-caption text-danger">{shortCause(s)}</p>}
              <RunNowButton sourceName={s.name} state={st} disabled={!s.isEnabled} onClick={() => onRunNow(s.id)} className="min-h-10" />
            </div>
          </div>
        );
      },
    },
    {
      id: 'health', header: 'Salute', sortable: true, hideBelow: 'md',
      cell: s => (
        <div className="flex flex-col items-start gap-1 py-2">
          <SourceHealthBadge value={s.health} consecutiveFailures={s.consecutiveFailures} />
          {s.pendingPageChanges > 0 && <PageChangeFlag count={s.pendingPageChanges} onClick={() => onOpen(s.id, 'cambi')} />}
        </div>
      ),
    },
    {
      id: 'lastRun', header: 'Ultimo run', sortable: true, hideBelow: 'md',
      cell: s => {
        const st = runState(s);
        const stalled = stalledMinutes(s);
        return (
          <div className="flex flex-col items-start gap-1 py-2">
            {st === 'running' && <RunStatusBadge value="Running" size="sm" />}
            {st === 'queued' && (stalled !== null
              ? <Badge tone="warn" icon={Hourglass}>In coda da {stalled} min</Badge>
              : <RunStatusBadge value="Queued" size="sm" />)}
            {s.lastRun ? (
              <>
                <span className="flex flex-wrap items-center gap-1.5">
                  <RelTime iso={s.lastRun.at} />
                  <RunStatusBadge value={s.lastRun.status} size="sm" />
                </span>
                <span className="max-w-64 truncate text-caption font-normal text-ink-muted" title={shortCause(s) ?? undefined}>
                  {shortCause(s) ?? `${s.lastRun.found} trovati · ${s.lastRun.new} nuovi`}
                </span>
              </>
            ) : <span className="text-ink-muted">Mai eseguita</span>}
          </div>
        );
      },
    },
    { id: 'nextRunAt', header: 'Prossimo run', sortable: true, hideBelow: 'lg', cell: s => nextRunCell(s) },
    { id: 'license', header: 'Licenza', hideBelow: 'lg', cell: s => <div className="py-2"><LicenseCell license={s.license} /></div> },
    { id: 'policy', header: 'Policy', hideBelow: 'xl', cell: s => <div className="py-2"><PolicyBadges robots={s.robotsPolicy} userAgent={s.userAgentPolicy} /></div> },
    {
      id: 'enabled', header: 'Attiva', hideBelow: 'md',
      cell: s => <Switch checked={s.isEnabled} onCheckedChange={v => onToggleEnabled(s.id, v)} label={`Attiva ${s.name}`} />,
    },
    {
      id: 'actions', header: 'Azioni', align: 'end',
      cell: s => {
        const st = runState(s);
        const canRun = s.isEnabled && st === 'idle';
        return (
          <div className="flex items-center justify-end gap-1">
            <span className="max-md:hidden">
              <RunNowButton sourceName={s.name} state={st} disabled={!s.isEnabled} onClick={() => onRunNow(s.id)} />
            </span>
            <DropdownMenu.Root>
              <DropdownMenu.Trigger asChild>
                <IconButton label={`Altre azioni per ${s.name}`} icon={MoreHorizontal} size="sm" />
              </DropdownMenu.Trigger>
              <DropdownMenu.Portal>
                <DropdownMenu.Content align="end" sideOffset={4} className={menuContent}>
                  <DropdownMenu.Item className={menuItem} onSelect={() => onOpen(s.id)}>Apri dettagli</DropdownMenu.Item>
                  <DropdownMenu.Item className={menuItem} disabled={!canRun} onSelect={() => onRunNow(s.id)}>
                    <span className="flex flex-col">
                      Esegui ora
                      {!canRun && <span className="text-caption text-ink-muted">{!s.isEnabled ? 'La fonte è disattivata' : 'Già in coda o in esecuzione'}</span>}
                    </span>
                  </DropdownMenu.Item>
                  <DropdownMenu.Item className={menuItem} onSelect={() => onToggleEnabled(s.id, !s.isEnabled)}>
                    {s.isEnabled ? 'Disattiva' : 'Attiva'}
                  </DropdownMenu.Item>
                  <DropdownMenu.Item className={menuItem} onSelect={() => onEditSchedule(s.id)}>Modifica pianificazione…</DropdownMenu.Item>
                  {s.callRicorrenteId ? (
                    <DropdownMenu.Item className={menuItem} asChild>
                      <Link to={`/bandi/call-ricorrenti?call=${s.callRicorrenteId}`}>Vai alla call ricorrente</Link>
                    </DropdownMenu.Item>
                  ) : null}
                </DropdownMenu.Content>
              </DropdownMenu.Portal>
            </DropdownMenu.Root>
          </div>
        );
      },
    },
  ];

  return (
    <Table
      caption="Elenco delle fonti dati"
      columns={columns}
      rows={items}
      rowKey={s => String(s.id)}
      sort={sort}
      onSortChange={onSortChange}
      loading={loading}
      error={error}
      empty={empty}
      stickyHeader
    />
  );
}

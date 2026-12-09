import type { ReactNode } from 'react';
import { ExternalLink } from 'lucide-react';
import type { CallRicorrente } from '../../api/sourcesTypes';
import { Badge } from '../ui/Badge';
import { Table, type Column, type SortState } from '../ui/Table';
import { CallReliabilityBadge, PageChangeFlag, RecurrenceBadge, RelTime, TargetProjectBadge } from './badges';

interface Props {
  items: CallRicorrente[];
  loading?: boolean;
  error?: { message: string; onRetry: () => void };
  empty: ReactNode;
  sort: SortState;
  onSortChange: (s: SortState) => void;
  onOpen: (id: number) => void;
}

export function RecurringCallsTable({ items, loading, error, empty, sort, onSortChange, onOpen }: Props) {
  const columns: Column<CallRicorrente>[] = [
    {
      id: 'name', header: 'Call', sortable: true, isRowHeader: true,
      cell: c => (
        <div className="flex flex-col items-start gap-1 py-2">
          <span className="flex items-center gap-2">
            <button type="button" onClick={() => onOpen(c.id)} className="rounded-sm text-left font-medium text-ink hover:underline">{c.name}</button>
            {c.url && (
              <a href={c.url} target="_blank" rel="noopener noreferrer" aria-label={`Apri il sito di ${c.name}`} className="inline-flex size-6 items-center justify-center rounded-sm text-ink-muted hover:text-ink max-lg:hidden">
                <ExternalLink aria-hidden="true" className="size-4" />
              </a>
            )}
          </span>
          <span className="text-caption font-normal text-ink-muted md:hidden">{c.category} · {c.apertureText}{c.isEstimate ? ' (stima)' : ''}</span>
        </div>
      ),
    },
    { id: 'category', header: 'Categoria', sortable: true, hideBelow: 'md', cell: c => <Badge tone="neutral">{c.category}</Badge> },
    {
      id: 'apertureText', header: 'Apertura tipica', sortable: true, hideBelow: 'md',
      cell: c => (
        <span className="flex flex-wrap items-center gap-1.5 py-2">
          {c.apertureText}
          {c.isEstimate && <Badge tone="neutral" variant="outline">Stima</Badge>}
          <RecurrenceBadge value={c.recurrence} />
        </span>
      ),
    },
    {
      id: 'target', header: 'Per progetto', sortable: true, hideBelow: 'lg',
      cell: c => (
        <div className="flex flex-col items-start gap-0.5 py-2">
          <TargetProjectBadge value={c.targetProject} />
          {c.targetNote && <span className="text-caption font-normal text-ink-muted">{c.targetNote}</span>}
        </div>
      ),
    },
    {
      id: 'lastChecked', header: 'Ultimo controllo', sortable: true, hideBelow: 'lg',
      cell: c => c.lastCheckedAt ? <RelTime iso={c.lastCheckedAt} /> : <span className="text-ink-muted">{c.dataSourceId ? 'Mai controllata' : 'Non monitorata'}</span>,
    },
    {
      id: 'lastChange', header: 'Ultimo cambio', sortable: true, hideBelow: 'xl',
      cell: c => (
        <span className="flex flex-wrap items-center gap-1.5 py-2">
          {c.lastChangeDetectedAt ? <RelTime iso={c.lastChangeDetectedAt} /> : <span className="text-ink-muted">Nessuno</span>}
          {c.hasUnreviewedChange && <PageChangeFlag />}
        </span>
      ),
    },
    {
      id: 'reliability', header: 'Affidabilità', sortable: true,
      cell: c => (
        <div className="flex flex-col items-start gap-1 py-2">
          <CallReliabilityBadge value={c.reliability} verifiedAt={c.verifiedAt} />
          {c.hasUnreviewedChange && <span className="xl:hidden"><Badge tone="accent">Cambio da rivedere</Badge></span>}
        </div>
      ),
    },
  ];

  return (
    <Table
      caption="Registro delle call ricorrenti" columns={columns} rows={items} rowKey={c => String(c.id)}
      sort={sort} onSortChange={onSortChange} loading={loading} error={error} empty={empty}
    />
  );
}

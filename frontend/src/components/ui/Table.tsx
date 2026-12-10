import { useState, type ReactNode } from 'react';
import { ArrowDown, ArrowUp, ChevronsUpDown } from 'lucide-react';
import { cn } from '../../lib/cn';
import { Alert } from './Alert';
import { Skeleton } from './Skeleton';

export interface Column<T> {
  id: string;
  header: string;
  cell: (row: T) => ReactNode;
  sortable?: boolean;
  align?: 'start' | 'end' | 'center';
  width?: string;
  hideBelow?: 'sm' | 'md' | 'lg' | 'xl';
  isRowHeader?: boolean;
}

export type SortState = { columnId: string; direction: 'asc' | 'desc' } | null;

interface TableProps<T> {
  caption: string;
  columns: Column<T>[];
  rows: T[];
  rowKey: (row: T) => string;
  sort?: SortState;
  onSortChange?: (s: SortState) => void;
  loading?: boolean;
  error?: { message: string; onRetry?: () => void };
  empty?: ReactNode;
  density?: 'comfortable' | 'compact';
  stickyHeader?: boolean;
}

const hide = { sm: 'max-sm:hidden', md: 'max-md:hidden', lg: 'max-lg:hidden', xl: 'max-xl:hidden' };
const align = { start: 'text-left', end: 'text-right', center: 'text-center' };

export function Table<T>({
  caption, columns, rows, rowKey, sort, onSortChange, loading, error, empty, density = 'comfortable', stickyHeader,
}: TableProps<T>) {
  const [announce, setAnnounce] = useState('');

  const nextSort = (columnId: string, header: string) => {
    let next: SortState;
    if (sort?.columnId !== columnId) next = { columnId, direction: 'asc' };
    else if (sort.direction === 'asc') next = { columnId, direction: 'desc' };
    else next = null;
    onSortChange?.(next);
    setAnnounce(next ? `Ordinato per ${header}, ${next.direction === 'asc' ? 'crescente' : 'decrescente'}` : 'Ordinamento rimosso');
  };

  const rowH = density === 'compact' ? 'h-10' : 'h-12';

  return (
    <div className="flex flex-col gap-3">
      {error && <Alert tone="danger" title="Non riesco a caricare i dati" action={error.onRetry ? { label: 'Riprova', onClick: error.onRetry } : undefined}>{error.message}</Alert>}
      <div role="region" aria-label={caption} tabIndex={0} className="overflow-x-auto rounded-lg border border-line bg-surface">
        <table aria-busy={loading || undefined} className="w-full border-collapse text-body">
          <caption className="sr-only">{caption}</caption>
          <thead className={cn(stickyHeader && 'sticky top-0 z-(--z-sticky)', 'bg-surface')}>
            <tr className="border-b border-line">
              {columns.map(c => {
                const sorted = sort?.columnId === c.id ? sort.direction : null;
                return (
                  <th
                    key={c.id}
                    scope="col"
                    style={{ width: c.width }}
                    aria-sort={c.sortable ? (sorted === 'asc' ? 'ascending' : sorted === 'desc' ? 'descending' : 'none') : undefined}
                    className={cn('px-4 py-2 text-overline text-ink-muted', align[c.align ?? 'start'], c.hideBelow && hide[c.hideBelow])}
                  >
                    {c.sortable ? (
                      <button type="button" onClick={() => nextSort(c.id, c.header)} className="inline-flex items-center gap-1 rounded-sm uppercase">
                        {c.header}
                        {sorted === 'asc' ? <ArrowUp aria-hidden="true" className="size-3.5" />
                          : sorted === 'desc' ? <ArrowDown aria-hidden="true" className="size-3.5" />
                          : <ChevronsUpDown aria-hidden="true" className="size-3.5" />}
                      </button>
                    ) : c.header}
                  </th>
                );
              })}
            </tr>
          </thead>
          <tbody>
            {loading
              ? Array.from({ length: 5 }).map((_, i) => (
                  <tr key={i} aria-hidden="true" className={cn('border-b border-line last:border-0', rowH)}>
                    {columns.map(c => (
                      <td key={c.id} className={cn('px-4', c.hideBelow && hide[c.hideBelow])}><Skeleton shape="text" /></td>
                    ))}
                  </tr>
                ))
              : rows.length === 0
                ? (
                  <tr><td colSpan={columns.length} className="p-4">{empty}</td></tr>
                )
                : rows.map(row => (
                    <tr key={rowKey(row)} className={cn('border-b border-line last:border-0 hover:bg-hover', rowH)}>
                      {columns.map(c => {
                        const cls = cn('px-4 tabular-nums', align[c.align ?? 'start'], c.hideBelow && hide[c.hideBelow]);
                        return c.isRowHeader
                          ? <th key={c.id} scope="row" className={cn(cls, 'font-medium')}>{c.cell(row)}</th>
                          : <td key={c.id} className={cls}>{c.cell(row)}</td>;
                      })}
                    </tr>
                  ))}
          </tbody>
        </table>
      </div>
      <span role="status" className="sr-only">{announce}</span>
    </div>
  );
}

import { useCallback, useMemo } from 'react';
import { useSearchParams } from 'react-router';
import { Repeat, SearchX } from 'lucide-react';
import type { Recurrence, TargetProject } from '../../api/sourcesTypes';
import { CallDrawer } from '../../components/sources/CallDrawer';
import { OpeningMonthsMatrix } from '../../components/sources/OpeningMonthsMatrix';
import { RecurringCallsFilterBar } from '../../components/sources/RecurringCallsFilterBar';
import { RecurringCallsTable } from '../../components/sources/RecurringCallsTable';
import { Alert } from '../../components/ui/Alert';
import { EmptyState } from '../../components/ui/EmptyState';
import type { SortState } from '../../components/ui/Table';
import { useRecurringCalls } from '../../hooks/useRecurringCalls';
import { CALL_SORTABLE, EMPTY_CALL_FILTERS, filterCalls, sortCalls, type CallFilters } from '../../lib/recurring-calls';
import { hasMonths } from '../../lib/sources-format';
import { useMediaQuery } from '../../lib/useMediaQuery';

const TARGETS: TargetProject[] = ['Penelope', 'LeMani', 'Entrambi', 'NonSpecificato'];
const TARGET_SLUG: Record<TargetProject, string> = { Penelope: 'penelope', LeMani: 'lemani', Entrambi: 'entrambi', NonSpecificato: 'nd' };
const RECURRENCES: Recurrence[] = ['Annuale', 'AnniAlterni', 'Triennale', 'NonDefinita'];
const RECURRENCE_SLUG: Record<Recurrence, string> = { Annuale: 'annuale', AnniAlterni: 'alterni', Triennale: 'triennale', NonDefinita: 'nd' };

function parseSort(raw: string | null): SortState {
  if (!raw) return null;
  const [columnId, direction] = raw.split(':');
  if (!CALL_SORTABLE.includes(columnId) || (direction !== 'asc' && direction !== 'desc')) return null;
  return { columnId, direction };
}

export function BandiRecurringCallsPage() {
  const [params, setParams] = useSearchParams();
  const isMobile = !useMediaQuery('(min-width: 768px)');
  const isLg = useMediaQuery('(min-width: 1024px)');
  const data = useRecurringCalls();

  const monthRaw = Number(params.get('mese') ?? '0');
  const filters: CallFilters = {
    q: params.get('q') ?? '',
    category: params.get('cat') ?? '',
    target: TARGETS.find(t => TARGET_SLUG[t] === params.get('prog')) ?? '',
    recurrence: RECURRENCES.find(r => RECURRENCE_SLUG[r] === params.get('ric')) ?? '',
    month: Number.isInteger(monthRaw) && monthRaw >= 1 && monthRaw <= 12 ? monthRaw : 0,
    changedOnly: params.get('cambi') === '1',
    view: params.get('vista') === 'mesi' ? 'months' : 'list',
  };
  const sort = parseSort(params.get('sort'));
  const callIdRaw = params.get('call');
  const callId = callIdRaw && Number.isInteger(Number(callIdRaw)) ? Number(callIdRaw) : callIdRaw ? -1 : null;

  const update = useCallback((patch: Record<string, string>, opts: { replace?: boolean } = {}) =>
    setParams(prev => {
      const n = new URLSearchParams(prev);
      for (const [k, v] of Object.entries(patch)) { if (v) n.set(k, v); else n.delete(k); }
      return n;
    }, { replace: opts.replace ?? true }), [setParams]);

  const setFilters = (f: CallFilters) => update({
    q: f.q, cat: f.category, prog: f.target ? TARGET_SLUG[f.target] : '', ric: f.recurrence ? RECURRENCE_SLUG[f.recurrence] : '',
    mese: f.month ? String(f.month) : '', cambi: f.changedOnly ? '1' : '', vista: f.view === 'months' ? 'mesi' : '',
  });

  const all = data.calls;
  const categories = useMemo(() => [...new Set((all ?? []).map(c => c.category))].sort((a, b) => a.localeCompare(b, 'it')), [all]);
  const filtered = useMemo(
    () => (all ? sortCalls(filterCalls(all, filters), sort) : []),
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [all, filters.q, filters.category, filters.target, filters.recurrence, filters.month, filters.changedOnly, sort?.columnId, sort?.direction],
  );
  const changedCount = all?.filter(c => c.hasUnreviewedChange).length ?? 0;
  const toVerifyCount = all?.filter(c => c.reliability !== 'Verificato').length ?? 0;
  const excludedByMonth = filters.month && all ? filterCalls(all, { ...filters, month: 0 }).filter(c => !hasMonths(c)).length : 0;
  const anyFilter = filters.q !== '' || !!(filters.category || filters.target || filters.recurrence || filters.month || filters.changedOnly);
  const resetAll = () => setFilters({ ...filters, ...EMPTY_CALL_FILTERS });
  const showMonths = filters.view === 'months' && isLg;

  const callItem = callId !== null && all ? all.find(c => c.id === callId) ?? null : null;

  if (all && all.length === 0 && !data.error) {
    return (
      <EmptyState
        variant="page" icon={Repeat} title="Nessuna call ricorrente"
        description="Il registro si compila da solo all'avvio dell'app. Se vuoto, verifica che l'aggiornamento iniziale sia stato eseguito."
        primaryAction={{ label: 'Vai a Fonti dati', to: '/fonti' }}
      />
    );
  }

  return (
    <div>
      <p className="mb-4 text-body text-ink-muted">
        {all ? `${all.length} call · ${changedCount} con cambio pagina da rivedere · ${toVerifyCount} da verificare` : <span aria-label="non disponibile">—</span>}
      </p>

      {data.error && all && <Alert tone="warn" title="Non riesco ad aggiornare le call" className="mb-4">{data.error}</Alert>}

      <RecurringCallsFilterBar
        value={filters} onChange={setFilters} categories={categories} resultCount={filtered.length}
        changedCount={changedCount} isMobile={isMobile} canShowMonths={isLg} excludedByMonth={excludedByMonth}
      />

      {showMonths && !data.loading && !data.error ? (
        filtered.length === 0
          ? <EmptyState variant="inline" live icon={SearchX} title="Nessuna call con questi filtri" primaryAction={anyFilter ? { label: 'Reimposta filtri', onClick: resetAll } : undefined} />
          : <OpeningMonthsMatrix calls={filtered} onOpen={id => update({ call: String(id) }, { replace: false })} />
      ) : (
        <RecurringCallsTable
          items={filtered}
          loading={data.loading && !all}
          error={data.error && !all ? { message: data.error, onRetry: data.retry } : undefined}
          sort={sort}
          onSortChange={s => update({ sort: s ? `${s.columnId}:${s.direction}` : '' })}
          onOpen={id => update({ call: String(id) }, { replace: false })}
          empty={<EmptyState variant="inline" live icon={SearchX} title="Nessuna call con questi filtri" primaryAction={anyFilter ? { label: 'Reimposta filtri', onClick: resetAll } : undefined} />}
        />
      )}

      <CallDrawer
        callId={callId}
        call={callItem}
        listLoading={data.loading}
        onClose={() => update({ call: '' })}
        onUpdate={data.update}
        onReviewChange={data.reviewChange}
      />
    </div>
  );
}

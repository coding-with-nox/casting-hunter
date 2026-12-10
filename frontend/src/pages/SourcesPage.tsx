import { useCallback, useMemo, useState } from 'react';
import { useSearchParams } from 'react-router';
import { CircleCheck, Database, Eye, RefreshCw, SearchX, TriangleAlert } from 'lucide-react';
import type { DataSource, SourceKind } from '../api/sourcesTypes';
import { ManualSourcesNote } from '../components/sources/ManualSourcesNote';
import { SourceDrawer, type SourceTab } from '../components/sources/SourceDrawer';
import { PageChangesPanel } from '../components/sources/PageChangesPanel';
import { ScheduleDialog } from '../components/sources/ScheduleDialog';
import { SourcesFilterBar, type SourcesFilters } from '../components/sources/SourcesFilterBar';
import { SourcesTable } from '../components/sources/SourcesTable';
import { PageContainer } from '../components/shell/PageContainer';
import { PageHeader } from '../components/shell/PageHeader';
import { Alert } from '../components/ui/Alert';
import { Button } from '../components/ui/Button';
import { ConfirmDialog } from '../components/ui/Dialog';
import { EmptyState } from '../components/ui/EmptyState';
import { KpiCard } from '../components/ui/KpiCard';
import type { SortState } from '../components/ui/Table';
import { Tabs } from '../components/ui/Tabs';
import { usePageChanges, useSources, useTick } from '../hooks/useSources';
import { useMediaQuery } from '../lib/useMediaQuery';
import {
  HEALTH_ORDER, HEALTH_SLUG, healthsFromSlugs, KIND_SLUG, kindFromSlug, NEEDS_ATTENTION, parseUtc,
} from '../lib/sources-format';

const HINT_KEY = 'cr.sources.hintDismissed';
const SORTABLE = ['name', 'health', 'lastRun', 'nextRunAt'];
const TABS: SourceTab[] = ['panoramica', 'run', 'cambi'];

function parseSort(raw: string | null): SortState {
  if (!raw) return null;
  const [columnId, direction] = raw.split(':');
  if (!SORTABLE.includes(columnId) || (direction !== 'asc' && direction !== 'desc')) return null;
  return { columnId, direction };
}

const time = (iso: string | null | undefined, fallback: number) => (iso ? parseUtc(iso).getTime() : fallback);

function sortSources(list: DataSource[], sort: SortState): DataSource[] {
  const byName = (a: DataSource, b: DataSource) => a.name.localeCompare(b.name, 'it');
  const out = [...list];
  if (!sort) {
    // Predefinito: da controllare (in errore, bloccate, non aggiornate) prima, poi per nome.
    out.sort((a, b) => Number(!NEEDS_ATTENTION.includes(a.health)) - Number(!NEEDS_ATTENTION.includes(b.health))
      || (NEEDS_ATTENTION.includes(a.health) ? HEALTH_ORDER[a.health] - HEALTH_ORDER[b.health] : 0) || byName(a, b));
    return out;
  }
  const d = sort.direction === 'asc' ? 1 : -1;
  const cmp: Record<string, (a: DataSource, b: DataSource) => number> = {
    name: byName,
    health: (a, b) => HEALTH_ORDER[a.health] - HEALTH_ORDER[b.health],
    lastRun: (a, b) => time(a.lastRun?.at, 0) - time(b.lastRun?.at, 0),
    nextRunAt: (a, b) => time(a.nextRunAt, Number.MAX_SAFE_INTEGER) - time(b.nextRunAt, Number.MAX_SAFE_INTEGER),
  };
  out.sort((a, b) => d * cmp[sort.columnId](a, b) || byName(a, b));
  return out;
}

export function SourcesPage() {
  const [params, setParams] = useSearchParams();
  const isMd = useMediaQuery('(min-width: 768px)');
  useTick(60_000);

  const kind = kindFromSlug(params.get('tipo'));
  const health = healthsFromSlugs(params.get('salute'));
  const enabledOnly = params.get('abilitate') === '1';
  const q = params.get('q') ?? '';
  const sort = parseSort(params.get('sort'));
  const sourceIdRaw = params.get('fonte');
  const sourceId = sourceIdRaw && Number.isInteger(Number(sourceIdRaw)) ? Number(sourceIdRaw) : sourceIdRaw ? -1 : null;
  const rawTab = params.get('ftab');
  const tab: SourceTab = TABS.includes(rawTab as SourceTab) ? (rawTab as SourceTab) : 'panoramica';

  const src = useSources();
  const changes = usePageChanges(src.reload, src.setAnnounce);
  const [hintDismissed, setHintDismissed] = useState(() => localStorage.getItem(HINT_KEY) === '1');
  const [scheduleId, setScheduleId] = useState<number | null>(null);
  const [confirmDisable, setConfirmDisable] = useState<DataSource | null>(null);

  const update = useCallback((patch: Record<string, string>, opts: { replace?: boolean } = {}) =>
    setParams(prev => {
      const n = new URLSearchParams(prev);
      for (const [k, v] of Object.entries(patch)) { if (v) n.set(k, v); else n.delete(k); }
      return n;
    }, { replace: opts.replace ?? true }), [setParams]);

  const all = src.sources;
  const filters: SourcesFilters = { health, enabledOnly, q };
  const setFilters = (f: SourcesFilters) => update({
    salute: f.health.map(h => HEALTH_SLUG[h]).join(','), abilitate: f.enabledOnly ? '1' : '', q: f.q,
  });

  const filtered = useMemo(() => {
    if (!all) return [];
    const needle = q.trim().toLowerCase();
    const list = all.filter(s =>
      (!kind || s.kind === kind)
      && (health.length === 0 || health.includes(s.health))
      && (!enabledOnly || s.isEnabled)
      && (!needle || [s.name, s.connectorType, s.regione, s.category].some(v => v?.toLowerCase().includes(needle))));
    return sortSources(list, sort);
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [all, kind, health.join(','), enabledOnly, q, sort?.columnId, sort?.direction]);

  const kpis = useMemo(() => {
    if (!all) return null;
    return {
      total: all.length,
      enabled: all.filter(s => s.isEnabled).length,
      ok: all.filter(s => s.health === 'Ok').length,
      attention: all.filter(s => NEEDS_ATTENTION.includes(s.health)).length,
      pendingChanges: all.reduce((n, s) => n + s.pendingPageChanges, 0),
    };
  }, [all]);

  const kindCount = (k?: SourceKind) => (all ? all.filter(s => !k || s.kind === k).length : undefined);
  const activeFilters = health.length + (enabledOnly ? 1 : 0) + (q ? 1 : 0);
  const anyFilter = activeFilters > 0 || !!kind;
  const resetAll = () => update({ tipo: '', salute: '', abilitate: '', q: '' });
  const hasMonitor = all?.some(s => s.kind === 'PageMonitor') ?? false;

  const openSource = (id: number, t?: SourceTab) => update({ fonte: String(id), ftab: t && t !== 'panoramica' ? t : '' }, { replace: false });
  const closeSource = () => update({ fonte: '', ftab: '' }, { replace: true });

  const toggleEnabled = (id: number, enabled: boolean) => {
    const s = all?.find(x => x.id === id);
    if (!s) return;
    if (!enabled && s.isRunning) { setConfirmDisable(s); return; }
    void src.setEnabled(id, enabled).catch(() => { /* rollback e toast già gestiti */ });
  };

  const drawerSource = sourceId !== null && all ? all.find(s => s.id === sourceId) ?? null : null;
  const scheduleSource = scheduleId !== null && all ? all.find(s => s.id === scheduleId) ?? null : null;
  const dismissHint = () => { localStorage.setItem(HINT_KEY, '1'); setHintDismissed(true); };

  const showAll = () => {
    update({ tipo: KIND_SLUG.PageMonitor, salute: '' });
    const first = changes.events?.[0];
    if (first) openSource(first.dataSourceId, 'cambi');
  };

  return (
    <PageContainer variant="wide">
      <PageHeader
        title="Fonti dati"
        meta={all ? `${all.length} fonti · ${kpis?.enabled ?? 0} attive` : undefined}
        description="Stato di salute, licenze e pianificazione delle fonti che alimentano Casting, Bandi e Distribuzione."
        actions={<Button variant="secondary" leadingIcon={RefreshCw} loading={src.refreshing} onClick={() => { void src.refresh(); }}>Aggiorna elenco</Button>}
      />
      <span role="status" className="sr-only">{src.announce}</span>

      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        <KpiCard label="Fonti attive" value={kpis ? `${kpis.enabled} di ${kpis.total}` : null} loading={src.loading} />
        <KpiCard label="In salute" value={kpis?.ok} tone="ok" icon={CircleCheck} loading={src.loading} />
        <KpiCard
          label="Da controllare" value={kpis?.attention} tone={kpis && kpis.attention > 0 ? 'danger' : 'neutral'} icon={TriangleAlert}
          helper="non aggiornate, in errore o bloccate" loading={src.loading}
          href={kpis && kpis.attention > 0 ? `?salute=${NEEDS_ATTENTION.map(h => HEALTH_SLUG[h]).join(',')}` : undefined}
        />
        <KpiCard
          label="Cambi pagina da rivedere" value={kpis?.pendingChanges} tone={kpis && kpis.pendingChanges > 0 ? 'warn' : 'neutral'} icon={Eye}
          helper="pagine monitorate cambiate" loading={src.loading}
        />
      </div>

      {hasMonitor && !hintDismissed && (
        <Alert tone="info" className="mt-4" onDismiss={dismissHint}>
          Un cambio di pagina indica che il sito è cambiato, non che ci sia un nuovo bando. Controlla sempre la fonte ufficiale.
        </Alert>
      )}

      <div className="mt-5 flex flex-col gap-4">
        {all && all.length === 0 && !src.error ? (
          <EmptyState
            variant="page" icon={Database} title="Nessuna fonte configurata"
            description="Le fonti integrate non sono state caricate. Aggiungi una fonte curata dalle impostazioni dei bandi."
            primaryAction={{ label: 'Impostazioni bandi', to: '/bandi/impostazioni' }}
          />
        ) : (
          <>
            <PageChangesPanel
              events={changes.events ?? []}
              loading={changes.loading && !changes.events}
              error={changes.error && !changes.events ? { message: changes.error, onRetry: changes.retry } : undefined}
              onReview={changes.review}
              onOpenSource={id => openSource(id, 'cambi')}
              onShowAll={showAll}
            />

            <Tabs
              variant="segmented" size="sm" aria-label="Tipo di fonte"
              value={kind ? KIND_SLUG[kind] : 'all'}
              onValueChange={v => update({ tipo: v === 'all' ? '' : v })}
              items={[
                { value: 'all', label: 'Tutte', count: kindCount() },
                { value: KIND_SLUG.Casting, label: 'Casting', count: kindCount('Casting') },
                { value: KIND_SLUG.Bando, label: 'Bandi', count: kindCount('Bando') },
                { value: KIND_SLUG.Lead, label: 'Lead', count: kindCount('Lead') },
                { value: KIND_SLUG.PageMonitor, label: 'Monitor pagine', count: kindCount('PageMonitor') },
              ]}
            />
            <SourcesFilterBar value={filters} onChange={setFilters} resultCount={filtered.length} isMobile={!isMd} activeCount={activeFilters} />

            <SourcesTable
              items={filtered}
              loading={src.loading && !all}
              error={src.error && !all ? { message: src.error, onRetry: src.retry } : undefined}
              sort={sort}
              onSortChange={s => update({ sort: s ? `${s.columnId}:${s.direction}` : '' })}
              runState={src.runState}
              queuedSince={src.queuedSince}
              onOpen={openSource}
              onRunNow={id => { void src.runNow(id); }}
              onToggleEnabled={toggleEnabled}
              onEditSchedule={setScheduleId}
              empty={
                <EmptyState
                  variant="inline" live icon={SearchX} title="Nessuna fonte con questi filtri"
                  primaryAction={anyFilter ? { label: 'Reimposta filtri', onClick: resetAll } : undefined}
                />
              }
            />

            <ManualSourcesNote />
          </>
        )}
      </div>

      <SourceDrawer
        sourceId={sourceId}
        source={drawerSource}
        listLoading={src.loading}
        tab={tab}
        onTabChange={t => update({ ftab: t === 'panoramica' ? '' : t })}
        onClose={closeSource}
        runState={drawerSource ? src.runState(drawerSource) : 'idle'}
        queuedSince={drawerSource ? src.queuedSince(drawerSource) : null}
        onRunNow={() => { if (drawerSource) void src.runNow(drawerSource.id); }}
        onToggleEnabled={v => { if (drawerSource) toggleEnabled(drawerSource.id, v); }}
        onEditSchedule={() => { if (drawerSource) setScheduleId(drawerSource.id); }}
        onReviewChange={changes.review}
        pageChangesVersion={changes.version}
      />

      <ScheduleDialog
        source={scheduleSource}
        open={scheduleSource !== null}
        onOpenChange={o => { if (!o) setScheduleId(null); }}
        nested={sourceId !== null}
        onSaved={src.reload}
      />

      <ConfirmDialog
        open={confirmDisable !== null}
        onOpenChange={o => { if (!o) setConfirmDisable(null); }}
        title={`Disattivare «${confirmDisable?.name ?? ''}»?`}
        description="Il run in corso termina, poi la fonte non verrà più eseguita."
        confirmLabel="Disattiva"
        nested={sourceId !== null}
        onConfirm={async () => { if (confirmDisable) await src.setEnabled(confirmDisable.id, false); }}
      />
    </PageContainer>
  );
}

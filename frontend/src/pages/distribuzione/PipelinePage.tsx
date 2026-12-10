import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useSearchParams } from 'react-router';
import { CalendarX, CircleCheck, Columns3, Plus, Wallet, Briefcase } from 'lucide-react';
import { crmApi } from '../../api/crmApi';
import type { OpportunitySummary, PriorityKey, StageKey } from '../../api/crmTypes';
import { CardList, PipelineBoard } from '../../components/crm/PipelineBoard';
import { PipelineFilterBar } from '../../components/crm/PipelineFilterBar';
import { ActivityFormDialog } from '../../components/crm/ActivityFormDialog';
import { OpportunityFormDialog } from '../../components/crm/OpportunityFormDialog';
import { OrganizationFormDialog } from '../../components/crm/OrganizationFormDialog';
import { StageChangeDialog } from '../../components/crm/StageChangeDialog';
import { CardSkeleton } from '../../components/crm/CardSkeleton';
import { PageContainer } from '../../components/shell/PageContainer';
import { PageHeader } from '../../components/shell/PageHeader';
import { Alert } from '../../components/ui/Alert';
import { Button } from '../../components/ui/Button';
import { EmptyState } from '../../components/ui/EmptyState';
import { KpiCard } from '../../components/ui/KpiCard';
import { Switch } from '../../components/ui/Switch';
import { Tabs } from '../../components/ui/Tabs';
import { useToast } from '../../components/ui/toast-context';
import { useCrm } from '../../context/crm-context';
import { useProject } from '../../context/project-context';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { dayDiff, formatCurrency } from '../../lib/crm-format';
import { EMPTY_FILTERS, hasActiveFilters, RELIABILITY_KEYS, type PipelineFilters } from '../../lib/crm-pipeline';
import { isOpenStage, splitStages, stageKind } from '../../lib/crm-stages';
import { useMediaQuery } from '../../lib/useMediaQuery';

const LS_COLLAPSED = 'cr.pipeline.collapsed';
const LS_COMPACT = 'cr.pipeline.compactEmpty';
const LS_TAIL = 'cr.pipeline.tailOpen';

function readLs<T>(key: string, fallback: T): T {
  try { const v = localStorage.getItem(key); return v === null ? fallback : (JSON.parse(v) as T); } catch { return fallback; }
}
function writeLs(key: string, value: unknown) {
  try { localStorage.setItem(key, JSON.stringify(value)); } catch { /* ignora */ }
}

const PRIO_ORDER: Record<PriorityKey, number> = { Alta: 0, Media: 1, Bassa: 2 };
function sortCards(a: OpportunitySummary, b: OpportunitySummary): number {
  const da = a.nextActionDate ?? '9999', db = b.nextActionDate ?? '9999';
  if (da !== db) return da.localeCompare(db);
  if (a.priority !== b.priority) return PRIO_ORDER[a.priority] - PRIO_ORDER[b.priority];
  return a.organizationName.localeCompare(b.organizationName, 'it');
}

export function PipelinePage() {
  const { meta, projectCampaignIds, version, invalidate, openOpportunity, labelOf, defaultCampaignId } = useCrm();
  const { project, projectId } = useProject();
  const { toast } = useToast();
  const [params, setParams] = useSearchParams();
  const isMd = useMediaQuery('(min-width: 768px)');

  const [collapsed, setCollapsedState] = useState<string[]>(() => readLs<string[]>(LS_COLLAPSED, []));
  const [compactEmpty, setCompactEmpty] = useState(() => readLs(LS_COMPACT, false));
  const [tailOpen, setTailOpen] = useState(() => readLs(LS_TAIL, false));
  const [highlightedId, setHighlightedId] = useState<string | null>(null);
  const [announce, setAnnounce] = useState('');
  const [moveDialog, setMoveDialog] = useState<{ opp: OpportunitySummary; target: StageKey } | null>(null);
  const [creating, setCreating] = useState(false);
  const [creatingOrg, setCreatingOrg] = useState(false);
  const [activityFor, setActivityFor] = useState<OpportunitySummary | null>(null);
  const pendingFocus = useRef<string | null>(null);

  const relParam = params.get('reliability');
  const reliability = RELIABILITY_KEYS.find(k => k === relParam) ?? '';
  const q = useCrmQuery(() => crmApi.getOpportunities(reliability ? { reliability } : {}), `opps:${version}:${reliability}`);

  const filters: PipelineFilters = useMemo(() => ({
    q: params.get('q') ?? '',
    priorities: (params.get('prio')?.split(',').filter(Boolean) ?? []) as PriorityKey[],
    overdueOnly: params.get('scadute') === '1',
    reliability,
  }), [params, reliability]);

  const setFilters = (f: PipelineFilters) => setParams(prev => {
    const n = new URLSearchParams(prev);
    const set = (k: string, v: string) => { if (v) n.set(k, v); else n.delete(k); };
    set('q', f.q); set('prio', f.priorities.join(',')); set('scadute', f.overdueOnly ? '1' : ''); set('reliability', f.reliability);
    return n;
  }, { replace: true });

  const { main, tail } = useMemo(() => splitStages(meta.stages), [meta.stages]);

  // Trattative del progetto selezionato.
  const projectOpps = useMemo(
    () => (q.data ?? []).filter(o => !projectCampaignIds || projectCampaignIds.includes(o.campaignId)),
    [q.data, projectCampaignIds],
  );

  const filtered = useMemo(() => projectOpps.filter(o => {
    if (filters.q && !o.organizationName.toLowerCase().includes(filters.q.toLowerCase())) return false;
    if (filters.priorities.length > 0 && !filters.priorities.includes(o.priority)) return false;
    if (filters.overdueOnly && !(isOpenStage(o.stage) && o.nextActionDate && dayDiff(o.nextActionDate) < 0)) return false;
    return true;
  }), [projectOpps, filters]);

  const byStage = useMemo(() => {
    const m = new Map<StageKey, OpportunitySummary[]>(meta.stages.map(s => [s.key, []]));
    for (const o of [...filtered].sort(sortCards)) m.get(o.stage)?.push(o);
    return m;
  }, [filtered, meta.stages]);
  const totalByStage = useMemo(() => {
    const m = new Map<StageKey, number>();
    for (const o of projectOpps) m.set(o.stage, (m.get(o.stage) ?? 0) + 1);
    return m;
  }, [projectOpps]);

  // KPI derivati dai dati.
  const kpis = useMemo(() => {
    const open = projectOpps.filter(o => isOpenStage(o.stage));
    const withValue = open.filter(o => o.expectedValue !== null);
    const overdue = open.filter(o => o.nextActionDate && dayDiff(o.nextActionDate) < 0).length;
    const soon = open.filter(o => o.nextActionDate && dayDiff(o.nextActionDate) >= 0 && dayDiff(o.nextActionDate) <= 7).length;
    return {
      open: open.length, overdue, soon,
      confirmed: projectOpps.filter(o => stageKind(o.stage) === 'won').length,
      value: withValue.reduce((s, o) => s + (o.expectedValue ?? 0), 0),
      margin: withValue.reduce((s, o) => s + (o.expectedMargin ?? 0), 0),
      valueCount: withValue.length,
    };
  }, [projectOpps]);

  const setCollapsed = (key: StageKey) => {
    const next = collapsed.includes(key) ? collapsed.filter(k => k !== key) : [...collapsed, key];
    setCollapsedState(next);
    writeLs(LS_COLLAPSED, next);
  };

  // Dopo uno spostamento il focus va al pulsante della card nella nuova colonna.
  useEffect(() => {
    const id = pendingFocus.current;
    if (!id) return;
    const el = document.querySelector<HTMLElement>(`[data-opp-id="${id}"]`);
    if (el) { el.focus(); pendingFocus.current = null; }
  });
  useEffect(() => {
    if (!highlightedId) return;
    const t = setTimeout(() => setHighlightedId(null), 2000);
    return () => clearTimeout(t);
  }, [highlightedId]);

  const patchStage = useCallback((id: string, stage: StageKey) => {
    q.setData(prev => prev?.map(o => (o.id === id ? { ...o, stage } : o)) ?? prev);
  }, [q]);

  const describeMove = (o: OpportunitySummary, to: StageKey) => {
    const list = (byStage.get(to) ?? []).filter(x => x.id !== o.id);
    const label = labelOf(meta.stages, to);
    return `${o.organizationName} spostata in ${label}. Ora in ${label}, posizione ${list.length + 1} di ${list.length + 1}.`;
  };

  const afterMove = (o: OpportunitySummary, from: StageKey, to: StageKey) => {
    pendingFocus.current = o.id;
    setHighlightedId(o.id);
    const label = labelOf(meta.stages, to);
    const inClosedGroup = !tailOpen && tail.some(s => s.key === to);
    setAnnounce(describeMove(o, to));
    toast({
      tone: 'ok', title: `Spostata in ${label}`,
      action: inClosedGroup
        ? { label: 'Mostra', onClick: () => { setTailOpen(true); writeLs(LS_TAIL, true); pendingFocus.current = o.id; } }
        : {
          label: 'Annulla',
          onClick: () => {
            patchStage(o.id, from);
            crmApi.changeStage(o.id, { stage: from }).then(
              () => { pendingFocus.current = o.id; invalidate(); },
              e => { patchStage(o.id, to); toast({ tone: 'danger', title: 'Non riesco ad annullare', description: e instanceof Error ? e.message : undefined }); },
            );
          },
        },
    });
  };

  const requestMove = (o: OpportunitySummary, to: StageKey) => {
    if (o.stage === to) return;
    const kind = stageKind(to);
    if (kind === 'open' || kind === 'won') {
      const from = o.stage;
      patchStage(o.id, to);
      crmApi.changeStage(o.id, { stage: to }).then(
        () => afterMove(o, from, to),
        e => {
          patchStage(o.id, from);
          pendingFocus.current = o.id;
          const msg = e instanceof Error ? e.message : '';
          setAnnounce(`Spostamento non riuscito: ${msg}`);
          toast({ tone: 'danger', title: 'Spostamento non riuscito', description: msg });
        },
      );
    } else {
      setMoveDialog({ opp: o, target: to });
    }
  };

  const title = projectId === 'tutti' ? 'Pipeline · Tutti i progetti' : `Pipeline · ${project.name}`;
  const showProject = projectId === 'tutti';
  const loadingInitial = q.loading && !q.data;
  const empty = !loadingInitial && !q.error && projectOpps.length === 0;
  const active = hasActiveFilters(filters);

  const fase = params.get('fase');
  const phase = meta.stages.find(s => s.key === fase)?.key ?? main[0]?.key;
  const mobileTabs = meta.stages.map(s => ({ value: s.key, label: s.label, count: byStage.get(s.key)?.length ?? 0 }));

  const cardProps = {
    stages: meta.stages, showProject, highlightedId,
    onOpen: (id: string) => openOpportunity(id),
    onRequestMove: requestMove,
    onAddActivity: (o: OpportunitySummary) => setActivityFor(o),
  };

  return (
    <PageContainer variant="wide">
      <PageHeader
        title={title}
        meta={q.error ? undefined : `${kpis.open} trattative aperte`}
        actions={
          <>
            {isMd && !empty && (
              <div className="flex items-center gap-2 text-body text-ink">
                <Switch checked={compactEmpty} onCheckedChange={v => { setCompactEmpty(v); writeLs(LS_COMPACT, v); }} label="Compatta colonne vuote" />
                <span aria-hidden="true">Compatta colonne vuote</span>
              </div>
            )}
            <Button variant="primary" leadingIcon={Plus} onClick={() => setCreating(true)} className="max-sm:w-full">Nuova trattativa</Button>
          </>
        }
      />

      <div className="mb-4 grid grid-cols-2 gap-3 lg:grid-cols-4">
        <KpiCard label="Trattative aperte" icon={Briefcase} value={q.error ? null : kpis.open} loading={loadingInitial} />
        <KpiCard
          label="Follow-up scaduti" icon={CalendarX} tone={kpis.overdue > 0 ? 'danger' : 'neutral'} value={q.error ? null : kpis.overdue} loading={loadingInitial}
          helper={kpis.soon > 0 ? `${kpis.soon} in scadenza entro 7 giorni` : 'da gestire'}
          href={kpis.overdue > 0 ? '?scadute=1' : undefined}
        />
        <KpiCard label="Date confermate" icon={CircleCheck} tone="ok" value={q.error ? null : kpis.confirmed} loading={loadingInitial} />
        <KpiCard
          label="Valore previsto" icon={Wallet} loading={loadingInitial}
          value={q.error || kpis.valueCount === 0 ? null : formatCurrency(kpis.value)}
          helper={kpis.valueCount > 0 ? `margine ${formatCurrency(kpis.margin)} · su ${kpis.valueCount} con valore` : undefined}
        />
      </div>

      {q.error && !q.data ? (
        <Alert tone="danger" title="Non riesco a caricare la pipeline" action={{ label: 'Riprova', onClick: q.reload }}>{q.error}</Alert>
      ) : empty ? (
        <EmptyState
          variant="inline" icon={Columns3}
          title={projectId === 'tutti' ? 'Nessuna trattativa' : `Nessuna trattativa per ${project.name}`}
          description="Crea la prima trattativa da un'organizzazione già in anagrafica."
          primaryAction={{ label: 'Nuova trattativa', onClick: () => setCreating(true) }}
          secondaryAction={{ label: 'Vai alle organizzazioni', to: '/distribuzione/organizzazioni' }}
        />
      ) : (
        <>
          <PipelineFilterBar value={filters} onChange={setFilters} resultCount={filtered.length} isMobile={!isMd} />
          {active && filtered.length === 0 && (
            <div className="mb-3">
              <EmptyState variant="compact" live icon={Columns3} title="Nessuna trattativa con questi filtri"
                primaryAction={{ label: 'Reimposta filtri', onClick: () => setFilters(EMPTY_FILTERS) }} />
            </div>
          )}
          {loadingInitial ? (
            <div role="status" aria-busy="true"><span className="sr-only">Caricamento della pipeline…</span>
              <div className="grid gap-2 md:grid-cols-3">{[0, 1, 2].map(i => <CardSkeleton key={i} />)}</div></div>
          ) : isMd ? (
            <PipelineBoard
              {...cardProps} byStage={byStage} totalByStage={totalByStage} filtered={active} loading={q.loading && !q.data}
              collapsed={collapsed} onToggleCollapsed={setCollapsed} compactEmpty={compactEmpty}
              tailOpen={tailOpen} onToggleTail={v => { setTailOpen(v); writeLs(LS_TAIL, v); }}
            />
          ) : (
            <Tabs
              size="sm" variant="segmented" aria-label="Fase della pipeline" value={phase ?? ''} items={mobileTabs}
              onValueChange={v => setParams(prev => { const n = new URLSearchParams(prev); n.set('fase', v); return n; }, { replace: true })}
            >
              <div className="pt-3" aria-live="polite">
                <CardList {...cardProps} items={byStage.get(phase as StageKey) ?? []} filtered={active} loading={false} />
              </div>
            </Tabs>
          )}
        </>
      )}
      <span role="status" className="sr-only">{announce}</span>

      {moveDialog && (
        <StageChangeDialog
          opportunityId={moveDialog.opp.id} organizationName={moveDialog.opp.organizationName}
          currentStage={moveDialog.opp.stage} targetStage={moveDialog.target}
          onClose={() => setMoveDialog(null)}
          onDone={(_d, from, to) => {
            const o = moveDialog.opp;
            setMoveDialog(null);
            patchStage(o.id, to);
            afterMove(o, from, to);
            invalidate();
          }}
        />
      )}
      {creating && (
        <OpportunityFormDialog
          onClose={() => setCreating(false)}
          onCreateOrganization={() => { setCreating(false); setCreatingOrg(true); }}
          onSaved={d => {
            setCreating(false);
            invalidate();
            toast({ tone: 'ok', title: 'Trattativa creata', action: { label: 'Apri', onClick: () => openOpportunity(d.opportunity.id) } });
          }}
        />
      )}
      {creatingOrg && (
        <OrganizationFormDialog
          defaultCampaignIds={defaultCampaignId ? [defaultCampaignId] : undefined}
          onClose={() => setCreatingOrg(false)}
          onSaved={o => { setCreatingOrg(false); toast({ tone: 'ok', title: 'Organizzazione creata', description: `${o.name}: ora puoi creare la trattativa.` }); setCreating(true); }}
        />
      )}
      {activityFor && (
        <ActivityFormDialog
          opportunityId={activityFor.id}
          onClose={() => setActivityFor(null)}
          onSaved={() => { setActivityFor(null); invalidate(); toast({ tone: 'ok', title: 'Attività aggiunta' }); }}
        />
      )}
    </PageContainer>
  );
}

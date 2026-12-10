import { useEffect, useMemo, useState } from 'react';
import { useSearchParams } from 'react-router';
import { Download, Landmark, Plus, SearchX, SlidersHorizontal } from 'lucide-react';
import { crmApi } from '../../api/crmApi';
import type { OrganizationSort, OrganizationSummary, ReliabilityKey } from '../../api/crmTypes';
import { Input } from '../../components/ui/Input';
import type { SortState } from '../../components/ui/Table';
import { ImportTeatroDialog } from '../../components/crm/ImportTeatroDialog';
import { OrganizationDrawer, type OrgTab } from '../../components/crm/OrganizationDrawer';
import { OrganizationFormDialog } from '../../components/crm/OrganizationFormDialog';
import { ReliabilityBadge } from '../../components/crm/badges';
import { PageContainer } from '../../components/shell/PageContainer';
import { PageHeader } from '../../components/shell/PageHeader';
import { Badge } from '../../components/ui/Badge';
import { Button } from '../../components/ui/Button';
import { Drawer } from '../../components/ui/Drawer';
import { EmptyState } from '../../components/ui/EmptyState';
import { Field } from '../../components/ui/Field';
import { Pagination } from '../../components/ui/Pagination';
import { SearchField } from '../../components/ui/SearchField';
import { Select } from '../../components/ui/Select';
import { Table, type Column } from '../../components/ui/Table';
import { Tag } from '../../components/ui/Tag';
import { useToast } from '../../components/ui/toast-context';
import { useCrm } from '../../context/crm-context';
import { useProject } from '../../context/project-context';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { useMediaQuery } from '../../lib/useMediaQuery';

const PAGE_SIZE = 25;
const ORG_TABS: OrgTab[] = ['dettagli', 'referenti', 'trattative'];

function locationOf(o: OrganizationSummary): string {
  const city = o.city ? (o.province ? `${o.city} (${o.province})` : o.city) : '';
  return [city, o.region].filter(Boolean).join(' · ');
}

export function OrganizationsPage() {
  const { meta, campaigns, projectCampaignIds, version, invalidate, campaignName, defaultCampaignId } = useCrm();
  const { project, projectId } = useProject();
  const { toast } = useToast();
  const [params, setParams] = useSearchParams();
  const isMd = useMediaQuery('(min-width: 768px)');

  const cat = params.get('cat') ?? '';
  const reg = params.get('reg') ?? '';
  const prov = (params.get('prov') ?? '').toUpperCase();
  const sortParam = params.get('sort') ?? '';
  const dirParam = params.get('dir') === 'desc' ? 'desc' : 'asc';
  const SORT_BY_COLUMN: Record<string, OrganizationSort> = { name: 'name', location: 'city', reliability: 'reliability' };
  const sortState: SortState = Object.entries(SORT_BY_COLUMN).find(([, v]) => v === sortParam) ? { columnId: Object.entries(SORT_BY_COLUMN).find(([, v]) => v === sortParam)![0], direction: dirParam } : null;
  const aff = (params.get('aff') ?? '') as ReliabilityKey | '';
  const camp = params.get('camp') ?? '';
  const qParam = params.get('q') ?? '';
  const page = Math.max(1, Number(params.get('page') ?? '1') || 1);
  const orgId = params.get('org');
  const rawTab = params.get('orgtab');
  const orgTab: OrgTab = ORG_TABS.includes(rawTab as OrgTab) ? (rawTab as OrgTab) : 'dettagli';

  const [qInput, setQInput] = useState(qParam);
  const [filtersOpen, setFiltersOpen] = useState(false);
  const [creating, setCreating] = useState(false);
  const [importing, setImporting] = useState(false);

  const update = (patch: Record<string, string>, opts: { keepPage?: boolean; replace?: boolean } = {}) =>
    setParams(prev => {
      const n = new URLSearchParams(prev);
      for (const [k, v] of Object.entries(patch)) { if (v) n.set(k, v); else n.delete(k); }
      if (!opts.keepPage && !('page' in patch)) n.delete('page');
      return n;
    }, { replace: opts.replace ?? true });

  // Ricerca testuale con attesa: aggiorna l'URL 250 ms dopo l'ultima digitazione.
  useEffect(() => {
    if (qInput === qParam) return;
    const t = setTimeout(() => update({ q: qInput }), 250);
    return () => clearTimeout(t);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [qInput]);

  // Filtro campagna: il progetto lo impone, altrimenti è un filtro libero.
  const lockedCampaign = projectCampaignIds ? projectCampaignIds[0] ?? '__none__' : null;
  const campaignId = lockedCampaign ?? (camp || undefined);
  const noCampaignForProject = lockedCampaign === '__none__';

  const key = `orgs:${version}:${campaignId}:${cat}:${reg}:${prov}:${sortParam}:${dirParam}:${aff}:${qParam}:${page}`;
  const list = useCrmQuery(
    () => (noCampaignForProject
      ? Promise.resolve({ items: [], total: 0, page: 1, pageSize: PAGE_SIZE })
      : crmApi.searchOrganizations({ campaignId, category: cat || undefined, region: reg || undefined, province: prov || undefined, sort: (sortParam || undefined) as OrganizationSort | undefined, dir: sortParam ? dirParam : undefined, reliability: aff || undefined, q: qParam || undefined, page, pageSize: PAGE_SIZE })),
    key,
  );
  const toVerify = useCrmQuery(
    () => (noCampaignForProject ? Promise.resolve(null) : crmApi.searchOrganizations({ campaignId, reliability: 'DaVerificare', pageSize: 1 })),
    `orgs-verify:${version}:${campaignId}`,
  );
  const regions = useCrmQuery(() => crmApi.getTeatroRegions().catch(() => [] as string[]), 'regions');

  const categories = useMemo(() => [...new Set(Object.values(meta.categoriesByCampaign).flat())], [meta.categoriesByCampaign]);
  const regionOptions = useMemo(() => [...new Set([...(regions.data ?? []), ...(reg ? [reg] : [])])].sort((a, b) => a.localeCompare(b, 'it')), [regions.data, reg]);

  const data = list.data;
  const loadingInitial = list.loading && !data;
  const filterCount = [cat, reg, prov, aff, camp && !lockedCampaign ? camp : '', qParam].filter(Boolean).length;
  const anyFilter = filterCount > 0;
  const totalAll = !anyFilter ? data?.total : undefined;
  const verifyCount = toVerify.data?.total;

  const reset = () => { setQInput(''); setParams(prev => { const n = new URLSearchParams(); const org = prev.get('org'); if (org) n.set('org', org); return n; }, { replace: true }); };

  const columns: Column<OrganizationSummary>[] = [
    {
      id: 'name', header: 'Nome', isRowHeader: true, sortable: true,
      cell: o => (
        <div className="py-1.5">
          <button type="button" onClick={() => update({ org: o.id, orgtab: '' }, { keepPage: true, replace: false })} className="rounded-sm text-left font-medium text-ink hover:underline">
            {o.name}
          </button>
          <p className="text-caption font-normal text-ink-muted md:hidden">{[locationOf(o), o.categories[0]].filter(Boolean).join(' · ')}</p>
          {o.reliability === 'DaVerificare' && <p className="hidden text-caption font-normal text-warn-text md:block">Controlla la fonte</p>}
        </div>
      ),
    },
    { id: 'location', header: 'Località', hideBelow: 'md', sortable: true, cell: o => locationOf(o) || <span className="text-ink-muted">Da completare</span> },
    {
      id: 'categories', header: 'Categorie', hideBelow: 'lg',
      cell: o => (
        <span className="flex flex-wrap gap-1">
          {o.categories.slice(0, 2).map(c => <Badge key={c} tone="neutral">{c}</Badge>)}
          {o.categories.length > 2 && <Badge tone="neutral">+{o.categories.length - 2}</Badge>}
          {o.categories.length === 0 && <span className="text-ink-muted">Da completare</span>}
        </span>
      ),
    },
    {
      id: 'campaigns', header: 'Campagne', hideBelow: 'lg',
      cell: o => <span className="flex flex-wrap gap-1">{o.campaignIds.map(c => <Badge key={c} tone="neutral" variant="outline">{campaignName(c)}</Badge>)}</span>,
    },
    { id: 'reliability', header: 'Affidabilità', sortable: true, cell: o => <ReliabilityBadge value={o.reliability} /> },
  ];

  const filterFields = (
    <>
      <Field label="Categoria" hideLabel>
        <Select value={cat} onChange={e => update({ cat: e.target.value })} aria-label="Categoria">
          <option value="">Categoria: tutte</option>
          {categories.map(c => <option key={c} value={c}>{c}</option>)}
        </Select>
      </Field>
      <Field label="Regione" hideLabel>
        <Select value={reg} onChange={e => update({ reg: e.target.value })} aria-label="Regione">
          <option value="">Regione: tutte</option>
          {regionOptions.map(r => <option key={r} value={r}>{r}</option>)}
        </Select>
      </Field>
      <Field label="Provincia" hideLabel>
        <Input value={prov} maxLength={2} onChange={e => update({ prov: e.target.value.toUpperCase() })} placeholder="Provincia (sigla)" aria-label="Provincia" wrapperClassName="w-40" />
      </Field>
      <Field label="Affidabilità" hideLabel>
        <Select value={aff} onChange={e => update({ aff: e.target.value })} aria-label="Affidabilità">
          <option value="">Affidabilità: tutte</option>
          {meta.reliabilities.map(r => <option key={r.key} value={r.key}>{r.label}</option>)}
        </Select>
      </Field>
      {!lockedCampaign && (
        <Field label="Campagna" hideLabel>
          <Select value={camp} onChange={e => update({ camp: e.target.value })} aria-label="Campagna">
            <option value="">Campagna: tutte</option>
            {campaigns.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}
          </Select>
        </Field>
      )}
    </>
  );

  const activeTags: { label: string; remove: () => void; removeLabel: string }[] = [
    ...(cat ? [{ label: cat, removeLabel: `Rimuovi filtro Categoria ${cat}`, remove: () => update({ cat: '' }) }] : []),
    ...(reg ? [{ label: reg, removeLabel: `Rimuovi filtro Regione ${reg}`, remove: () => update({ reg: '' }) }] : []),
    ...(prov ? [{ label: `Prov. ${prov}`, removeLabel: `Rimuovi filtro Provincia ${prov}`, remove: () => update({ prov: '' }) }] : []),
    ...(aff ? [{ label: meta.reliabilities.find(r => r.key === aff)?.label ?? aff, removeLabel: 'Rimuovi filtro Affidabilità', remove: () => update({ aff: '' }) }] : []),
    ...(camp && !lockedCampaign ? [{ label: campaignName(camp), removeLabel: 'Rimuovi filtro Campagna', remove: () => update({ camp: '' }) }] : []),
  ];

  const title = projectId === 'tutti' ? 'Organizzazioni · Tutti i progetti' : `Organizzazioni · ${project.name}`;
  const absoluteEmpty = !!data && data.total === 0 && !anyFilter;

  return (
    <PageContainer>
      <PageHeader
        title={title}
        meta={data ? `${totalAll ?? data.total} organizzazioni${verifyCount !== undefined ? ` · ${verifyCount} da verificare` : ''}${lockedCampaign ? ` · collegate a ${project.name}` : ''}` : '—'}
        actions={
          <>
            <Button variant="secondary" leadingIcon={Download} onClick={() => setImporting(true)}>Importa da contatti teatri</Button>
            <Button variant="primary" leadingIcon={Plus} onClick={() => setCreating(true)}>Nuova organizzazione</Button>
          </>
        }
      />

      {absoluteEmpty ? (
        <EmptyState
          variant="page" icon={Landmark} title="Nessuna organizzazione"
          description="Aggiungi organizzazioni a mano o importale dai contatti teatri già raccolti."
          primaryAction={{ label: 'Nuova organizzazione', onClick: () => setCreating(true) }}
          secondaryAction={{ label: 'Importa da contatti teatri', onClick: () => setImporting(true) }}
        />
      ) : (
        <div className="flex flex-col gap-4">
          <div className="flex flex-wrap items-end gap-3">
            <SearchField label="Cerca organizzazioni" placeholder="Cerca per nome, città…" value={qInput} onChange={setQInput} className="w-full sm:w-72" />
            {isMd ? (
              <div className="flex flex-wrap items-end gap-3">{filterFields}</div>
            ) : (
              <Button variant="secondary" leadingIcon={SlidersHorizontal} onClick={() => setFiltersOpen(true)}>Filtri{filterCount > 0 ? ` (${filterCount})` : ''}</Button>
            )}
            <Tag selected={aff === 'DaVerificare'} onToggle={() => update({ aff: aff === 'DaVerificare' ? '' : 'DaVerificare' })}>
              Da verificare{verifyCount !== undefined ? ` ${verifyCount}` : ''}
            </Tag>
            {anyFilter && <Button variant="ghost" size="sm" onClick={reset}>Reimposta filtri</Button>}
          </div>
          {activeTags.length > 0 && (
            <div className="flex flex-wrap items-center gap-2" aria-label="Filtri attivi" role="group">
              <span className="text-caption text-ink-muted">Filtri attivi:</span>
              {activeTags.map(t => <Tag key={t.label} onRemove={t.remove} removeLabel={t.removeLabel}>{t.label}</Tag>)}
            </div>
          )}
          <span role="status" className="sr-only">{data ? `${data.total} organizzazioni` : ''}</span>

          <Table
            caption="Elenco organizzazioni" density="comfortable" stickyHeader
            columns={columns} rows={data?.items ?? []} rowKey={o => o.id}
            sort={sortState} onSortChange={s => update(s ? { sort: SORT_BY_COLUMN[s.columnId] ?? '', dir: s.direction } : { sort: '', dir: '' })}
            loading={loadingInitial}
            error={list.error ? { message: list.error, onRetry: list.reload } : undefined}
            empty={<EmptyState variant="inline" live icon={SearchX} title="Nessuna organizzazione con questi filtri" primaryAction={{ label: 'Reimposta filtri', onClick: reset }} />}
          />
          {data && data.total > 0 && (
            <Pagination page={data.page} pageSize={data.pageSize} total={data.total} onPageChange={p => update({ page: p > 1 ? String(p) : '' }, { keepPage: true, replace: false })} />
          )}
        </div>
      )}

      <Drawer
        open={filtersOpen} onOpenChange={setFiltersOpen} side="bottom" title="Filtri organizzazioni"
        footer={<><Button variant="primary" onClick={() => setFiltersOpen(false)}>Mostra {data?.total ?? 0} risultati</Button>{anyFilter && <Button variant="ghost" onClick={reset}>Reimposta</Button>}</>}
      >
        <div className="flex flex-col gap-3">{filterFields}</div>
      </Drawer>

      {orgId && (
        <OrganizationDrawer
          key={orgId} id={orgId} tab={orgTab}
          onTabChange={t => update({ orgtab: t }, { keepPage: true })}
          onClose={() => update({ org: '', orgtab: '' }, { keepPage: true })}
        />
      )}
      {creating && (
        <OrganizationFormDialog
          defaultCampaignIds={defaultCampaignId ? [defaultCampaignId] : undefined}
          onClose={() => setCreating(false)}
          onSaved={o => {
            setCreating(false); invalidate();
            toast({ tone: 'ok', title: 'Organizzazione creata', action: { label: 'Apri', onClick: () => update({ org: o.id }, { keepPage: true, replace: false }) } });
          }}
        />
      )}
      {importing && (
        <ImportTeatroDialog
          onClose={() => { setImporting(false); invalidate(); }}
          onImported={r => {
            setImporting(false); invalidate();
            toast({
              tone: 'ok', title: `${r.created} organizzazioni importate, ${r.skipped} già presenti`,
              action: { label: 'Mostra', onClick: () => update({ aff: 'DaVerificare' }) },
            });
          }}
        />
      )}
    </PageContainer>
  );
}

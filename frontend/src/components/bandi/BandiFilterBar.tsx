import { SlidersHorizontal } from 'lucide-react';
import { DEFAULT_USER_STATUS_FILTER, SORT_OPTIONS, USER_STATUS_OPTIONS, type BandiFilters, type SortMode } from '../../hooks/useBandiFilters';
import { Button } from '../ui/Button';
import { SearchField } from '../ui/SearchField';
import { Select } from '../ui/Select';
import { Tag } from '../ui/Tag';

interface Props {
  filters: BandiFilters;
  onOpenFilters: () => void;
}

export function BandiFilterBar({ filters: f, onOpenFilters }: Props) {
  const activeTags: { key: string; label: string; clear: () => void }[] = [];
  if (f.sourceFilter !== 'all') activeTags.push({ key: 'src', label: `Fonte: ${f.sourceFilter}`, clear: () => f.setSourceFilter('all') });
  if (f.issuerTypeFilter !== 'all') activeTags.push({ key: 'iss', label: `Tipo ente: ${f.issuerTypeFilter}`, clear: () => f.setIssuerTypeFilter('all') });
  if (f.disciplineFilter !== 'all') activeTags.push({ key: 'dis', label: `Disciplina: ${f.disciplineFilter}`, clear: () => f.setDisciplineFilter('all') });
  if (f.statusFilter !== 'all') activeTags.push({ key: 'sta', label: `Stato: ${f.statusFilter}`, clear: () => f.setStatusFilter('all') });
  if (f.userStatusFilter !== DEFAULT_USER_STATUS_FILTER) {
    const label = USER_STATUS_OPTIONS.find(o => o.value === f.userStatusFilter)?.label ?? f.userStatusFilter;
    activeTags.push({ key: 'usr', label: `Considerazione: ${label}`, clear: () => f.setUserStatusFilter(DEFAULT_USER_STATUS_FILTER) });
  }

  return (
    <div className="flex flex-col gap-3 rounded-lg border border-line bg-surface p-3 shadow-card">
      <div className="flex flex-wrap items-center gap-2">
        <SearchField value={f.search} onChange={f.setSearch} label="Cerca bandi" placeholder="Titolo, ente, ruolo…" className="min-w-52 flex-1" />
        <div className="hidden flex-wrap items-center gap-2 md:flex">
          <Tag selected={f.onlyActorial} onToggle={() => f.setOnlyActorial(!f.onlyActorial)}>Solo attoriali</Tag>
          <Tag selected={f.onlyPublic} onToggle={() => f.setOnlyPublic(!f.onlyPublic)}>Solo pubblici</Tag>
          <label htmlFor="bandi-sort" className="text-caption text-ink-muted">Ordina per</label>
          <Select id="bandi-sort" inputSize="sm" value={f.sortMode} onChange={e => f.setSortMode(e.target.value as SortMode)} options={SORT_OPTIONS} wrapperClassName="w-40" />
        </div>
        <Button
          variant="secondary"
          leadingIcon={SlidersHorizontal}
          aria-haspopup="dialog"
          aria-label={`Filtri${f.drawerActiveCount ? `, ${f.drawerActiveCount} attivi` : ''}`}
          onClick={onOpenFilters}
        >
          Filtri{f.drawerActiveCount > 0 && <span className="tabular-nums"> ({f.drawerActiveCount})</span>}
        </Button>
        {f.hasActiveFilters && <Button variant="ghost" onClick={f.reset}>Reimposta filtri</Button>}
      </div>
      {activeTags.length > 0 && (
        <div className="flex flex-wrap items-center gap-2">
          <span className="text-caption text-ink-muted">Attivi:</span>
          {activeTags.map(t => <Tag key={t.key} onRemove={t.clear} removeLabel={`Rimuovi filtro ${t.label}`}>{t.label}</Tag>)}
        </div>
      )}
    </div>
  );
}

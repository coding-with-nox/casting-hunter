import { SORT_OPTIONS, type BandiFilters, type SortMode, type UserStatusFilter } from '../../hooks/useBandiFilters';
import { Button } from '../ui/Button';
import { Drawer } from '../ui/Drawer';
import { Field } from '../ui/Field';
import { Select } from '../ui/Select';
import { Tag } from '../ui/Tag';

interface Props {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  filters: BandiFilters;
  resultCount: number;
}

const withAll = (all: string, values: string[]) => [{ value: 'all', label: all }, ...values.map(v => ({ value: v, label: v }))];

export function BandiFilterDrawer({ open, onOpenChange, filters: f, resultCount }: Props) {
  return (
    <Drawer
      open={open}
      onOpenChange={onOpenChange}
      title="Filtri"
      size="sm"
      footer={
        <>
          <Button variant="primary" className="flex-1" onClick={() => onOpenChange(false)}>Mostra {resultCount} risultati</Button>
          <Button variant="secondary" onClick={f.reset}>Reimposta</Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        <div className="flex flex-wrap items-center gap-2 md:hidden">
          <Tag selected={f.onlyActorial} onToggle={() => f.setOnlyActorial(!f.onlyActorial)}>Solo attoriali</Tag>
          <Tag selected={f.onlyPublic} onToggle={() => f.setOnlyPublic(!f.onlyPublic)}>Solo pubblici</Tag>
        </div>
        <Field label="Ordina per" className="md:hidden">
          <Select value={f.sortMode} onChange={e => f.setSortMode(e.target.value as SortMode)} options={SORT_OPTIONS} />
        </Field>
        <Field label="Fonte">
          <Select value={f.sourceFilter} onChange={e => f.setSourceFilter(e.target.value)} options={withAll('Tutte', f.options.source)} />
        </Field>
        <Field label="Tipo ente">
          <Select value={f.issuerTypeFilter} onChange={e => f.setIssuerTypeFilter(e.target.value)} options={withAll('Tutti', f.options.issuerType)} />
        </Field>
        <Field label="Disciplina">
          <Select value={f.disciplineFilter} onChange={e => f.setDisciplineFilter(e.target.value)} options={withAll('Tutte', f.options.discipline)} />
        </Field>
        <Field label="Stato">
          <Select value={f.statusFilter} onChange={e => f.setStatusFilter(e.target.value)} options={withAll('Tutti', f.options.status)} />
        </Field>
        <Field label="Considerazione">
          <Select
            value={f.userStatusFilter}
            onChange={e => f.setUserStatusFilter(e.target.value as UserStatusFilter)}
            options={[{ value: 'all', label: 'Tutti' }, { value: 'Considerato', label: 'Considerato' }, { value: 'Escluso', label: 'Escluso' }]}
          />
        </Field>
      </div>
    </Drawer>
  );
}

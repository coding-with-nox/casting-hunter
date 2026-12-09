import { useState } from 'react';
import { FileDiff, SlidersHorizontal } from 'lucide-react';
import type { Recurrence, TargetProject } from '../../api/sourcesTypes';
import { EMPTY_CALL_FILTERS, type CallFilters } from '../../lib/recurring-calls';
import { MONTHS, RECURRENCE_LABEL, TARGET_LABEL } from '../../lib/sources-format';
import { Button } from '../ui/Button';
import { Drawer } from '../ui/Drawer';
import { Field } from '../ui/Field';
import { SearchField } from '../ui/SearchField';
import { Select } from '../ui/Select';
import { Tabs } from '../ui/Tabs';
import { Tag } from '../ui/Tag';

interface Props {
  value: CallFilters;
  onChange: (v: CallFilters) => void;
  categories: string[];
  resultCount: number;
  changedCount: number;
  isMobile: boolean;
  canShowMonths: boolean;
  /** Call senza mesi definiti, escluse dal filtro "Apre a". */
  excludedByMonth: number;
}

export function RecurringCallsFilterBar({ value, onChange, categories, resultCount, changedCount, isMobile, canShowMonths, excludedByMonth }: Props) {
  const [open, setOpen] = useState(false);
  const activeCount = [value.category, value.target, value.recurrence, value.month || '', value.changedOnly ? '1' : ''].filter(Boolean).length;
  const anyActive = activeCount > 0 || value.q !== '';
  const reset = () => onChange({ ...value, ...EMPTY_CALL_FILTERS });

  const selects = (
    <>
      <Field label="Categoria" hideLabel>
        <Select value={value.category} aria-label="Categoria" onChange={e => onChange({ ...value, category: e.target.value })}>
          <option value="">Categoria: tutte</option>
          {categories.map(c => <option key={c} value={c}>{c}</option>)}
        </Select>
      </Field>
      <Field label="Per progetto" hideLabel hint={value.target === 'LeMani' || value.target === 'Penelope' ? 'Include le call per entrambi i progetti' : undefined}>
        <Select value={value.target} aria-label="Per progetto" onChange={e => onChange({ ...value, target: e.target.value as TargetProject | '' })}>
          <option value="">Per progetto: tutti</option>
          {(['Penelope', 'LeMani', 'Entrambi', 'NonSpecificato'] as TargetProject[]).map(t => <option key={t} value={t}>{TARGET_LABEL[t]}</option>)}
        </Select>
      </Field>
      <Field label="Ricorrenza" hideLabel>
        <Select value={value.recurrence} aria-label="Ricorrenza" onChange={e => onChange({ ...value, recurrence: e.target.value as Recurrence | '' })}>
          <option value="">Ricorrenza: tutte</option>
          {(['Annuale', 'AnniAlterni', 'Triennale', 'NonDefinita'] as Recurrence[]).map(r => <option key={r} value={r}>{RECURRENCE_LABEL[r]}</option>)}
        </Select>
      </Field>
      <Field label="Apre a" hideLabel hint={value.month && excludedByMonth > 0 ? `Escluse ${excludedByMonth} call senza periodo definito` : undefined}>
        <Select value={String(value.month)} aria-label="Apre a" onChange={e => onChange({ ...value, month: Number(e.target.value) })}>
          <option value="0">Apre a: qualsiasi mese</option>
          {MONTHS.map((m, i) => <option key={m} value={i + 1}>{m.charAt(0).toUpperCase() + m.slice(1)}</option>)}
        </Select>
      </Field>
    </>
  );
  const changedTag = (
    <Tag icon={FileDiff} selected={value.changedOnly} onToggle={() => onChange({ ...value, changedOnly: !value.changedOnly })}>
      Con cambio da rivedere{changedCount > 0 ? ` (${changedCount})` : ''}
    </Tag>
  );

  return (
    <div className="mb-4 flex flex-col gap-3">
      <div className="flex flex-wrap items-start gap-x-3 gap-y-2">
        <SearchField label="Cerca call" placeholder="Cerca call…" value={value.q} onChange={q => onChange({ ...value, q })} className="w-full sm:w-64" />
        {isMobile ? (
          <>
            <Button variant="secondary" leadingIcon={SlidersHorizontal} onClick={() => setOpen(true)}>Filtri{activeCount > 0 ? ` (${activeCount})` : ''}</Button>
            <Drawer
              open={open} onOpenChange={setOpen} side="bottom" title="Filtri call ricorrenti"
              footer={<><Button variant="primary" onClick={() => setOpen(false)}>Mostra {resultCount} risultati</Button>{anyActive && <Button variant="ghost" onClick={reset}>Reimposta</Button>}</>}
            >
              <div className="flex flex-col gap-4">{selects}{changedTag}</div>
            </Drawer>
          </>
        ) : (
          <div className="grid grid-cols-2 gap-2 sm:flex sm:flex-wrap">{selects}</div>
        )}
      </div>
      {!isMobile && (
        <div className="flex flex-wrap items-center gap-3">
          {changedTag}
          {canShowMonths && (
            <Tabs
              variant="segmented" size="sm" aria-label="Vista" value={value.view}
              onValueChange={v => onChange({ ...value, view: v as 'list' | 'months' })}
              items={[{ value: 'list', label: 'Elenco' }, { value: 'months', label: 'Per mese' }]}
            />
          )}
          {anyActive && <Button variant="ghost" size="sm" className="sm:ml-auto" onClick={reset}>Reimposta filtri</Button>}
        </div>
      )}
      <span role="status" className="sr-only">{resultCount} call</span>
    </div>
  );
}

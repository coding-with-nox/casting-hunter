import { useState } from 'react';
import { Power, SlidersHorizontal } from 'lucide-react';
import type { SourceHealth } from '../../api/sourcesTypes';
import { HEALTH_LABEL, NEEDS_ATTENTION } from '../../lib/sources-format';
import { Button } from '../ui/Button';
import { Drawer } from '../ui/Drawer';
import { Field } from '../ui/Field';
import { SearchField } from '../ui/SearchField';
import { Select } from '../ui/Select';
import { Tag } from '../ui/Tag';

export interface SourcesFilters { health: SourceHealth[]; enabledOnly: boolean; q: string }

interface Props {
  value: SourcesFilters;
  onChange: (v: SourcesFilters) => void;
  resultCount: number;
  isMobile: boolean;
  /** Filtri attivi oltre al tipo (che resta nelle tab). */
  activeCount: number;
}

const ATTENTION = 'attention';
const OTHER = 'multi';
const sameSet = (a: SourceHealth[], b: SourceHealth[]) => a.length === b.length && a.every(x => b.includes(x));

function toSelectValue(h: SourceHealth[]): string {
  if (h.length === 0) return '';
  if (h.length === 1) return h[0];
  return sameSet(h, NEEDS_ATTENTION) ? ATTENTION : OTHER;
}

export function SourcesFilterBar({ value, onChange, resultCount, isMobile, activeCount }: Props) {
  const [open, setOpen] = useState(false);
  const reset = () => onChange({ health: [], enabledOnly: false, q: '' });

  const selectValue = toSelectValue(value.health);
  const healthSelect = (
    <Field label="Salute" hideLabel>
      <Select
        value={selectValue}
        aria-label="Salute"
        onChange={e => {
          const v = e.target.value;
          onChange({ ...value, health: v === '' ? [] : v === ATTENTION ? NEEDS_ATTENTION : [v as SourceHealth] });
        }}
      >
        <option value="">Salute: tutte</option>
        {(['Ok', 'Stale', 'Failing', 'Blocked', 'Disabled', 'NeverRun'] as SourceHealth[]).map(h => <option key={h} value={h}>{HEALTH_LABEL[h]}</option>)}
        <option value={ATTENTION}>Da controllare (3 stati)</option>
        {selectValue === OTHER && <option value={OTHER}>Più stati ({value.health.length})</option>}
      </Select>
    </Field>
  );
  const enabledTag = (
    <Tag icon={Power} selected={value.enabledOnly} onToggle={() => onChange({ ...value, enabledOnly: !value.enabledOnly })}>Solo attive</Tag>
  );

  return (
    <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
      <SearchField label="Cerca fonte" placeholder="Cerca fonte…" value={value.q} onChange={q => onChange({ ...value, q })} className="w-full sm:w-64" />
      {isMobile ? (
        <>
          <Button variant="secondary" leadingIcon={SlidersHorizontal} onClick={() => setOpen(true)}>Filtri{activeCount > 0 ? ` (${activeCount})` : ''}</Button>
          <Drawer
            open={open} onOpenChange={setOpen} side="bottom" title="Filtri fonti"
            footer={<><Button variant="primary" onClick={() => setOpen(false)}>Mostra {resultCount} risultati</Button>{activeCount > 0 && <Button variant="ghost" onClick={reset}>Reimposta</Button>}</>}
          >
            <div className="flex flex-col gap-4">{healthSelect}{enabledTag}</div>
          </Drawer>
        </>
      ) : (
        <>
          <div className="w-52">{healthSelect}</div>
          {enabledTag}
          {activeCount > 0 && <Button variant="ghost" size="sm" onClick={reset}>Reimposta filtri</Button>}
        </>
      )}
      <span role="status" className="sr-only">{resultCount} fonti</span>
    </div>
  );
}

import { useState } from 'react';
import { CalendarX, SlidersHorizontal } from 'lucide-react';
import { useCrm } from '../../context/crm-context';
import type { ReliabilityKey } from '../../api/crmTypes';
import { EMPTY_FILTERS, hasActiveFilters, RELIABILITY_KEYS, type PipelineFilters } from '../../lib/crm-pipeline';
import { Button } from '../ui/Button';
import { Drawer } from '../ui/Drawer';
import { SearchField } from '../ui/SearchField';
import { Tag } from '../ui/Tag';

interface Props {
  value: PipelineFilters;
  onChange: (v: PipelineFilters) => void;
  resultCount: number;
  isMobile: boolean;
}

export function PipelineFilterBar({ value, onChange, resultCount, isMobile }: Props) {
  const { meta } = useCrm();
  const [open, setOpen] = useState(false);
  const active = hasActiveFilters(value);
  const count = value.priorities.length + (value.overdueOnly ? 1 : 0) + (value.reliability ? 1 : 0);
  const reset = () => onChange(EMPTY_FILTERS);

  const tags = (
    <>
      <div role="group" aria-label="Priorità" className="flex flex-wrap items-center gap-2">
        <span className="text-caption text-ink-muted-strong">Priorità:</span>
        {meta.priorities.map(p => (
          <Tag key={p.key} selected={value.priorities.includes(p.key)}
            onToggle={() => onChange({ ...value, priorities: value.priorities.includes(p.key) ? value.priorities.filter(x => x !== p.key) : [...value.priorities, p.key] })}>
            {p.label}
          </Tag>
        ))}
      </div>
      <div role="group" aria-label="Affidabilità" className="flex flex-wrap items-center gap-2">
        <span className="text-caption text-ink-muted-strong">Affidabilità:</span>
        {RELIABILITY_KEYS.map(k => (
          <Tag key={k} selected={value.reliability === k}
            onToggle={() => onChange({ ...value, reliability: value.reliability === k ? '' : (k as ReliabilityKey) })}>
            {meta.reliabilities.find(r => r.key === k)?.label ?? k}
          </Tag>
        ))}
      </div>
      <Tag icon={CalendarX} selected={value.overdueOnly} onToggle={() => onChange({ ...value, overdueOnly: !value.overdueOnly })}>Prossima azione scaduta</Tag>
    </>
  );

  return (
    <div className="mb-4 flex flex-wrap items-center gap-x-4 gap-y-2">
      <SearchField label="Cerca organizzazione" placeholder="Cerca organizzazione…" value={value.q} onChange={q => onChange({ ...value, q })} className="w-full sm:w-64" />
      {isMobile ? (
        <>
          <Button variant="secondary" leadingIcon={SlidersHorizontal} onClick={() => setOpen(true)}>Filtri{count > 0 ? ` (${count})` : ''}</Button>
          <Drawer open={open} onOpenChange={setOpen} side="bottom" title="Filtri pipeline"
            footer={<><Button variant="primary" onClick={() => setOpen(false)}>Mostra {resultCount} risultati</Button>{active && <Button variant="ghost" onClick={reset}>Reimposta</Button>}</>}>
            <div className="flex flex-col gap-4">{tags}</div>
          </Drawer>
        </>
      ) : tags}
      {active && !isMobile && <Button variant="ghost" size="sm" onClick={reset}>Reimposta filtri</Button>}
      <span role="status" className="sr-only">{resultCount} trattative</span>
    </div>
  );
}

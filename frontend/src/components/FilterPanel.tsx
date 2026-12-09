import { useState } from 'react';
import * as Popover from '@radix-ui/react-popover';
import { ChevronDown, EyeOff, Globe, Globe2, MapPin, type LucideIcon } from 'lucide-react';
import type { CastingType, SourceRegion } from '../api/types';
import { isDefaultTypes } from '../hooks/useFilters';
import { cn } from '../lib/cn';
import { Button } from './ui/Button';
import { Checkbox } from './ui/Checkbox';
import { SearchField } from './ui/SearchField';
import { Tag } from './ui/Tag';

const TYPES: CastingType[] = ['Film', 'TV', 'Teatro', 'Pubblicità', 'Cortometraggio', 'Internazionale', 'Altro'];
const REGIONS: SourceRegion[] = ['Italy', 'Europe', 'International'];

const REGION_LABEL: Record<SourceRegion, string> = { Italy: 'Italia', Europe: 'Europa', International: 'Internazionale' };
const REGION_ICON: Record<SourceRegion, LucideIcon> = { Italy: MapPin, Europe: Globe, International: Globe2 };

interface Props {
  keywords: string;
  selectedTypes: CastingType[];
  selectedRegions: SourceRegion[];
  showHidden: boolean;
  onKeywordsChange: (v: string) => void;
  onToggleType: (t: CastingType) => void;
  onToggleRegion: (r: SourceRegion) => void;
  onToggleShowHidden: () => void;
  onReset: () => void;
  /** 'bar': barra orizzontale (>= md); 'stack': colonna dentro un Drawer. */
  layout?: 'bar' | 'stack';
}

function MultiSelect<T extends string>({
  label, options, selected, onToggle, renderLabel,
}: { label: string; options: T[]; selected: T[]; onToggle: (v: T) => void; renderLabel?: (v: T) => string }) {
  const [open, setOpen] = useState(false);
  return (
    <Popover.Root open={open} onOpenChange={setOpen}>
      <Popover.Trigger asChild>
        <Button variant="secondary" aria-label={`${label}${selected.length ? `, ${selected.length} selezionati` : ''}`}>
          {label}{selected.length > 0 && <span className="tabular-nums"> · {selected.length}</span>}
          <ChevronDown aria-hidden="true" className="size-4 text-ink-muted" />
        </Button>
      </Popover.Trigger>
      <Popover.Portal>
        <Popover.Content
          align="start"
          sideOffset={6}
          className="z-(--z-popover) w-56 rounded-lg border border-line bg-surface p-2 shadow-pop data-[state=open]:animate-fade-in"
        >
          <fieldset>
            <legend className="sr-only">{label}</legend>
            {options.map(o => (
              <Checkbox key={o} label={renderLabel ? renderLabel(o) : o} checked={selected.includes(o)} onCheckedChange={() => onToggle(o)} className="px-1.5" />
            ))}
          </fieldset>
        </Popover.Content>
      </Popover.Portal>
    </Popover.Root>
  );
}

export function FilterPanel({
  keywords, selectedTypes, selectedRegions, showHidden,
  onKeywordsChange, onToggleType, onToggleRegion, onToggleShowHidden, onReset, layout = 'bar',
}: Props) {
  const hasFilters = !!keywords || selectedTypes.length > 0 || selectedRegions.length > 0 || showHidden;
  const typeTags = isDefaultTypes(selectedTypes) ? [] : selectedTypes;

  const hiddenToggle = (
    <Tag selected={showHidden} onToggle={onToggleShowHidden} icon={EyeOff}>
      {showHidden ? 'Mostra nascosti' : 'Nascosti'}
    </Tag>
  );

  const resetButton = hasFilters && (
    <Button variant="ghost" onClick={onReset}>Reimposta filtri</Button>
  );

  if (layout === 'stack') {
    return (
      <div className="flex flex-col gap-5">
        <SearchField value={keywords} onChange={onKeywordsChange} label="Parole chiave" placeholder="Parole chiave…" />
        <fieldset>
          <legend className="mb-1 text-overline text-ink-muted">Tipo</legend>
          {TYPES.map(t => (
            <Checkbox key={t} label={t} checked={selectedTypes.includes(t)} onCheckedChange={() => onToggleType(t)} />
          ))}
        </fieldset>
        <fieldset>
          <legend className="mb-1 text-overline text-ink-muted">Zona</legend>
          {REGIONS.map(r => (
            <Checkbox key={r} label={REGION_LABEL[r]} checked={selectedRegions.includes(r)} onCheckedChange={() => onToggleRegion(r)} />
          ))}
        </fieldset>
        <div>
          <p className="mb-1 text-overline text-ink-muted">Archivio</p>
          {hiddenToggle}
        </div>
        {resetButton}
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-3 rounded-lg border border-line bg-surface p-3 shadow-card">
      <div className="flex flex-wrap items-center gap-2">
        <SearchField value={keywords} onChange={onKeywordsChange} label="Parole chiave" placeholder="Parole chiave…" className="min-w-52 flex-1" />
        <MultiSelect label="Tipo" options={TYPES} selected={selectedTypes} onToggle={onToggleType} />
        <MultiSelect label="Zona" options={REGIONS} selected={selectedRegions} onToggle={onToggleRegion} renderLabel={r => REGION_LABEL[r]} />
        {hiddenToggle}
        {resetButton}
      </div>
      {(typeTags.length > 0 || selectedRegions.length > 0) && (
        <div className={cn('flex flex-wrap items-center gap-2')}>
          <span className="text-caption text-ink-muted">Filtri attivi:</span>
          {typeTags.map(t => <Tag key={t} onRemove={() => onToggleType(t)}>{t}</Tag>)}
          {selectedRegions.map(r => (
            <Tag key={r} icon={REGION_ICON[r]} onRemove={() => onToggleRegion(r)} removeLabel={`Rimuovi filtro ${REGION_LABEL[r]}`}>
              {REGION_LABEL[r]}
            </Tag>
          ))}
        </div>
      )}
    </div>
  );
}

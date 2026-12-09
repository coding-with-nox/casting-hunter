import { useState } from 'react';
import type { CastingType, FilterState, SourceRegion } from '../api/types';

export const ACTING_TYPES: CastingType[] = [
  'Film', 'TV', 'Teatro', 'Pubblicità', 'Cortometraggio', 'Internazionale',
];

export function isDefaultTypes(types: CastingType[]): boolean {
  return types.length === ACTING_TYPES.length && ACTING_TYPES.every(t => types.includes(t));
}

const DEFAULT_FILTER: FilterState = { types: ACTING_TYPES };

export function useFilters(initial?: FilterState) {
  const [filter, setFilter] = useState<FilterState>(initial ?? DEFAULT_FILTER);

  const setKeywords = (keywords: string) => setFilter(f => ({ ...f, keywords: keywords || undefined }));
  const toggleType = (type: CastingType) => setFilter(f => {
    const types = f.types ?? [];
    return { ...f, types: types.includes(type) ? types.filter(t => t !== type) : [...types, type] };
  });
  const toggleRegion = (region: SourceRegion) => setFilter(f => {
    const regions = f.regions ?? [];
    return { ...f, regions: regions.includes(region) ? regions.filter(r => r !== region) : [...regions, region] };
  });
  const setOnlyPaid = (onlyPaid: boolean) => setFilter(f => ({ ...f, onlyPaid }));
  const toggleShowHidden = () => setFilter(f => ({ ...f, showHidden: !f.showHidden }));
  const reset = () => setFilter(DEFAULT_FILTER);

  return { filter, setKeywords, toggleType, toggleRegion, setOnlyPaid, toggleShowHidden, reset };
}

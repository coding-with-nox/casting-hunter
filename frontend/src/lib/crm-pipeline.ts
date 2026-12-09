import type { PriorityKey } from '../api/crmTypes';

export interface PipelineFilters { q: string; priorities: PriorityKey[]; overdueOnly: boolean }

export const hasActiveFilters = (f: PipelineFilters) => f.q !== '' || f.priorities.length > 0 || f.overdueOnly;

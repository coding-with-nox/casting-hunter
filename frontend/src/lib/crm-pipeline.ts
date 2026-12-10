import type { PriorityKey, ReliabilityKey } from '../api/crmTypes';

export interface PipelineFilters { q: string; priorities: PriorityKey[]; overdueOnly: boolean; reliability: ReliabilityKey | '' }

export const RELIABILITY_KEYS: ReliabilityKey[] = ['DaVerificare', 'Verificato', 'NonAggiornato'];
export const EMPTY_FILTERS: PipelineFilters = { q: '', priorities: [], overdueOnly: false, reliability: '' };

export const hasActiveFilters = (f: PipelineFilters) => f.q !== '' || f.priorities.length > 0 || f.overdueOnly || f.reliability !== '';

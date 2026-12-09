import type { CallReliability, CallRicorrente, Recurrence, TargetProject } from '../api/sourcesTypes';
import type { SortState } from '../components/ui/Table';
import { hasMonths, monthsUntilOpening, opensInMonth, parseUtc } from './sources-format';

export interface CallFilters {
  q: string;
  category: string;
  target: TargetProject | '';
  recurrence: Recurrence | '';
  /** 0 = qualsiasi mese. */
  month: number;
  changedOnly: boolean;
  view: 'list' | 'months';
}

export const EMPTY_CALL_FILTERS: Omit<CallFilters, 'view'> = { q: '', category: '', target: '', recurrence: '', month: 0, changedOnly: false };

export const CALL_SORTABLE = ['name', 'category', 'apertureText', 'target', 'lastChecked', 'lastChange', 'reliability'];

/** Penelope e Le mani includono anche le call "Entrambi". */
function matchesTarget(c: CallRicorrente, target: TargetProject | ''): boolean {
  if (!target) return true;
  if (target === 'Penelope' || target === 'LeMani') return c.targetProject === target || c.targetProject === 'Entrambi';
  return c.targetProject === target;
}

/** Filtri applicati dal client: il registro conta decine di righe e il filtro "Apre a" deve poter contare le escluse. */
export function filterCalls(calls: CallRicorrente[], f: CallFilters): CallRicorrente[] {
  const needle = f.q.trim().toLowerCase();
  return calls.filter(c =>
    (!needle || [c.name, c.category, c.apertureText, c.targetNote, c.origin].some(v => v?.toLowerCase().includes(needle)))
    && (!f.category || c.category === f.category)
    && matchesTarget(c, f.target)
    && (!f.recurrence || c.recurrence === f.recurrence)
    && (!f.month || opensInMonth(c, f.month))
    && (!f.changedOnly || c.hasUnreviewedChange));
}

const RELIABILITY_ORDER: Record<CallReliability, number> = { DaVerificare: 0, NonAggiornato: 1, Verificato: 2 };
const t = (iso: string | null | undefined) => (iso ? parseUtc(iso).getTime() : 0);

export function sortCalls(list: CallRicorrente[], sort: SortState): CallRicorrente[] {
  const byName = (a: CallRicorrente, b: CallRicorrente) => a.name.localeCompare(b.name, 'it');
  const out = [...list];
  if (!sort) {
    // Predefinito: con cambio da rivedere prima, poi apertura imminente (da oggi, ciclico), poi nome.
    out.sort((a, b) => Number(b.hasUnreviewedChange) - Number(a.hasUnreviewedChange)
      || monthsUntilOpening(a) - monthsUntilOpening(b) || byName(a, b));
    return out;
  }
  const d = sort.direction === 'asc' ? 1 : -1;
  const cmp: Record<string, (a: CallRicorrente, b: CallRicorrente) => number> = {
    name: byName,
    category: (a, b) => a.category.localeCompare(b.category, 'it'),
    apertureText: (a, b) => (hasMonths(a) ? (a.apertureFromMonth as number) : 99) - (hasMonths(b) ? (b.apertureFromMonth as number) : 99),
    target: (a, b) => a.targetProject.localeCompare(b.targetProject),
    lastChecked: (a, b) => t(a.lastCheckedAt) - t(b.lastCheckedAt),
    lastChange: (a, b) => t(a.lastChangeDetectedAt) - t(b.lastChangeDetectedAt),
    reliability: (a, b) => RELIABILITY_ORDER[a.reliability] - RELIABILITY_ORDER[b.reliability],
  };
  out.sort((a, b) => d * cmp[sort.columnId](a, b) || byName(a, b));
  return out;
}

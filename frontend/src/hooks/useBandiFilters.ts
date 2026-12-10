import { useMemo, useState } from 'react';
import type { Bando } from '../api/types';

export type SortMode = 'recent' | 'deadline' | 'confidence';
export type ConfidenceFilter = 'all' | 'high' | 'medium' | 'low';
export type UserStatusFilter = 'notExcluded' | 'all' | 'Considerato' | 'Escluso';
export const DEFAULT_USER_STATUS_FILTER: UserStatusFilter = 'notExcluded';
export const USER_STATUS_OPTIONS: { value: UserStatusFilter; label: string }[] = [
  { value: 'notExcluded', label: 'Non esclusi' },
  { value: 'all', label: 'Tutti' },
  { value: 'Considerato', label: 'Considerato' },
  { value: 'Escluso', label: 'Escluso' },
];

export const SORT_OPTIONS: { value: SortMode; label: string }[] = [
  { value: 'recent', label: 'Più recenti' },
  { value: 'deadline', label: 'Scadenza' },
  { value: 'confidence', label: 'Confidenza' },
];

const uniqueSorted = (values: string[]) => Array.from(new Set(values)).sort((a, b) => a.localeCompare(b));

export function useBandiFilters(bandi: Bando[]) {
  const [search, setSearch] = useState('');
  const [sourceFilter, setSourceFilter] = useState('all');
  const [issuerTypeFilter, setIssuerTypeFilter] = useState('all');
  const [disciplineFilter, setDisciplineFilter] = useState('all');
  const [statusFilter, setStatusFilter] = useState('all');
  const [sortMode, setSortMode] = useState<SortMode>('recent');
  // Senza UI in questa fase: resta nello stato come prima, al valore di default.
  const [confidenceFilter, setConfidenceFilter] = useState<ConfidenceFilter>('all');
  const [onlyPublic, setOnlyPublic] = useState(false);
  const [userStatusFilter, setUserStatusFilter] = useState<UserStatusFilter>(DEFAULT_USER_STATUS_FILTER);
  const [onlyActorial, setOnlyActorial] = useState(true);

  const options = useMemo(() => ({
    source: uniqueSorted(bandi.map(b => b.sourceName)),
    issuerType: uniqueSorted(bandi.map(b => b.issuerType)),
    discipline: uniqueSorted(bandi.flatMap(b => (b.discipline ? [b.discipline] : []))),
    status: uniqueSorted(bandi.map(b => b.status)),
  }), [bandi]);

  const filteredBandi = useMemo(() => [...bandi]
    .filter(b => {
      if (onlyActorial && (b.discipline === 'Musica' || b.discipline === 'Danza')) return false;
      const hay = `${b.title} ${b.issuerName} ${b.role ?? ''} ${b.bodyText}`.toLowerCase();
      const needle = search.trim().toLowerCase();
      if (needle && !hay.includes(needle)) return false;
      if (sourceFilter !== 'all' && b.sourceName !== sourceFilter) return false;
      if (issuerTypeFilter !== 'all' && b.issuerType !== issuerTypeFilter) return false;
      if (disciplineFilter !== 'all' && b.discipline !== disciplineFilter) return false;
      if (statusFilter !== 'all' && b.status !== statusFilter) return false;
      if (confidenceFilter === 'high' && b.confidenceScore < 0.85) return false;
      if (confidenceFilter === 'medium' && (b.confidenceScore < 0.70 || b.confidenceScore >= 0.85)) return false;
      if (confidenceFilter === 'low' && b.confidenceScore >= 0.70) return false;
      if (onlyPublic && !b.isPublic) return false;
      if (userStatusFilter === 'notExcluded' && b.userStatus === 'Escluso') return false;
      if (userStatusFilter === 'Considerato' && b.userStatus !== 'Considerato') return false;
      if (userStatusFilter === 'Escluso' && b.userStatus !== 'Escluso') return false;
      return true;
    })
    .sort((l, r) => {
      if (sortMode === 'confidence') return l.confidenceScore - r.confidenceScore;
      if (sortMode === 'deadline') {
        const ld = l.deadline ? new Date(l.deadline).getTime() : Number.MAX_SAFE_INTEGER;
        const rd = r.deadline ? new Date(r.deadline).getTime() : Number.MAX_SAFE_INTEGER;
        if (ld !== rd) return ld - rd;
      }
      return new Date(r.publishedAt ?? r.createdAt).getTime() - new Date(l.publishedAt ?? l.createdAt).getTime();
    }), [bandi, onlyActorial, search, sourceFilter, issuerTypeFilter, disciplineFilter, statusFilter, confidenceFilter, onlyPublic, userStatusFilter, sortMode]);

  const reset = () => {
    setSearch(''); setSourceFilter('all'); setIssuerTypeFilter('all'); setDisciplineFilter('all'); setStatusFilter('all');
    setSortMode('recent'); setConfidenceFilter('all'); setOnlyPublic(false); setUserStatusFilter(DEFAULT_USER_STATUS_FILTER); setOnlyActorial(true);
  };

  // Filtri diversi dal default, esclusi ricerca e chip rapidi (stanno nella barra)
  const drawerActiveCount =
    (sourceFilter !== 'all' ? 1 : 0) + (issuerTypeFilter !== 'all' ? 1 : 0) + (disciplineFilter !== 'all' ? 1 : 0)
    + (statusFilter !== 'all' ? 1 : 0) + (userStatusFilter !== DEFAULT_USER_STATUS_FILTER ? 1 : 0);
  const hasActiveFilters = drawerActiveCount > 0 || search.trim() !== '' || onlyPublic || !onlyActorial
    || sortMode !== 'recent' || confidenceFilter !== 'all';

  return {
    search, setSearch, sourceFilter, setSourceFilter, issuerTypeFilter, setIssuerTypeFilter,
    disciplineFilter, setDisciplineFilter, statusFilter, setStatusFilter, sortMode, setSortMode,
    onlyPublic, setOnlyPublic, userStatusFilter, setUserStatusFilter, onlyActorial, setOnlyActorial,
    options, filteredBandi, reset, drawerActiveCount, hasActiveFilters,
  };
}

export type BandiFilters = ReturnType<typeof useBandiFilters>;

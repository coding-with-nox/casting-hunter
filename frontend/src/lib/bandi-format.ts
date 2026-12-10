import type { Bando } from '../api/types';

export type DeadlineUrgency = 'none' | 'expired' | 'soon' | 'ok';

export function formatDate(value: string | null | undefined): string {
  if (!value) return 'Non indicata';
  const parsed = new Date(value);
  if (Number.isNaN(parsed.getTime())) return 'Non indicata';
  return parsed.toLocaleDateString('it-IT');
}

export function formatLongDate(value: string | null | undefined): string | null {
  if (!value) return null;
  const parsed = new Date(value);
  if (Number.isNaN(parsed.getTime())) return null;
  return parsed.toLocaleDateString('it-IT', { day: 'numeric', month: 'long', year: 'numeric' });
}

export function getPreview(bodyText: string): string {
  const normalized = bodyText.replace(/\s+/g, ' ').trim();
  if (normalized.length <= 170) return normalized;
  return `${normalized.slice(0, 167)}...`;
}

/** Giorni da oggi (a mezzanotte) alla scadenza; null se assente o non valida. */
export function daysUntil(deadline: string | null | undefined, now: Date = new Date()): number | null {
  if (!deadline) return null;
  const parsed = new Date(deadline);
  if (Number.isNaN(parsed.getTime())) return null;
  const today = new Date(now);
  today.setHours(0, 0, 0, 0);
  return Math.ceil((parsed.getTime() - today.getTime()) / 86400000);
}

export function getDeadlineUrgency(
  deadline: string | null | undefined,
  soonThresholdDays = 10,
  now: Date = new Date(),
): DeadlineUrgency {
  const diff = daysUntil(deadline, now);
  if (diff === null) return 'none';
  if (diff < 0) return 'expired';
  if (diff <= soonThresholdDays) return 'soon';
  return 'ok';
}

export type StatusTone = 'danger' | 'warn' | 'ok';

export function getStatusTone(status: string): StatusTone {
  if (status === 'Scaduto') return 'danger';
  if (status === 'Da rivedere') return 'warn';
  return 'ok';
}

export function getUserStatusLabel(userStatus: Bando['userStatus']): string {
  if (userStatus === 'Considerato') return 'Considerato';
  if (userStatus === 'Escluso') return 'Escluso';
  return 'Non valutato';
}

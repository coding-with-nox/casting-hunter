import type { EngagementStatusKey } from '../api/crmTypes';

export const ENGAGEMENT_STATUSES: EngagementStatusKey[] = ['Ipotesi', 'Opzionata', 'Confermata', 'Svolta', 'Annullata'];

/** ISO UTC -> valore per `datetime-local` (ora locale). */
export function isoToLocalInput(iso: string | null | undefined): string {
  if (!iso) return '';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '';
  const p = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(d.getHours())}:${p(d.getMinutes())}`;
}

export const localInputToIso = (v: string): string | null => (v ? new Date(v).toISOString() : null);

/** Mostra solo il dominio di un link: mai l'URL completo (puo' contenere token di condivisione). */
export function hostOf(url: string): string {
  try { return new URL(url).host; } catch { return url; }
}

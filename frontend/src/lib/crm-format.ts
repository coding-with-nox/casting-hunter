import type { Contact } from '../api/crmTypes';

const MS_DAY = 86_400_000;

export function startOfDay(d: Date): Date {
  const x = new Date(d);
  x.setHours(0, 0, 0, 0);
  return x;
}

/** Giorni di calendario da oggi alla data (negativo = passata). */
export function dayDiff(iso: string, now: Date = new Date()): number {
  return Math.round((startOfDay(new Date(iso)).getTime() - startOfDay(now).getTime()) / MS_DAY);
}

export function formatDate(iso: string | null | undefined): string | null {
  if (!iso) return null;
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return null;
  return d.toLocaleDateString('it-IT', { day: 'numeric', month: 'short', year: 'numeric' });
}

export function formatDateTime(iso: string | null | undefined): string | null {
  if (!iso) return null;
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return null;
  return d.toLocaleString('it-IT', { day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' });
}

const eur = new Intl.NumberFormat('it-IT', { style: 'currency', currency: 'EUR', maximumFractionDigits: 2 });
export function formatCurrency(v: number | null | undefined): string | null {
  return v === null || v === undefined ? null : eur.format(v);
}

/** `yyyy-mm-dd` (valore di input date, data locale) -> ISO a mezzogiorno locale (evita slittamenti di giorno in UTC). */
export function dateInputToIso(v: string): string | null {
  if (!v) return null;
  const [y, m, d] = v.split('-').map(Number);
  if (!y || !m || !d) return null;
  return new Date(y, m - 1, d, 12, 0, 0).toISOString();
}

/** ISO -> `yyyy-mm-dd` nella data locale. */
export function isoToDateInput(iso: string | null | undefined): string {
  if (!iso) return '';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '';
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
}

export function todayInput(): string { return isoToDateInput(new Date().toISOString()); }

export function addDaysInput(days: number): string {
  const d = new Date();
  d.setDate(d.getDate() + days);
  return isoToDateInput(d.toISOString());
}

/** Importo in formato it-IT ("1.200,50", "1200,5", "1200") -> numero; null se vuoto; NaN se non valido. */
export function parseAmount(raw: string): number | null {
  const s = raw.replace(/[€\s]/g, '');
  if (s === '') return null;
  let n: string;
  if (s.includes(',')) n = s.replace(/\./g, '').replace(',', '.');
  else if (/^\d{1,3}(\.\d{3})+$/.test(s)) n = s.replace(/\./g, '');
  else n = s;
  return /^-?\d+(\.\d+)?$/.test(n) ? Number(n) : Number.NaN;
}

export function amountToInput(v: number | null | undefined): string {
  return v === null || v === undefined ? '' : v.toLocaleString('it-IT', { maximumFractionDigits: 2 });
}

export function isEmptyText(v: string | null | undefined): boolean { return !v || v.trim() === ''; }

export function contactName(c: Contact): string {
  return `${c.firstName} ${c.lastName}`.trim();
}

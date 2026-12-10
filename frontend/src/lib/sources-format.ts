import type { CallRicorrente, DataSource, Recurrence, SourceHealth, SourceKind, TargetProject } from '../api/sourcesTypes';

/** Il server serializza `DateTime` UTC a volte senza suffisso di fuso: senza `Z` il browser li leggerebbe come locali. */
export function parseUtc(iso: string): Date {
  const hasZone = /([zZ]|[+-]\d{2}:?\d{2})$/.test(iso);
  return new Date(hasZone ? iso : `${iso}Z`);
}

export function fullDateTime(iso: string | null | undefined): string | null {
  if (!iso) return null;
  const d = parseUtc(iso);
  if (Number.isNaN(d.getTime())) return null;
  return d.toLocaleString('it-IT', { day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' });
}

export function fullDate(iso: string | null | undefined): string | null {
  if (!iso) return null;
  const d = parseUtc(iso);
  if (Number.isNaN(d.getTime())) return null;
  return d.toLocaleDateString('it-IT', { day: 'numeric', month: 'short', year: 'numeric' });
}

/** "2 h fa", "tra 3 g", "adesso". */
export function relativeTime(iso: string, now: number = Date.now()): string {
  const diff = parseUtc(iso).getTime() - now;
  const abs = Math.abs(diff);
  const minutes = Math.round(abs / 60_000);
  let text: string;
  if (minutes < 1) return diff < 0 ? 'adesso' : 'tra pochi istanti';
  if (minutes < 60) text = `${minutes} min`;
  else if (abs < 48 * 3_600_000) text = `${Math.round(abs / 3_600_000)} h`;
  else text = `${Math.round(abs / 86_400_000)} g`;
  return diff < 0 ? `${text} fa` : `tra ${text}`;
}

export function formatDuration(ms: number | null | undefined): string | null {
  if (ms === null || ms === undefined) return null;
  if (ms < 1000) return `${ms} ms`;
  const s = Math.round(ms / 1000);
  if (s < 90) return `${s} s`;
  return `${Math.round(s / 60)} min`;
}

export function humanizeInterval(minutes: number): string {
  if (minutes % 1440 === 0) { const d = minutes / 1440; return d === 1 ? 'ogni giorno' : `ogni ${d} giorni`; }
  if (minutes % 60 === 0) { const h = minutes / 60; return h === 1 ? 'ogni ora' : `ogni ${h} ore`; }
  return `ogni ${minutes} minuti`;
}

export function scheduleText(s: Pick<DataSource, 'scheduleMode' | 'intervalMinutes' | 'cronExpression'>): string {
  if (s.scheduleMode === 'Manual') return 'Solo manuale';
  if (s.scheduleMode === 'Cron') return `Cron · ${s.cronExpression ?? 'non indicato'}`;
  return s.intervalMinutes ? humanizeInterval(s.intervalMinutes) : 'Intervallo non indicato';
}

/** Ordine di attenzione: i problemi prima. */
export const HEALTH_ORDER: Record<SourceHealth, number> = { Failing: 0, Blocked: 1, Stale: 2, NeverRun: 3, Ok: 4, Disabled: 5 };

export const NEEDS_ATTENTION: SourceHealth[] = ['Stale', 'Failing', 'Blocked'];

export const KIND_LABEL: Record<SourceKind, string> = { Casting: 'Casting', Bando: 'Bando', Lead: 'Lead', PageMonitor: 'Monitor pagine' };

export const HEALTH_LABEL: Record<SourceHealth, string> = {
  Ok: 'In salute', Stale: 'Non aggiornata', Failing: 'In errore', Blocked: 'Bloccata', Disabled: 'Disattivata', NeverRun: 'Mai eseguita',
};

/** Slug usati nell'URL (`?tipo=`, `?salute=`). */
export const KIND_SLUG: Record<SourceKind, string> = { Casting: 'casting', Bando: 'bando', Lead: 'lead', PageMonitor: 'monitor' };
export const HEALTH_SLUG: Record<SourceHealth, string> = {
  Ok: 'ok', Stale: 'stale', Failing: 'failing', Blocked: 'blocked', Disabled: 'disabled', NeverRun: 'never',
};

export function kindFromSlug(slug: string | null): SourceKind | undefined {
  return (Object.keys(KIND_SLUG) as SourceKind[]).find(k => KIND_SLUG[k] === slug);
}
export function healthsFromSlugs(raw: string | null): SourceHealth[] {
  if (!raw) return [];
  const slugs = raw.split(',');
  return (Object.keys(HEALTH_SLUG) as SourceHealth[]).filter(h => slugs.includes(HEALTH_SLUG[h]));
}

export const MONTHS = ['gennaio', 'febbraio', 'marzo', 'aprile', 'maggio', 'giugno', 'luglio', 'agosto', 'settembre', 'ottobre', 'novembre', 'dicembre'];
export const MONTHS_SHORT = ['gen', 'feb', 'mar', 'apr', 'mag', 'giu', 'lug', 'ago', 'set', 'ott', 'nov', 'dic'];

export const RECURRENCE_LABEL: Record<Recurrence, string> = {
  Annuale: 'Annuale', AnniAlterni: 'Anni alterni', Triennale: 'Triennale', NonDefinita: 'Non definita',
};
export const TARGET_LABEL: Record<TargetProject, string> = {
  Penelope: 'Penelope', LeMani: 'Le mani', Entrambi: 'Entrambi', NonSpecificato: 'Non specificato',
};

/** "da febbraio a marzo" / "a febbraio" / null se i mesi non sono definiti. */
export function monthsText(c: Pick<CallRicorrente, 'apertureFromMonth' | 'apertureToMonth'>): string | null {
  const from = c.apertureFromMonth;
  const to = c.apertureToMonth ?? from;
  if (!from || !to) return null;
  return from === to ? `a ${MONTHS[from - 1]}` : `da ${MONTHS[from - 1]} a ${MONTHS[to - 1]}`;
}

export function hasMonths(c: Pick<CallRicorrente, 'apertureFromMonth' | 'apertureToMonth'>): boolean {
  return !!c.apertureFromMonth && c.apertureFromMonth >= 1 && c.apertureFromMonth <= 12;
}

/** Il mese (1-12) cade nell'intervallo di apertura (attraversa l'anno se from > to). */
export function opensInMonth(c: Pick<CallRicorrente, 'apertureFromMonth' | 'apertureToMonth'>, month: number): boolean {
  if (!hasMonths(c)) return false;
  const from = c.apertureFromMonth as number;
  const to = c.apertureToMonth ?? from;
  return from <= to ? month >= from && month <= to : month >= from || month <= to;
}

/** Mesi (da oggi, ciclico) mancanti all'apertura: 0 = si apre questo mese o è già aperta. */
export function monthsUntilOpening(c: Pick<CallRicorrente, 'apertureFromMonth' | 'apertureToMonth'>, now: Date = new Date()): number {
  if (!hasMonths(c)) return 99;
  const current = now.getMonth() + 1;
  if (opensInMonth(c, current)) return 0;
  return (((c.apertureFromMonth as number) - current) + 12) % 12;
}

export const PAGE_CHANGE_CAUTION =
  'Il sito è cambiato: potrebbe esserci una novità, oppure solo un aggiornamento grafico. Controlla sempre la fonte ufficiale.';

export function urlHost(url: string): string {
  try { return new URL(url).host; } catch { return url; }
}

/** Minuti di attesa di una richiesta in coda se oltre la soglia, altrimenti null. */
export function stalledMinutes(since: number | null, thresholdMs: number): number | null {
  if (since === null) return null;
  const ms = Date.now() - since;
  return ms > thresholdMs ? Math.round(ms / 60_000) : null;
}

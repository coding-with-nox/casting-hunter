import { useEffect, useMemo, useRef, useState, type CSSProperties, type KeyboardEvent } from 'react';
import { CalendarDays, ListChecks } from 'lucide-react';
import type { CalendarEvent } from '../../api/crmTypes';
import { cn } from '../../lib/cn';

const pad = (n: number) => String(n).padStart(2, '0');
const dayKeyOf = (d: Date) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
const HOURS = Array.from({ length: 24 }, (_, h) => h);
const MIN_DURATION = 30;
const DEFAULT_DURATION = 60;
const FIRST_VISIBLE_HOUR = 8;
const timeOf = (d: Date) => d.toLocaleTimeString('it-IT', { hour: '2-digit', minute: '2-digit' });
const longDay = (d: Date) => d.toLocaleDateString('it-IT', { weekday: 'long', day: 'numeric', month: 'long' });

interface Placed { e: CalendarEvent; id: string; start: number; duration: number; lane: number; lanes: number }

/** Minuti dall'inizio del giorno e durata (limitata a mezzanotte), poi affiancamento delle date sovrapposte. */
function layoutDay(events: CalendarEvent[]): Placed[] {
  const items = events
    .map(e => {
      const s = new Date(e.start);
      const start = s.getHours() * 60 + s.getMinutes();
      const rawEnd = e.end ? (new Date(e.end).getTime() - s.getTime()) / 60000 : DEFAULT_DURATION;
      const duration = Math.max(MIN_DURATION, Math.min(rawEnd > 0 ? rawEnd : DEFAULT_DURATION, 1440 - start));
      return { e, id: `${e.kind}-${e.id}`, start, duration, lane: 0, lanes: 1 };
    })
    .sort((a, b) => a.start - b.start || b.duration - a.duration);

  let cluster: Placed[] = [];
  let clusterEnd = -1;
  const flush = () => {
    const lanes = cluster.reduce((m, p) => Math.max(m, p.lane + 1), 1);
    for (const p of cluster) p.lanes = lanes;
    cluster = [];
  };
  for (const p of items) {
    if (cluster.length > 0 && p.start >= clusterEnd) { flush(); clusterEnd = -1; }
    const taken = new Set(cluster.filter(c => c.start + c.duration > p.start).map(c => c.lane));
    while (taken.has(p.lane)) p.lane += 1;
    cluster.push(p);
    clusterEnd = Math.max(clusterEnd, p.start + p.duration);
  }
  flush();
  return items;
}

interface Props {
  weekStart: Date;
  events: CalendarEvent[];
  onOpen: (e: CalendarEvent) => void;
}

export function CalendarWeekGrid({ weekStart, events, onOpen }: Props) {
  const scroller = useRef<HTMLDivElement>(null);
  const [focusId, setFocusId] = useState<string | null>(null);
  const todayKey = dayKeyOf(new Date());

  const days = useMemo(() => Array.from({ length: 7 }, (_, i) => new Date(weekStart.getFullYear(), weekStart.getMonth(), weekStart.getDate() + i)), [weekStart]);
  const columns = useMemo(() => days.map(d => {
    const k = dayKeyOf(d);
    return layoutDay(events.filter(e => dayKeyOf(new Date(e.start)) === k));
  }), [days, events]);

  // Una sola data e' raggiungibile con Tab (roving tabindex): le frecce fanno il resto.
  const firstId = columns.find(c => c.length > 0)?.[0].id ?? null;
  const tabId = columns.some(c => c.some(p => p.id === focusId)) ? focusId : firstId;

  // All'apertura della settimana si parte dalle 8:00.
  useEffect(() => {
    const el = scroller.current;
    const row = el?.querySelector<HTMLElement>(`[data-hour="${FIRST_VISIBLE_HOUR}"]`);
    const head = el?.querySelector<HTMLElement>('[data-week-head]');
    if (el && row) el.scrollTop = row.offsetTop - (head?.offsetHeight ?? 0);
  }, [weekStart]);

  const focusEvent = (id: string) => {
    setFocusId(id);
    scroller.current?.querySelector<HTMLElement>(`[data-ev="${id}"]`)?.focus();
  };

  const onKey = (ev: KeyboardEvent<HTMLElement>, col: number, idx: number) => {
    const here = columns[col][idx];
    if (ev.key === 'ArrowDown' || ev.key === 'ArrowUp') {
      const next = columns[col][idx + (ev.key === 'ArrowDown' ? 1 : -1)];
      if (next) { ev.preventDefault(); focusEvent(next.id); }
    } else if (ev.key === 'ArrowRight' || ev.key === 'ArrowLeft') {
      const step = ev.key === 'ArrowRight' ? 1 : -1;
      for (let c = col + step; c >= 0 && c < 7; c += step) {
        if (columns[c].length === 0) continue;
        const nearest = columns[c].reduce((best, p) => (Math.abs(p.start - here.start) < Math.abs(best.start - here.start) ? p : best));
        ev.preventDefault();
        focusEvent(nearest.id);
        break;
      }
    } else if (ev.key === 'Home' || ev.key === 'End') {
      const list = columns[col];
      ev.preventDefault();
      focusEvent(list[ev.key === 'Home' ? 0 : list.length - 1].id);
    }
  };

  return (
    <div>
      <p className="mb-2 text-caption text-ink-muted-strong">
        Usa Tab per entrare nella settimana, poi le frecce: su e giù tra le date del giorno, destra e sinistra tra i giorni.
      </p>
      <div ref={scroller} role="region" aria-label="Calendario della settimana" className="week-scroller rounded-lg border border-line bg-surface">
        <div className="week-grid">
          <div data-week-head className="week-head">
            <div className="week-corner" />
            {days.map(d => {
              const k = dayKeyOf(d);
              return (
                <div key={k} className={cn('week-day-head', k === todayKey && 'font-semibold text-accent-text')}>
                  <span className="text-caption uppercase text-ink-muted-strong">{d.toLocaleDateString('it-IT', { weekday: 'short' })}</span>{' '}
                  <time dateTime={k} className={cn('inline-flex size-6 items-center justify-center rounded-full tabular-nums', k === todayKey ? 'bg-accent text-accent-ink' : 'text-ink')}>
                    {d.getDate()}{k === todayKey && <span className="sr-only"> (oggi)</span>}
                  </time>
                </div>
              );
            })}
          </div>

          <div className="week-body">
            <div className="week-hours" aria-hidden="true">
              {HOURS.map(h => <div key={h} data-hour={h} className="week-hour-label">{h === 0 ? '' : `${pad(h)}:00`}</div>)}
            </div>
            {days.map((d, c) => {
              const k = dayKeyOf(d);
              return (
                <section key={k} aria-label={`${longDay(d)}${k === todayKey ? ' (oggi)' : ''}, ${columns[c].length} ${columns[c].length === 1 ? 'data' : 'date'}`}
                  className={cn('week-col', k === todayKey && 'bg-accent-soft/30')}>
                  <ul>
                    {columns[c].map((p, i) => {
                      const isRep = p.e.kind === 'replica';
                      const s = new Date(p.e.start);
                      return (
                        <li key={p.id} className="week-event-slot" style={{ '--start': p.start, '--dur': p.duration, '--lane': p.lane, '--lanes': p.lanes } as CSSProperties}>
                          <button
                            type="button" data-ev={p.id} tabIndex={p.id === tabId ? 0 : -1}
                            onClick={() => onOpen(p.e)} onFocus={() => setFocusId(p.id)} onKeyDown={ev => onKey(ev, c, i)}
                            aria-label={`${isRep ? p.e.replicaStatus ?? 'Data' : 'Attività'}, ${longDay(s)} ${timeOf(s)}, ${p.e.kind === 'activity' ? `Attività: ${p.e.title}` : p.e.title} · ${p.e.organizationName}`}
                            className={cn(
                              'flex size-full flex-col items-start gap-0 overflow-hidden rounded-sm border px-1.5 py-0.5 text-left text-caption',
                              isRep ? 'border-line-strong bg-accent-soft text-accent-text' : 'border-dashed border-line-strong bg-surface text-ink-muted-strong',
                              p.e.replicaStatus === 'Annullata' && 'bg-surface text-ink-muted-strong line-through',
                            )}
                          >
                            <span className="flex items-center gap-1 tabular-nums">
                              {isRep ? <CalendarDays aria-hidden="true" className="size-3 shrink-0" /> : <ListChecks aria-hidden="true" className="size-3 shrink-0" />}
                              {timeOf(s)}
                            </span>
                            <span className="w-full truncate font-medium">{p.e.organizationName}</span>
                            {p.duration >= 60 && <span className="w-full truncate">{p.e.title}</span>}
                          </button>
                        </li>
                      );
                    })}
                  </ul>
                </section>
              );
            })}
          </div>
        </div>
      </div>
    </div>
  );
}

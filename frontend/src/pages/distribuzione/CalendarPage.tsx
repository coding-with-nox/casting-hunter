import { useState } from 'react';
import { CalendarDays, ChevronLeft, ChevronRight, Download, ListChecks, Upload } from 'lucide-react';
import { crmApi } from '../../api/crmApi';
import type { CalendarEvent, EngagementStatusKey } from '../../api/crmTypes';
import { IcsImportDialog } from '../../components/crm/EngagementsTab';
import { EngagementStatusBadge } from '../../components/crm/EngagementsTab';
import { CalendarWeekGrid } from '../../components/crm/CalendarWeekGrid';
import { PageContainer } from '../../components/shell/PageContainer';
import { PageHeader } from '../../components/shell/PageHeader';
import { Alert } from '../../components/ui/Alert';
import { Button } from '../../components/ui/Button';
import { Dialog } from '../../components/ui/Dialog';
import { EmptyState } from '../../components/ui/EmptyState';
import { Field } from '../../components/ui/Field';
import { IconButton } from '../../components/ui/IconButton';
import { Select } from '../../components/ui/Select';
import { LoadingRegion, Skeleton } from '../../components/ui/Skeleton';
import { Switch } from '../../components/ui/Switch';
import { Tabs } from '../../components/ui/Tabs';
import { Tag } from '../../components/ui/Tag';
import { useToast } from '../../components/ui/toast-context';
import { useCrm } from '../../context/crm-context';
import { useProject } from '../../context/project-context';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { cn } from '../../lib/cn';
import { ENGAGEMENT_STATUSES } from '../../lib/crm-engagement';
import { errorMessage } from '../../lib/crm-errors';
import { isOpenStage } from '../../lib/crm-stages';

type View = 'mese' | 'settimana' | 'lista';
const DAY_NAMES = ['lun', 'mar', 'mer', 'gio', 'ven', 'sab', 'dom'];
const pad = (n: number) => String(n).padStart(2, '0');
const dayKey = (d: Date) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
const timeOf = (iso: string) => new Date(iso).toLocaleTimeString('it-IT', { hour: '2-digit', minute: '2-digit' });
const monthLabel = (d: Date) => d.toLocaleDateString('it-IT', { month: 'long', year: 'numeric' });
const mondayOf = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate() - ((d.getDay() + 6) % 7));
const weekLabel = (start: Date) => {
  const end = new Date(start.getFullYear(), start.getMonth(), start.getDate() + 6);
  const sameMonth = start.getMonth() === end.getMonth();
  const a = start.toLocaleDateString('it-IT', sameMonth ? { day: 'numeric' } : { day: 'numeric', month: 'short' });
  return `${a} – ${end.toLocaleDateString('it-IT', { day: 'numeric', month: 'long', year: 'numeric' })}`;
};
const dayLabel = (key: string) => new Date(`${key}T12:00:00`).toLocaleDateString('it-IT', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' });

/** Giorni visualizzati: dal lunedi' della settimana del 1 al giorno finale della griglia (multipli di 7). */
function gridDays(month: Date): Date[] {
  const first = new Date(month.getFullYear(), month.getMonth(), 1);
  const offset = (first.getDay() + 6) % 7;
  const start = new Date(first.getFullYear(), first.getMonth(), 1 - offset);
  const last = new Date(month.getFullYear(), month.getMonth() + 1, 0);
  const total = Math.ceil((offset + last.getDate()) / 7) * 7;
  return Array.from({ length: total }, (_, i) => new Date(start.getFullYear(), start.getMonth(), start.getDate() + i));
}

function eventName(e: CalendarEvent): string {
  const base = e.kind === 'activity' ? `Attività: ${e.title}` : e.title;
  return `${base} · ${e.organizationName}`;
}

function EventButton({ e, onOpen }: { e: CalendarEvent; onOpen: (e: CalendarEvent) => void }) {
  const isRep = e.kind === 'replica';
  return (
    <button
      type="button" onClick={() => onOpen(e)}
      aria-label={`${isRep ? e.replicaStatus ?? 'Data' : 'Attività'}, ${new Date(e.start).toLocaleString('it-IT', { dateStyle: 'long', timeStyle: 'short' })}, ${eventName(e)}`}
      className={cn(
        'flex w-full items-center gap-1 truncate rounded-sm border px-1.5 py-0.5 text-left text-caption',
        isRep ? 'border-line-strong bg-accent-soft text-accent-text' : 'border-dashed border-line-strong bg-surface text-ink-muted-strong',
        e.replicaStatus === 'Annullata' && 'bg-surface text-ink-muted-strong',
      )}
    >
      {isRep ? <CalendarDays aria-hidden="true" className="size-3 shrink-0" /> : <ListChecks aria-hidden="true" className="size-3 shrink-0" />}
      <span className="tabular-nums">{timeOf(e.start)}</span>
      <span className="truncate">{e.organizationName}</span>
    </button>
  );
}

function ImportDialog({ onClose, onDone }: { onClose: () => void; onDone: () => void }) {
  const { projectCampaignIds } = useCrm();
  const opps = useCrmQuery(() => crmApi.getOpportunities(), 'opps-for-ics');
  const [oppId, setOppId] = useState('');
  const [step, setStep] = useState<'pick' | 'file'>('pick');
  const list = (opps.data ?? []).filter(o => isOpenStage(o.stage) || o.stage === 'Confermato').filter(o => !projectCampaignIds || projectCampaignIds.includes(o.campaignId));
  const chosen = oppId || list[0]?.id || '';

  if (step === 'file' && chosen) return <IcsImportDialog opportunityId={chosen} onClose={onClose} onImported={onDone} />;
  return (
    <Dialog
      open onOpenChange={o => { if (!o) onClose(); }} title="Importa calendario (.ics)"
      description="Scegli la trattativa a cui collegare le date importate."
      footer={<><Button variant="secondary" onClick={onClose}>Annulla</Button><Button variant="primary" disabled={!chosen} onClick={() => setStep('file')}>Avanti</Button></>}
    >
      {opps.error && !opps.data ? <Alert tone="danger" title="Non riesco a caricare le trattative" action={{ label: 'Riprova', onClick: opps.reload }}>{opps.error}</Alert>
        : !opps.data ? <LoadingRegion label="Caricamento trattative…"><Skeleton height="2.5rem" /></LoadingRegion>
        : list.length === 0 ? <EmptyState variant="compact" icon={CalendarDays} title="Nessuna trattativa disponibile" description="Le date si collegano a una trattativa: creane una dalla pipeline." />
        : (
          <Field label="Trattativa" required>
            <Select value={chosen} onChange={e => setOppId(e.target.value)}
              options={list.map(o => ({ value: o.id, label: `${o.organizationName} · ${o.campaignName}` }))} />
          </Field>
        )}
    </Dialog>
  );
}

export function CalendarPage() {
  const { projectCampaignIds, campaigns, version, invalidate, openOpportunity } = useCrm();
  const { project, projectId } = useProject();
  const { toast } = useToast();
  const [view, setView] = useState<View>(() => {
    try { const v = localStorage.getItem('cr.calendar.view'); if (v === 'mese' || v === 'settimana' || v === 'lista') return v; } catch { /* ignora */ }
    return 'mese';
  });
  const [month, setMonth] = useState(() => { const n = new Date(); return new Date(n.getFullYear(), n.getMonth(), 1); });
  const [weekStart, setWeekStart] = useState(() => mondayOf(new Date()));
  const [statuses, setStatuses] = useState<EngagementStatusKey[]>(['Ipotesi', 'Opzionata', 'Confermata', 'Svolta']);
  const [showActivities, setShowActivities] = useState(false);
  const [importing, setImporting] = useState(false);
  const [exporting, setExporting] = useState(false);
  const [selectedDay, setSelectedDay] = useState<string | null>(null);

  const days = gridDays(month);
  const isWeek = view === 'settimana';
  const rangeStart = isWeek ? weekStart : days[0];
  const rangeEndDay = isWeek ? new Date(weekStart.getFullYear(), weekStart.getMonth(), weekStart.getDate() + 6) : days[days.length - 1];
  const from = rangeStart.toISOString();
  const to = new Date(rangeEndDay.getFullYear(), rangeEndDay.getMonth(), rangeEndDay.getDate() + 1).toISOString();
  const q = useCrmQuery(() => crmApi.getCalendar({ from, to, activities: showActivities }), `cal:${from}:${showActivities}:${version}`);

  const campaignIdByName = (name: string) => campaigns.find(c => c.name === name)?.id;
  const events = (q.data ?? []).filter(e =>
    (!projectCampaignIds || projectCampaignIds.includes(campaignIdByName(e.campaignName) ?? ''))
    && (e.kind === 'activity' || (e.replicaStatus !== null && statuses.includes(e.replicaStatus))));
  const byDay = new Map<string, CalendarEvent[]>();
  for (const e of events) {
    const k = dayKey(new Date(e.start));
    byDay.set(k, [...(byDay.get(k) ?? []), e]);
  }
  const replicaCount = events.filter(e => e.kind === 'replica').length;
  const todayKey = dayKey(new Date());
  const open = (e: CalendarEvent) => openOpportunity(e.opportunityId, e.kind === 'replica' ? 'date' : 'attivita');
  const title = projectId === 'tutti' ? 'Calendario · Tutti i progetti' : `Calendario · ${project.name}`;
  const changeView = (v: string) => { setView(v as View); try { localStorage.setItem('cr.calendar.view', v); } catch { /* ignora */ } };
  const shift = (delta: number) => {
    if (isWeek) setWeekStart(new Date(weekStart.getFullYear(), weekStart.getMonth(), weekStart.getDate() + delta * 7));
    else setMonth(new Date(month.getFullYear(), month.getMonth() + delta, 1));
    setSelectedDay(null);
  };
  const goToday = () => { const n = new Date(); setMonth(new Date(n.getFullYear(), n.getMonth(), 1)); setWeekStart(mondayOf(n)); setSelectedDay(null); };
  const periodLabel = isWeek ? weekLabel(weekStart) : monthLabel(month);
  const toggle = (s: EngagementStatusKey) => setStatuses(cur => cur.includes(s) ? cur.filter(x => x !== s) : [...cur, s]);

  const exportFeed = async () => {
    setExporting(true);
    try { await crmApi.downloadCalendarIcs(); toast({ tone: 'ok', title: 'Calendario esportato', description: 'File .ics scaricato.' }); }
    catch (e) { toast({ tone: 'danger', title: 'Esportazione non riuscita', description: errorMessage(e) }); }
    setExporting(false);
  };

  const dayEvents = selectedDay ? byDay.get(selectedDay) ?? [] : [];
  const sortedDays = [...byDay.keys()].filter(k => k >= dayKey(days[0])).sort().filter(k => new Date(`${k}T12:00:00`).getMonth() === month.getMonth());

  return (
    <PageContainer>
      <PageHeader
        title={title}
        meta={q.loading && !q.data ? undefined : `${replicaCount} ${replicaCount === 1 ? 'data' : 'date'} ${isWeek ? 'nella settimana' : `in ${monthLabel(month)}`}`}
        actions={
          <div className="flex flex-wrap gap-2">
            <Button variant="secondary" leadingIcon={Upload} onClick={() => setImporting(true)}>Importa .ics</Button>
            <Button variant="secondary" leadingIcon={Download} loading={exporting} onClick={() => { void exportFeed(); }}>Esporta .ics</Button>
          </div>
        }
      />

      <div className="mb-4 flex flex-wrap items-center gap-x-4 gap-y-2">
        <div className="flex items-center gap-1">
          <IconButton label={isWeek ? 'Settimana precedente' : 'Mese precedente'} icon={ChevronLeft} onClick={() => shift(-1)} />
          <Button variant="secondary" size="sm" onClick={goToday}>Oggi</Button>
          <IconButton label={isWeek ? 'Settimana successiva' : 'Mese successivo'} icon={ChevronRight} onClick={() => shift(1)} />
          <h2 aria-live="polite" className="ml-2 font-display text-h3 capitalize text-ink">{periodLabel}</h2>
        </div>
        <Tabs value={view} onValueChange={changeView} variant="segmented" size="sm" aria-label="Vista del calendario"
          items={[{ value: 'mese', label: 'Mese' }, { value: 'settimana', label: 'Settimana' }, { value: 'lista', label: 'Lista' }]} />
        <Switch checked={showActivities} onCheckedChange={setShowActivities} label="Mostra attività da fare" />
      </div>
      <div role="group" aria-label="Stato della data" className="mb-4 flex flex-wrap gap-2">
        {ENGAGEMENT_STATUSES.map(s => <Tag key={s} selected={statuses.includes(s)} onToggle={() => toggle(s)}>{s}</Tag>)}
      </div>

      {q.error && !q.data ? (
        <Alert tone="danger" title="Non riesco a caricare il calendario" action={{ label: 'Riprova', onClick: q.reload }}>{q.error}</Alert>
      ) : q.loading && !q.data ? (
        <LoadingRegion label="Caricamento del calendario…"><Skeleton height="24rem" /></LoadingRegion>
      ) : (q.data?.length ?? 0) === 0 && !showActivities ? (
        <EmptyState
          variant="page" icon={CalendarDays} title={isWeek ? 'Nessuna data in questa settimana' : `Nessuna data a ${monthLabel(month)}`}
          description="Registra le date opzionate e confermate dalla scheda di una trattativa (tab Date), oppure importale da un file .ics."
          primaryAction={{ label: 'Importa .ics', onClick: () => setImporting(true) }}
          secondaryAction={{ label: 'Vai alla pipeline', to: '/distribuzione/pipeline' }}
        />
      ) : isWeek ? (
        <CalendarWeekGrid weekStart={weekStart} events={events} onOpen={open} />
      ) : view === 'mese' ? (
        <>
          <div role="region" aria-label={`Calendario ${monthLabel(month)}`} tabIndex={0} className="overflow-x-auto rounded-lg border border-line bg-surface">
            <table className="w-full min-w-[40rem] table-fixed border-collapse">
              <caption className="sr-only">Calendario {monthLabel(month)}</caption>
              <thead>
                <tr className="border-b border-line">
                  {DAY_NAMES.map(d => <th key={d} scope="col" className="p-2 text-left text-caption font-medium uppercase text-ink-muted-strong">{d}</th>)}
                </tr>
              </thead>
              <tbody>
                {Array.from({ length: days.length / 7 }, (_, w) => (
                  <tr key={w} className="border-b border-line last:border-0">
                    {days.slice(w * 7, w * 7 + 7).map(d => {
                      const k = dayKey(d);
                      const list = byDay.get(k) ?? [];
                      const inMonth = d.getMonth() === month.getMonth();
                      return (
                        <td key={k} className={cn('h-24 min-h-24 border-r border-line p-1 align-top last:border-r-0', !inMonth && 'bg-sunken')}>
                          <time dateTime={k} className={cn('mb-1 inline-flex size-6 items-center justify-center rounded-full text-caption tabular-nums', k === todayKey ? 'bg-accent text-accent-ink font-semibold' : inMonth ? 'text-ink' : 'text-ink-muted-strong')}>
                            {d.getDate()}{k === todayKey && <span className="sr-only"> (oggi)</span>}
                          </time>
                          <ul className="flex flex-col gap-0.5">
                            {list.slice(0, 2).map(e => <li key={`${e.kind}-${e.id}`}><EventButton e={e} onOpen={open} /></li>)}
                            {list.length > 2 && (
                              <li><Button variant="ghost" size="sm" className="h-6 px-1 text-caption" onClick={() => setSelectedDay(k)}>+{list.length - 2} altre</Button></li>
                            )}
                          </ul>
                        </td>
                      );
                    })}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {selectedDay && (
            <section aria-labelledby="day-panel" className="mt-4 rounded-lg border border-line bg-surface p-4">
              <h3 id="day-panel" className="mb-2 font-display text-h3 capitalize text-ink">{dayLabel(selectedDay)}</h3>
              <ul className="flex flex-col gap-1.5">{dayEvents.map(e => <li key={`${e.kind}-${e.id}`}><EventButton e={e} onOpen={open} /></li>)}</ul>
            </section>
          )}
        </>
      ) : sortedDays.length === 0 ? (
        <EmptyState variant="inline" live icon={CalendarDays} title={`Nessuna data a ${monthLabel(month)}`} description="Prova un altro mese o cambia i filtri di stato." />
      ) : (
        <div className="flex flex-col gap-4">
          {sortedDays.map(k => (
            <section key={k} aria-labelledby={`d-${k}`} className="rounded-lg border border-line bg-surface">
              <h3 id={`d-${k}`} className="border-b border-line px-4 py-2 font-display text-body-lg capitalize text-ink">{dayLabel(k)}</h3>
              <ul className="divide-y divide-line">
                {(byDay.get(k) ?? []).map(e => (
                  <li key={`${e.kind}-${e.id}`} className="flex flex-wrap items-center gap-2 p-3">
                    <time dateTime={e.start} className="w-12 shrink-0 tabular-nums text-ink">{timeOf(e.start)}</time>
                    <div className="min-w-0 flex-1">
                      <button type="button" onClick={() => open(e)} className="rounded-sm text-left font-medium text-ink hover:underline">
                        {e.kind === 'activity' ? `Attività: ${e.title}` : e.organizationName}
                      </button>
                      <p className="text-caption text-ink-muted">{[e.kind === 'replica' ? e.title : e.organizationName, e.location, e.campaignName].filter(Boolean).join(' · ')}</p>
                    </div>
                    {e.replicaStatus && <EngagementStatusBadge status={e.replicaStatus} />}
                  </li>
                ))}
              </ul>
            </section>
          ))}
        </div>
      )}

      {importing && <ImportDialog onClose={() => setImporting(false)} onDone={() => { invalidate(); toast({ tone: 'ok', title: 'Date importate' }); }} />}
    </PageContainer>
  );
}

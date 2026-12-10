import { useRef, useState } from 'react';
import { CalendarCheck, CalendarClock, CalendarDays, CalendarX, CircleCheckBig, ClipboardList, Download, MoreHorizontal, Pencil, Plus, Trash2, Upload } from 'lucide-react';
import * as DropdownMenu from '@radix-ui/react-dropdown-menu';
import { crmApi } from '../../api/crmApi';
import type { Engagement, EngagementStatusKey, IcsImportResult, Replica } from '../../api/crmTypes';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { errorMessage } from '../../lib/crm-errors';
import { ENGAGEMENT_STATUSES, isoToLocalInput, localInputToIso } from '../../lib/crm-engagement';
import { formatCurrency, formatDateTime } from '../../lib/crm-format';
import { Alert } from '../ui/Alert';
import { Badge } from '../ui/Badge';
import type { Tone } from '../ui/badge-styles';
import { Button } from '../ui/Button';
import { Card, CardHeader, CardTitle } from '../ui/Card';
import { ConfirmDialog, Dialog } from '../ui/Dialog';
import { EmptyState } from '../ui/EmptyState';
import { Field } from '../ui/Field';
import { IconButton } from '../ui/IconButton';
import { Input } from '../ui/Input';
import { menuContent, menuItem } from '../ui/menu-styles';
import { Select } from '../ui/Select';
import { Textarea } from '../ui/Textarea';
import { useToast } from '../ui/toast-context';
import { CardSkeleton } from './CardSkeleton';
import { FormErrorSummary, RequiredLegend } from './form-utils';
import { ReplicaDrawer } from './ReplicaDrawer';

const VISUAL: Record<EngagementStatusKey, { tone: Tone; variant: 'soft' | 'outline'; icon: typeof CalendarCheck }> = {
  Ipotesi: { tone: 'neutral', variant: 'outline', icon: CalendarDays },
  Opzionata: { tone: 'gold', variant: 'soft', icon: CalendarClock },
  Confermata: { tone: 'ok', variant: 'soft', icon: CalendarCheck },
  Svolta: { tone: 'info', variant: 'soft', icon: CircleCheckBig },
  Annullata: { tone: 'neutral', variant: 'outline', icon: CalendarX },
};

/** Stato sempre con icona + testo (mai solo colore). */
export function EngagementStatusBadge({ status }: { status: EngagementStatusKey }) {
  const v = VISUAL[status];
  return <Badge tone={v.tone} variant={v.variant} icon={v.icon}>{status}</Badge>;
}


function EngagementFormDialog({ opportunityId, engagement, onClose, onSaved }: {
  opportunityId: string; engagement?: Engagement; onClose: () => void; onSaved: () => void;
}) {
  const [title, setTitle] = useState(engagement?.title ?? '');
  const [venue, setVenue] = useState(engagement?.venue ?? '');
  const [status, setStatus] = useState<EngagementStatusKey>(engagement?.status ?? 'Ipotesi');
  const [notes, setNotes] = useState(engagement?.notes ?? '');
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [serverError, setServerError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const submit = async () => {
    if (title.trim() === '') { setErrors({ title: 'Indica un titolo.' }); return; }
    setErrors({});
    setLoading(true);
    setServerError(null);
    const req = { title: title.trim(), venue: venue.trim() || null, status, notes: notes.trim() || null };
    try {
      if (engagement) await crmApi.updateEngagement(engagement.id, req); else await crmApi.createEngagement(opportunityId, req);
      onSaved();
    } catch (e) { setServerError(errorMessage(e, 'Salvataggio non riuscito')); setLoading(false); }
  };
  return (
    <Dialog
      open nested dismissible={!loading} onOpenChange={o => { if (!o) onClose(); }} title={engagement ? 'Modifica ingaggio' : 'Nuovo ingaggio'}
      description="Un ingaggio raggruppa le date (repliche) concordate con l'organizzazione."
      footer={<><Button variant="secondary" onClick={onClose} disabled={loading}>Annulla</Button><Button type="submit" form="eng-form" variant="primary" loading={loading}>Salva</Button></>}
    >
      <form id="eng-form" noValidate className="flex flex-col gap-4" onSubmit={e => { e.preventDefault(); void submit(); }}>
        <RequiredLegend />
        <FormErrorSummary errors={errors} labels={{ title: 'Titolo' }} />
        {serverError && <Alert tone="danger">{serverError}</Alert>}
        <Field label="Titolo" required error={errors.title}><Input name="title" value={title} onChange={e => setTitle(e.target.value)} maxLength={200} disabled={loading} /></Field>
        <Field label="Luogo"><Input value={venue} onChange={e => setVenue(e.target.value)} maxLength={200} disabled={loading} /></Field>
        <Field label="Stato"><Select value={status} onChange={e => setStatus(e.target.value as EngagementStatusKey)} options={ENGAGEMENT_STATUSES.map(s => ({ value: s, label: s }))} disabled={loading} /></Field>
        <Field label="Note"><Textarea value={notes} onChange={e => setNotes(e.target.value)} maxLength={2000} disabled={loading} /></Field>
      </form>
    </Dialog>
  );
}

function ReplicaFormDialog({ engagement, replica, onClose, onSaved }: {
  engagement: Engagement; replica?: Replica; onClose: () => void; onSaved: () => void;
}) {
  const [startsAt, setStartsAt] = useState(isoToLocalInput(replica?.startsAt));
  const [endsAt, setEndsAt] = useState(isoToLocalInput(replica?.endsAt));
  const [location, setLocation] = useState(replica?.location ?? engagement.venue ?? '');
  const [status, setStatus] = useState<EngagementStatusKey>(replica?.status ?? engagement.status);
  const [notes, setNotes] = useState(replica?.notes ?? '');
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [serverError, setServerError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const submit = async () => {
    const errs: Record<string, string> = {};
    if (!startsAt) errs.startsAt = 'Indica data e ora di inizio.';
    if (startsAt && endsAt && endsAt < startsAt) errs.endsAt = 'La fine non può precedere l\'inizio.';
    if (Object.keys(errs).length) { setErrors(errs); return; }
    setErrors({});
    setLoading(true);
    setServerError(null);
    const req = { startsAt: localInputToIso(startsAt)!, endsAt: localInputToIso(endsAt), location: location.trim() || null, notes: notes.trim() || null, status };
    try {
      if (replica) await crmApi.updateReplica(engagement.id, replica.id, req); else await crmApi.createReplica(engagement.id, req);
      onSaved();
    } catch (e) { setServerError(errorMessage(e, 'Salvataggio non riuscito')); setLoading(false); }
  };
  return (
    <Dialog
      open nested dismissible={!loading} onOpenChange={o => { if (!o) onClose(); }} title={replica ? 'Modifica data' : 'Nuova data'} description={engagement.title}
      footer={<><Button variant="secondary" onClick={onClose} disabled={loading}>Annulla</Button><Button type="submit" form="rep-form" variant="primary" loading={loading}>Salva</Button></>}
    >
      <form id="rep-form" noValidate className="flex flex-col gap-4" onSubmit={e => { e.preventDefault(); void submit(); }}>
        <RequiredLegend />
        <FormErrorSummary errors={errors} labels={{ startsAt: 'Inizio', endsAt: 'Fine' }} />
        {serverError && <Alert tone="danger">{serverError}</Alert>}
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <Field label="Inizio" required error={errors.startsAt}><Input name="startsAt" type="datetime-local" value={startsAt} onChange={e => setStartsAt(e.target.value)} disabled={loading} /></Field>
          <Field label="Fine" error={errors.endsAt}><Input name="endsAt" type="datetime-local" value={endsAt} onChange={e => setEndsAt(e.target.value)} disabled={loading} /></Field>
        </div>
        <Field label="Luogo"><Input value={location} onChange={e => setLocation(e.target.value)} maxLength={200} disabled={loading} /></Field>
        <Field label="Stato"><Select value={status} onChange={e => setStatus(e.target.value as EngagementStatusKey)} options={ENGAGEMENT_STATUSES.map(s => ({ value: s, label: s }))} disabled={loading} /></Field>
        <Field label="Note"><Textarea value={notes} onChange={e => setNotes(e.target.value)} maxLength={2000} disabled={loading} /></Field>
      </form>
    </Dialog>
  );
}

/** Import di un file .ics: le date finiscono in un ingaggio della trattativa (dedup sul server). */
export function IcsImportDialog({ opportunityId, nested, onClose, onImported }: {
  opportunityId: string; nested?: boolean; onClose: () => void; onImported: (r: IcsImportResult) => void;
}) {
  const [file, setFile] = useState<File | null>(null);
  const [title, setTitle] = useState('');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useState<IcsImportResult | null>(null);
  const inputRef = useRef<HTMLInputElement>(null);

  const submit = async () => {
    if (!file) { setError('Scegli un file .ics.'); return; }
    if (file.size > 2 * 1024 * 1024) { setError('Il file supera i 2 MB.'); return; }
    setLoading(true);
    setError(null);
    try {
      const r = await crmApi.importIcs(file, { opportunityId, title: title.trim() || undefined });
      setResult(r);
      onImported(r);
    } catch (e) { setError(errorMessage(e, 'Importazione non riuscita')); }
    setLoading(false);
  };

  return (
    <Dialog
      open nested={nested} dismissible={!loading} onOpenChange={o => { if (!o) onClose(); }} title="Importa da calendario (.ics)"
      description="Le date vengono lette dal file e aggiunte come repliche. Quelle già presenti sono riconosciute e non duplicate."
      footer={result
        ? <Button variant="primary" onClick={onClose}>Chiudi</Button>
        : <><Button variant="secondary" onClick={onClose} disabled={loading}>Annulla</Button><Button variant="primary" leadingIcon={Upload} loading={loading} onClick={() => { void submit(); }}>Importa</Button></>}
    >
      <div className="flex flex-col gap-4">
        {error && <Alert tone="danger">{error}</Alert>}
        {result ? (
          <div role="status" className="flex flex-col gap-2">
            <Alert tone="ok" title={`${result.imported} date importate`}>
              {result.duplicates} già presenti · {result.skipped} saltate{result.recurring > 0 ? ` · ${result.recurring} ricorrenti (importata solo la prima occorrenza)` : ''}.
            </Alert>
            {result.warnings.length > 0 && (
              <Alert tone="warn" title="Avvisi">
                <ul className="list-disc pl-5">{result.warnings.map((w, i) => <li key={i}>{w}</li>)}</ul>
              </Alert>
            )}
          </div>
        ) : (
          <>
            <Field label="File .ics" required hint="Massimo 2 MB. Sono ignorati gli eventi senza data.">
              <input
                ref={inputRef} type="file" accept=".ics,text/calendar" disabled={loading}
                onChange={e => { setFile(e.target.files?.[0] ?? null); setError(null); }}
                className="block w-full text-body text-ink file:mr-3 file:h-9 file:rounded-md file:border file:border-line-strong file:bg-surface file:px-3 file:text-body file:text-ink"
              />
            </Field>
            <Field label="Titolo dell'ingaggio" hint="Facoltativo. Senza titolo si usa «Date importate da calendario».">
              <Input value={title} onChange={e => setTitle(e.target.value)} maxLength={200} disabled={loading} />
            </Field>
          </>
        )}
      </div>
    </Dialog>
  );
}

export function EngagementsTab({ opportunityId, onChanged }: { opportunityId: string; onChanged: () => void }) {
  const q = useCrmQuery(() => crmApi.getEngagements(opportunityId), `engagements:${opportunityId}`);
  const { toast } = useToast();
  const [dialog, setDialog] = useState<
    | { kind: 'eng'; engagement?: Engagement }
    | { kind: 'rep'; engagement: Engagement; replica?: Replica }
    | { kind: 'actuals'; engagement: Engagement; replica: Replica }
    | { kind: 'ics' } | null>(null);
  const [del, setDel] = useState<{ engagement: Engagement; replica?: Replica } | null>(null);

  const done = (msg: string) => { setDialog(null); toast({ tone: 'ok', title: msg }); q.reload(); onChanged(); };
  const exportIcs = async (e: Engagement, r: Replica) => {
    try { await crmApi.downloadReplicaIcs(e.id, r.id); toast({ tone: 'ok', title: 'File .ics scaricato' }); }
    catch (err) { toast({ tone: 'danger', title: 'Esportazione non riuscita', description: errorMessage(err) }); }
  };

  const list = q.data ?? [];
  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap justify-end gap-2">
        <Button variant="secondary" leadingIcon={Upload} onClick={() => setDialog({ kind: 'ics' })}>Importa .ics</Button>
        <Button variant="primary" leadingIcon={Plus} onClick={() => setDialog({ kind: 'eng' })}>Nuovo ingaggio</Button>
      </div>
      {q.error && !q.data ? (
        <Alert tone="danger" title="Non riesco a caricare le date" action={{ label: 'Riprova', onClick: q.reload }}>{q.error}</Alert>
      ) : q.loading && !q.data ? (
        <div role="status" aria-label="Caricamento delle date" className="flex flex-col gap-2"><CardSkeleton /><CardSkeleton /></div>
      ) : list.length === 0 ? (
        <EmptyState variant="compact" icon={CalendarDays} title="Nessuna data" description="Registra le date opzionate o confermate delle repliche, oppure importale da un file .ics." primaryAction={{ label: 'Nuovo ingaggio', onClick: () => setDialog({ kind: 'eng' }) }} secondaryAction={{ label: 'Importa .ics', onClick: () => setDialog({ kind: 'ics' }) }} />
      ) : (
        <ul className="flex flex-col gap-3">
          {list.map(e => (
            <Card as="li" key={e.id} aria-labelledby={`eng-${e.id}`}>
              <CardHeader>
                <div className="min-w-0">
                  <div className="flex flex-wrap items-center gap-2">
                    <CardTitle id={`eng-${e.id}`} as="h3">{e.title}</CardTitle>
                    <EngagementStatusBadge status={e.status} />
                  </div>
                  {e.venue && <p className="text-caption text-ink-muted">{e.venue}</p>}
                </div>
                <div className="flex shrink-0 items-center gap-1">
                  <Button variant="ghost" size="sm" leadingIcon={Plus} aria-label={`Aggiungi una data a ${e.title}`} onClick={() => setDialog({ kind: 'rep', engagement: e })}>Data</Button>
                  <DropdownMenu.Root>
                    <DropdownMenu.Trigger asChild><IconButton label={`Altre azioni per ${e.title}`} icon={MoreHorizontal} size="sm" /></DropdownMenu.Trigger>
                    <DropdownMenu.Portal>
                      <DropdownMenu.Content align="end" className={menuContent}>
                        <DropdownMenu.Item className={menuItem} onSelect={() => setDialog({ kind: 'eng', engagement: e })}>Modifica ingaggio</DropdownMenu.Item>
                        <DropdownMenu.Item className={menuItem} onSelect={() => setDel({ engagement: e })}>Elimina ingaggio</DropdownMenu.Item>
                      </DropdownMenu.Content>
                    </DropdownMenu.Portal>
                  </DropdownMenu.Root>
                </div>
              </CardHeader>
              {e.notes && <p className="mb-2 text-body text-ink-muted-strong">{e.notes}</p>}
              {e.replicas.length === 0 ? (
                <p className="text-body text-ink-muted">Nessuna data in questo ingaggio.</p>
              ) : (
                <ul className="divide-y divide-line rounded-md border border-line">
                  {e.replicas.map(r => (
                    <li key={r.id} className="flex flex-wrap items-center gap-2 p-2.5">
                      <div className="min-w-0 flex-1">
                        <p className="flex flex-wrap items-center gap-2 text-body font-medium text-ink">
                          <time dateTime={r.startsAt} className="tabular-nums">{formatDateTime(r.startsAt)}</time>
                          <EngagementStatusBadge status={r.status} />
                        </p>
                        {(r.location || r.notes) && <p className="text-caption text-ink-muted">{[r.location, r.notes].filter(Boolean).join(' · ')}</p>}
                        {r.status === 'Svolta' && (
                          <p className="text-caption text-ink-muted-strong">
                            {r.attendance === null && r.revenue === null
                              ? 'Consuntivo da registrare'
                              : [r.attendance !== null ? `${r.attendance} spettatori` : null, r.revenue !== null ? `incasso ${formatCurrency(r.revenue)}` : null].filter(Boolean).join(' · ')}
                          </p>
                        )}
                      </div>
                      <div className="flex items-center gap-1">
                        <IconButton label={`Dettagli e consuntivo: ${formatDateTime(r.startsAt) ?? 'data'}`} icon={ClipboardList} size="sm" onClick={() => setDialog({ kind: 'actuals', engagement: e, replica: r })} />
                        <IconButton label={`Esporta .ics: ${formatDateTime(r.startsAt) ?? 'data'}`} icon={Download} size="sm" onClick={() => { void exportIcs(e, r); }} />
                        <IconButton label={`Modifica la data ${formatDateTime(r.startsAt) ?? ''}`} icon={Pencil} size="sm" onClick={() => setDialog({ kind: 'rep', engagement: e, replica: r })} />
                        <IconButton label={`Elimina la data ${formatDateTime(r.startsAt) ?? ''}`} icon={Trash2} size="sm" variant="danger" onClick={() => setDel({ engagement: e, replica: r })} />
                      </div>
                    </li>
                  ))}
                </ul>
              )}
            </Card>
          ))}
        </ul>
      )}
      {dialog?.kind === 'eng' && <EngagementFormDialog opportunityId={opportunityId} engagement={dialog.engagement} onClose={() => setDialog(null)} onSaved={() => done('Ingaggio salvato')} />}
      {dialog?.kind === 'rep' && <ReplicaFormDialog engagement={dialog.engagement} replica={dialog.replica} onClose={() => setDialog(null)} onSaved={() => done('Data salvata')} />}
      {dialog?.kind === 'actuals' && (
        <ReplicaDrawer
          engagement={dialog.engagement} replica={dialog.replica} statusBadge={<EngagementStatusBadge status={dialog.replica.status} />}
          onClose={() => setDialog(null)} onSaved={done}
        />
      )}
      {dialog?.kind === 'ics' && <IcsImportDialog opportunityId={opportunityId} nested onClose={() => setDialog(null)} onImported={r => { toast({ tone: 'ok', title: `${r.imported} date importate` }); q.reload(); onChanged(); }} />}
      {del && (
        <ConfirmDialog
          open nested onOpenChange={o => { if (!o) setDel(null); }} tone="danger"
          title={del.replica ? 'Eliminare la data?' : 'Eliminare l\'ingaggio?'}
          description={del.replica ? 'La data verrà rimossa dal calendario.' : `«${del.engagement.title}» e tutte le sue date verranno rimossi.`}
          confirmLabel="Elimina"
          onConfirm={async () => {
            if (del.replica) await crmApi.deleteReplica(del.engagement.id, del.replica.id); else await crmApi.deleteEngagement(del.engagement.id);
            toast({ tone: 'ok', title: 'Eliminato' });
            q.reload();
            onChanged();
          }}
        />
      )}
    </div>
  );
}

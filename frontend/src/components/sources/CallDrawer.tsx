import { useState } from 'react';
import { SearchX, ShieldCheck } from 'lucide-react';
import { Link } from 'react-router';
import { sourcesApi } from '../../api/sourcesApi';
import type { CallRicorrente, UpdateCallRicorrenteRequest } from '../../api/sourcesTypes';
import { useApiQuery } from '../../hooks/useApiQuery';
import { dateInputToIso, todayInput } from '../../lib/crm-format';
import { fullDate, fullDateTime, monthsText, RECURRENCE_LABEL, urlHost } from '../../lib/sources-format';
import { Alert } from '../ui/Alert';
import { Badge } from '../ui/Badge';
import { Button, ButtonExternalLink } from '../ui/Button';
import { Checkbox } from '../ui/Checkbox';
import { Dialog } from '../ui/Dialog';
import { Drawer } from '../ui/Drawer';
import { EmptyState } from '../ui/EmptyState';
import { Field } from '../ui/Field';
import { Input } from '../ui/Input';
import { Skeleton } from '../ui/Skeleton';
import { useToast } from '../ui/toast-context';
import { CallReliabilityBadge, PageChangeFlag, RelTime, SourceHealthBadge, TargetProjectBadge } from './badges';
import { CallEditDialog } from './CallEditDialog';
import { DetailList } from './DetailList';

interface Props {
  callId: number | null;
  call: CallRicorrente | null;
  listLoading: boolean;
  onClose: () => void;
  onUpdate: (id: number, r: UpdateCallRicorrenteRequest) => Promise<void>;
  onReviewChange: (c: CallRicorrente) => Promise<void>;
  onCloseAutoFocus?: (e: Event) => void;
}

export function CallDrawer({ callId, call, listLoading, onClose, onUpdate, onReviewChange, onCloseAutoFocus }: Props) {
  const [editing, setEditing] = useState(false);
  const [verifying, setVerifying] = useState(false);
  const [reviewing, setReviewing] = useState(false);

  return (
    <Drawer
      open={callId !== null}
      onOpenChange={o => { if (!o) onClose(); }}
      size="md"
      title={call?.name ?? 'Call ricorrente'}
      description={call ? `${call.category} · ${RECURRENCE_LABEL[call.recurrence]}` : undefined}
      onCloseAutoFocus={onCloseAutoFocus}
      headerExtra={call ? (
        <>
          <CallReliabilityBadge value={call.reliability} verifiedAt={call.verifiedAt} size="md" />
          <TargetProjectBadge value={call.targetProject} />
          {call.hasUnreviewedChange && <PageChangeFlag />}
        </>
      ) : undefined}
      footer={call ? (
        <>
          <Button variant="secondary" onClick={() => setEditing(true)}>Modifica</Button>
          <Button variant="primary" leadingIcon={ShieldCheck} onClick={() => setVerifying(true)}>
            {call.reliability === 'Verificato' ? 'Aggiorna verifica' : 'Segna come verificata'}
          </Button>
        </>
      ) : undefined}
    >
      {listLoading && !call ? (
        <div aria-busy="true" className="flex flex-col gap-3"><span role="status" className="sr-only">Caricamento della call…</span><Skeleton height="2rem" /><Skeleton height="10rem" /></div>
      ) : !call ? (
        <EmptyState icon={SearchX} tone="error" variant="compact" title="Call non trovata" description="La call richiesta non esiste più o l'indirizzo non è corretto." primaryAction={{ label: 'Chiudi', onClick: onClose }} />
      ) : (
        <>
          <CallBody
            call={call} reviewing={reviewing}
            onReview={async () => { setReviewing(true); try { await onReviewChange(call); } finally { setReviewing(false); } }}
          />
          <CallEditDialog key={`e${call.id}`} open={editing} onOpenChange={setEditing} call={call} onSave={r => onUpdate(call.id, r)} />
          <VerifyDialog key={`v${call.id}`} open={verifying} onOpenChange={setVerifying} call={call} onSave={r => onUpdate(call.id, r)} />
        </>
      )}
    </Drawer>
  );
}

function CallBody({ call, onReview, reviewing }: { call: CallRicorrente; onReview: () => Promise<void>; reviewing: boolean }) {
  const source = useApiQuery(
    () => (call.dataSourceId ? sourcesApi.getSource(call.dataSourceId) : Promise.resolve(null)),
    `call-src:${call.id}:${call.dataSourceId ?? ''}`,
  );
  const months = monthsText(call);
  return (
    <div className="flex flex-col gap-4">
      {call.reliability === 'NonAggiornato' ? (
        <Alert tone="info" title="Dati non aggiornati">{call.verifiedAt ? `Dati non aggiornati dal ${fullDate(call.verifiedAt)}. ` : ''}Controlla l&apos;avviso ufficiale.</Alert>
      ) : call.reliability !== 'Verificato' ? (
        <Alert tone="warn" title="Periodi da verificare">
          Le date sono stime della ricerca{call.origin ? ` (${call.origin})` : ''}. Prima di candidarti controlla l&apos;avviso ufficiale.
        </Alert>
      ) : null}
      {call.hasUnreviewedChange && (
        <Alert tone="warn" title="La pagina è cambiata">
          {call.lastChangeDetectedAt ? `Il ${fullDateTime(call.lastChangeDetectedAt)} abbiamo rilevato una modifica alla pagina. ` : ''}
          Potrebbe esserci una novità: controlla l&apos;avviso ufficiale.
          <span className="mt-2 flex flex-wrap gap-2">
            {call.url && <ButtonExternalLink size="sm" variant="secondary" href={call.url}>Apri pagina</ButtonExternalLink>}
            <Button size="sm" variant="secondary" loading={reviewing} onClick={() => { void onReview(); }}>Segna come rivisto</Button>
          </span>
        </Alert>
      )}
      <DetailList items={[
        { label: 'Apertura tipica', value: <span className="inline-flex flex-wrap items-center gap-1.5">{call.apertureText}{call.isEstimate && <Badge tone="neutral" variant="outline">Stima</Badge>}</span> },
        { label: 'Mesi noti', value: months ?? 'Non definiti' },
        { label: 'Ricorrenza', value: RECURRENCE_LABEL[call.recurrence] },
        { label: 'Per progetto', value: <span className="flex flex-col"><TargetProjectBadge value={call.targetProject} />{call.targetNote && <span className="mt-0.5 text-caption text-ink-muted">{call.targetNote}</span>}</span> },
        { label: 'Sito ufficiale', value: call.url ? <ButtonExternalLink variant="ghost" size="sm" href={call.url} className="-ml-3">{urlHost(call.url)}</ButtonExternalLink> : null },
        { label: 'Ultimo controllo', value: call.lastCheckedAt ? <RelTime iso={call.lastCheckedAt} /> : 'Mai' },
        { label: 'Ultimo cambio rilevato', value: call.lastChangeDetectedAt ? <RelTime iso={call.lastChangeDetectedAt} /> : 'Nessuno' },
        {
          label: 'Fonte monitorata',
          value: call.dataSourceId
            ? (
              <span className="inline-flex flex-wrap items-center gap-2">
                {source.data && <SourceHealthBadge value={source.data.health} />}
                <Link className="text-accent-text hover:underline" to={`/fonti?fonte=${call.dataSourceId}&ftab=cambi`}>{source.data?.name ?? 'Apri la fonte'}</Link>
              </span>
            ) : <span className="text-ink-muted">Non monitorata</span>,
        },
        { label: 'Verificata il', value: call.verifiedAt ? fullDate(call.verifiedAt) : 'Mai verificata' },
        { label: 'Note', value: call.notes },
        { label: 'Origine', value: call.origin },
      ]} />
    </div>
  );
}

function VerifyDialog({ open, onOpenChange, call, onSave }: { open: boolean; onOpenChange: (o: boolean) => void; call: CallRicorrente; onSave: (r: UpdateCallRicorrenteRequest) => Promise<void> }) {
  if (!open) return null;
  return <VerifyDialogInner onOpenChange={onOpenChange} call={call} onSave={onSave} />;
}

function VerifyDialogInner({ onOpenChange, call, onSave }: { onOpenChange: (o: boolean) => void; call: CallRicorrente; onSave: (r: UpdateCallRicorrenteRequest) => Promise<void> }) {
  const { toast } = useToast();
  const [checked, setChecked] = useState(false);
  const [date, setDate] = useState(todayInput());
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const today = todayInput();
  const dateError = !date ? 'Indica la data di verifica.' : date > today ? 'La data di verifica non può essere futura.' : undefined;

  const submit = async () => {
    if (!checked || dateError) { setError(!checked ? 'Conferma di aver controllato la pagina ufficiale.' : null); return; }
    setSaving(true); setError(null);
    try {
      await onSave({ reliability: 'Verificato', verifiedAt: dateInputToIso(date) ?? undefined });
      toast({ tone: 'ok', title: 'Call segnata come verificata' });
      onOpenChange(false);
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Salvataggio non riuscito');
    } finally { setSaving(false); }
  };

  return (
    <Dialog
      open nested size="sm" onOpenChange={o => { if (!saving) onOpenChange(o); }}
      title="Segna come verificata" description={call.name}
      footer={<><Button variant="secondary" disabled={saving} onClick={() => onOpenChange(false)}>Annulla</Button><Button variant="primary" loading={saving} onClick={() => { void submit(); }}>Conferma verifica</Button></>}
    >
      <div className="flex flex-col gap-3">
        {error && <Alert tone="danger">{error}</Alert>}
        <Checkbox checked={checked} onCheckedChange={setChecked} label="Ho controllato la pagina ufficiale" />
        <Field label="Data di verifica" required error={dateError}>
          <Input type="date" max={today} value={date} onChange={e => setDate(e.target.value)} />
        </Field>
      </div>
    </Dialog>
  );
}

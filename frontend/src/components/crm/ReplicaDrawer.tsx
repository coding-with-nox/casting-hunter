import { useState, type ReactNode } from 'react';
import { CircleCheckBig } from 'lucide-react';
import { crmApi } from '../../api/crmApi';
import type { Engagement, Replica } from '../../api/crmTypes';
import { errorMessage } from '../../lib/crm-errors';
import { amountToInput, formatCurrency, formatDateTime, parseAmount } from '../../lib/crm-format';
import { Alert } from '../ui/Alert';
import { Button } from '../ui/Button';
import { Drawer } from '../ui/Drawer';
import { Field } from '../ui/Field';
import { Input } from '../ui/Input';
import { Textarea } from '../ui/Textarea';
import { FormErrorSummary } from './form-utils';

function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex gap-3 py-1.5">
      <dt className="w-24 shrink-0 text-caption text-ink-muted-strong">{label}</dt>
      <dd className="min-w-0 flex-1 text-body text-ink">{children}</dd>
    </div>
  );
}

interface Props {
  engagement: Engagement;
  replica: Replica;
  statusBadge: ReactNode;
  onClose: () => void;
  onSaved: (message: string) => void;
}

/** Dettaglio di una replica con chiusura (stato Svolta) e consuntivo: spettatori, incasso, note. */
export function ReplicaDrawer({ engagement, replica, statusBadge, onClose, onSaved }: Props) {
  const done = replica.status === 'Svolta';
  const cancelled = replica.status === 'Annullata' || engagement.status === 'Annullata';
  const [isFuture] = useState(() => new Date(replica.startsAt).getTime() > Date.now());
  const future = !done && isFuture;
  const [attendance, setAttendance] = useState(replica.attendance === null ? '' : String(replica.attendance));
  const [revenue, setRevenue] = useState(amountToInput(replica.revenue));
  const [notes, setNotes] = useState(replica.actualsNotes ?? '');
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [serverError, setServerError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const submit = async () => {
    const errs: Record<string, string> = {};
    const att = attendance.trim() === '' ? null : Number(attendance.trim());
    if (att !== null && !(/^\d+$/.test(attendance.trim()))) errs.attendance = 'Inserisci un numero intero, ad esempio 180.';
    const rev = parseAmount(revenue);
    if (rev !== null && (Number.isNaN(rev) || rev < 0)) errs.revenue = Number.isNaN(rev) ? 'Inserisci un importo valido, ad esempio 1200,50.' : 'L\'importo non può essere negativo.';
    setErrors(errs);
    if (Object.keys(errs).length > 0) return;
    setLoading(true);
    setServerError(null);
    const req = { attendance: att, revenue: rev, notes: notes.trim() || null };
    try {
      if (done) { await crmApi.saveReplicaActuals(engagement.id, replica.id, req); onSaved('Consuntivo salvato'); }
      else { await crmApi.completeReplica(engagement.id, replica.id, req); onSaved('Data segnata come svolta'); }
    } catch (e) { setServerError(errorMessage(e, 'Salvataggio non riuscito')); setLoading(false); }
  };

  return (
    <Drawer
      open onOpenChange={o => { if (!o) onClose(); }} dismissible={!loading} size="md"
      title={`Data del ${formatDateTime(replica.startsAt) ?? ''}`} description={engagement.title} headerExtra={statusBadge}
      footer={cancelled
        ? <Button variant="secondary" onClick={onClose}>Chiudi</Button>
        : (
          <>
            <Button variant="secondary" onClick={onClose} disabled={loading}>Annulla</Button>
            <Button type="submit" form="replica-actuals-form" variant="primary" leadingIcon={CircleCheckBig} loading={loading}>
              {done ? 'Salva consuntivo' : future ? 'Segna comunque come svolta' : 'Segna come svolta'}
            </Button>
          </>
        )}
    >
      <div className="flex flex-col gap-5">
        <dl className="divide-y divide-line">
          <Row label="Inizio"><time dateTime={replica.startsAt} className="tabular-nums">{formatDateTime(replica.startsAt)}</time></Row>
          {replica.endsAt && <Row label="Fine"><time dateTime={replica.endsAt} className="tabular-nums">{formatDateTime(replica.endsAt)}</time></Row>}
          <Row label="Luogo">{replica.location ?? <span className="text-ink-muted">Non indicato</span>}</Row>
          {replica.notes && <Row label="Note">{replica.notes}</Row>}
        </dl>

        <form id="replica-actuals-form" noValidate onSubmit={e => { e.preventDefault(); void submit(); }} className="flex flex-col gap-4">
          <h3 className="font-display text-h3 text-ink">Consuntivo</h3>
          {cancelled && <Alert tone="info">La data è annullata: non si può registrare il consuntivo.</Alert>}
          {future && !cancelled && (
            <Alert tone="warn" title="La data è nel futuro">Segnarla come svolta ora ne cambia lo stato: conferma solo se si è già tenuta.</Alert>
          )}
          {done && replica.actualsRecordedAt && (
            <p className="text-caption text-ink-muted-strong">Registrato il {formatDateTime(replica.actualsRecordedAt)}</p>
          )}
          <FormErrorSummary errors={errors} labels={{ attendance: 'Spettatori', revenue: 'Incasso' }} />
          {serverError && <Alert tone="danger">{serverError}</Alert>}
          {cancelled ? (
            <dl className="divide-y divide-line">
              <Row label="Spettatori">{replica.attendance ?? <span className="text-ink-muted">Non registrati</span>}</Row>
              <Row label="Incasso">{formatCurrency(replica.revenue) ?? <span className="text-ink-muted">Non registrato</span>}</Row>
            </dl>
          ) : (
            <>
              <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                <Field label="Spettatori" error={errors.attendance}>
                  <Input name="attendance" inputMode="numeric" value={attendance} onChange={e => setAttendance(e.target.value)} disabled={loading} />
                </Field>
                <Field label="Incasso (€)" error={errors.revenue}>
                  <Input name="revenue" inputMode="decimal" value={revenue} onChange={e => setRevenue(e.target.value)}
                    onBlur={() => { const v = parseAmount(revenue); if (v !== null && !Number.isNaN(v)) setRevenue(amountToInput(v)); }} disabled={loading} />
                </Field>
              </div>
              <Field label="Note del consuntivo">
                <Textarea value={notes} onChange={e => setNotes(e.target.value)} maxLength={2000} disabled={loading} />
              </Field>
            </>
          )}
        </form>
      </div>
    </Drawer>
  );
}

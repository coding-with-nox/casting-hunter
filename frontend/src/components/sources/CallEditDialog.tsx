import { useState } from 'react';
import type { CallReliability, CallRicorrente, UpdateCallRicorrenteRequest } from '../../api/sourcesTypes';
import { dateInputToIso, isoToDateInput, todayInput } from '../../lib/crm-format';
import { Alert } from '../ui/Alert';
import { Button } from '../ui/Button';
import { ConfirmDialog, Dialog } from '../ui/Dialog';
import { Field } from '../ui/Field';
import { Input } from '../ui/Input';
import { Select } from '../ui/Select';
import { Textarea } from '../ui/Textarea';
import { useToast } from '../ui/toast-context';

interface Props {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  call: CallRicorrente;
  onSave: (r: UpdateCallRicorrenteRequest) => Promise<void>;
}

export function CallEditDialog({ open, onOpenChange, call, onSave }: Props) {
  if (!open) return null;
  return <CallEditForm onOpenChange={onOpenChange} call={call} onSave={onSave} />;
}

function CallEditForm({ onOpenChange, call, onSave }: Omit<Props, 'open'>) {
  const { toast } = useToast();
  const [apertureText, setApertureText] = useState(call.apertureText);
  const [reliability, setReliability] = useState<CallReliability>(call.reliability);
  const [verifiedAt, setVerifiedAt] = useState(isoToDateInput(call.verifiedAt));
  const [notes, setNotes] = useState(call.notes ?? '');
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [confirmDiscard, setConfirmDiscard] = useState(false);
  const [submitted, setSubmitted] = useState(false);

  const today = todayInput();
  const dirty = apertureText !== call.apertureText || reliability !== call.reliability
    || verifiedAt !== isoToDateInput(call.verifiedAt) || notes !== (call.notes ?? '');
  const errors = {
    apertureText: apertureText.trim() === '' ? 'Indica l’apertura tipica.' : apertureText.length > 100 ? 'Massimo 100 caratteri.' : undefined,
    verifiedAt: verifiedAt > today ? 'La data di verifica non può essere futura.'
      : reliability === 'Verificato' && !verifiedAt ? 'Per segnare come verificata indica la data di verifica.' : undefined,
    notes: notes.length > 2000 ? 'Massimo 2000 caratteri.' : undefined,
  };
  const hasErrors = Object.values(errors).some(Boolean);

  const requestClose = () => { if (dirty) setConfirmDiscard(true); else onOpenChange(false); };

  const save = async () => {
    setSubmitted(true);
    if (hasErrors) return;
    setSaving(true); setError(null);
    try {
      await onSave({
        apertureText: apertureText.trim(),
        notes,
        reliability,
        ...(verifiedAt ? { verifiedAt: dateInputToIso(verifiedAt) ?? undefined } : {}),
      });
      toast({ tone: 'ok', title: 'Call aggiornata' });
      onOpenChange(false);
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Salvataggio non riuscito');
    } finally { setSaving(false); }
  };

  const show = <K extends keyof typeof errors>(k: K) => (submitted ? errors[k] : undefined);

  return (
    <>
      <Dialog
        open nested onOpenChange={o => { if (!saving && !o) requestClose(); }}
        title="Modifica call" description={`${call.name}: nome, categoria, sito e ricorrenza non sono modificabili.`}
        footer={<><Button variant="secondary" disabled={saving} onClick={requestClose}>Annulla</Button><Button variant="primary" loading={saving} onClick={() => { void save(); }}>Salva</Button></>}
      >
        <div className="flex flex-col gap-4">
          {submitted && hasErrors && <Alert tone="danger">Correggi i campi evidenziati.</Alert>}
          {error && <Alert tone="danger">{error}</Alert>}
          <Field label="Apertura tipica" required hint="Come appare sul sito, es. «feb→mar»" error={show('apertureText')}>
            <Input maxLength={100} value={apertureText} onChange={e => setApertureText(e.target.value)} />
          </Field>
          <Field label="Affidabilità">
            <Select value={reliability} onChange={e => setReliability(e.target.value as CallReliability)}>
              <option value="DaVerificare">Da verificare</option>
              <option value="Verificato">Verificata</option>
              <option value="NonAggiornato">Non aggiornata</option>
            </Select>
          </Field>
          <Field label="Data verifica" required={reliability === 'Verificato'} error={show('verifiedAt')}>
            <Input type="date" max={today} value={verifiedAt} onChange={e => setVerifiedAt(e.target.value)} />
          </Field>
          <Field label="Note" error={show('notes')}>
            <Textarea maxLength={2000} value={notes} onChange={e => setNotes(e.target.value)} />
          </Field>
        </div>
      </Dialog>
      <ConfirmDialog
        open={confirmDiscard} onOpenChange={setConfirmDiscard} nested
        title="Scartare le modifiche?" description="Le modifiche non salvate andranno perse."
        confirmLabel="Scarta" tone="danger" onConfirm={() => onOpenChange(false)}
      />
    </>
  );
}

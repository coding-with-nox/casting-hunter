import { useState } from 'react';
import { addDaysInput, dateInputToIso, formatDate, isoToDateInput, todayInput } from '../../lib/crm-format';
import { Alert } from '../ui/Alert';
import { Button } from '../ui/Button';
import { Dialog } from '../ui/Dialog';
import { Field } from '../ui/Field';
import { Input } from '../ui/Input';
import { Tag } from '../ui/Tag';
import { errorMessage } from '../../lib/crm-errors';

interface Props {
  title: string;
  currentDue: string | null;
  onClose: () => void;
  onSubmit: (dueAtIso: string) => Promise<void>;
}

function nextMondayInput(): string {
  const d = new Date();
  const add = ((8 - d.getDay()) % 7) || 7;
  return addDaysInput(add);
}

export function RescheduleActivityDialog({ title, currentDue, onClose, onSubmit }: Props) {
  const [date, setDate] = useState('');
  const [dateError, setDateError] = useState('');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const shortcuts = [
    { label: 'Domani', value: addDaysInput(1) },
    { label: 'Tra 3 giorni', value: addDaysInput(3) },
    { label: 'Prossima settimana', value: nextMondayInput() },
  ];

  const submit = async () => {
    if (date === '') { setDateError('Indica la nuova data.'); return; }
    if (currentDue && date === isoToDateInput(currentDue)) { setDateError('Scegli una data diversa.'); return; }
    setLoading(true);
    setError(null);
    try { await onSubmit(dateInputToIso(date)!); } catch (e) { setError(errorMessage(e)); setLoading(false); }
  };

  return (
    <Dialog
      open nested dismissible={!loading} onOpenChange={o => { if (!o) onClose(); }}
      title="Riprogramma attività"
      description={currentDue ? `${title} · scadenza attuale ${formatDate(currentDue)}` : title}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={loading}>Annulla</Button>
          <Button type="submit" form="reschedule-form" variant="primary" loading={loading}>Riprogramma</Button>
        </>
      }
    >
      <form id="reschedule-form" noValidate className="flex flex-col gap-4" onSubmit={e => { e.preventDefault(); void submit(); }}>
        {error && <Alert tone="danger">{error}</Alert>}
        <div role="group" aria-label="Scorciatoie" className="flex flex-wrap gap-2">
          {shortcuts.map(s => (
            <Tag key={s.label} selected={date === s.value} onToggle={() => { setDate(s.value); setDateError(''); }}>{s.label}</Tag>
          ))}
        </div>
        <Field
          label="Nuova data" required error={dateError}
          hint={date !== '' && date < todayInput() ? 'La data è passata: l\'attività risulterà scaduta.' : undefined}
        >
          <Input autoFocus type="date" value={date} onChange={e => { setDate(e.target.value); setDateError(''); }} disabled={loading} />
        </Field>
      </form>
    </Dialog>
  );
}

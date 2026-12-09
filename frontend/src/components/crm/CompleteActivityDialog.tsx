import { useState } from 'react';
import { addBusinessDays, FOLLOW_UP_BUSINESS_DAYS } from '../../lib/crm-activity';
import { dateInputToIso, isoToDateInput } from '../../lib/crm-format';
import { useCrm } from '../../context/crm-context';
import { Alert } from '../ui/Alert';
import { Button } from '../ui/Button';
import { Checkbox } from '../ui/Checkbox';
import { Dialog } from '../ui/Dialog';
import { Field } from '../ui/Field';
import { Input } from '../ui/Input';
import { Textarea } from '../ui/Textarea';
import { errorMessage } from '../../lib/crm-errors';

export interface CompleteResult { outcome: string | null; followUp: { title: string; dueAt: string } | null }

interface Props {
  title: string;
  onClose: () => void;
  onSubmit: (r: CompleteResult) => Promise<void>;
}

export function CompleteActivityDialog({ title, onClose, onSubmit }: Props) {
  const { meta, labelOf } = useCrm();
  const [outcome, setOutcome] = useState('');
  const [follow, setFollow] = useState(false);
  const [followTitle, setFollowTitle] = useState(labelOf(meta.activityTypes, 'FollowUp'));
  const [followDate, setFollowDate] = useState(() => isoToDateInput(addBusinessDays(new Date(), FOLLOW_UP_BUSINESS_DAYS).toISOString()));
  const [dateError, setDateError] = useState('');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async () => {
    if (follow && followDate === '') { setDateError('Indica quando.'); return; }
    setLoading(true);
    setError(null);
    try {
      await onSubmit({
        outcome: outcome.trim() || null,
        followUp: follow ? { title: followTitle.trim() || labelOf(meta.activityTypes, 'FollowUp'), dueAt: dateInputToIso(followDate)! } : null,
      });
    } catch (e) {
      setError(errorMessage(e));
      setLoading(false);
    }
  };

  return (
    <Dialog
      open nested dismissible={!loading} onOpenChange={o => { if (!o) onClose(); }}
      title="Completa attività" description={title}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={loading}>Annulla</Button>
          <Button type="submit" form="complete-form" variant="primary" loading={loading}>Segna come completata</Button>
        </>
      }
    >
      <form id="complete-form" noValidate className="flex flex-col gap-4" onSubmit={e => { e.preventDefault(); void submit(); }}>
        {error && <Alert tone="danger">{error}</Alert>}
        <Field label="Esito">
          <Textarea autoFocus value={outcome} onChange={e => setOutcome(e.target.value)} maxLength={1000} disabled={loading} />
        </Field>
        <Checkbox checked={follow} onCheckedChange={setFollow} label="Pianifica un follow-up" disabled={loading} />
        {follow && (
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <Field label="Titolo"><Input value={followTitle} onChange={e => setFollowTitle(e.target.value)} maxLength={200} disabled={loading} /></Field>
            <Field label="Quando" required error={dateError}>
              <Input type="date" value={followDate} onChange={e => { setFollowDate(e.target.value); setDateError(''); }} disabled={loading} />
            </Field>
          </div>
        )}
      </form>
    </Dialog>
  );
}

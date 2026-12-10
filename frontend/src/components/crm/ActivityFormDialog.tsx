import { useState } from 'react';
import { crmApi } from '../../api/crmApi';
import type { Activity, ActivityStatusKey, ActivityTypeKey, OpportunitySummary } from '../../api/crmTypes';
import { useCrm } from '../../context/crm-context';
import { LAST_TYPE_KEY, readLastType } from '../../lib/crm-activity';
import { errorMessage } from '../../lib/crm-errors';
import { dateInputToIso, isoToDateInput, todayInput } from '../../lib/crm-format';
import { Alert } from '../ui/Alert';
import { Button } from '../ui/Button';
import { Dialog } from '../ui/Dialog';
import { Field } from '../ui/Field';
import { Input } from '../ui/Input';
import { RadioGroup } from '../ui/RadioGroup';
import { Select } from '../ui/Select';
import { Textarea } from '../ui/Textarea';
import { NextStepSuggestion } from './NextStepSuggestion';
import { FormErrorSummary, RequiredLegend } from './form-utils';

interface Props {
  /** Trattativa fissa (dalla scheda). Senza: si sceglie tra `opportunities`. */
  opportunityId?: string;
  opportunities?: OpportunitySummary[];
  activity?: Activity;
  defaults?: { type?: ActivityTypeKey; title?: string; mode?: 'todo' | 'done'; date?: string };
  onClose: () => void;
  onSaved: (a: Activity) => void;
}

export function ActivityFormDialog({ opportunityId, opportunities, activity, defaults, onClose, onSaved }: Props) {
  const { meta, labelOf } = useCrm();
  const editing = !!activity;
  const initialMode = defaults?.mode ?? 'todo';
  const [oppId, setOppId] = useState(opportunityId ?? '');
  const [type, setType] = useState<ActivityTypeKey>(activity?.type ?? defaults?.type ?? readLastType() ?? 'Altro');
  const [title, setTitle] = useState(activity?.title ?? defaults?.title ?? '');
  const [status, setStatus] = useState<ActivityStatusKey>(activity?.status ?? (initialMode === 'done' ? 'Completata' : 'DaFare'));
  const [date, setDate] = useState(
    activity ? isoToDateInput(activity.dueAt ?? activity.activityAt) : defaults?.date ?? (initialMode === 'done' ? todayInput() : ''),
  );
  const [outcome, setOutcome] = useState(activity?.outcome ?? '');
  const [notes, setNotes] = useState(activity?.notes ?? '');
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [serverError, setServerError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const isDone = status === 'Completata';
  const typeLabel = labelOf(meta.activityTypes, type);
  const dateIsPast = !isDone && date !== '' && date < todayInput();

  const submit = async () => {
    const next: Record<string, string> = {};
    if (!oppId) next.opportunityId = 'Scegli la trattativa.';
    if (title.trim() === '' && type === 'Altro') next.title = 'Scrivi un titolo per l\'attività.';
    if (date === '' && (status === 'DaFare' || isDone)) next.date = isDone ? 'Indica quando è stata fatta.' : 'Indica quando va fatta.';
    setErrors(next);
    if (Object.keys(next).length > 0) return;
    setLoading(true);
    setServerError(null);
    const iso = dateInputToIso(date);
    const req = {
      type,
      title: title.trim() || typeLabel,
      status,
      activityAt: isDone ? iso : activity?.activityAt ?? null,
      dueAt: isDone ? activity?.dueAt ?? null : iso,
      outcome: isDone ? outcome.trim() || null : activity?.outcome ?? null,
      notes: notes.trim() || null,
    };
    try {
      const saved = activity
        ? await crmApi.updateActivity(activity.opportunityId, activity.id, req)
        : await crmApi.createActivity(oppId, req);
      try { localStorage.setItem(LAST_TYPE_KEY, type); } catch { /* ignora */ }
      onSaved(saved);
    } catch (e) {
      setServerError(`Non siamo riusciti a salvare. ${errorMessage(e, '')}`.trim());
      setLoading(false);
    }
  };

  return (
    <Dialog
      open
      nested
      onOpenChange={o => { if (!o) onClose(); }}
      dismissible={!loading}
      title={editing ? 'Modifica attività' : 'Nuova attività'}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={loading}>Annulla</Button>
          <Button type="submit" form="activity-form" variant="primary" loading={loading}>{editing ? 'Salva modifiche' : 'Crea attività'}</Button>
        </>
      }
    >
      <form id="activity-form" noValidate onSubmit={e => { e.preventDefault(); void submit(); }}>
        <RequiredLegend />
        <div className="flex flex-col gap-4">
          <FormErrorSummary errors={errors} />
          {serverError && <Alert tone="danger">{serverError}</Alert>}
          {!opportunityId && (
            <Field label="Trattativa" required error={errors.opportunityId}>
              <Select name="opportunityId" value={oppId} onChange={e => setOppId(e.target.value)} disabled={loading}>
                <option value="">Scegli la trattativa…</option>
                {(opportunities ?? []).map(o => <option key={o.id} value={o.id}>{o.organizationName} · {o.campaignName}</option>)}
              </Select>
            </Field>
          )}
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <Field label="Tipo" required>
              <Select name="type" value={type} onChange={e => setType(e.target.value as ActivityTypeKey)} disabled={loading}
                options={meta.activityTypes.map(t => ({ value: t.key, label: t.label }))} />
            </Field>
            <Field label="Titolo" error={errors.title} hint={`Se vuoto: «${typeLabel}»`}>
              <Input name="title" value={title} onChange={e => setTitle(e.target.value)} maxLength={200} disabled={loading} />
            </Field>
          </div>
          {editing ? (
            <Field label="Stato">
              <Select value={status} onChange={e => setStatus(e.target.value as ActivityStatusKey)} disabled={loading}
                options={meta.activityStatuses.map(s => ({ value: s.key, label: s.label }))} />
            </Field>
          ) : (
            <RadioGroup
              legend="Stato"
              value={status}
              onValueChange={v => { setStatus(v as ActivityStatusKey); if (v === 'Completata' && date === '') setDate(todayInput()); }}
              disabled={loading}
              options={(['DaFare', 'Completata'] as const).map(k => ({ value: k, label: labelOf(meta.activityStatuses, k) }))}
            />
          )}
          <Field
            label={isDone ? 'Data' : 'Scadenza'} required={status === 'DaFare' || isDone} error={errors.date}
            hint={dateIsPast ? 'La data è passata: l\'attività risulterà scaduta.' : undefined}
          >
            <Input name="date" type="date" value={date} onChange={e => setDate(e.target.value)} disabled={loading} />
          </Field>
          {!editing && status === 'DaFare' && <NextStepSuggestion selected={date} disabled={loading} onPick={setDate} />}
          {isDone && (
            <Field label="Esito">
              <Textarea value={outcome} onChange={e => setOutcome(e.target.value)} maxLength={1000} disabled={loading} />
            </Field>
          )}
          <Field label="Note">
            <Textarea value={notes} onChange={e => setNotes(e.target.value)} maxLength={2000} disabled={loading} />
          </Field>
        </div>
      </form>
    </Dialog>
  );
}

import { useState } from 'react';
import { Plus, Trash2 } from 'lucide-react';
import { crmApi } from '../../api/crmApi';
import type { DistributionSettings } from '../../api/crmTypes';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { errorMessage } from '../../lib/crm-errors';
import { Alert } from '../ui/Alert';
import { Button } from '../ui/Button';
import { Card, CardHeader, CardTitle } from '../ui/Card';
import { Field } from '../ui/Field';
import { IconButton } from '../ui/IconButton';
import { Input } from '../ui/Input';
import { Select } from '../ui/Select';
import { LoadingRegion, Skeleton } from '../ui/Skeleton';
import { Switch } from '../ui/Switch';
import { useToast } from '../ui/toast-context';

/** Giorni in ordine italiano; il valore e' il campo "giorno della settimana" del cron (0 = domenica). */
const WEEKDAYS = [
  { value: '1', label: 'Lunedì' }, { value: '2', label: 'Martedì' }, { value: '3', label: 'Mercoledì' }, { value: '4', label: 'Giovedì' },
  { value: '5', label: 'Venerdì' }, { value: '6', label: 'Sabato' }, { value: '0', label: 'Domenica' },
];
const CRON_WEEKLY = /^(\d{1,2}) (\d{1,2}) \* \* ([0-7])$/;
const pad = (n: number | string) => String(n).padStart(2, '0');

interface Schedule { day: string; time: string }
const DEFAULT_SCHEDULE: Schedule = { day: '1', time: '08:00' };

/** Cron settimanale -> scelta semplice; null se il cron e' piu' articolato. */
function parseWeeklyCron(cron: string): Schedule | null {
  const m = CRON_WEEKLY.exec(cron.trim());
  if (!m || Number(m[1]) > 59 || Number(m[2]) > 23) return null;
  return { day: m[3] === '7' ? '0' : m[3], time: `${pad(m[2])}:${pad(m[1])}` };
}
function weeklyCron(s: Schedule): string {
  const [h, m] = s.time.split(':').map(Number);
  return `${m} ${h} * * ${s.day}`;
}

function Form({ initial, onSaved }: { initial: DistributionSettings; onSaved: (s: DistributionSettings) => void }) {
  const { toast } = useToast();
  const parsed = parseWeeklyCron(initial.followUp.cron);
  const [enabled, setEnabled] = useState(initial.followUp.enabled);
  const [schedule, setSchedule] = useState<Schedule | null>(parsed ?? DEFAULT_SCHEDULE);
  const [customCron, setCustomCron] = useState(parsed ? null : initial.followUp.cron);
  const [first, setFirst] = useState(String(initial.followUp.firstReminderDays));
  const [second, setSecond] = useState(String(initial.followUp.secondReminderDays));
  const [reasons, setReasons] = useState<string[]>(initial.lossReasons);
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [serverError, setServerError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const useCustom = customCron !== null;
  const setReason = (i: number, v: string) => setReasons(r => r.map((x, j) => (j === i ? v : x)));

  const submit = async () => {
    const errs: Record<string, string> = {};
    const f = Number(first), s = Number(second);
    if (!/^\d+$/.test(first.trim()) || f < 1) errs.first = 'Inserisci un numero di giorni maggiore di 0.';
    if (!/^\d+$/.test(second.trim()) || s < 1) errs.second = 'Inserisci un numero di giorni maggiore di 0.';
    else if (!errs.first && s <= f) errs.second = 'Il secondo promemoria deve venire dopo il primo.';
    if (!useCustom && !/^\d{2}:\d{2}$/.test(schedule?.time ?? '')) errs.time = 'Indica un orario valido.';
    const cleaned = reasons.map(r => r.trim());
    if (cleaned.some(r => r === '')) errs.reasons = 'Ogni motivo deve avere un testo: compilalo o eliminalo.';
    else if (new Set(cleaned.map(r => r.toLowerCase())).size !== cleaned.length) errs.reasons = 'Ci sono motivi ripetuti.';
    else if (cleaned.some(r => r.length > 200)) errs.reasons = 'Un motivo può avere al massimo 200 caratteri.';
    setErrors(errs);
    if (Object.keys(errs).length > 0) return;
    setLoading(true);
    setServerError(null);
    try {
      const saved = await crmApi.saveDistributionSettings({
        followUp: {
          enabled, cron: useCustom ? customCron : weeklyCron(schedule ?? DEFAULT_SCHEDULE), timeZone: initial.followUp.timeZone,
          firstReminderDays: f, secondReminderDays: s,
        },
        lossReasons: cleaned,
      });
      toast({ tone: 'ok', title: 'Impostazioni salvate' });
      onSaved(saved);
    } catch (e) { setServerError(errorMessage(e, 'Salvataggio non riuscito')); }
    setLoading(false);
  };

  return (
    <form noValidate onSubmit={e => { e.preventDefault(); void submit(); }} className="flex flex-col gap-5">
      {serverError && <Alert tone="danger">{serverError}</Alert>}
      <div className="grid grid-cols-1 items-start gap-5 lg:grid-cols-2">
        <Card as="section" aria-labelledby="fu-title">
          <CardHeader><CardTitle id="fu-title" as="h2">Promemoria di follow-up</CardTitle></CardHeader>
          <p className="mb-3 text-body text-ink-muted-strong">
            Una volta a settimana il sistema suggerisce le trattative in attesa da troppo tempo. Sono solo suggerimenti: non invia mai nulla.
          </p>
          <div className="flex flex-col gap-4">
            <div className="flex items-center gap-2 text-body text-ink">
              <Switch checked={enabled} onCheckedChange={setEnabled} label="Promemoria di follow-up attivi" disabled={loading} />
              <span aria-hidden="true">{enabled ? 'Attivi' : 'Disattivati'}</span>
            </div>
            {useCustom ? (
              <Alert tone="info" title="Pianificazione personalizzata" action={{ label: 'Usa giorno e ora', onClick: () => { setCustomCron(null); setSchedule(DEFAULT_SCHEDULE); } }}>
                Il controllo gira con la regola «{customCron}». Scegli un giorno e un'ora per sostituirla con una pianificazione settimanale.
              </Alert>
            ) : (
              <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                <Field label="Giorno">
                  <Select value={schedule?.day ?? '1'} disabled={loading || !enabled} options={WEEKDAYS}
                    onChange={e => setSchedule(s => ({ ...(s ?? DEFAULT_SCHEDULE), day: e.target.value }))} />
                </Field>
                <Field label="Ora" error={errors.time} hint={`Fuso orario ${initial.followUp.timeZone}`}>
                  <Input name="time" type="time" value={schedule?.time ?? ''} disabled={loading || !enabled}
                    onChange={e => setSchedule(s => ({ ...(s ?? DEFAULT_SCHEDULE), time: e.target.value }))} />
                </Field>
              </div>
            )}
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
              <Field label="Primo promemoria dopo (giorni)" error={errors.first} hint="Giorni senza cambio di fase.">
                <Input name="first" inputMode="numeric" value={first} onChange={e => setFirst(e.target.value)} disabled={loading} />
              </Field>
              <Field label="Secondo promemoria dopo (giorni)" error={errors.second}>
                <Input name="second" inputMode="numeric" value={second} onChange={e => setSecond(e.target.value)} disabled={loading} />
              </Field>
            </div>
          </div>
        </Card>

        <Card as="section" aria-labelledby="lr-title">
          <CardHeader><CardTitle id="lr-title" as="h2">Motivi di perdita</CardTitle></CardHeader>
          <p className="mb-3 text-body text-ink-muted-strong">Sono le scelte proposte quando una trattativa viene chiusa come persa.</p>
          {reasons.length === 0 && <p className="mb-3 text-body text-ink-muted">Nessun motivo: aggiungine almeno uno.</p>}
          <ul className="flex flex-col gap-2">
            {reasons.map((r, i) => (
              <li key={i} className="flex items-center gap-2">
                <Input aria-label={`Motivo ${i + 1}`} value={r} maxLength={200} disabled={loading} onChange={e => setReason(i, e.target.value)} />
                <IconButton label={`Elimina il motivo ${r || i + 1}`} icon={Trash2} size="sm" variant="danger" disabled={loading}
                  onClick={() => setReasons(list => list.filter((_, j) => j !== i))} />
              </li>
            ))}
          </ul>
          {errors.reasons && <p role="alert" className="mt-2 text-caption text-danger">{errors.reasons}</p>}
          <Button variant="secondary" size="sm" leadingIcon={Plus} className="mt-3" disabled={loading} onClick={() => setReasons(list => [...list, ''])}>Aggiungi motivo</Button>
        </Card>
      </div>
      <div className="flex justify-end"><Button type="submit" variant="primary" loading={loading}>Salva impostazioni</Button></div>
    </form>
  );
}

export function DistributionSettingsPanel() {
  const q = useCrmQuery(() => crmApi.getDistributionSettings(), 'distribution-settings');
  if (q.error && !q.data) return <Alert tone="danger" title="Non riesco a caricare le impostazioni" action={{ label: 'Riprova', onClick: q.reload }}>{q.error}</Alert>;
  if (!q.data) return <LoadingRegion label="Caricamento delle impostazioni…"><Skeleton height="16rem" /></LoadingRegion>;
  return <Form key={JSON.stringify(q.data)} initial={q.data} onSaved={q.setData} />;
}

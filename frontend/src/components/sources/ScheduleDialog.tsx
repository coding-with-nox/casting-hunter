import { useState } from 'react';
import { sourcesApi, SourcesApiError } from '../../api/sourcesApi';
import type { DataSource, ScheduleMode } from '../../api/sourcesTypes';
import { Alert } from '../ui/Alert';
import { Button } from '../ui/Button';
import { Dialog } from '../ui/Dialog';
import { Field } from '../ui/Field';
import { Input } from '../ui/Input';
import { RadioGroup } from '../ui/RadioGroup';
import { Select } from '../ui/Select';
import { Switch } from '../ui/Switch';
import { useToast } from '../ui/toast-context';

type Unit = 'minuti' | 'ore' | 'giorni';
const UNIT_MINUTES: Record<Unit, number> = { minuti: 1, ore: 60, giorni: 1440 };
/** Intervallo minimo proposto dal design (connectors-design §5.2); la validazione definitiva resta del server. */
const MIN_INTERVAL_MINUTES = 60;

function initialInterval(minutes: number | null | undefined): { value: string; unit: Unit } {
  if (!minutes) return { value: '12', unit: 'ore' };
  if (minutes % 1440 === 0) return { value: String(minutes / 1440), unit: 'giorni' };
  if (minutes % 60 === 0) return { value: String(minutes / 60), unit: 'ore' };
  return { value: String(minutes), unit: 'minuti' };
}

interface Props {
  source: DataSource | null;
  open: boolean;
  onOpenChange: (open: boolean) => void;
  nested?: boolean;
  onSaved: () => void;
}

export function ScheduleDialog({ source, open, onOpenChange, nested, onSaved }: Props) {
  if (!open || !source) return null;
  return <ScheduleDialogInner key={source.id} source={source} onOpenChange={onOpenChange} nested={nested} onSaved={onSaved} />;
}

function ScheduleDialogInner({ source, onOpenChange, nested, onSaved }: { source: DataSource; onOpenChange: (o: boolean) => void; nested?: boolean; onSaved: () => void }) {
  const { toast } = useToast();
  const init = initialInterval(source.intervalMinutes);
  const [mode, setMode] = useState<ScheduleMode>(source.scheduleMode);
  const [value, setValue] = useState(init.value);
  const [unit, setUnit] = useState<Unit>(init.unit);
  const [enabled, setEnabled] = useState(source.isEnabled);
  const [cron, setCron] = useState(source.cronExpression ?? '');
  const [fieldError, setFieldError] = useState<string | null>(null);
  const [cronError, setCronError] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const save = async () => {
    setError(null);
    setCronError(null);
    let minutes: number | undefined;
    if (mode === 'Interval') {
      const n = Number(value);
      minutes = n * UNIT_MINUTES[unit];
      if (!Number.isInteger(n) || n <= 0) { setFieldError('Indica un numero intero maggiore di zero.'); return; }
      if (minutes < MIN_INTERVAL_MINUTES) { setFieldError('L’intervallo minimo è 1 ora.'); return; }
    }
    if (mode === 'Cron' && !cron.trim()) { setCronError('Indica un’espressione cron (5 campi, UTC).'); return; }
    setFieldError(null);
    setSaving(true);
    try {
      await sourcesApi.updateSource(source.id, {
        scheduleMode: mode,
        ...(minutes !== undefined ? { intervalMinutes: minutes } : {}),
        ...(mode === 'Cron' ? { cronExpression: cron.trim() } : {}),
        isEnabled: enabled,
      });
      toast({ tone: 'ok', title: 'Pianificazione aggiornata' });
      onSaved();
      onOpenChange(false);
    } catch (e) {
      if (e instanceof SourcesApiError && e.status === 422) {
        const fe = e.fieldErrors;
        if (fe.intervalMinutes) setFieldError(fe.intervalMinutes);
        if (fe.cronExpression) setCronError(fe.cronExpression);
        const other = Object.entries(fe).filter(([k]) => k !== 'intervalMinutes' && k !== 'cronExpression').map(([, v]) => v);
        setError(other.length > 0 ? other.join(' ') : Object.keys(fe).length > 0 ? null : e.message);
      } else {
        setError(e instanceof Error ? e.message : 'Salvataggio non riuscito');
      }
    } finally {
      setSaving(false);
    }
  };

  return (
    <Dialog
      open
      onOpenChange={o => { if (!saving) onOpenChange(o); }}
      nested={nested}
      title="Modifica pianificazione"
      description={source.name}
      footer={
        <>
          <Button variant="secondary" onClick={() => onOpenChange(false)} disabled={saving}>Annulla</Button>
          <Button variant="primary" loading={saving} onClick={() => { void save(); }}>Salva pianificazione</Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        {error && <Alert tone="danger">{error}</Alert>}
        <RadioGroup
          legend="Modalità" value={mode} onValueChange={v => setMode(v as ScheduleMode)} orientation="vertical"
          options={[{ value: 'Manual', label: 'Solo manuale' }, { value: 'Interval', label: 'A intervalli' }, { value: 'Cron', label: 'Espressione cron (UTC)' }]}
        />
        {mode === 'Interval' && (
          <div className="grid grid-cols-[minmax(0,1fr)_8rem] gap-2">
            <Field label="Ripeti ogni" required error={fieldError ?? undefined} hint={`L’intervallo minimo è 1 ora.`}>
              <Input type="number" min={1} step={1} inputMode="numeric" value={value} onChange={e => setValue(e.target.value)} />
            </Field>
            <Field label="Unità">
              <Select value={unit} onChange={e => setUnit(e.target.value as Unit)}>
                <option value="minuti">minuti</option>
                <option value="ore">ore</option>
                <option value="giorni">giorni</option>
              </Select>
            </Field>
          </div>
        )}
        {mode === 'Cron' && (
          <Field label="Espressione cron" required error={cronError ?? undefined} hint="5 campi, orari in UTC (es. 0 6 * * 1).">
            <Input value={cron} onChange={e => setCron(e.target.value)} spellCheck={false} autoComplete="off" />
          </Field>
        )}
        <div className="flex items-center justify-between gap-3">
          <span className="text-body text-ink">Fonte attiva</span>
          <Switch checked={enabled} onCheckedChange={setEnabled} label={`Attiva ${source.name}`} />
        </div>
        <p className="text-caption text-ink-muted">Robots.txt, User-Agent, licenza e indirizzo non si modificano da qui.</p>
      </div>
    </Dialog>
  );
}

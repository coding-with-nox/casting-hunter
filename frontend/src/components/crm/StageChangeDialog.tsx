import { useState } from 'react';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { crmApi } from '../../api/crmApi';
import type { OpportunityDetail, StageKey } from '../../api/crmTypes';
import { useCrm } from '../../context/crm-context';
import { splitStages, stageKind } from '../../lib/crm-stages';
import { Alert } from '../ui/Alert';
import { Button } from '../ui/Button';
import { Dialog } from '../ui/Dialog';
import { Field } from '../ui/Field';
import { Input } from '../ui/Input';
import { Select } from '../ui/Select';
import { Textarea } from '../ui/Textarea';
import { errorMessage } from '../../lib/crm-errors';

/** Motivi dalla lista configurata in Impostazioni; se non e' disponibile si scrive a mano. */
function LossReasonField({ value, error, disabled, onChange }: { value: string; error: string; disabled: boolean; onChange: (v: string) => void }) {
  const q = useCrmQuery(() => crmApi.getDistributionSettings(), 'distribution-settings');
  const reasons = q.data?.lossReasons ?? [];
  if (q.loading && !q.data) return <p role="status" className="text-caption text-ink-muted">Caricamento dei motivi…</p>;
  if (reasons.length === 0) {
    return (
      <Field label="Motivo di perdita" required error={error}>
        <Input name="lossReason" value={value} autoFocus maxLength={200} disabled={disabled} onChange={e => onChange(e.target.value)}
          placeholder="Es. nessuna risposta dopo i follow-up" />
      </Field>
    );
  }
  return (
    <Field label="Motivo di perdita" required error={error}>
      <Select name="lossReason" value={value} autoFocus disabled={disabled} onChange={e => onChange(e.target.value)}>
        <option value="">Scegli il motivo…</option>
        {reasons.map(r => <option key={r} value={r}>{r}</option>)}
      </Select>
    </Field>
  );
}

interface Props {
  opportunityId: string;
  organizationName: string;
  currentStage: StageKey;
  /** Fase di destinazione iniziale. */
  targetStage: StageKey;
  /** Mostra il selettore "Torna alla fase" (riapertura). */
  allowPick?: boolean;
  onClose: () => void;
  onDone: (detail: OpportunityDetail, from: StageKey, to: StageKey) => void;
}

/** Cambio fase tracciato (nota facoltativa; motivo di perdita obbligatorio per "Perso"). Montare solo quando serve. */
export function StageChangeDialog({ opportunityId, organizationName, currentStage, targetStage, allowPick, onClose, onDone }: Props) {
  const { meta, labelOf } = useCrm();
  const [stage, setStage] = useState<StageKey>(targetStage);
  const [note, setNote] = useState('');
  const [lossReason, setLossReason] = useState('');
  const [reasonError, setReasonError] = useState('');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const label = (k: StageKey) => labelOf(meta.stages, k);
  const isLost = stageKind(stage) === 'lost';
  const { main } = splitStages(meta.stages);

  const submit = async () => {
    if (isLost && lossReason.trim() === '') { setReasonError('Indica il motivo di perdita.'); return; }
    setLoading(true);
    setError(null);
    try {
      const detail = await crmApi.changeStage(opportunityId, {
        stage, note: note.trim() || null, lossReason: isLost ? lossReason.trim() : null,
      });
      onDone(detail, currentStage, stage);
    } catch (e) {
      setError(errorMessage(e, 'Cambio fase non riuscito'));
      setLoading(false);
    }
  };

  return (
    <Dialog
      open
      nested
      onOpenChange={o => { if (!o) onClose(); }}
      dismissible={!loading}
      title={allowPick ? 'Riapri la trattativa' : `Sposta in «${label(stage)}»`}
      description={`${organizationName} · da «${label(currentStage)}»${allowPick ? '' : ` a «${label(stage)}»`}`}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={loading}>Annulla</Button>
          <Button type="submit" form="stage-change-form" variant={isLost ? 'danger' : 'primary'} loading={loading}>
            {isLost ? 'Segna come persa' : `Sposta in ${label(stage)}`}
          </Button>
        </>
      }
    >
      <form id="stage-change-form" noValidate className="flex flex-col gap-4" onSubmit={e => { e.preventDefault(); void submit(); }}>
        {error && <Alert tone="danger">{error}</Alert>}
        {allowPick && (
          <Field label="Torna alla fase">
            <Select value={stage} onChange={e => setStage(e.target.value as StageKey)} disabled={loading}
              options={main.filter(s => s.key !== currentStage).map(s => ({ value: s.key, label: s.label }))} />
          </Field>
        )}
        {isLost && (
          <LossReasonField value={lossReason} error={reasonError} disabled={loading} onChange={v => { setLossReason(v); setReasonError(''); }} />
        )}
        <Field label="Nota" hint="Resterà nello storico delle fasi.">
          <Textarea
            name="note" value={note} onChange={e => setNote(e.target.value)} disabled={loading} maxLength={1000}
            autoFocus={!isLost}
            onKeyDown={e => { if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) { e.preventDefault(); void submit(); } }}
          />
        </Field>
      </form>
    </Dialog>
  );
}

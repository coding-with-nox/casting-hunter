import { useState } from 'react';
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
          <Field label="Motivo di perdita" required error={reasonError}>
            <Input
              name="lossReason" value={lossReason} autoFocus maxLength={200} disabled={loading}
              onChange={e => { setLossReason(e.target.value); setReasonError(''); }}
              placeholder="Es. nessuna risposta dopo i follow-up"
            />
          </Field>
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

import type { MaterialKindKey } from '../../api/crmTypes';
import { MATERIAL_KINDS } from '../../lib/crm-attachments';
import { Checkbox } from '../ui/Checkbox';

/** Tipi di materiale proposti come allegati quando si genera l'email. */
export function AttachmentTypesPicker({ value, onChange, disabled }: {
  value: MaterialKindKey[]; onChange: (v: MaterialKindKey[]) => void; disabled?: boolean;
}) {
  return (
    <fieldset className="flex flex-col gap-1" disabled={disabled}>
      <legend className="mb-1 text-caption font-medium text-ink">Allegati suggeriti</legend>
      <div className="grid grid-cols-2 gap-x-4 sm:flex sm:flex-wrap">
        {MATERIAL_KINDS.map(k => (
          <Checkbox key={k} label={k} disabled={disabled} checked={value.includes(k)}
            onCheckedChange={on => onChange(on ? [...value, k] : value.filter(x => x !== k))} />
        ))}
      </div>
      <p className="text-caption text-ink-muted">Verranno proposte le versioni approvate e condivisibili di questi tipi quando generi l'email.</p>
    </fieldset>
  );
}

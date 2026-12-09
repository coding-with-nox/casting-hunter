import { CircleAlert, CircleCheck, Pencil, Trash2 } from 'lucide-react';
import type { BandoSource } from '../../api/types';
import { cn } from '../../lib/cn';
import { Badge } from '../ui/Badge';
import { Button } from '../ui/Button';
import { Field } from '../ui/Field';
import { IconButton } from '../ui/IconButton';
import { Input } from '../ui/Input';
import { Switch } from '../ui/Switch';

interface SourceRowProps {
  source: BandoSource;
  editing: boolean;
  editBaseUrl: string;
  editRegione: string;
  saving: boolean;
  onEdit: () => void;
  onCancelEdit: () => void;
  onBaseUrlChange: (v: string) => void;
  onRegioneChange: (v: string) => void;
  onSave: () => void;
  onToggle: (enabled: boolean) => void;
  onDelete: () => void;
}

export function SourceRow({ source, editing, editBaseUrl, editRegione, saving, onEdit, onCancelEdit, onBaseUrlChange, onRegioneChange, onSave, onToggle, onDelete }: SourceRowProps) {
  const failed = !!source.lastRunError;
  const ok = !failed && !!source.lastRunAt;
  return (
    <li className={cn('rounded-lg border bg-surface px-4 py-3', failed ? 'border-danger' : ok ? 'border-ok' : 'border-line')}>
      <div className="flex items-start justify-between gap-3">
        <div className="min-w-0 flex-1">
          <p className="text-body font-semibold text-ink">{source.name}</p>
          <div className="mt-0.5 flex flex-wrap items-center gap-1.5">
            <span className="text-caption text-ink-muted-strong">{source.category}</span>
            {source.regione && <Badge>{source.regione}</Badge>}
          </div>
        </div>
        <div className="flex shrink-0 items-center gap-1">
          <Switch checked={source.isEnabled} label={`Fonte ${source.name} attiva`} onCheckedChange={onToggle} />
          <IconButton label={`Modifica ${source.name}`} icon={Pencil} size="sm" aria-expanded={editing} onClick={onEdit} />
          <IconButton label={`Elimina ${source.name}`} icon={Trash2} size="sm" variant="danger" onClick={onDelete} />
        </div>
      </div>

      {editing && (
        <form className="mt-3 flex flex-col gap-3" onSubmit={e => { e.preventDefault(); onSave(); }}>
          <Field label="URL base"><Input inputSize="sm" value={editBaseUrl} onChange={e => onBaseUrlChange(e.target.value)} placeholder="URL base" /></Field>
          <Field label="Regione"><Input inputSize="sm" value={editRegione} onChange={e => onRegioneChange(e.target.value)} placeholder="Regione" /></Field>
          <div className="flex gap-2">
            <Button type="submit" size="sm" variant="primary" loading={saving}>{saving ? 'Salvataggio…' : 'Salva'}</Button>
            <Button size="sm" variant="ghost" onClick={onCancelEdit}>Annulla</Button>
          </div>
        </form>
      )}

      {source.lastRunAt ? (
        <dl className="mt-2 flex flex-wrap gap-x-4 gap-y-0.5 text-caption">
          <div className="flex gap-1"><dt className="text-ink-muted">Run:</dt><dd className="text-ink-muted-strong">{new Date(source.lastRunAt).toLocaleString('it-IT')}</dd></div>
          <div className="flex gap-1"><dt className="text-ink-muted">Trovati:</dt><dd className="text-ink-muted-strong">{source.lastRunFound}</dd></div>
          <div className="flex gap-1"><dt className="text-ink-muted">Artistici:</dt><dd className="text-ink-muted-strong">{source.lastRunEligible}</dd></div>
          <div className="flex gap-1"><dt className="text-ink-muted">Nuovi:</dt><dd className={source.lastRunNew > 0 ? 'font-semibold text-ok' : 'text-ink-muted-strong'}>{source.lastRunNew}</dd></div>
          {failed
            ? <div className="flex items-center gap-1 text-danger"><CircleAlert aria-hidden="true" className="size-3.5" /> {source.lastRunError}</div>
            : <div className="flex items-center gap-1 text-ok"><CircleCheck aria-hidden="true" className="size-3.5" /> Ultimo run ok</div>}
        </dl>
      ) : (
        <p className="mt-1 text-caption text-ink-muted">Mai eseguito</p>
      )}
      <p className="mt-1 break-all text-caption text-ink-muted">{source.baseUrl}</p>
    </li>
  );
}

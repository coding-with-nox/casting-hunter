import { useRef } from 'react';
import { Download, RefreshCw, Trash2, TriangleAlert, Upload } from 'lucide-react';
import { FILE_TYPES_LABEL, formatBytes } from '../../lib/crm-attachments';
import { Button } from '../ui/Button';
import { Spinner } from '../ui/Spinner';
import { MaterialFileInfo } from './MaterialFileInfo';

interface Props {
  id: string;
  value?: { name: string; size: number } | null;
  accept: string;
  maxBytes: number;
  uploading?: boolean;
  error?: string | null;
  disabled?: boolean;
  onSelect: (f: File) => void;
  onRemove: () => void;
  onCancel?: () => void;
  /** Presente solo se il file è già sul server e scaricabile. */
  onDownload?: () => void;
}

/** Campo file controllato: l'input reale è nascosto con sr-only e attivato dal pulsante. */
export function FileUploadField({ id, value, accept, maxBytes, uploading, error, disabled, onSelect, onRemove, onCancel, onDownload }: Props) {
  const inputRef = useRef<HTMLInputElement>(null);
  const hintId = `${id}-hint`;
  const errId = `${id}-err`;
  return (
    <div className="flex flex-col gap-2" aria-busy={uploading || undefined}>
      <input
        ref={inputRef} id={id} type="file" accept={accept} className="sr-only" tabIndex={-1}
        aria-describedby={hintId} disabled={disabled || uploading}
        onChange={e => { const f = e.target.files?.[0]; if (f) onSelect(f); e.target.value = ''; }}
      />
      <div className="flex flex-col gap-2 rounded-md border border-line-strong bg-surface p-3 sm:flex-row sm:flex-wrap sm:items-center">
        {uploading ? (
          <div className="flex min-w-0 flex-1 items-center gap-2 text-body text-ink-muted">
            <Spinner size="sm" label={`Caricamento di ${value?.name ?? 'file'}…`} />
            <span className="truncate">Caricamento di {value?.name}…</span>
            {onCancel && <Button variant="ghost" size="sm" onClick={onCancel}>Annulla</Button>}
          </div>
        ) : value ? (
          <>
            <div className="min-w-0 flex-1"><MaterialFileInfo name={value.name} size={value.size} /></div>
            <div className="flex flex-wrap gap-1">
              {onDownload && <Button variant="ghost" size="sm" leadingIcon={Download} aria-label={`Scarica ${value.name}`} onClick={onDownload} disabled={disabled}>Scarica</Button>}
              <Button variant="ghost" size="sm" leadingIcon={RefreshCw} disabled={disabled} onClick={() => inputRef.current?.click()}>Sostituisci</Button>
              <Button variant="ghost" size="sm" leadingIcon={Trash2} aria-label={`Rimuovi ${value.name}`} disabled={disabled} onClick={onRemove}>Rimuovi</Button>
            </div>
          </>
        ) : (
          <div className="flex flex-wrap items-center gap-3">
            <Button variant="secondary" size="sm" leadingIcon={Upload} disabled={disabled} onClick={() => inputRef.current?.click()}>Scegli un file</Button>
            <span className="text-caption text-ink-muted">Nessun file</span>
          </div>
        )}
      </div>
      <p id={hintId} className="text-caption text-ink-muted">{FILE_TYPES_LABEL} · max {formatBytes(maxBytes)}</p>
      {error && (
        <p id={errId} role="alert" className="flex items-start gap-1.5 text-caption text-danger">
          <TriangleAlert aria-hidden="true" className="mt-0.5 size-3.5 shrink-0" />{error}
        </p>
      )}
    </div>
  );
}

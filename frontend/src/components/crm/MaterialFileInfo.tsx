import { FileText } from 'lucide-react';
import { cn } from '../../lib/cn';
import { formatBytes } from '../../lib/crm-attachments';

/** Nome e dimensione di un file allegato a una versione. */
export function MaterialFileInfo({ name, size, compact }: { name: string; size: number; compact?: boolean }) {
  return (
    <span className={cn('inline-flex min-w-0 items-center gap-1.5', compact ? 'text-caption text-ink-muted' : 'text-body text-ink')}>
      <FileText aria-hidden="true" className="size-4 shrink-0" />
      <span className="truncate" title={name}>{name}</span>
      <span className="shrink-0 tabular-nums text-ink-muted">· {formatBytes(size)}</span>
    </span>
  );
}

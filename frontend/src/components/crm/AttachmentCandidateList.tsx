import { Link2, Paperclip } from 'lucide-react';
import type { RenderedMaterial } from '../../api/crmTypes';
import { formatBytes } from '../../lib/crm-attachments';
import { Alert } from '../ui/Alert';
import { Checkbox } from '../ui/Checkbox';

/** Materiali candidati: i link entrano nel testo con {{materiali}}, i file diventano allegati .eml. */
export function AttachmentCandidateList({ candidates, selectedIds, warnings, maxBytes, onToggle }: {
  candidates: RenderedMaterial[]; selectedIds: string[]; warnings: string[]; maxBytes: number;
  onToggle: (id: string, on: boolean) => void;
}) {
  const selectedFiles = candidates.filter(c => c.file && selectedIds.includes(c.materialId));
  const total = selectedFiles.reduce((n, c) => n + (c.file?.sizeBytes ?? 0), 0);
  const over = total > maxBytes;
  return (
    <section aria-labelledby="att-title" className="flex flex-col gap-2">
      <h3 id="att-title" className="font-display text-h3 text-ink">Materiali da includere</h3>
      {candidates.length === 0 && (
        <p className="text-body text-ink-muted">Nessun materiale condivisibile per questo modello.</p>
      )}
      {candidates.length > 0 && (
        <ul className="divide-y divide-line rounded-lg border border-line px-3">
          {candidates.map(c => {
            const Icon = c.file ? Paperclip : Link2;
            const detail = c.file ? `${c.file.fileName} · ${formatBytes(c.file.sizeBytes)}` : 'link';
            return (
              <li key={c.materialId} className="flex items-start gap-2">
                <Icon aria-hidden="true" className="mt-3 size-4 shrink-0 text-ink-muted" />
                <Checkbox className="flex-1" checked={selectedIds.includes(c.materialId)} onCheckedChange={on => onToggle(c.materialId, on)}
                  label={`${c.title} v${c.versionNumber}`} description={`${c.kind} · ${c.file ? 'File' : 'Link'}: ${detail}`} />
              </li>
            );
          })}
        </ul>
      )}
      {warnings.map(w => <Alert key={w} tone="warn">{w}</Alert>)}
      {selectedFiles.length > 0 && (
        <p className="text-caption tabular-nums text-ink-muted-strong">
          Allegati: {selectedFiles.length} file · {formatBytes(total)} di {formatBytes(maxBytes)}
        </p>
      )}
      {over && (
        <Alert tone="warn">Gli allegati pesano {formatBytes(total)}: il limite è {formatBytes(maxBytes)}. Deseleziona un file.</Alert>
      )}
    </section>
  );
}

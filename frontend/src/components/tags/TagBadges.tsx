import { EyeOff, Tag as TagIcon } from 'lucide-react';
import { Badge } from '../ui/Badge';
import { Tooltip } from '../ui/Tooltip';

const MAX_VISIBLE = 3;

/** Motivo dell'esclusione (visibile solo con "Mostra esclusi"). */
export function ExcludedBadge({ reason, id }: { reason: string; id?: string }) {
  return (
    <span id={id} className="inline-flex">
      <Badge tone="danger" variant="outline" icon={EyeOff}>{reason}</Badge>
    </span>
  );
}

/** Tag che hanno fatto combaciare l'annuncio (max 3, poi "+N" con tooltip). */
export function MatchedTagBadges({ tags }: { tags?: string[] }) {
  if (!tags || tags.length === 0) return null;
  const visible = tags.slice(0, MAX_VISIBLE);
  const rest = tags.slice(MAX_VISIBLE);
  return (
    <>
      {visible.map(t => <Badge key={t} tone="gold" icon={TagIcon}>{t}</Badge>)}
      {rest.length > 0 && (
        <Tooltip content={rest.join(', ')}>
          <button type="button" aria-label={`Altri ${rest.length} tag: ${rest.join(', ')}`} className="rounded-full">
            <Badge tone="gold">+{rest.length}</Badge>
          </button>
        </Tooltip>
      )}
    </>
  );
}

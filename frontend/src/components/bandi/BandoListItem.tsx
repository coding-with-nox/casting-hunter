import { useId } from 'react';
import { Download, ExternalLink, EyeOff, Globe, Undo2 } from 'lucide-react';
import type { Bando } from '../../api/types';
import { getPreview } from '../../lib/bandi-format';
import { cn } from '../../lib/cn';
import { ExcludedBadge, MatchedTagBadges } from '../tags/TagBadges';
import { Badge } from '../ui/Badge';
import { DeadlineBadge } from '../ui/DeadlineBadge';
import { BandoStatusBadge, UserStatusBadge } from './BandoStatusBadges';

interface BandoListItemProps {
  bando: Bando;
  selected: boolean;
  onOpen: (id: string) => void;
  showInternationalBadge?: boolean;
  showConfidence?: boolean;
  onToggleExcluded?: (bando: Bando) => void;
}

const linkClass =
  'relative z-10 inline-flex min-h-8 items-center gap-1 rounded-md border border-line-strong bg-surface px-2 text-caption font-medium text-ink-muted-strong hover:bg-sunken hover:text-ink';

export function BandoListItem({ bando, selected, onOpen, showInternationalBadge, showConfidence = true, onToggleExcluded }: BandoListItemProps) {
  const excluded = bando.userStatus === 'Escluso';
  const tagExcluded = !!bando.excludedReason;
  const reasonId = useId();
  return (
    <li>
      <article
        aria-describedby={tagExcluded ? reasonId : undefined}
        className={cn(
          'relative rounded-lg border p-4 transition-colors duration-(--duration-fast) focus-within:border-line-strong hover:border-line-strong',
          selected ? 'border-accent bg-accent-soft/40'
            : tagExcluded ? 'border-dashed border-line bg-sunken'
            : excluded ? 'border-line bg-sunken'
            : bando.userStatus === 'Considerato' ? 'border-ok bg-surface'
            : 'border-line bg-surface',
        )}
      >
        <div className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between sm:gap-4">
          <div className="min-w-0 flex-1">
            <div className="flex flex-wrap items-center gap-2">
              {showInternationalBadge && <Badge tone="info" icon={Globe}>Int'l</Badge>}
              <h3 className="text-body font-semibold text-ink">
                <button
                  type="button"
                  aria-haspopup="dialog"
                  onClick={() => onOpen(bando.id)}
                  className={cn(
                    'text-left after:absolute after:inset-0 after:content-[""] focus-visible:outline-offset-4',
                    (excluded || tagExcluded) && 'text-ink-muted-strong',
                  )}
                >
                  {bando.title}
                </button>
              </h3>
              {bando.sourceUrl && (
                <a
                  href={bando.sourceUrl}
                  target="_blank"
                  rel="noopener noreferrer"
                  aria-label={`Apri pagina web del bando ${bando.title} (nuova scheda)`}
                  className={linkClass}
                >
                  <ExternalLink aria-hidden="true" className="size-3.5" />
                  Pagina
                </a>
              )}
              {bando.applicationUrl && (
                <a
                  href={bando.applicationUrl}
                  target="_blank"
                  rel="noopener noreferrer"
                  aria-label={`Scarica PDF o candidatura ${bando.title} (nuova scheda)`}
                  className={linkClass}
                >
                  <Download aria-hidden="true" className="size-3.5" />
                  PDF
                </a>
              )}
              {onToggleExcluded && (
                <button
                  type="button"
                  onClick={() => onToggleExcluded(bando)}
                  aria-label={`${excluded ? 'Ripristina' : 'Escludi'} il bando ${bando.title}`}
                  className={linkClass}
                >
                  {excluded ? <Undo2 aria-hidden="true" className="size-3.5" /> : <EyeOff aria-hidden="true" className="size-3.5" />}
                  {excluded ? 'Ripristina' : 'Escludi'}
                </button>
              )}
            </div>
            <p className="mt-0.5 text-caption text-ink-muted-strong">{bando.issuerName} — {bando.sourceName}</p>
            <p className="mt-2 text-caption text-ink-muted-strong">{getPreview(bando.bodyText)}</p>
          </div>
          <DeadlineBadge deadline={bando.deadline} className="shrink-0 self-start" />
        </div>
        <div className="mt-3 flex flex-wrap items-center gap-1.5">
          <BandoStatusBadge status={bando.status} />
          {bando.discipline && <Badge tone="info">{bando.discipline}</Badge>}
          {showConfidence && <Badge tone="neutral" variant="outline">Conf. {bando.confidenceScore.toFixed(2)}</Badge>}
          <UserStatusBadge userStatus={bando.userStatus} />
          {tagExcluded ? <ExcludedBadge id={reasonId} reason={bando.excludedReason ?? ''} /> : <MatchedTagBadges tags={bando.matchedTags} />}
        </div>
      </article>
    </li>
  );
}

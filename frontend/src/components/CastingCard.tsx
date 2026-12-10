import { useId, useState } from 'react';
import { Banknote, Check, EyeOff, Link2, MapPin, Star, X } from 'lucide-react';
import type { CastingCall } from '../api/types';
import { cn } from '../lib/cn';
import { SourceBadge } from './SourceBadge';
import { ExcludedBadge, MatchedTagBadges } from './tags/TagBadges';
import { Badge } from './ui/Badge';
import { ButtonExternalLink } from './ui/Button';
import { Card, CardFooter } from './ui/Card';
import { DeadlineBadge } from './ui/DeadlineBadge';
import { IconButton } from './ui/IconButton';
import { useToast } from './ui/toast-context';

interface Props {
  casting: CastingCall;
  onToggleFavorite: (id: string) => void;
  onMarkApplied: (id: string) => void;
  onUnmarkApplied: (id: string) => void;
  onToggleHidden: (id: string) => void;
}

export function CastingCard({ casting, onToggleFavorite, onMarkApplied, onUnmarkApplied, onToggleHidden }: Props) {
  const [copied, setCopied] = useState(false);
  const { toast } = useToast();
  const reasonId = useId();
  const excluded = !!casting.excludedReason;

  const handleCopyLink = async () => {
    try {
      await navigator.clipboard.writeText(casting.sourceUrl);
      setCopied(true);
      setTimeout(() => setCopied(false), 2000);
      toast({ tone: 'ok', title: 'Link copiato' });
    } catch {
      toast({ tone: 'danger', title: 'Impossibile copiare il link' });
    }
  };

  return (
    <Card
      as="article"
      interactive
      tone={excluded ? 'sunken' : 'default'}
      aria-describedby={excluded ? reasonId : undefined}
      className={cn('flex h-full flex-col gap-3', excluded && 'border-dashed', casting.isApplied && 'border-ok')}
    >
      <div className="flex items-start gap-2">
        <h3 className={cn('flex-1 font-display text-body-lg font-semibold leading-snug', excluded ? 'text-ink-muted-strong' : 'text-ink')}>{casting.title}</h3>
        <div className="-mr-1 -mt-1 flex shrink-0 items-center">
          <IconButton
            label={casting.isFavorite ? 'Rimuovi dai preferiti' : 'Aggiungi ai preferiti'}
            icon={Star}
            size="sm"
            pressed={casting.isFavorite}
            pressedClassName="text-gold-text"
            onClick={() => onToggleFavorite(casting.id)}
          />
          <IconButton label="Scarta casting" icon={EyeOff} size="sm" variant="danger" onClick={() => onToggleHidden(casting.id)} />
        </div>
      </div>

      <div className="flex flex-wrap items-center gap-1.5">
        <SourceBadge name={casting.sourceName} region={casting.region} />
        <Badge tone="neutral">{casting.type}</Badge>
        {casting.isPaid && <Badge tone="ok" icon={Banknote}>Pagato</Badge>}
        {casting.isApplied && <Badge tone="ok" icon={Check}>Candidata</Badge>}
        {excluded && <ExcludedBadge id={reasonId} reason={casting.excludedReason ?? ''} />}
        {!excluded && <MatchedTagBadges tags={casting.matchedTags} />}
      </div>

      <div className="flex flex-col gap-2">
        <DeadlineBadge deadline={casting.deadline} dateStyle="long" className="self-start" />
        {casting.location && (
          <p className="flex items-center gap-1.5 text-caption text-ink-muted-strong">
            <MapPin aria-hidden="true" className="size-3.5 shrink-0" />
            {casting.location}
          </p>
        )}
        {casting.description && <p className="line-clamp-2 text-caption text-ink-muted-strong">{casting.description}</p>}
      </div>

      <CardFooter className="mt-auto">
        <ButtonExternalLink href={casting.sourceUrl} variant="primary" className="flex-1">
          Candidati
        </ButtonExternalLink>
        <IconButton
          label="Copia link"
          icon={copied ? Check : Link2}
          variant="secondary"
          onClick={() => { void handleCopyLink(); }}
        />
        {casting.isApplied ? (
          <IconButton label="Annulla candidatura" icon={X} variant="secondary" onClick={() => onUnmarkApplied(casting.id)} />
        ) : (
          <IconButton label="Conferma candidatura" icon={Check} variant="secondary" onClick={() => onMarkApplied(casting.id)} />
        )}
      </CardFooter>
    </Card>
  );
}

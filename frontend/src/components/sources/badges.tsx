import {
  Ban, Bot, BadgeCheck, CircleCheck, CircleDashed, CirclePause, CircleX, Clapperboard, Clock, ExternalLink, Eye, FileDiff, FileText, History, Hourglass,
  LoaderCircle, Quote, ShieldCheck, SkipForward, TriangleAlert, Users, type LucideIcon,
} from 'lucide-react';
import type {
  CallReliability, DataSourceLicense, Recurrence, RobotsPolicy, RunStatus, SourceHealth, SourceKind, TargetProject, UserAgentPolicy,
} from '../../api/sourcesTypes';
import { fullDateTime, HEALTH_LABEL, KIND_LABEL, RECURRENCE_LABEL, relativeTime, TARGET_LABEL } from '../../lib/sources-format';
import { Badge } from '../ui/Badge';
import type { Tone } from '../ui/badge-styles';

const HEALTH_STYLE: Record<SourceHealth, { tone: Tone; outline?: boolean; icon: LucideIcon }> = {
  Ok: { tone: 'ok', icon: CircleCheck },
  Stale: { tone: 'gold', icon: Clock },
  Failing: { tone: 'danger', icon: CircleX },
  Blocked: { tone: 'warn', icon: Ban },
  Disabled: { tone: 'neutral', outline: true, icon: CirclePause },
  NeverRun: { tone: 'neutral', outline: true, icon: CircleDashed },
};

export function SourceHealthBadge({ value, consecutiveFailures, size }: { value: SourceHealth; consecutiveFailures?: number; size?: 'sm' | 'md' }) {
  const s = HEALTH_STYLE[value];
  return (
    <span className="inline-flex flex-col items-start gap-0.5">
      <Badge tone={s.tone} variant={s.outline ? 'outline' : 'soft'} icon={s.icon} size={size}>{HEALTH_LABEL[value]}</Badge>
      {value === 'Failing' && consecutiveFailures ? (
        <span className="text-caption font-normal text-ink-muted">{consecutiveFailures} fallimenti di fila</span>
      ) : null}
    </span>
  );
}

const RUN_STYLE: Record<RunStatus | 'Queued', { tone: Tone; outline?: boolean; icon: LucideIcon; label: string }> = {
  Never: { tone: 'neutral', outline: true, icon: CircleDashed, label: 'Mai eseguita' },
  Running: { tone: 'info', icon: LoaderCircle, label: 'In esecuzione' },
  Queued: { tone: 'info', outline: true, icon: Hourglass, label: 'In coda' },
  Success: { tone: 'ok', icon: CircleCheck, label: 'Riuscito' },
  Partial: { tone: 'warn', icon: TriangleAlert, label: 'Parziale' },
  Error: { tone: 'danger', icon: CircleX, label: 'Errore' },
  Blocked: { tone: 'warn', icon: Ban, label: 'Bloccato da robots.txt' },
  Skipped: { tone: 'neutral', outline: true, icon: SkipForward, label: 'Saltato (già in esecuzione)' },
};

export function RunStatusBadge({ value, size }: { value: RunStatus | 'Queued'; size?: 'sm' | 'md' }) {
  const s = RUN_STYLE[value];
  const Icon = s.icon;
  return (
    <Badge tone={s.tone} variant={s.outline ? 'outline' : 'soft'} size={size}>
      <Icon aria-hidden="true" className={value === 'Running' ? 'size-3.5 shrink-0 motion-safe:animate-spin' : 'size-3.5 shrink-0'} />
      {s.label}
    </Badge>
  );
}

export function PolicyBadges({ robots, userAgent, layout = 'stacked' }: { robots: RobotsPolicy; userAgent: UserAgentPolicy; layout?: 'stacked' | 'inline' }) {
  return (
    <span className={layout === 'stacked' ? 'flex flex-col items-start gap-1' : 'flex flex-wrap items-center gap-1.5'}>
      {robots === 'Respect' && <Badge tone="neutral" variant="outline" icon={ShieldCheck}>robots.txt: rispettato</Badge>}
      {robots === 'ReportOnly' && <Badge tone="gold" icon={Eye}>robots.txt: solo segnalazione</Badge>}
      {robots === 'Ignore' && <Badge tone="warn" icon={TriangleAlert}>robots.txt: ignorato (eccezione)</Badge>}
      {userAgent === 'Honest' && <Badge tone="neutral" variant="outline" icon={Bot}>User-Agent: dichiarato</Badge>}
      {userAgent === 'Browser' && <Badge tone="warn" icon={TriangleAlert}>User-Agent: da browser (eccezione)</Badge>}
    </span>
  );
}

const KIND_ICON: Record<SourceKind, LucideIcon> = { Casting: Clapperboard, Bando: FileText, Lead: Users, PageMonitor: Eye };

export function KindLabel({ kind }: { kind: SourceKind }) {
  const Icon = KIND_ICON[kind];
  return (
    <span className="inline-flex items-center gap-1">
      <Icon aria-hidden="true" className="size-3.5 shrink-0" />
      {KIND_LABEL[kind]}
    </span>
  );
}

export function LicenseCell({ license }: { license: DataSourceLicense }) {
  const name = license.name?.trim();
  return (
    <span className="flex flex-col items-start gap-1">
      {name
        ? license.url
          ? (
            <a href={license.url} target="_blank" rel="noopener noreferrer" className="inline-flex items-center gap-1 rounded-sm text-accent-text underline-offset-2 hover:underline">
              {name}
              <span className="sr-only"> (si apre in una nuova scheda)</span>
              <ExternalLink aria-hidden="true" className="size-3.5" />
            </a>
          )
          : <span>{name}</span>
        : <span className="text-ink-muted">Non indicata</span>}
      {license.notes?.trim() ? <Badge tone="neutral" variant="outline" icon={Quote}>Attribuzione</Badge> : null}
    </span>
  );
}

export function PageChangeFlag({ count, onClick }: { count?: number; onClick?: () => void }) {
  const text = count && count > 1 ? `Cambio rilevato (${count})` : 'Cambio rilevato';
  const badge = <Badge tone="accent" icon={FileDiff}>{text}</Badge>;
  if (!onClick) return badge;
  return (
    <button type="button" onClick={onClick} className="rounded-full" aria-label={`${text}: apri i cambi pagina`}>
      {badge}
    </button>
  );
}

export function RecurrenceBadge({ value }: { value: Recurrence }) {
  if (value === 'Annuale') return null;
  return <Badge tone="neutral" variant="outline">{RECURRENCE_LABEL[value]}</Badge>;
}

export function TargetProjectBadge({ value }: { value: TargetProject }) {
  return <Badge tone="neutral" variant="outline">{TARGET_LABEL[value]}</Badge>;
}

const RELIABILITY_LABEL: Record<CallReliability, string> = { DaVerificare: 'Da verificare', Verificato: 'Verificata', NonAggiornato: 'Non aggiornata' };

/** Stessa resa visiva di `ReliabilityBadge` (CRM), ma senza dipendere dal provider CRM. */
export function CallReliabilityBadge({ value, verifiedAt, size }: { value: CallReliability; verifiedAt?: string | null; size?: 'sm' | 'md' }) {
  const when = verifiedAt ? fullDateTime(verifiedAt) : null;
  const label = RELIABILITY_LABEL[value];
  const content = (
    <>
      {label}
      {when ? <span className="sr-only"> il {when}</span> : null}
    </>
  );
  if (value === 'Verificato') return <Badge tone="ok" icon={ShieldCheck} size={size}>{content}</Badge>;
  if (value === 'NonAggiornato') return <Badge tone="gold" icon={History} size={size}>{content}</Badge>;
  return <Badge tone="warn" icon={TriangleAlert} size={size ?? 'md'}>{content}</Badge>;
}

export function OfficialBadge() {
  return <Badge tone="neutral" icon={BadgeCheck}>Ufficiale</Badge>;
}

/** Data relativa con data completa per gli screen reader. */
export function RelTime({ iso, className }: { iso: string; className?: string }) {
  const full = fullDateTime(iso);
  return (
    <time dateTime={iso} className={className}>
      <span aria-hidden="true">{relativeTime(iso)}</span>
      <span className="sr-only">{full}</span>
    </time>
  );
}

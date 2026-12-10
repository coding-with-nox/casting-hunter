import { CalendarClock, CalendarOff, CalendarX, Clock, type LucideIcon } from 'lucide-react';
import { cn } from '../../lib/cn';
import { daysUntil, formatDate, formatLongDate, getDeadlineUrgency, type DeadlineUrgency } from '../../lib/bandi-format';

interface DeadlineBadgeProps {
  deadline: string | null;
  size?: 'md' | 'lg';
  showLabel?: boolean;
  soonThresholdDays?: number;
  /** 'long' = "12 gennaio 2027" (casting), 'short' = "12/01/2027" (bandi). */
  dateStyle?: 'long' | 'short';
  className?: string;
}

const styles: Record<DeadlineUrgency, { box: string; text: string; icon: LucideIcon; label: string }> = {
  none: { box: 'border-line bg-sunken', text: 'text-ink-muted-strong', icon: CalendarOff, label: 'Scadenza' },
  expired: { box: 'border-danger bg-danger-soft', text: 'text-danger', icon: CalendarX, label: 'Scaduto' },
  soon: { box: 'border-warn bg-warn-soft', text: 'text-warn-text', icon: Clock, label: 'In scadenza' },
  ok: { box: 'border-gold bg-gold-soft', text: 'text-gold-text', icon: CalendarClock, label: 'Scadenza' },
};

export function DeadlineBadge({ deadline, size = 'md', showLabel = true, soonThresholdDays = 10, dateStyle = 'short', className }: DeadlineBadgeProps) {
  const urgency = getDeadlineUrgency(deadline, soonThresholdDays);
  const s = styles[urgency];
  const Icon = s.icon;
  const text = urgency === 'none'
    ? 'Non indicata'
    : dateStyle === 'long' ? (formatLongDate(deadline) ?? 'Non indicata') : formatDate(deadline);

  const diff = daysUntil(deadline);
  const srText = urgency === 'none'
    ? 'Scadenza non indicata'
    : urgency === 'expired'
      ? `Scaduto il ${formatLongDate(deadline)}`
      : `Scadenza ${formatLongDate(deadline)}, ${diff === 0 ? 'oggi' : `tra ${diff} giorni`}`;

  return (
    <div className={cn('inline-flex items-center gap-2 rounded-lg border px-3 py-2', s.box, s.text, size === 'lg' && 'px-4 py-3', className)}>
      <Icon aria-hidden="true" className={cn('shrink-0', size === 'lg' ? 'size-6' : 'size-4')} />
      <span aria-hidden="true" className="flex flex-col text-left">
        {showLabel && <span className="text-overline">{s.label}</span>}
        <span className={cn('font-semibold', size === 'lg' ? 'text-body-lg' : 'text-body')}>{text}</span>
      </span>
      <span className="sr-only">{srText}</span>
    </div>
  );
}

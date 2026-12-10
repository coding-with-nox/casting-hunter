import type { ReactNode } from 'react';
import type { LucideIcon } from 'lucide-react';
import { Hourglass } from 'lucide-react';
import { cn } from '../../lib/cn';
import { Badge } from './Badge';
import { Button, ButtonLink } from './Button';

interface Action { label: string; onClick?: () => void; to?: string }

interface EmptyStateProps {
  icon: LucideIcon;
  title: string;
  description?: string;
  primaryAction?: Action;
  secondaryAction?: Action;
  variant?: 'page' | 'inline' | 'compact';
  tone?: 'neutral' | 'error' | 'soon';
  headingLevel?: 2 | 3;
  /** Annuncia il messaggio (solo quando compare dopo un'azione dell'utente). */
  live?: boolean;
  children?: ReactNode;
}

function ActionButton({ action, primary }: { action: Action; primary: boolean }) {
  const variant = primary ? 'primary' : 'secondary';
  if (action.to) return <ButtonLink to={action.to} variant={variant}>{action.label}</ButtonLink>;
  return <Button variant={variant} onClick={action.onClick}>{action.label}</Button>;
}

export function EmptyState({
  icon: Icon, title, description, primaryAction, secondaryAction,
  variant = 'inline', tone = 'neutral', headingLevel, live, children,
}: EmptyStateProps) {
  const level = headingLevel ?? (variant === 'page' ? 2 : 3);
  const Heading = (`h${level}`) as 'h2' | 'h3';
  return (
    <div
      role={live ? 'status' : undefined}
      className={cn(
        'flex flex-col items-center text-center',
        variant === 'page' && 'px-4 py-16 md:py-24',
        variant === 'inline' && 'rounded-lg border border-dashed border-line-strong bg-surface px-4 py-10',
        variant === 'compact' && 'px-3 py-5',
      )}
    >
      {tone === 'soon' && <Badge tone="gold" icon={Hourglass} className="mb-3">In arrivo</Badge>}
      <span
        className={cn(
          'mb-3 flex items-center justify-center rounded-full bg-sunken',
          variant === 'compact' ? 'size-9' : 'size-12',
          tone === 'error' ? 'text-danger' : 'text-ink-muted-strong',
        )}
      >
        <Icon aria-hidden="true" className={variant === 'compact' ? 'size-5' : 'size-6'} />
      </span>
      <Heading className={cn('font-display text-ink', variant === 'page' ? 'text-h2' : 'text-h3')}>{title}</Heading>
      {description && <p className="mt-1 max-w-[40ch] text-body text-ink-muted">{description}</p>}
      {children}
      {(primaryAction || secondaryAction) && (
        <div className="mt-4 flex flex-wrap justify-center gap-2">
          {primaryAction && <ActionButton action={primaryAction} primary />}
          {secondaryAction && <ActionButton action={secondaryAction} primary={false} />}
        </div>
      )}
    </div>
  );
}

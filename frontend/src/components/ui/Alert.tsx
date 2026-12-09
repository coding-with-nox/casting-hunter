import type { ReactNode } from 'react';
import { CircleAlert, CircleCheck, Info, TriangleAlert, X } from 'lucide-react';
import { cn } from '../../lib/cn';
import { Button } from './Button';
import { IconButton } from './IconButton';

type AlertTone = 'info' | 'warn' | 'danger' | 'ok';

const icons = { info: Info, warn: TriangleAlert, danger: CircleAlert, ok: CircleCheck };
const styles: Record<AlertTone, string> = {
  info: 'bg-info-soft border-info',
  warn: 'bg-warn-soft border-warn',
  danger: 'bg-danger-soft border-danger',
  ok: 'bg-ok-soft border-ok',
};
const titleStyles: Record<AlertTone, string> = {
  info: 'text-info',
  warn: 'text-warn-text',
  danger: 'text-danger',
  ok: 'text-ok',
};

interface AlertProps {
  tone: AlertTone;
  title?: string;
  children?: ReactNode;
  action?: { label: string; onClick: () => void };
  onDismiss?: () => void;
  className?: string;
}

export function Alert({ tone, title, children, action, onDismiss, className }: AlertProps) {
  const Icon = icons[tone];
  return (
    <div
      role={tone === 'danger' || tone === 'warn' ? 'alert' : 'status'}
      className={cn('flex items-start gap-3 rounded-lg border p-3', styles[tone], className)}
    >
      <Icon aria-hidden="true" className={cn('mt-0.5 size-5 shrink-0', titleStyles[tone])} />
      <div className="min-w-0 flex-1 text-body text-ink">
        {title && <p className={cn('font-semibold', titleStyles[tone])}>{title}</p>}
        {children && <div className={cn(title && 'mt-0.5')}>{children}</div>}
        {action && (
          <Button size="sm" variant="secondary" className="mt-2" onClick={action.onClick}>{action.label}</Button>
        )}
      </div>
      {onDismiss && <IconButton label="Chiudi avviso" icon={X} size="sm" onClick={onDismiss} />}
    </div>
  );
}

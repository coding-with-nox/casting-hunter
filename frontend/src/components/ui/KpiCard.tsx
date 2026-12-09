import type { LucideIcon } from 'lucide-react';
import { Link } from 'react-router';
import { cn } from '../../lib/cn';
import { Skeleton } from './Skeleton';

interface KpiCardProps {
  label: string;
  value: string | number | null | undefined;
  helper?: string;
  tone?: 'neutral' | 'ok' | 'warn' | 'danger' | 'accent';
  icon?: LucideIcon;
  loading?: boolean;
  href?: string;
}

const helperTone = {
  neutral: 'text-ink-muted',
  ok: 'text-ok',
  warn: 'text-warn-text',
  danger: 'text-danger',
  accent: 'text-accent-text',
};

export function KpiCard({ label, value, helper, tone = 'neutral', icon: Icon, loading, href }: KpiCardProps) {
  const body = (
    <>
      <div className="flex items-center justify-between gap-2">
        <p className="text-caption text-ink-muted">{label}</p>
        {Icon && <Icon aria-hidden="true" className={cn('size-4', helperTone[tone])} />}
      </div>
      {loading ? (
        <Skeleton width="40%" height="2rem" className="mt-1" />
      ) : (
        <p className="mt-1 font-display text-kpi tabular-nums text-ink">
          {value === null || value === undefined ? <span aria-label="non disponibile">—</span> : value}
        </p>
      )}
      {helper && !loading && <p className={cn('mt-0.5 text-caption', helperTone[tone])}>{helper}</p>}
    </>
  );
  const cls = 'relative block rounded-xl border border-line bg-surface p-4 shadow-card';
  if (href) {
    return (
      <Link to={href} className={cn(cls, 'transition-colors hover:border-line-strong')}>{body}</Link>
    );
  }
  return <div className={cls} aria-busy={loading || undefined}>{body}</div>;
}

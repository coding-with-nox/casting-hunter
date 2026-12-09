import { cn } from '../lib/cn';

interface Props {
  count: number;
  max?: number;
  /** Testo per screen reader, es. "nuovi" -> "12 nuovi". */
  label?: string;
  size?: 'sm' | 'md';
  className?: string;
}

export function NotificationBadge({ count, max = 99, label, size = 'md', className }: Props) {
  if (count <= 0) return null;
  const shown = count > max ? `${max}+` : String(count);
  return (
    <span
      className={cn(
        'inline-flex min-w-5 items-center justify-center rounded-full bg-gold-soft px-1.5 text-caption font-semibold tabular-nums text-gold-text',
        size === 'md' ? 'h-5' : 'h-4',
        className,
      )}
    >
      <span aria-hidden="true">{shown}</span>
      <span className="sr-only">{label ? `${count} ${label}` : count}</span>
    </span>
  );
}

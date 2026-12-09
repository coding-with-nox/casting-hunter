import { cn } from '../../lib/cn';

export function controlStyles(opts: { invalid?: boolean; size?: 'sm' | 'md'; className?: string } = {}): string {
  const { invalid, size = 'md', className } = opts;
  return cn(
    'w-full rounded-md border bg-surface text-body text-ink transition-colors duration-(--duration-fast)',
    'hover:border-ink-muted focus:border-accent focus:outline-2 focus:outline-offset-0 focus:outline-focus',
    'disabled:cursor-not-allowed disabled:bg-sunken disabled:opacity-50',
    invalid ? 'border-danger' : 'border-line-strong',
    size === 'sm' ? 'h-8 px-2.5 pointer-coarse:h-10' : 'h-9 px-3 pointer-coarse:h-10',
    className,
  );
}

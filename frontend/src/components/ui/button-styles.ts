import { cn } from '../../lib/cn';

export type ButtonVariant = 'primary' | 'secondary' | 'ghost' | 'subtle' | 'danger';
export type ButtonSize = 'sm' | 'md' | 'lg';

const base =
  'inline-flex items-center justify-center gap-2 rounded-md font-medium whitespace-nowrap select-none transition-colors duration-(--duration-fast) disabled:opacity-50 disabled:cursor-not-allowed aria-disabled:cursor-not-allowed';

const variants: Record<ButtonVariant, string> = {
  primary: 'bg-accent text-accent-ink hover:bg-accent-hover active:bg-accent-hover',
  secondary: 'bg-surface text-ink border border-line-strong hover:bg-sunken',
  ghost: 'bg-transparent text-ink hover:bg-hover',
  subtle: 'bg-accent-soft text-accent-text hover:bg-accent-soft/70',
  danger: 'bg-danger text-danger-ink hover:opacity-90',
};

const sizes: Record<ButtonSize, string> = {
  sm: 'h-8 px-3 text-caption pointer-coarse:h-10',
  md: 'h-9 px-4 text-body pointer-coarse:h-10',
  lg: 'h-11 px-5 text-body-lg',
};

export function buttonStyles(opts: {
  variant?: ButtonVariant;
  size?: ButtonSize;
  fullWidth?: boolean;
  className?: string;
} = {}): string {
  const { variant = 'secondary', size = 'md', fullWidth, className } = opts;
  return cn(base, variants[variant], sizes[size], fullWidth && 'w-full', className);
}

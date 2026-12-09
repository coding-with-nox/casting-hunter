import { forwardRef, type ButtonHTMLAttributes } from 'react';
import { Loader2, type LucideIcon } from 'lucide-react';
import { cn } from '../../lib/cn';
import { Tooltip } from './Tooltip';

interface IconButtonProps extends Omit<ButtonHTMLAttributes<HTMLButtonElement>, 'aria-label'> {
  label: string;
  icon: LucideIcon;
  variant?: 'ghost' | 'secondary' | 'primary' | 'danger';
  size?: 'sm' | 'md' | 'lg';
  pressed?: boolean;
  /** Colore dell'icona quando `pressed` (es. stella dei preferiti). */
  pressedClassName?: string;
  loading?: boolean;
  tooltipSide?: 'top' | 'right' | 'bottom' | 'left';
  noTooltip?: boolean;
}

const variants = {
  ghost: 'text-ink-muted-strong hover:bg-hover hover:text-ink',
  secondary: 'bg-surface border border-line-strong text-ink hover:bg-sunken',
  primary: 'bg-accent text-accent-ink hover:bg-accent-hover',
  danger: 'text-ink-muted-strong hover:bg-danger-soft hover:text-danger',
};

const sizes = {
  sm: 'size-8 pointer-coarse:size-10',
  md: 'size-9 pointer-coarse:size-10',
  lg: 'size-10',
};

export const IconButton = forwardRef<HTMLButtonElement, IconButtonProps>(function IconButton(
  { label, icon: Icon, variant = 'ghost', size = 'md', pressed, pressedClassName = 'text-accent-text', loading, tooltipSide, noTooltip, className, type = 'button', onClick, ...rest },
  ref,
) {
  const button = (
    <button
      ref={ref}
      type={type}
      aria-label={label}
      aria-pressed={pressed}
      aria-busy={loading || undefined}
      aria-disabled={loading || undefined}
      onClick={loading ? e => e.preventDefault() : onClick}
      className={cn(
        'inline-flex shrink-0 items-center justify-center rounded-md transition-colors duration-(--duration-fast) disabled:cursor-not-allowed disabled:opacity-50',
        variants[variant],
        sizes[size],
        pressed && pressedClassName,
        className,
      )}
      {...rest}
    >
      {loading
        ? <Loader2 aria-hidden="true" className="size-4 animate-spin motion-reduce:animate-none" />
        : <Icon aria-hidden="true" className={cn(size === 'sm' ? 'size-4' : 'size-5', pressed && 'fill-current')} />}
    </button>
  );
  return <Tooltip content={label} side={tooltipSide} disabled={noTooltip}>{button}</Tooltip>;
});

import type { ReactNode } from 'react';
import { Check, X, type LucideIcon } from 'lucide-react';
import { cn } from '../../lib/cn';
import { toneSoft, type Tone } from './badge-styles';

interface TagProps {
  children: ReactNode;
  tone?: Tone;
  icon?: LucideIcon;
  selected?: boolean;
  onToggle?: () => void;
  onRemove?: () => void;
  removeLabel?: string;
  disabled?: boolean;
  className?: string;
}

const chip =
  'inline-flex min-h-8 items-center gap-1.5 rounded-full px-3 text-caption font-medium transition-colors duration-(--duration-fast)';

export function Tag({ children, tone = 'neutral', icon: Icon, selected, onToggle, onRemove, removeLabel, disabled, className }: TagProps) {
  if (onToggle) {
    return (
      <button
        type="button"
        aria-pressed={!!selected}
        disabled={disabled}
        onClick={onToggle}
        className={cn(
          chip,
          'pointer-coarse:min-h-10 disabled:cursor-not-allowed disabled:opacity-50',
          selected ? 'bg-accent-soft text-accent-text' : 'border border-line-strong bg-surface text-ink-muted-strong hover:bg-sunken',
          className,
        )}
      >
        {selected ? <Check aria-hidden="true" className="size-3.5" /> : Icon && <Icon aria-hidden="true" className="size-3.5" />}
        {children}
      </button>
    );
  }
  return (
    <span className={cn(chip, toneSoft[tone], onRemove && 'pr-1', className)}>
      {Icon && <Icon aria-hidden="true" className="size-3.5" />}
      {children}
      {onRemove && (
        <button
          type="button"
          onClick={onRemove}
          aria-label={removeLabel ?? `Rimuovi filtro ${typeof children === 'string' ? children : ''}`.trim()}
          className="inline-flex size-6 items-center justify-center rounded-full hover:bg-hover"
        >
          <X aria-hidden="true" className="size-3.5" />
        </button>
      )}
    </span>
  );
}

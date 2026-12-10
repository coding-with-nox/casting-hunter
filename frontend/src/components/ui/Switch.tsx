import { Loader2 } from 'lucide-react';
import { cn } from '../../lib/cn';

interface SwitchProps {
  checked: boolean;
  onCheckedChange: (checked: boolean) => void;
  /** Nome accessibile (es. "Sito Casting Italia attivo"). */
  label: string;
  loading?: boolean;
  disabled?: boolean;
  className?: string;
}

export function Switch({ checked, onCheckedChange, label, loading, disabled, className }: SwitchProps) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={checked}
      aria-label={label}
      aria-busy={loading || undefined}
      disabled={disabled}
      onClick={() => { if (!loading) onCheckedChange(!checked); }}
      className={cn(
        'relative inline-flex h-6 w-11 shrink-0 items-center rounded-full border transition-colors duration-(--duration-fast) disabled:cursor-not-allowed disabled:opacity-50',
        checked ? 'border-accent bg-accent' : 'border-line-strong bg-line-strong',
        className,
      )}
    >
      <span
        className={cn(
          'flex size-4 items-center justify-center rounded-full bg-surface shadow-card transition-transform duration-(--duration-fast)',
          checked ? 'translate-x-6' : 'translate-x-1',
        )}
      >
        {loading && <Loader2 aria-hidden="true" className="size-3 animate-spin text-ink-muted motion-reduce:animate-none" />}
      </span>
    </button>
  );
}

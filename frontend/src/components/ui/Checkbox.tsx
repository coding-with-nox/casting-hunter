import { useId } from 'react';
import { Check } from 'lucide-react';
import { cn } from '../../lib/cn';

interface CheckboxProps {
  checked: boolean;
  onCheckedChange: (checked: boolean) => void;
  label: string;
  description?: string;
  disabled?: boolean;
  className?: string;
}

export function Checkbox({ checked, onCheckedChange, label, description, disabled, className }: CheckboxProps) {
  const id = useId();
  return (
    <label htmlFor={id} className={cn('flex min-h-9 cursor-pointer items-start gap-2.5 rounded-md py-1.5', disabled && 'cursor-not-allowed opacity-50', className)}>
      <span className="relative mt-0.5 inline-flex size-5 shrink-0">
        <input
          id={id}
          type="checkbox"
          checked={checked}
          disabled={disabled}
          aria-describedby={description ? `${id}-d` : undefined}
          onChange={e => onCheckedChange(e.target.checked)}
          className="peer absolute inset-0 size-5 cursor-[inherit] appearance-none rounded-sm border border-line-strong bg-surface checked:border-accent checked:bg-accent"
        />
        <Check aria-hidden="true" className="pointer-events-none absolute inset-0.5 size-4 text-accent-ink opacity-0 peer-checked:opacity-100" />
      </span>
      <span className="text-body text-ink">
        {label}
        {description && <span id={`${id}-d`} className="block text-caption text-ink-muted">{description}</span>}
      </span>
    </label>
  );
}

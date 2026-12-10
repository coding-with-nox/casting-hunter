import { useId } from 'react';
import { cn } from '../../lib/cn';

interface RadioOption { value: string; label: string; description?: string; disabled?: boolean }

interface RadioGroupProps {
  legend: string;
  value: string;
  onValueChange: (v: string) => void;
  options: RadioOption[];
  /** Nasconde la legenda alla vista (resta per gli screen reader). */
  hideLegend?: boolean;
  orientation?: 'horizontal' | 'vertical';
  disabled?: boolean;
  className?: string;
}

/** Gruppo di radio nativi: tastiera (frecce) e semantica gestite dal browser. */
export function RadioGroup({ legend, value, onValueChange, options, hideLegend, orientation = 'horizontal', disabled, className }: RadioGroupProps) {
  const name = useId();
  return (
    <fieldset disabled={disabled} className={cn('min-w-0', className)}>
      <legend className={cn('mb-1.5 text-caption font-medium text-ink', hideLegend && 'sr-only')}>{legend}</legend>
      <div className={cn('flex gap-x-4 gap-y-1', orientation === 'vertical' ? 'flex-col' : 'flex-wrap')}>
        {options.map(o => {
          const id = `${name}-${o.value}`;
          return (
            <label
              key={o.value}
              htmlFor={id}
              className={cn('flex min-h-9 cursor-pointer items-start gap-2 py-1.5 pointer-coarse:min-h-10', (o.disabled || disabled) && 'cursor-not-allowed opacity-50')}
            >
              <input
                id={id}
                type="radio"
                name={name}
                value={o.value}
                checked={value === o.value}
                disabled={o.disabled}
                onChange={() => onValueChange(o.value)}
                className="mt-0.5 size-4 shrink-0 appearance-none rounded-full border border-line-strong bg-surface checked:border-4 checked:border-accent"
              />
              <span className="text-body text-ink">
                {o.label}
                {o.description && <span className="block text-caption text-ink-muted">{o.description}</span>}
              </span>
            </label>
          );
        })}
      </div>
    </fieldset>
  );
}

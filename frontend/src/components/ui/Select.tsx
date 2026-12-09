import { forwardRef, type SelectHTMLAttributes } from 'react';
import { ChevronDown } from 'lucide-react';
import { cn } from '../../lib/cn';
import { controlStyles } from './control-styles';

interface SelectProps extends SelectHTMLAttributes<HTMLSelectElement> {
  invalid?: boolean;
  inputSize?: 'sm' | 'md';
  options?: { value: string; label: string; disabled?: boolean }[];
  wrapperClassName?: string;
}

export const Select = forwardRef<HTMLSelectElement, SelectProps>(function Select(
  { invalid, inputSize, options, className, wrapperClassName, children, ...rest },
  ref,
) {
  return (
    <div className={cn('relative flex items-center', wrapperClassName)}>
      <select
        ref={ref}
        aria-invalid={invalid || undefined}
        className={controlStyles({ invalid, size: inputSize, className: cn('appearance-none pr-8', className) })}
        {...rest}
      >
        {options
          ? options.map(o => <option key={o.value} value={o.value} disabled={o.disabled}>{o.label}</option>)
          : children}
      </select>
      <ChevronDown aria-hidden="true" className="pointer-events-none absolute right-2.5 size-4 text-ink-muted" />
    </div>
  );
});

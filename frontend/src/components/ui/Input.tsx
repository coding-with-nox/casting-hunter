import { forwardRef, type InputHTMLAttributes, type ReactNode } from 'react';
import type { LucideIcon } from 'lucide-react';
import { cn } from '../../lib/cn';
import { controlStyles } from './control-styles';

interface InputProps extends InputHTMLAttributes<HTMLInputElement> {
  invalid?: boolean;
  leadingIcon?: LucideIcon;
  trailing?: ReactNode;
  inputSize?: 'sm' | 'md';
  wrapperClassName?: string;
}

export const Input = forwardRef<HTMLInputElement, InputProps>(function Input(
  { invalid, leadingIcon: Icon, trailing, inputSize, className, wrapperClassName, ...rest },
  ref,
) {
  return (
    <div className={cn('relative flex items-center', wrapperClassName)}>
      {Icon && <Icon aria-hidden="true" className="pointer-events-none absolute left-2.5 size-4 text-ink-muted" />}
      <input
        ref={ref}
        aria-invalid={invalid || undefined}
        className={controlStyles({ invalid, size: inputSize, className: cn(!!Icon && 'pl-8', !!trailing && 'pr-10', className) })}
        {...rest}
      />
      {trailing && <div className="absolute right-1 flex items-center">{trailing}</div>}
    </div>
  );
});

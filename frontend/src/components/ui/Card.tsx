import { forwardRef, type HTMLAttributes } from 'react';
import { cn } from '../../lib/cn';

interface CardProps extends HTMLAttributes<HTMLElement> {
  as?: 'div' | 'article' | 'section' | 'li';
  padding?: 'none' | 'sm' | 'md' | 'lg';
  tone?: 'default' | 'sunken' | 'dashed';
  interactive?: boolean;
  selected?: boolean;
}

const paddings = { none: 'p-0', sm: 'p-3', md: 'p-4', lg: 'p-5' };

export const Card = forwardRef<HTMLElement, CardProps>(function Card(
  { as = 'div', padding = 'md', tone = 'default', interactive, selected, className, ...rest },
  ref,
) {
  const Tag = as as 'div';
  return (
    <Tag
      ref={ref as React.Ref<HTMLDivElement>}
      className={cn(
        'relative rounded-lg border',
        tone === 'default' && 'border-line bg-surface shadow-card',
        tone === 'sunken' && 'border-line bg-sunken',
        tone === 'dashed' && 'border-dashed border-line-strong bg-surface',
        interactive && 'transition-colors duration-(--duration-fast) hover:border-line-strong hover:shadow-pop focus-within:border-line-strong',
        selected && 'border-accent bg-accent-soft/40',
        paddings[padding],
        className,
      )}
      {...rest}
    />
  );
});

export function CardHeader({ className, ...rest }: HTMLAttributes<HTMLDivElement>) {
  return <div className={cn('mb-3 flex items-start justify-between gap-3', className)} {...rest} />;
}

export function CardTitle({ as: Tag = 'h3', className, ...rest }: HTMLAttributes<HTMLHeadingElement> & { as?: 'h2' | 'h3' | 'h4' }) {
  return <Tag className={cn('font-display text-h3 text-ink', className)} {...rest} />;
}

export function CardContent({ className, ...rest }: HTMLAttributes<HTMLDivElement>) {
  return <div className={cn(className)} {...rest} />;
}

export function CardFooter({ className, ...rest }: HTMLAttributes<HTMLDivElement>) {
  return <div className={cn('mt-4 flex items-center gap-2 border-t border-line pt-3', className)} {...rest} />;
}

import { useEffect, useRef, type ReactNode } from 'react';
import { NavLink } from 'react-router';
import * as RadixTabs from '@radix-ui/react-tabs';
import type { LucideIcon } from 'lucide-react';
import { cn } from '../../lib/cn';

type Variant = 'underline' | 'segmented';

const listStyles: Record<Variant, string> = {
  underline: 'flex gap-1 border-b border-line',
  segmented: 'inline-flex gap-0.5 rounded-md bg-sunken p-0.5',
};

function itemStyles(variant: Variant, active: boolean, size: 'sm' | 'md' = 'md') {
  const pad = size === 'sm' ? 'h-8 px-3' : 'h-10 px-4';
  if (variant === 'underline') {
    return cn(
      'relative -mb-px inline-flex shrink-0 items-center gap-2 border-b-2 text-body transition-colors duration-(--duration-fast)',
      pad,
      active ? 'border-accent font-semibold text-ink' : 'border-transparent font-medium text-ink-muted-strong hover:text-ink',
    );
  }
  return cn(
    'inline-flex shrink-0 items-center gap-2 rounded-sm text-body transition-colors duration-(--duration-fast)',
    size === 'sm' ? 'h-7 px-3' : 'h-8 px-3',
    active ? 'bg-surface font-semibold text-ink shadow-card' : 'font-medium text-ink-muted-strong hover:text-ink',
  );
}

interface TabItem { value: string; label: string; icon?: LucideIcon; count?: number; disabled?: boolean }

interface TabsProps {
  value: string;
  onValueChange: (v: string) => void;
  items: TabItem[];
  variant?: Variant;
  size?: 'sm' | 'md';
  'aria-label': string;
  children?: ReactNode;
}

export function Tabs({ value, onValueChange, items, variant = 'underline', size = 'md', children, ...rest }: TabsProps) {
  return (
    <RadixTabs.Root value={value} onValueChange={onValueChange}>
      <div className="fade-x overflow-x-auto">
        <RadixTabs.List aria-label={rest['aria-label']} className={listStyles[variant]}>
          {items.map(({ value: v, label, icon: Icon, count, disabled }) => (
            <RadixTabs.Trigger key={v} value={v} disabled={disabled} className={itemStyles(variant, v === value, size)}>
              {Icon && <Icon aria-hidden="true" className="size-4" />}
              {label}
              {count !== undefined && <span className="text-caption tabular-nums text-ink-muted-strong">{count}</span>}
            </RadixTabs.Trigger>
          ))}
        </RadixTabs.List>
      </div>
      {children}
    </RadixTabs.Root>
  );
}

export function TabsContent({ className, ...rest }: RadixTabs.TabsContentProps) {
  return <RadixTabs.Content tabIndex={0} className={cn('pt-4', className)} {...rest} />;
}

interface TabNavProps {
  items: { to: string; label: string; icon?: LucideIcon; end?: boolean }[];
  'aria-label': string;
  variant?: Variant;
}

/** Sotto-pagine con URL: link di navigazione, non ruoli tab. */
export function TabNav({ items, variant = 'underline', ...rest }: TabNavProps) {
  const navRef = useRef<HTMLElement>(null);

  // Porta in vista la voce attiva (overflow orizzontale su schermi stretti).
  useEffect(() => {
    navRef.current?.querySelector('[aria-current="page"]')?.scrollIntoView({ block: 'nearest', inline: 'nearest' });
  });

  return (
    <nav ref={navRef} aria-label={rest['aria-label']} className="fade-x overflow-x-auto">
      <ul className={listStyles[variant]}>
        {items.map(({ to, label, icon: Icon, end }) => (
          <li key={to}>
            <NavLink to={to} end={end} className={({ isActive }) => itemStyles(variant, isActive)}>
              {Icon && <Icon aria-hidden="true" className="size-4" />}
              {label}
            </NavLink>
          </li>
        ))}
      </ul>
    </nav>
  );
}

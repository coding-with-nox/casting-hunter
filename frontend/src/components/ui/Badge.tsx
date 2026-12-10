import type { ReactNode } from 'react';
import type { LucideIcon } from 'lucide-react';
import { cn } from '../../lib/cn';
import { toneOutline, toneSoft, type Tone } from './badge-styles';

interface BadgeProps {
  tone?: Tone;
  variant?: 'soft' | 'outline';
  size?: 'sm' | 'md';
  icon?: LucideIcon;
  className?: string;
  children: ReactNode;
}

export function Badge({ tone = 'neutral', variant = 'soft', size = 'sm', icon: Icon, className, children }: BadgeProps) {
  return (
    <span
      className={cn(
        'inline-flex items-center gap-1 rounded-full text-caption font-medium',
        size === 'sm' ? 'px-2 py-0.5' : 'px-2.5 py-1',
        variant === 'soft' ? toneSoft[tone] : toneOutline[tone],
        className,
      )}
    >
      {Icon && <Icon aria-hidden="true" className="size-3.5 shrink-0" />}
      {children}
    </span>
  );
}

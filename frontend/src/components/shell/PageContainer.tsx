import type { ReactNode } from 'react';
import { cn } from '../../lib/cn';

export function PageContainer({ variant = 'default', children, className }: { variant?: 'default' | 'wide'; children: ReactNode; className?: string }) {
  return (
    <div className={cn('mx-auto w-full px-4 py-6 md:px-6 xl:px-8', variant === 'default' && 'max-w-content', className)}>
      {children}
    </div>
  );
}

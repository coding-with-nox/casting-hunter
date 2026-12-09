import { cn } from '../../lib/cn';

interface SkeletonProps {
  shape?: 'text' | 'rect' | 'circle';
  lines?: number;
  width?: string;
  height?: string;
  className?: string;
}

export function Skeleton({ shape = 'rect', lines = 1, width, height, className }: SkeletonProps) {
  if (shape === 'text') {
    return (
      <span aria-hidden="true" className="flex flex-col gap-2">
        {Array.from({ length: lines }).map((_, i) => (
          <span
            key={i}
            className={cn('skeleton block h-3.5 rounded-sm', className)}
            style={{ width: i === lines - 1 && lines > 1 ? '60%' : width ?? '100%' }}
          />
        ))}
      </span>
    );
  }
  return (
    <span
      aria-hidden="true"
      className={cn('skeleton block', shape === 'circle' ? 'rounded-full' : 'rounded-md', className)}
      style={{ width, height: height ?? (shape === 'circle' ? width : undefined) }}
    />
  );
}

/** Contenitore di una regione in caricamento: un solo annuncio per lo screen reader. */
export function LoadingRegion({ label = 'Caricamento…', className, children }: { label?: string; className?: string; children: React.ReactNode }) {
  return (
    <div aria-busy="true" className={className}>
      <span role="status" className="sr-only">{label}</span>
      {children}
    </div>
  );
}

export function CastingCardSkeleton() {
  return (
    <div aria-hidden="true" className="flex h-72 flex-col gap-3 rounded-lg border border-line bg-surface p-4 shadow-card">
      <Skeleton shape="text" width="80%" />
      <div className="flex gap-2"><Skeleton width="5rem" height="1.25rem" className="rounded-full" /><Skeleton width="4rem" height="1.25rem" className="rounded-full" /></div>
      <Skeleton height="3.25rem" />
      <Skeleton shape="text" lines={2} />
      <Skeleton height="2.25rem" className="mt-auto" />
    </div>
  );
}

export function BandoListItemSkeleton() {
  return (
    <div aria-hidden="true" className="flex flex-col gap-3 rounded-lg border border-line bg-surface p-4">
      <Skeleton shape="text" width="60%" />
      <Skeleton shape="text" lines={2} />
      <div className="flex gap-2"><Skeleton width="4rem" height="1.25rem" className="rounded-full" /><Skeleton width="5rem" height="1.25rem" className="rounded-full" /></div>
    </div>
  );
}

export function KpiSkeleton() {
  return (
    <div aria-hidden="true" className="flex flex-col gap-2 rounded-xl border border-line bg-surface p-4 shadow-card">
      <Skeleton width="50%" height="0.875rem" />
      <Skeleton width="35%" height="2rem" />
    </div>
  );
}

export function DetailSkeleton() {
  return (
    <div aria-hidden="true" className="flex flex-col gap-4">
      <Skeleton height="2.5rem" />
      <Skeleton height="4rem" />
      <Skeleton shape="text" lines={5} />
    </div>
  );
}

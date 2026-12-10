import { Skeleton } from '../ui/Skeleton';

export function CardSkeleton() {
  return (
    <div aria-hidden="true" className="flex flex-col gap-2 rounded-lg border border-line bg-surface p-3">
      <Skeleton shape="text" width="70%" />
      <Skeleton width="4rem" height="1.25rem" className="rounded-full" />
      <Skeleton shape="text" width="40%" />
    </div>
  );
}

import type { ReactNode } from 'react';

export interface DetailItem { label: string; value: ReactNode | null | undefined }

/** Elenco di definizioni: i campi assenti mostrano "Non indicato", mai valori finti. */
export function DetailList({ items }: { items: DetailItem[] }) {
  return (
    <dl className="grid grid-cols-[minmax(0,9rem)_minmax(0,1fr)] gap-x-3 gap-y-2 text-body">
      {items.map(({ label, value }) => (
        <div key={label} className="contents">
          <dt className="text-ink-muted">{label}</dt>
          <dd className="min-w-0 break-words text-ink">
            {value === null || value === undefined || value === '' ? <span className="text-ink-muted">Non indicato</span> : value}
          </dd>
        </div>
      ))}
    </dl>
  );
}

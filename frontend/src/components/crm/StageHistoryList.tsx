import type { StageChange } from '../../api/crmTypes';
import { formatDateTime } from '../../lib/crm-format';
import { StageBadge } from './badges';
import { useCrm } from '../../context/crm-context';

export function StageHistoryList({ history }: { history: StageChange[] }) {
  const { meta, labelOf } = useCrm();
  const items = [...history].sort((a, b) => b.changedAt.localeCompare(a.changedAt));
  return (
    <ol className="flex flex-col gap-3">
      {items.map(h => (
        <li key={h.id} className="rounded-lg border border-line bg-surface p-3">
          <p className="flex flex-wrap items-center gap-2 text-body text-ink">
            {h.fromStage === null
              ? <>Trattativa creata in <StageBadge stage={h.toStage} /></>
              : <>Da «{labelOf(meta.stages, h.fromStage)}» a <StageBadge stage={h.toStage} /></>}
          </p>
          <p className="mt-1 text-caption text-ink-muted">
            <time dateTime={h.changedAt}>{formatDateTime(h.changedAt)}</time>
          </p>
          {h.note && h.note !== 'Creazione' && <p className="mt-1 text-body text-ink">Nota: {h.note}</p>}
        </li>
      ))}
    </ol>
  );
}

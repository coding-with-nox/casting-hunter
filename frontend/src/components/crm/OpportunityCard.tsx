import type { CrmLabel, OpportunitySummary, StageKey } from '../../api/crmTypes';
import { useCrm } from '../../context/crm-context';
import { cn } from '../../lib/cn';
import { formatCurrency } from '../../lib/crm-format';
import { Badge } from '../ui/Badge';
import { Card } from '../ui/Card';
import { DueBadge, NoActionBadge, PriorityBadge, ReliabilityBadge } from './badges';
import { MoveToStageMenu } from './MoveToStageMenu';

interface Props {
  opportunity: OpportunitySummary;
  stages: CrmLabel<StageKey>[];
  showProject: boolean;
  highlighted?: boolean;
  onOpen: (id: string) => void;
  onRequestMove: (opp: OpportunitySummary, to: StageKey) => void;
  onAddActivity: (opp: OpportunitySummary) => void;
}

export function OpportunityCard({ opportunity: o, stages, showProject, highlighted, onOpen, onRequestMove, onAddActivity }: Props) {
  const { campaigns } = useCrm();
  const camp = campaigns.find(c => c.id === o.campaignId);
  return (
    <Card as="li" padding="sm" interactive className={cn(highlighted && 'bg-accent-soft')}>
      <div className="flex items-start justify-between gap-1">
        <button
          type="button"
          data-opp-id={o.id}
          onClick={() => onOpen(o.id)}
          className="line-clamp-2 min-w-0 rounded-sm text-left text-body font-medium text-ink after:absolute after:inset-0 after:rounded-lg focus-visible:outline-none focus-visible:after:outline-2 focus-visible:after:outline-offset-2 focus-visible:after:outline-focus"
        >
          {o.organizationName}
        </button>
        <MoveToStageMenu
          stages={stages} currentStage={o.stage} organizationName={o.organizationName}
          onSelect={to => onRequestMove(o, to)} onOpen={() => onOpen(o.id)} onAddActivity={() => onAddActivity(o)}
          className="relative z-10 -mr-1 -mt-1"
        />
      </div>
      <div className="mt-1.5 flex flex-wrap items-center gap-1.5">
        <PriorityBadge priority={o.priority} />
        {o.organizationReliability && <ReliabilityBadge value={o.organizationReliability} size="sm" />}
        {showProject && <Badge tone="neutral" variant="outline">{camp?.productionTitle ?? o.campaignName}</Badge>}
      </div>
      <p className="mt-2 font-display text-body-lg tabular-nums text-ink">
        {formatCurrency(o.expectedValue) ?? <span className="font-sans text-body text-ink-muted">Valore da definire</span>}
      </p>
      <div className="mt-2 flex flex-wrap items-center gap-1.5">
        {o.nextAction ? (
          <>
            <DueBadge dueAt={o.nextActionDate} />
            <span className="min-w-0 max-w-full truncate text-caption text-ink-muted">{o.nextAction}</span>
          </>
        ) : <NoActionBadge />}
      </div>
    </Card>
  );
}

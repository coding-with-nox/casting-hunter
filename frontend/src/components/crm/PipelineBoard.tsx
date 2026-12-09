import type { ReactNode } from 'react';
import { ChevronRight, ChevronsLeft, ChevronsRight } from 'lucide-react';
import type { CrmLabel, OpportunitySummary, StageKey } from '../../api/crmTypes';
import { cn } from '../../lib/cn';
import { formatCurrency } from '../../lib/crm-format';
import { splitStages } from '../../lib/crm-stages';
import { Badge } from '../ui/Badge';
import { Button } from '../ui/Button';
import { IconButton } from '../ui/IconButton';
import { CardSkeleton } from './CardSkeleton';
import { OpportunityCard } from './OpportunityCard';

export interface BoardProps {
  stages: CrmLabel<StageKey>[];
  /** Trattative già filtrate, raggruppate per fase. */
  byStage: Map<StageKey, OpportunitySummary[]>;
  /** Totale per fase prima dei filtri (per "3/6"). */
  totalByStage: Map<StageKey, number>;
  filtered: boolean;
  loading: boolean;
  showProject: boolean;
  highlightedId: string | null;
  collapsed: string[];
  onToggleCollapsed: (key: StageKey) => void;
  compactEmpty: boolean;
  tailOpen: boolean;
  onToggleTail: (open: boolean) => void;
  onOpen: (id: string) => void;
  onRequestMove: (o: OpportunitySummary, to: StageKey) => void;
  onAddActivity: (o: OpportunitySummary) => void;
}

export function CardList({ items, filtered, loading, ...card }: Pick<BoardProps, 'stages' | 'showProject' | 'highlightedId' | 'onOpen' | 'onRequestMove' | 'onAddActivity'> & { items: OpportunitySummary[]; filtered: boolean; loading: boolean }) {
  if (loading) return <div className="flex flex-col gap-2" aria-hidden="true">{[0, 1, 2].map(i => <CardSkeleton key={i} />)}</div>;
  if (items.length === 0) {
    return (
      <p className="rounded-lg border border-dashed border-line-strong p-3 text-caption text-ink-muted-strong">
        {filtered ? 'Nessuna corrispondenza' : 'Nessuna trattativa'}
      </p>
    );
  }
  return (
    <ul role="list" className="flex flex-col gap-2">
      {items.map(o => (
        <OpportunityCard key={o.id} opportunity={o} stages={card.stages} showProject={card.showProject}
          highlighted={card.highlightedId === o.id} onOpen={card.onOpen} onRequestMove={card.onRequestMove} onAddActivity={card.onAddActivity} />
      ))}
    </ul>
  );
}

function sumValue(items: OpportunitySummary[]): number | null {
  const withValue = items.filter(i => i.expectedValue !== null);
  return withValue.length === 0 ? null : withValue.reduce((s, i) => s + (i.expectedValue ?? 0), 0);
}

function StageColumn({ stage, order, props, isCollapsed }: { stage: CrmLabel<StageKey>; order: number; props: BoardProps; isCollapsed: boolean }) {
  const items = props.byStage.get(stage.key) ?? [];
  const total = props.totalByStage.get(stage.key) ?? 0;
  const value = sumValue(items);
  const countText = props.filtered ? `${items.length}/${total}` : String(items.length);

  if (isCollapsed) {
    return (
      <section aria-labelledby={`col-${stage.key}`} className="w-(--kanban-col-w-collapsed) shrink-0 snap-start">
        <h2 id={`col-${stage.key}`} className="sr-only">{order} {stage.label}</h2>
        <button
          type="button"
          onClick={() => props.onToggleCollapsed(stage.key)}
          aria-label={`Espandi colonna ${stage.label}, ${items.length} trattative`}
          aria-expanded={false}
          className="flex h-40 w-full flex-col items-center gap-2 rounded-xl bg-sunken py-3 text-ink-muted-strong hover:bg-hover"
        >
          <Badge tone="neutral">{countText}</Badge>
          <span className="text-caption [writing-mode:vertical-rl]">{order} {stage.label}</span>
          <ChevronsRight aria-hidden="true" className="mt-auto size-4" />
        </button>
      </section>
    );
  }

  return (
    <section aria-labelledby={`col-${stage.key}`} className="flex w-(--kanban-col-w) shrink-0 snap-start flex-col rounded-xl bg-sunken p-2 md:max-h-[calc(100dvh-var(--topbar-h)-14rem)]">
      <header className="sticky top-0 z-(--z-sticky) mb-2 flex items-start justify-between gap-1 rounded-lg bg-sunken px-1 pb-1">
        <div className="min-w-0">
          <h2 id={`col-${stage.key}`} className="text-body font-semibold text-ink">
            <span className="tabular-nums">{order}</span> {stage.label}
          </h2>
          <p className="mt-0.5 flex items-center gap-2 text-caption text-ink-muted-strong">
            <Badge tone="neutral"><span aria-hidden="true">{countText}</span><span className="sr-only">{props.filtered ? `${items.length} di ${total} trattative` : `${items.length} trattative`}</span></Badge>
            {value !== null && value > 0 && <span className="tabular-nums">{formatCurrency(value)}</span>}
          </p>
        </div>
        <IconButton label={`Comprimi colonna ${stage.label}`} icon={ChevronsLeft} size="sm" aria-expanded onClick={() => props.onToggleCollapsed(stage.key)} />
      </header>
      <div className="min-h-0 flex-1 overflow-y-auto">
        <CardList items={items} filtered={props.filtered} loading={props.loading} stages={props.stages} showProject={props.showProject}
          highlightedId={props.highlightedId} onOpen={props.onOpen} onRequestMove={props.onRequestMove} onAddActivity={props.onAddActivity} />
      </div>
    </section>
  );
}

export function PipelineBoard(props: BoardProps) {
  const { main, tail } = splitStages(props.stages);
  const isCollapsed = (s: CrmLabel<StageKey>) =>
    props.collapsed.includes(s.key) || (props.compactEmpty && (props.byStage.get(s.key)?.length ?? 0) === 0 && !props.loading);
  const tailCount = tail.reduce((n, s) => n + (props.byStage.get(s.key)?.length ?? 0), 0);

  const tailColumns = tail.map((s, i) => <StageColumn key={s.key} stage={s} order={main.length + i + 1} props={props} isCollapsed={isCollapsed(s)} />);
  const content: ReactNode = (
    <>
      {main.map((s, i) => <StageColumn key={s.key} stage={s} order={i + 1} props={props} isCollapsed={isCollapsed(s)} />)}
      {props.tailOpen ? (
        <>
          {tailColumns}
          <div className="shrink-0 self-start">
            <Button variant="ghost" size="sm" aria-expanded onClick={() => props.onToggleTail(false)}>Comprimi gruppo</Button>
          </div>
        </>
      ) : (
        <div className="w-56 shrink-0 snap-start self-start rounded-xl bg-sunken">
          <button
            type="button"
            aria-expanded={false}
            onClick={() => props.onToggleTail(true)}
            aria-label={`Mostra chiuse e in pausa, ${tailCount} trattative: ${tail.map(s => `${s.label} ${props.byStage.get(s.key)?.length ?? 0}`).join(', ')}`}
            className="flex w-full flex-col gap-1 rounded-xl p-3 text-left text-ink-muted-strong hover:bg-hover"
          >
            <span className="flex items-center justify-between text-body font-semibold text-ink">
              Chiuse e in pausa <ChevronRight aria-hidden="true" className="size-4" />
            </span>
            {tail.map(s => (
              <span key={s.key} className="flex items-center justify-between text-caption">
                <span>{s.label}</span><span className="tabular-nums">{props.byStage.get(s.key)?.length ?? 0}</span>
              </span>
            ))}
          </button>
        </div>
      )}
    </>
  );

  return (
    <div
      role="region"
      aria-label="Pipeline, colonne per fase"
      aria-busy={props.loading || undefined}
      tabIndex={0}
      className={cn('flex snap-x snap-proximity items-start gap-(--kanban-gap) overflow-x-auto pb-3')}
    >
      {content}
    </div>
  );
}

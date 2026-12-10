import {
  ArrowDown, ArrowUp, CalendarClock, CalendarOff, CalendarX, CircleAlert, History, Minus, ShieldCheck, TriangleAlert,
} from 'lucide-react';
import type { PriorityKey, ReliabilityKey, StageKey } from '../../api/crmTypes';
import { useCrm } from '../../context/crm-context';
import { dayDiff } from '../../lib/crm-format';
import { stageVisual } from '../../lib/crm-stages';
import { Badge } from '../ui/Badge';

export function StageBadge({ stage, size }: { stage: StageKey; size?: 'sm' | 'md' }) {
  const { meta, labelOf } = useCrm();
  const order = meta.stages.findIndex(s => s.key === stage) + 1;
  const v = stageVisual(stage, order);
  return <Badge tone={v.tone} variant={v.variant} icon={v.icon} size={size}>{labelOf(meta.stages, stage)}</Badge>;
}

export function PriorityBadge({ priority }: { priority: PriorityKey }) {
  const { meta, labelOf } = useCrm();
  const label = labelOf(meta.priorities, priority);
  if (priority === 'Alta') return <Badge tone="accent" icon={ArrowUp}>{label}</Badge>;
  if (priority === 'Bassa') return <Badge tone="neutral" variant="outline" icon={ArrowDown}>{label}</Badge>;
  return <Badge tone="neutral" icon={Minus}>{label}</Badge>;
}

export function ReliabilityBadge({ value, size }: { value: ReliabilityKey; size?: 'sm' | 'md' }) {
  const { meta, labelOf } = useCrm();
  const label = labelOf(meta.reliabilities, value);
  if (value === 'Verificato') return <Badge tone="ok" icon={ShieldCheck} size={size}>{label}</Badge>;
  if (value === 'NonAggiornato') return <Badge tone="gold" icon={History} size={size}>{label}</Badge>;
  return <Badge tone="warn" icon={TriangleAlert} size={size ?? 'md'}>{label}</Badge>;
}

/** Scadenza relativa: sempre icona + testo, mai solo colore. */
export function DueBadge({ dueAt, emptyLabel = 'Senza data' }: { dueAt: string | null | undefined; emptyLabel?: string }) {
  if (!dueAt) return <Badge tone="neutral" icon={CalendarOff}>{emptyLabel}</Badge>;
  const d = dayDiff(dueAt);
  if (d < 0) return <Badge tone="danger" icon={CalendarX}>{d === -1 ? 'Scaduta ieri' : `Scaduta da ${-d} g`}</Badge>;
  if (d === 0) return <Badge tone="warn" icon={CalendarClock}>Oggi</Badge>;
  if (d <= 7) return <Badge tone="gold" icon={CalendarClock}>{d === 1 ? 'Domani' : `Tra ${d} g`}</Badge>;
  return <Badge tone="neutral" icon={CalendarClock}>Tra {d} g</Badge>;
}

export function NoActionBadge() {
  return <Badge tone="warn" variant="outline" icon={CircleAlert}>Nessuna azione pianificata</Badge>;
}

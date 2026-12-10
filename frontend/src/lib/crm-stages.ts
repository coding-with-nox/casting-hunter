import {
  CircleCheck, CircleDashed, CircleDot, CirclePause, CircleX, RotateCcw, type LucideIcon,
} from 'lucide-react';
import type { Tone } from '../components/ui/badge-styles';
import type { CrmLabel, StageKey } from '../api/crmTypes';

export type StageKind = 'open' | 'won' | 'lost' | 'later' | 'paused';

/** Il significato di una fase dipende dalla sua chiave (enum), le etichette arrivano da /meta. */
export function stageKind(key: StageKey): StageKind {
  switch (key) {
    case 'Confermato': return 'won';
    case 'Perso': return 'lost';
    case 'DaRicontattareInFuturo': return 'later';
    case 'Sospeso': return 'paused';
    default: return 'open';
  }
}

export const isTailStage = (key: StageKey) => stageKind(key) === 'lost' || stageKind(key) === 'later' || stageKind(key) === 'paused';
export const isOpenStage = (key: StageKey) => stageKind(key) === 'open';

/** Fasi del flusso principale (1-9) e di coda, nell'ordine ricevuto dall'API. */
export function splitStages(stages: CrmLabel<StageKey>[]) {
  return {
    main: stages.filter(s => !isTailStage(s.key)),
    tail: stages.filter(s => isTailStage(s.key)),
  };
}

export function stageVisual(key: StageKey, order: number): { tone: Tone; variant: 'soft' | 'outline'; icon: LucideIcon } {
  switch (stageKind(key)) {
    case 'won': return { tone: 'ok', variant: 'soft', icon: CircleCheck };
    case 'lost': return { tone: 'danger', variant: 'soft', icon: CircleX };
    case 'later': return { tone: 'warn', variant: 'soft', icon: RotateCcw };
    case 'paused': return { tone: 'neutral', variant: 'outline', icon: CirclePause };
    default:
      if (order <= 2) return { tone: 'neutral', variant: 'soft', icon: CircleDashed };
      if (order <= 6) return { tone: 'info', variant: 'soft', icon: CircleDot };
      return { tone: 'gold', variant: 'soft', icon: CircleDot };
  }
}

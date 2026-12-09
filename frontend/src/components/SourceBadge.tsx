import { Globe, Globe2, MapPin, type LucideIcon } from 'lucide-react';
import type { SourceRegion } from '../api/types';
import { Badge } from './ui/Badge';
import type { Tone } from './ui/badge-styles';

const regionStyle: Record<SourceRegion, { tone: Tone; icon: LucideIcon }> = {
  Italy: { tone: 'neutral', icon: MapPin },
  Europe: { tone: 'info', icon: Globe },
  International: { tone: 'gold', icon: Globe2 },
};

interface Props {
  name: string;
  region: SourceRegion;
}

export function SourceBadge({ name, region }: Props) {
  const { tone, icon } = regionStyle[region];
  return <Badge tone={tone} icon={icon}>{name}</Badge>;
}

import { Check, CircleCheck, CircleX, TriangleAlert, X } from 'lucide-react';
import type { Bando } from '../../api/types';
import { getStatusTone, getUserStatusLabel } from '../../lib/bandi-format';
import { Badge } from '../ui/Badge';

export function BandoStatusBadge({ status }: { status: string }) {
  const tone = getStatusTone(status);
  return (
    <Badge tone={tone} icon={tone === 'danger' ? CircleX : tone === 'warn' ? TriangleAlert : CircleCheck}>{status}</Badge>
  );
}

export function UserStatusBadge({ userStatus, showUnrated = false }: { userStatus: Bando['userStatus']; showUnrated?: boolean }) {
  if (userStatus === 'Considerato') return <Badge tone="ok" icon={Check}>Considerato</Badge>;
  if (userStatus === 'Escluso') return <Badge tone="danger" icon={X}>Escluso</Badge>;
  return showUnrated ? <Badge tone="neutral">{getUserStatusLabel(null)}</Badge> : null;
}

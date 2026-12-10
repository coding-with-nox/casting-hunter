import { useState } from 'react';
import { Download } from 'lucide-react';
import type { Bando } from '../../api/types';
import { formatDate } from '../../lib/bandi-format';
import { Badge } from '../ui/Badge';
import { ButtonExternalLink } from '../ui/Button';
import { DeadlineBadge } from '../ui/DeadlineBadge';
import { Drawer } from '../ui/Drawer';
import { DetailSkeleton } from '../ui/Skeleton';
import { BandoStatusActions } from './BandoStatusActions';
import { BandoStatusBadge, UserStatusBadge } from './BandoStatusBadges';

interface BandoDetailDrawerProps {
  bando: Bando | null;
  loading: boolean;
  open: boolean;
  onClose: () => void;
  onSetUserStatus: (id: string, status: 'Considerato' | 'Escluso' | null) => void;
}

function Info({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div>
      <dt className="text-overline text-ink-muted">{label}</dt>
      <dd className="mt-0.5 text-body text-ink">{children}</dd>
    </div>
  );
}

export function BandoDetailDrawer({ bando, loading, open, onClose, onSetUserStatus }: BandoDetailDrawerProps) {
  // Mantiene l'ultimo bando mostrato durante l'animazione di chiusura.
  const [shown, setShown] = useState<Bando | null>(bando);
  if (bando && bando !== shown) setShown(bando);
  const b = bando ?? shown;

  return (
    <Drawer
      open={open}
      onOpenChange={o => { if (!o) onClose(); }}
      title={b?.title ?? 'Dettaglio bando'}
      description={b?.issuerName}
      size="lg"
      loading={loading && !!b}
      headerExtra={b && (
        <>
          <BandoStatusBadge status={b.status} />
          <UserStatusBadge userStatus={b.userStatus} showUnrated />
          {b.discipline && <Badge tone="info">{b.discipline}</Badge>}
          <Badge>{b.issuerType}</Badge>
          <Badge>{b.isPublic ? 'Pubblico' : 'Privato'}</Badge>
          <Badge variant="outline">Conf. {b.confidenceScore.toFixed(2)}</Badge>
          {b.role && <Badge>{b.role}</Badge>}
        </>
      )}
      footer={b && (
        <>
          <ButtonExternalLink href={b.sourceUrl} variant="primary">Pagina web</ButtonExternalLink>
          {b.applicationUrl && (
            <ButtonExternalLink href={b.applicationUrl} variant="secondary" trailingIcon={Download}>PDF / Candidatura</ButtonExternalLink>
          )}
        </>
      )}
    >
      {!b ? <DetailSkeleton /> : (
        <div className="flex flex-col gap-5">
          <BandoStatusActions userStatus={b.userStatus} onChange={status => onSetUserStatus(b.id, status)} />
          <div className="flex flex-col gap-1.5">
            <DeadlineBadge deadline={b.deadline} size="lg" className="self-start" />
            <p className="text-caption text-ink-muted">Pubblicato il {formatDate(b.publishedAt ?? b.createdAt)}</p>
          </div>
          <dl className="grid grid-cols-1 gap-4 md:grid-cols-2">
            <Info label="Fonte">{b.sourceName}</Info>
            <Info label="Luogo">{b.location ?? 'Non indicato'}</Info>
            <Info label="Tipo ente">{b.issuerType}</Info>
            <Info label="Ruolo">{b.role ?? 'Non indicato'}</Info>
          </dl>
          <section aria-labelledby="bando-desc">
            <h3 id="bando-desc" className="text-overline text-ink-muted">Descrizione</h3>
            <p className="mt-2 whitespace-pre-wrap text-body-lg text-ink">{b.bodyText || 'Non disponibile.'}</p>
          </section>
        </div>
      )}
    </Drawer>
  );
}

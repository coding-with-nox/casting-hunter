import { useRef, useState } from 'react';
import { Check, CircleCheck, FileDiff } from 'lucide-react';
import type { PageChangeEvent } from '../../api/sourcesTypes';
import { fullDateTime, PAGE_CHANGE_CAUTION, urlHost } from '../../lib/sources-format';
import { Alert } from '../ui/Alert';
import { Badge } from '../ui/Badge';
import { Button, ButtonExternalLink } from '../ui/Button';
import { Skeleton } from '../ui/Skeleton';

interface ItemProps {
  event: PageChangeEvent;
  onReview: (id: number) => Promise<unknown>;
  onOpenSource?: (id: number) => void;
  /** Mostra il nome fonte (nel pannello globale) oppure no (nel Drawer fonte). */
  showSource?: boolean;
}

export function PageChangeItem({ event, onReview, onOpenSource, showSource = true }: ItemProps) {
  const [busy, setBusy] = useState(false);
  const when = fullDateTime(event.detectedAt);
  const reviewed = !!event.reviewedAt;
  return (
    <li className="flex flex-col gap-2 border-b border-line py-3 last:border-0 sm:flex-row sm:items-start sm:justify-between">
      <div className="flex min-w-0 items-start gap-3">
        <FileDiff aria-hidden="true" className="mt-0.5 size-5 shrink-0 text-accent-text" />
        <div className="min-w-0">
          <p className="flex flex-wrap items-center gap-x-3 gap-y-1">
            {showSource && (onOpenSource
              ? <button type="button" onClick={() => onOpenSource(event.dataSourceId)} className="rounded-sm text-left font-medium text-ink hover:underline">{event.sourceName}</button>
              : <span className="font-medium text-ink">{event.sourceName}</span>)}
            <span className="text-body text-ink-muted">rilevato <time dateTime={event.detectedAt}>{when}</time></span>
            {reviewed
              ? <Badge tone="neutral" variant="outline" icon={CircleCheck}>Rivisto il {fullDateTime(event.reviewedAt)}</Badge>
              : <Badge tone="accent">Da rivedere</Badge>}
          </p>
          <p className="mt-0.5 break-all text-caption text-ink-muted">{event.title ? `${event.title} · ` : ''}{urlHost(event.url)}</p>
        </div>
      </div>
      <div className="flex gap-2 max-sm:[&>*]:flex-1 sm:shrink-0">
        <ButtonExternalLink size="sm" variant="secondary" href={event.url} aria-label={`Apri pagina: ${event.sourceName}`}>Apri pagina</ButtonExternalLink>
        {!reviewed && (
          <Button
            size="sm" variant="secondary" leadingIcon={Check} loading={busy}
            aria-label={`Segna come rivisto: ${event.sourceName}, ${when ?? ''}`}
            onClick={async () => { setBusy(true); try { await onReview(event.id); } catch { /* toast già mostrato */ } finally { setBusy(false); } }}
          >
            Segna come rivisto
          </Button>
        )}
      </div>
    </li>
  );
}

interface PanelProps {
  events: PageChangeEvent[];
  loading?: boolean;
  error?: { message: string; onRetry: () => void };
  onReview: (id: number) => Promise<unknown>;
  onOpenSource: (id: number) => void;
  onShowAll: () => void;
}

/** Sezione "Cambi pagina da rivedere": si mostra solo se ce ne sono (o in caricamento/errore). */
export function PageChangesPanel({ events, loading, error, onReview, onOpenSource, onShowAll }: PanelProps) {
  const ref = useRef<HTMLElement>(null);
  if (!loading && !error && events.length === 0) return null;
  const shown = events.slice(0, 5);
  const reviewAndMoveFocus = async (id: number) => {
    await onReview(id);
    // Il pulsante premuto sparisce: il focus passa alla riga successiva (o al titolo se la sezione si svuota).
    requestAnimationFrame(() => {
      const next = ref.current?.querySelector<HTMLElement>('button[aria-label^="Segna come rivisto"]');
      (next ?? ref.current?.querySelector<HTMLElement>('h2'))?.focus();
    });
  };
  return (
    <section ref={ref} aria-labelledby="cambi-pagina-titolo" className="rounded-xl border border-line bg-surface p-4 shadow-card">
      <h2 id="cambi-pagina-titolo" tabIndex={-1} className="font-display text-h3 text-ink">
        Cambi pagina da rivedere{!loading && !error ? ` (${events.length})` : ''}
      </h2>
      <p className="mt-0.5 text-body text-ink-muted">{PAGE_CHANGE_CAUTION}</p>
      {error ? (
        <Alert tone="danger" title="Non riesco a caricare i cambi pagina" action={{ label: 'Riprova', onClick: error.onRetry }} className="mt-3">{error.message}</Alert>
      ) : loading ? (
        <div aria-busy="true" className="mt-3 flex flex-col gap-3">
          <span role="status" className="sr-only">Caricamento dei cambi pagina…</span>
          {[0, 1, 2].map(i => <Skeleton key={i} height="2.5rem" />)}
        </div>
      ) : (
        <>
          <ul className="mt-2">
            {shown.map(e => <PageChangeItem key={e.id} event={e} onReview={reviewAndMoveFocus} onOpenSource={onOpenSource} />)}
          </ul>
          {events.length > shown.length && (
            <Button variant="ghost" size="sm" className="mt-2" onClick={onShowAll}>Mostra tutti ({events.length})</Button>
          )}
        </>
      )}
    </section>
  );
}

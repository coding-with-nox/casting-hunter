import { useState } from 'react';
import { CalendarDays, Check, Copy, TriangleAlert } from 'lucide-react';
import { crmApi } from '../../api/crmApi';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { errorMessage } from '../../lib/crm-errors';
import { Alert } from '../ui/Alert';
import { Badge } from '../ui/Badge';
import { Button } from '../ui/Button';
import { Card, CardHeader, CardTitle } from '../ui/Card';
import { ConfirmDialog } from '../ui/Dialog';
import { Field } from '../ui/Field';
import { Input } from '../ui/Input';
import { LoadingRegion, Skeleton } from '../ui/Skeleton';
import { useToast } from '../ui/toast-context';

/** Link segreto del feed calendario (.ics): l'URL è mostrato una sola volta, subito dopo la generazione. */
export function CalendarFeedCard() {
  const { toast } = useToast();
  const q = useCrmQuery(() => crmApi.getCalendarFeed(), 'calendar-feed');
  const [revealedUrl, setRevealedUrl] = useState<string | null>(null);
  const [copied, setCopied] = useState(false);
  const [busy, setBusy] = useState(false);
  const [confirmRotate, setConfirmRotate] = useState(false);
  const [confirmDisable, setConfirmDisable] = useState(false);

  const enabled = q.data?.enabled ?? false;

  const generate = async () => {
    setBusy(true);
    try {
      const feed = await crmApi.rotateCalendarFeed();
      q.setData({ enabled: true, url: null });
      setRevealedUrl(feed.url);
      setCopied(false);
    } catch (e) {
      toast({ tone: 'danger', title: 'Generazione del link non riuscita', description: errorMessage(e) });
    } finally {
      setBusy(false);
    }
  };

  // Lanciano in caso di errore: il ConfirmDialog lo mostra e resta aperto.
  const rotate = async () => {
    const feed = await crmApi.rotateCalendarFeed();
    q.setData({ enabled: true, url: null });
    setRevealedUrl(feed.url);
    setCopied(false);
  };
  const disable = async () => {
    await crmApi.disableCalendarFeed();
    q.setData({ enabled: false, url: null });
    setRevealedUrl(null);
    toast({ tone: 'ok', title: 'Feed calendario disattivato' });
  };

  const copy = async () => {
    if (!revealedUrl) return;
    try {
      await navigator.clipboard.writeText(revealedUrl);
      setCopied(true);
    } catch {
      toast({ tone: 'warn', title: 'Copia non riuscita', description: 'Seleziona il link e copialo a mano.' });
    }
  };

  return (
    <Card as="section" padding="lg" aria-labelledby="set-calfeed">
      <CardHeader>
        <CardTitle id="set-calfeed" as="h2">Feed calendario</CardTitle>
        {q.data && (enabled ? <Badge tone="ok" icon={Check}>Attivo</Badge> : <Badge tone="neutral">Non attivo</Badge>)}
      </CardHeader>
      <p className="mb-4 text-body text-ink-muted">
        Un link segreto per iscrivere il calendario delle repliche e delle attività a Google Calendar, Outlook o Apple Calendar.
      </p>

      {q.error && !q.data ? (
        <Alert tone="danger" title="Non riesco a caricare lo stato del feed" action={{ label: 'Riprova', onClick: q.reload }}>{q.error}</Alert>
      ) : !q.data ? (
        <LoadingRegion label="Caricamento feed calendario…"><Skeleton height="5rem" /></LoadingRegion>
      ) : (
        <div className="flex flex-col gap-4">
          {revealedUrl && (
            <div className="flex flex-col gap-3">
              <div className="flex items-end gap-2">
                <Field label="Link del feed" className="min-w-0 flex-1">
                  <Input readOnly value={revealedUrl} onFocus={e => e.currentTarget.select()} leadingIcon={CalendarDays} />
                </Field>
                <Button variant="secondary" leadingIcon={copied ? Check : Copy} onClick={() => { void copy(); }}>
                  {copied ? 'Copiato' : 'Copia'}
                </Button>
              </div>
              <div role="status" aria-live="polite" className="sr-only">{copied ? 'Link copiato negli appunti' : ''}</div>
              <Alert tone="warn" title="Conservalo: non verrà più mostrato">
                Chi ha questo link può leggere il tuo calendario. Se lo perdi, genera un nuovo link.
              </Alert>
            </div>
          )}

          {!revealedUrl && enabled && (
            <p className="flex items-center gap-1.5 text-caption text-ink-muted">
              <TriangleAlert aria-hidden="true" className="size-3.5" />
              Il link è già stato generato e non può essere mostrato di nuovo. Per ottenerne uno, rigeneralo.
            </p>
          )}

          <div className="flex flex-wrap gap-2">
            {enabled ? (
              <>
                <Button variant="secondary" onClick={() => setConfirmRotate(true)}>Rigenera link</Button>
                <Button variant="ghost" onClick={() => setConfirmDisable(true)}>Disattiva</Button>
              </>
            ) : (
              <Button variant="primary" loading={busy} onClick={() => { void generate(); }}>Genera link</Button>
            )}
          </div>
        </div>
      )}

      <ConfirmDialog
        open={confirmRotate}
        onOpenChange={setConfirmRotate}
        title="Rigenerare il link del calendario?"
        description="Il vecchio link smetterà di funzionare: dovrai aggiornare l'iscrizione in ogni app di calendario."
        confirmLabel="Rigenera link"
        tone="danger"
        onConfirm={rotate}
      />
      <ConfirmDialog
        open={confirmDisable}
        onOpenChange={setConfirmDisable}
        title="Disattivare il feed calendario?"
        description="Il link attuale smetterà di funzionare. Potrai generarne uno nuovo in ogni momento."
        confirmLabel="Disattiva"
        tone="danger"
        onConfirm={disable}
      />
    </Card>
  );
}

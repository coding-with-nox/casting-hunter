import { useState } from 'react';
import { ChevronDown, Copy, FileDiff, History, SearchX } from 'lucide-react';
import { Link } from 'react-router';
import { sourcesApi } from '../../api/sourcesApi';
import type { DataSource, PageChangeEvent } from '../../api/sourcesTypes';
import { useApiQuery } from '../../hooks/useApiQuery';
import { QUEUE_STALL_MS, type RunUiState } from '../../hooks/useSources';
import { cn } from '../../lib/cn';
import { fullDateTime, KIND_LABEL, PAGE_CHANGE_CAUTION, scheduleText, stalledMinutes, urlHost } from '../../lib/sources-format';
import { Alert } from '../ui/Alert';
import { Badge } from '../ui/Badge';
import { Button, ButtonExternalLink } from '../ui/Button';
import { Card, CardTitle } from '../ui/Card';
import { Drawer } from '../ui/Drawer';
import { EmptyState } from '../ui/EmptyState';
import { Skeleton } from '../ui/Skeleton';
import { Switch } from '../ui/Switch';
import { Tabs, TabsContent } from '../ui/Tabs';
import { useToast } from '../ui/toast-context';
import { LicenseCell, OfficialBadge, PolicyBadges, RelTime, RunStatusBadge, SourceHealthBadge } from './badges';
import { DetailList } from './DetailList';
import { PageChangeItem } from './PageChangesPanel';
import { RunHistoryList } from './RunHistoryList';
import { RunNowButton } from './RunNowButton';

export type SourceTab = 'panoramica' | 'run' | 'cambi';

interface Props {
  sourceId: number | null;
  /** Fonte dall'elenco (null se non esiste o l'elenco non è ancora caricato). */
  source: DataSource | null;
  listLoading: boolean;
  tab: SourceTab;
  onTabChange: (t: SourceTab) => void;
  onClose: () => void;
  runState: RunUiState;
  queuedSince: number | null;
  onRunNow: () => void;
  onToggleEnabled: (enabled: boolean) => void;
  onEditSchedule: () => void;
  onReviewChange: (id: number) => Promise<unknown>;
  pageChangesVersion: number;
  onCloseAutoFocus?: (e: Event) => void;
}

export function SourceDrawer(p: Props) {
  const { sourceId, source } = p;
  return (
    <Drawer
      open={sourceId !== null}
      onOpenChange={o => { if (!o) p.onClose(); }}
      size="lg"
      title={source?.name ?? 'Fonte dati'}
      description={source ? `${KIND_LABEL[source.kind]} · ${source.connectorType}` : undefined}
      onCloseAutoFocus={p.onCloseAutoFocus}
      headerExtra={source ? (
        <>
          <SourceHealthBadge value={source.health} size="md" />
          {source.isBuiltIn && <Badge tone="neutral" variant="outline">Integrata</Badge>}
          {source.isOfficial && <OfficialBadge />}
        </>
      ) : undefined}
      footer={source ? (
        <>
          <RunNowButton sourceName={source.name} state={p.runState} disabled={!source.isEnabled} onClick={p.onRunNow} size="md" variant="primary" className="max-sm:order-first max-sm:w-full" />
          <Button variant="secondary" onClick={p.onEditSchedule} className="max-sm:w-full">Modifica pianificazione</Button>
          <span className="flex items-center gap-2 sm:ml-auto">
            <span className="text-body text-ink">Attiva</span>
            <Switch checked={source.isEnabled} onCheckedChange={p.onToggleEnabled} label={`Attiva ${source.name}`} />
          </span>
          {(!source.isEnabled || p.runState === 'running' || p.runState === 'queued') && (
            <p className="basis-full text-caption text-ink-muted">
              Non disponibile: {!source.isEnabled ? 'la fonte è disattivata' : p.runState === 'running' ? 'già in esecuzione' : 'richiesta già in coda'}
            </p>
          )}
        </>
      ) : undefined}
    >
      {p.listLoading && !source ? (
        <div aria-busy="true" className="flex flex-col gap-3"><span role="status" className="sr-only">Caricamento della fonte…</span><Skeleton height="2rem" /><Skeleton height="8rem" /><Skeleton height="8rem" /></div>
      ) : !source ? (
        <EmptyState icon={SearchX} tone="error" variant="compact" title="Fonte non trovata" description="La fonte richiesta non esiste più o l'indirizzo non è corretto." primaryAction={{ label: 'Chiudi', onClick: p.onClose }} />
      ) : (
        <SourceDrawerBody key={source.id} {...p} source={source} />
      )}
    </Drawer>
  );
}

function SourceDrawerBody({ source, tab, onTabChange, queuedSince, runState, onReviewChange, pageChangesVersion }: Props & { source: DataSource }) {
  return (
    <Tabs
      aria-label={`Dettaglio di ${source.name}`}
      value={tab}
      onValueChange={v => onTabChange(v as SourceTab)}
      items={[
        { value: 'panoramica', label: 'Panoramica' },
        { value: 'run', label: 'Storico run' },
        { value: 'cambi', label: 'Cambi pagina', count: source.pendingPageChanges },
      ]}
    >
      <TabsContent value="panoramica"><Overview source={source} runState={runState} queuedSince={queuedSince} /></TabsContent>
      <TabsContent value="run"><RunsTab source={source} runState={runState} /></TabsContent>
      <TabsContent value="cambi"><ChangesTab source={source} onReview={onReviewChange} version={pageChangesVersion} /></TabsContent>
    </Tabs>
  );
}

function ContextAlert({ source, runState, queuedSince }: { source: DataSource; runState: RunUiState; queuedSince: number | null }) {
  const exception =
    source.robotsPolicy === 'Ignore' ? source.robotsExceptionReason
    : source.userAgentPolicy === 'Browser' ? source.userAgentExceptionReason : null;
  if (source.health === 'Failing') {
    return <Alert tone="danger" title="In errore">Fallita {source.consecutiveFailures} volte di fila. Il prossimo tentativo è rallentato automaticamente.{source.lastRun?.error ? ` Ultimo errore: ${source.lastRun.error}` : ''}</Alert>;
  }
  if (source.health === 'Blocked') {
    return <Alert tone="warn" title="Bloccata">Il sito vieta l&apos;accesso automatico (robots.txt). Riprova non prima di 24 ore.</Alert>;
  }
  const stalled = runState === 'queued' ? stalledMinutes(queuedSince, QUEUE_STALL_MS) : null;
  if (stalled !== null) {
    return <Alert tone="warn" title={`In coda da ${stalled} min`}>Il programma di aggiornamento potrebbe non essere attivo. Riprova più tardi.</Alert>;
  }
  if (source.health === 'Stale') {
    return <Alert tone="info" title="Non aggiornata">{source.lastSuccessAt ? `Nessun successo dal ${fullDateTime(source.lastSuccessAt)}. ` : ''}L&apos;ultimo successo è più vecchio di due volte l&apos;intervallo previsto.</Alert>;
  }
  if (source.health === 'Disabled') return <Alert tone="info" title="Disattivata">Non viene eseguita finché non la riattivi.</Alert>;
  if (source.health === 'NeverRun') return <Alert tone="info" title="Mai eseguita">Ancora nessun run: puoi avviarlo a mano.</Alert>;
  if (exception !== null && (source.robotsPolicy === 'Ignore' || source.userAgentPolicy === 'Browser')) {
    return <Alert tone="warn" title="Questa fonte usa un&apos;eccezione">{exception || 'Motivo non indicato.'}</Alert>;
  }
  return null;
}

function Overview({ source, runState, queuedSince }: { source: DataSource; runState: RunUiState; queuedSince: number | null }) {
  const { toast } = useToast();
  const detail = useApiQuery(() => sourcesApi.getSource(source.id), `src:${source.id}`);
  const [techOpen, setTechOpen] = useState(false);
  const attribution = source.license.notes?.trim();
  const licenseName = source.license.name?.trim();
  const full = detail.data ?? source;

  const copy = async () => {
    try {
      await navigator.clipboard.writeText(attribution ?? '');
      toast({ tone: 'ok', title: 'Testo copiato' });
    } catch {
      toast({ tone: 'warn', title: 'Non riesco a copiare il testo', description: 'Selezionalo e copialo a mano.' });
    }
  };

  return (
    <div className="@container flex flex-col gap-4">
      <ContextAlert source={source} runState={runState} queuedSince={queuedSince} />
      <div className="grid grid-cols-1 gap-4 @2xl:grid-cols-2">
        <Card as="section" aria-labelledby="src-origine">
          <CardTitle id="src-origine" className="mb-3">Origine</CardTitle>
          <DetailList items={[
            { label: 'Indirizzo', value: source.baseUrl ? <ButtonExternalLink variant="ghost" size="sm" href={source.baseUrl} className="-ml-3">{urlHost(source.baseUrl)}</ButtonExternalLink> : null },
            { label: 'Regione', value: source.regione },
            { label: 'Categoria', value: source.category },
            { label: 'Priorità', value: source.priority },
            { label: 'Ufficiale', value: source.isOfficial ? 'Sì' : 'No' },
            ...(source.callRicorrenteId ? [{ label: 'Call ricorrente', value: <Link className="text-accent-text hover:underline" to={`/bandi/call-ricorrenti?call=${source.callRicorrenteId}`}>Apri nel registro</Link> }] : []),
          ]} />
        </Card>
        <Card as="section" aria-labelledby="src-pian">
          <CardTitle id="src-pian" className="mb-3">Pianificazione</CardTitle>
          <DetailList items={[
            { label: 'Modalità', value: scheduleText(source) },
            { label: 'Prossimo run', value: !source.isEnabled ? 'Disattivata' : source.scheduleMode === 'Manual' ? 'Solo manuale' : source.nextRunAt ? <><RelTime iso={source.nextRunAt} /> <span className="text-ink-muted">({fullDateTime(source.nextRunAt)})</span></> : null },
            { label: 'Ultimo run', value: source.lastRun ? <span className="inline-flex flex-wrap items-center gap-1.5"><RelTime iso={source.lastRun.at} /><RunStatusBadge value={source.lastRun.status} size="sm" /></span> : 'Mai eseguita' },
            { label: 'Ultimo successo', value: source.lastSuccessAt ? <RelTime iso={source.lastSuccessAt} /> : null },
            { label: 'Fallimenti di fila', value: source.consecutiveFailures },
          ]} />
        </Card>
        <Card as="section" aria-labelledby="src-lic">
          <CardTitle id="src-lic" className="mb-3">Licenza e attribuzione</CardTitle>
          <LicenseCell license={{ name: source.license.name, url: source.license.url }} />
          {attribution ? (
            <Alert tone="info" title="Attribuzione richiesta" className="mt-3">
              <blockquote className="border-l-2 border-line-strong pl-3 text-ink select-text">{attribution}</blockquote>
              <Button variant="ghost" size="sm" leadingIcon={Copy} className="mt-2" onClick={() => { void copy(); }}>Copia testo di attribuzione</Button>
            </Alert>
          ) : !licenseName ? (
            <Alert tone="warn" title="Licenza non indicata" className="mt-3">Verifica le condizioni d&apos;uso prima di riutilizzare i dati.</Alert>
          ) : null}
        </Card>
        <Card as="section" aria-labelledby="src-pol">
          <CardTitle id="src-pol" className="mb-3">Politica di accesso</CardTitle>
          <PolicyBadges robots={source.robotsPolicy} userAgent={source.userAgentPolicy} layout="inline" />
          <div className="mt-3 flex flex-col gap-2 text-body">
            {source.robotsPolicy === 'ReportOnly' && <p className="text-ink-muted">robots.txt: registra le violazioni ma non blocca (transitorio).</p>}
            {source.robotsPolicy === 'Ignore' && <p><span className="font-medium">Motivo (robots.txt):</span> {source.robotsExceptionReason || <span className="text-ink-muted">Non indicato</span>}</p>}
            {source.userAgentPolicy === 'Browser' && <p><span className="font-medium">Motivo (User-Agent):</span> {source.userAgentExceptionReason || <span className="text-ink-muted">Non indicato</span>}</p>}
            <p className="text-ink-muted">Ritardo minimo tra richieste: {full.minDelayMs ?? '—'}{full.minDelayMs !== null && full.minDelayMs !== undefined ? ' ms' : ''}</p>
          </div>
        </Card>
      </div>
      <div className="rounded-lg border border-line">
        <button type="button" aria-expanded={techOpen} onClick={() => setTechOpen(o => !o)} className="flex w-full items-center justify-between rounded-lg px-4 py-3 text-left text-body font-medium text-ink hover:bg-hover">
          Dettagli tecnici (sola lettura)
          <ChevronDown aria-hidden="true" className={cn('size-4 text-ink-muted transition-transform', techOpen && 'rotate-180')} />
        </button>
        {techOpen && (
          <div className="flex flex-col gap-3 border-t border-line px-4 py-3">
            <DetailList items={[{ label: 'Connettore', value: <code>{source.connectorType}</code> }, { label: 'Note', value: full.notes }]} />
            {detail.error ? (
              <Alert tone="warn" title="Opzioni non disponibili" action={{ label: 'Riprova', onClick: detail.reload }}>{detail.error}</Alert>
            ) : detail.loading && !detail.data ? <Skeleton height="4rem" />
            : (
              <pre tabIndex={0} aria-label="Opzioni del connettore" className="max-h-60 overflow-auto rounded-md bg-sunken p-3 text-caption text-ink">{full.optionsJson ? prettyJson(full.optionsJson) : 'Nessuna opzione'}</pre>
            )}
          </div>
        )}
      </div>
    </div>
  );
}

function prettyJson(raw: string): string {
  try { return JSON.stringify(JSON.parse(raw), null, 2); } catch { return raw; }
}

function RunsTab({ source, runState }: { source: DataSource; runState: RunUiState }) {
  const [take, setTake] = useState(20);
  // Si ricarica da sola quando cambia l'ultimo run (polling dell'elenco).
  const q = useApiQuery(() => sourcesApi.getRuns(source.id, take), `runs:${source.id}:${take}:${source.lastRun?.at ?? ''}`);
  if (q.error && !q.data) return <Alert tone="danger" title="Non riesco a caricare lo storico" action={{ label: 'Riprova', onClick: q.reload }}>{q.error}</Alert>;
  if (q.loading && !q.data) {
    return <div aria-busy="true" className="flex flex-col gap-3"><span role="status" className="sr-only">Caricamento dello storico…</span>{[0, 1, 2, 3].map(i => <Skeleton key={i} height="3rem" />)}</div>;
  }
  const runs = q.data ?? [];
  if (runs.length === 0) {
    return (
      <EmptyState icon={History} variant="compact" title="Nessun run registrato" description="Avvia un run manuale per vedere il primo esito.">
        {source.isEnabled && runState === 'idle' ? null : <p className="mt-2 text-caption text-ink-muted">{source.isEnabled ? 'Richiesta già in corso.' : 'La fonte è disattivata.'}</p>}
      </EmptyState>
    );
  }
  return <RunHistoryList runs={runs} canLoadMore={take < 50 && runs.length >= take} onLoadMore={() => setTake(50)} />;
}

function ChangesTab({ source, onReview, version }: { source: DataSource; onReview: (id: number) => Promise<unknown>; version: number }) {
  const q = useApiQuery(() => sourcesApi.getSourcePageChanges(source.id), `chg:${source.id}:${version}:${source.pendingPageChanges}`);
  const [local, setLocal] = useState<Record<number, string>>({});
  if (q.error && !q.data) return <Alert tone="danger" title="Non riesco a caricare i cambi pagina" action={{ label: 'Riprova', onClick: q.reload }}>{q.error}</Alert>;
  if (q.loading && !q.data) {
    return <div aria-busy="true" className="flex flex-col gap-3"><span role="status" className="sr-only">Caricamento dei cambi pagina…</span>{[0, 1, 2].map(i => <Skeleton key={i} height="3rem" />)}</div>;
  }
  const events: PageChangeEvent[] = (q.data ?? []).map(e => (local[e.id] ? { ...e, reviewedAt: local[e.id] } : e));
  return (
    <div>
      <p className="mb-2 text-body text-ink-muted">{PAGE_CHANGE_CAUTION}</p>
      {events.length === 0 ? (
        <EmptyState icon={FileDiff} variant="compact" title="Nessun cambio rilevato" description="Il primo rilievo è solo la base di confronto: genera un cambio solo dal secondo controllo in poi." />
      ) : (
        <ul>
          {events.map(e => (
            <PageChangeItem
              key={e.id} event={e} showSource={false}
              onReview={async id => { await onReview(id); setLocal(prev => ({ ...prev, [id]: new Date().toISOString() })); }}
            />
          ))}
        </ul>
      )}
    </div>
  );
}

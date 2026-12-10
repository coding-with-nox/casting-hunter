import { useMemo, useRef, useState } from 'react';
import { CalendarClock, CalendarX, Check, CircleCheck, ListChecks, Plus, Sparkles, X } from 'lucide-react';
import { crmApi } from '../../api/crmApi';
import type { ActivityOverview, ActivityTypeKey } from '../../api/crmTypes';
import { ActivityFormDialog } from '../../components/crm/ActivityFormDialog';
import { DueBadge } from '../../components/crm/badges';
import { useActivityActions } from '../../components/crm/useActivityActions';
import { PageContainer } from '../../components/shell/PageContainer';
import { PageHeader } from '../../components/shell/PageHeader';
import { Alert } from '../../components/ui/Alert';
import { Badge } from '../../components/ui/Badge';
import { Button } from '../../components/ui/Button';
import { Card } from '../../components/ui/Card';
import { Dialog } from '../../components/ui/Dialog';
import { EmptyState } from '../../components/ui/EmptyState';
import { Field } from '../../components/ui/Field';
import { SearchField } from '../../components/ui/SearchField';
import { Select } from '../../components/ui/Select';
import { LoadingRegion, Skeleton } from '../../components/ui/Skeleton';
import { useToast } from '../../components/ui/toast-context';
import { useCrm } from '../../context/crm-context';
import { useProject } from '../../context/project-context';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { ACTIVITY_ICONS } from '../../lib/crm-activity';
import { errorMessage } from '../../lib/crm-errors';
import { formatDate } from '../../lib/crm-format';
import { activityToRequest } from '../../lib/crm-requests';
import { isOpenStage } from '../../lib/crm-stages';

interface SectionProps {
  id: string;
  title: string;
  hint?: string;
  icon: typeof CalendarX;
  tone: 'danger' | 'default';
  items: ActivityOverview[];
  emptyTitle: string;
  emptyIcon: typeof CalendarX;
  showProject: boolean;
  suggestions?: boolean;
  headingRef?: React.Ref<HTMLHeadingElement>;
  onOpen: (oppId: string) => void;
  onComplete: (a: ActivityOverview) => void;
  onReschedule: (a: ActivityOverview) => void;
  onAccept?: (a: ActivityOverview) => Promise<void>;
  onReject?: (a: ActivityOverview) => Promise<void>;
}

function ActivitySection({
  id, title, hint, icon: Icon, tone, items, emptyTitle, emptyIcon, showProject, suggestions, headingRef,
  onOpen, onComplete, onReschedule, onAccept, onReject,
}: SectionProps) {
  const { meta, labelOf, campaigns } = useCrm();
  const [busy, setBusy] = useState<string | null>(null);
  const run = async (fn: ((a: ActivityOverview) => Promise<void>) | undefined, o: ActivityOverview) => {
    if (!fn) return;
    setBusy(o.activity.id);
    try { await fn(o); } finally { setBusy(null); }
  };
  return (
    <section aria-labelledby={`sec-${id}`} className="flex flex-col gap-2">
      <h2 id={`sec-${id}`} ref={headingRef} tabIndex={-1} className={`flex items-center gap-2 text-h3 font-display outline-none ${tone === 'danger' ? 'text-danger' : 'text-ink'}`}>
        <Icon aria-hidden="true" className="size-5" />
        {title}
        <Badge tone={tone === 'danger' ? 'danger' : 'neutral'}>{items.length}</Badge>
      </h2>
      {hint && <p className="text-caption text-ink-muted">{hint}</p>}
      {items.length === 0 ? (
        <Card padding="none"><EmptyState variant="compact" icon={emptyIcon} title={emptyTitle} headingLevel={3} /></Card>
      ) : (
        <Card padding="none">
          <ul className="divide-y divide-line">
            {items.map(o => {
              const a = o.activity;
              const Ico = ACTIVITY_ICONS[a.type] ?? ACTIVITY_ICONS.Altro;
              const camp = campaigns.find(c => c.id === o.campaignId);
              const isBusy = busy === a.id;
              return (
                <li key={a.id} className="flex flex-col gap-2 p-3 sm:flex-row sm:items-center sm:gap-3">
                  <span aria-hidden="true" className="hidden size-9 shrink-0 items-center justify-center rounded-full bg-sunken text-ink-muted-strong sm:flex"><Ico className="size-4" /></span>
                  <div className="min-w-0 flex-1">
                    <p className="flex flex-wrap items-center gap-2">
                      <button type="button" onClick={() => onOpen(a.opportunityId)} className="rounded-sm text-left font-semibold text-ink hover:underline">{a.title}</button>
                      {a.isNextAction && <Badge tone="accent">Prossima azione</Badge>}
                      {showProject && <Badge tone="neutral" variant="outline">{camp?.productionTitle ?? o.campaignName}</Badge>}
                    </p>
                    <p className="text-caption text-ink-muted">{o.organizationName} · {labelOf(meta.activityTypes, a.type)}</p>
                  </div>
                  <div className="flex items-center gap-2 sm:flex-col sm:items-end sm:gap-1">
                    <DueBadge dueAt={a.dueAt} />
                    {a.dueAt && <time dateTime={a.dueAt} className="text-caption tabular-nums text-ink-muted">{formatDate(a.dueAt)}</time>}
                  </div>
                  {suggestions ? (
                    <div className="grid grid-cols-2 gap-2 sm:flex">
                      <Button variant="primary" size="sm" leadingIcon={Check} loading={isBusy} aria-label={`Accetta il suggerimento: ${a.title}`} onClick={() => { void run(onAccept, o); }}>Accetta</Button>
                      <Button variant="ghost" size="sm" leadingIcon={X} disabled={isBusy} aria-label={`Rifiuta il suggerimento: ${a.title}`} onClick={() => { void run(onReject, o); }}>Rifiuta</Button>
                    </div>
                  ) : (
                    <div className="grid grid-cols-2 gap-2 sm:flex">
                      <Button variant="secondary" size="sm" leadingIcon={Check} aria-label={`Completa: ${a.title}`} onClick={() => onComplete(o)}>Completa</Button>
                      <Button variant="ghost" size="sm" leadingIcon={CalendarClock} aria-label={`Riprogramma: ${a.title}`} onClick={() => onReschedule(o)}>Riprogramma</Button>
                    </div>
                  )}
                </li>
              );
            })}
          </ul>
        </Card>
      )}
    </section>
  );
}

function NewActivityDialog({ onClose, onSaved }: { onClose: () => void; onSaved: () => void }) {
  const { projectCampaignIds } = useCrm();
  const opps = useCrmQuery(() => crmApi.getOpportunities(), 'opps-for-activity');
  const list = useMemo(
    () => (opps.data ?? []).filter(o => isOpenStage(o.stage) && (!projectCampaignIds || projectCampaignIds.includes(o.campaignId))),
    [opps.data, projectCampaignIds],
  );
  if (!opps.data) {
    return (
      <Dialog open nested onOpenChange={o => { if (!o) onClose(); }} title="Nuova attività">
        {opps.error
          ? <Alert tone="danger" title="Non riesco a caricare le trattative" action={{ label: 'Riprova', onClick: opps.reload }}>{opps.error}</Alert>
          : <LoadingRegion label="Caricamento trattative…"><Skeleton height="2.5rem" /></LoadingRegion>}
      </Dialog>
    );
  }
  if (list.length === 0) {
    return (
      <Dialog open nested onOpenChange={o => { if (!o) onClose(); }} title="Nuova attività">
        <EmptyState variant="compact" icon={ListChecks} title="Nessuna trattativa aperta" description="Le attività si collegano a una trattativa: creane una dalla pipeline." primaryAction={{ label: 'Chiudi', onClick: onClose }} />
      </Dialog>
    );
  }
  return <ActivityFormDialog opportunities={list} onClose={onClose} onSaved={onSaved} />;
}

export function ActivitiesPage() {
  const { meta, projectCampaignIds, version, invalidate, openOpportunity } = useCrm();
  const { project, projectId } = useProject();
  const { toast } = useToast();
  const [qText, setQText] = useState('');
  const [type, setType] = useState<ActivityTypeKey | ''>('');
  const [creating, setCreating] = useState(false);
  const [announce, setAnnounce] = useState('');
  const firstRef = useRef<HTMLHeadingElement>(null);

  const todo = useCrmQuery(() => crmApi.getTodo(), `todo:${version}`);
  const actions = useActivityActions(msg => { setAnnounce(msg); invalidate(); requestAnimationFrame(() => firstRef.current?.focus()); });

  const filter = (list: ActivityOverview[] | undefined) => (list ?? []).filter(o =>
    (!projectCampaignIds || projectCampaignIds.includes(o.campaignId))
    && (!type || o.activity.type === type)
    && (!qText || `${o.activity.title} ${o.organizationName}`.toLowerCase().includes(qText.toLowerCase())));

  const t = todo.data;
  const all = [...(t?.overdue ?? []), ...(t?.today ?? []), ...(t?.week ?? [])];
  const real = (l: ActivityOverview[] | undefined) => filter((l ?? []).filter(o => !o.activity.isSuggested));
  const groups = { suggested: filter(all.filter(o => o.activity.isSuggested)), overdue: real(t?.overdue), today: real(t?.today), week: real(t?.week) };

  const total = groups.suggested.length + groups.overdue.length + groups.today.length + groups.week.length;
  const loading = todo.loading && !todo.data;
  const rawTotal = todo.data ? todo.data.overdue.length + todo.data.today.length + todo.data.week.length : 0;
  const filtering = qText !== '' || type !== '';
  const title = projectId === 'tutti' ? 'Da fare · Tutti i progetti' : `Da fare · ${project.name}`;
  const showProject = projectId === 'tutti';
  const resetFilters = () => { setQText(''); setType(''); };

  const handlers = {
    onOpen: (id: string) => openOpportunity(id, 'attivita'),
    onComplete: (o: ActivityOverview) => actions.complete(o.activity, `${o.activity.title} · ${o.organizationName}`),
    onReschedule: (o: ActivityOverview) => actions.reschedule(o.activity, `${o.activity.title} · ${o.organizationName}`),
  };

  const accept = async (o: ActivityOverview) => {
    try {
      await crmApi.acceptActivity(o.activity.opportunityId, o.activity.id);
      setAnnounce(`Suggerimento accettato: ${o.activity.title}`);
      toast({ tone: 'ok', title: 'Suggerimento accettato', description: o.activity.title });
      invalidate();
    } catch (e) { toast({ tone: 'danger', title: 'Non riesco ad accettare', description: errorMessage(e) }); }
  };
  const reject = async (o: ActivityOverview) => {
    try {
      await crmApi.updateActivity(o.activity.opportunityId, o.activity.id, activityToRequest(o.activity, { status: 'Annullata' }));
      setAnnounce(`Suggerimento rifiutato: ${o.activity.title}`);
      toast({ tone: 'ok', title: 'Suggerimento rifiutato' });
      invalidate();
    } catch (e) { toast({ tone: 'danger', title: 'Non riesco a rifiutare', description: errorMessage(e) }); }
  };

  return (
    <PageContainer>
      <PageHeader
        title={title}
        meta={loading || todo.error ? undefined : `${total} da fare · ${groups.overdue.length} scadute`}
        actions={<Button variant="primary" leadingIcon={Plus} onClick={() => setCreating(true)}>Nuova attività</Button>}
      />

      {todo.error && !todo.data ? (
        <Alert tone="danger" title="Non riesco a caricare le attività" action={{ label: 'Riprova', onClick: todo.reload }}>{todo.error}</Alert>
      ) : loading ? (
        <LoadingRegion label="Caricamento delle attività…" className="flex flex-col gap-6">
          {[0, 1].map(s => <div key={s} className="flex flex-col gap-2"><Skeleton width="10rem" height="1.5rem" />{[0, 1, 2].map(i => <Skeleton key={i} height="3.5rem" />)}</div>)}
        </LoadingRegion>
      ) : rawTotal === 0 ? (
        <EmptyState
          variant="page" icon={ListChecks} title="Nessuna attività da fare"
          description="Pianifica un follow-up o registra un contatto dalla scheda di una trattativa."
          primaryAction={{ label: 'Nuova attività', onClick: () => setCreating(true) }}
          secondaryAction={{ label: 'Vai alla pipeline', to: '/distribuzione/pipeline' }}
        />
      ) : (
        <div className="flex flex-col gap-6">
          <div className="flex flex-wrap items-end gap-3">
            <SearchField label="Cerca attività" placeholder="Cerca attività…" value={qText} onChange={setQText} className="w-full sm:w-72" />
            <Field label="Tipo" hideLabel>
              <Select value={type} onChange={e => setType(e.target.value as ActivityTypeKey | '')} aria-label="Tipo">
                <option value="">Tipo: tutti</option>
                {meta.activityTypes.map(t => <option key={t.key} value={t.key}>{t.label}</option>)}
              </Select>
            </Field>
            {filtering && <Button variant="ghost" size="sm" onClick={resetFilters}>Reimposta filtri</Button>}
          </div>
          {filtering && total === 0 ? (
            <EmptyState variant="inline" live icon={ListChecks} title="Nessuna attività con questi filtri" primaryAction={{ label: 'Reimposta filtri', onClick: resetFilters }} />
          ) : (
            <>
              {groups.suggested.length > 0 && (
                <ActivitySection id="suggested" title="Suggerimenti di follow-up" icon={Sparkles} tone="default" items={groups.suggested}
                  hint="Proposte automatiche: nulla viene inviato. Accettale per pianificarle, oppure rifiutale."
                  suggestions onAccept={accept} onReject={reject} headingRef={firstRef}
                  emptyTitle="Nessun suggerimento" emptyIcon={Sparkles} showProject={showProject} {...handlers} />
              )}
              <ActivitySection id="overdue" title="Scadute" icon={CalendarX} tone="danger" items={groups.overdue}
                emptyTitle="Nessuna attività scaduta" emptyIcon={CircleCheck} showProject={showProject} {...handlers} />
              <ActivitySection id="today" title="Oggi" icon={CalendarClock} tone="default" items={groups.today}
                emptyTitle="Niente in scadenza oggi" emptyIcon={CircleCheck} showProject={showProject} {...handlers} />
              <ActivitySection id="week" title="Prossimi 7 giorni" icon={CalendarClock} tone="default" items={groups.week}
                emptyTitle="Niente in programma nei prossimi 7 giorni" emptyIcon={CalendarClock} showProject={showProject} {...handlers} />
            </>
          )}
        </div>
      )}
      <span role="status" className="sr-only">{announce}</span>
      {actions.dialogs}
      {creating && (
        <NewActivityDialog
          onClose={() => setCreating(false)}
          onSaved={() => { setCreating(false); invalidate(); toast({ tone: 'ok', title: 'Attività aggiunta' }); }}
        />
      )}
    </PageContainer>
  );
}

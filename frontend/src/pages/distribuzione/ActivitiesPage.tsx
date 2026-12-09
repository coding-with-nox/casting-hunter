import { useMemo, useRef, useState } from 'react';
import { CalendarClock, CalendarX, Check, CircleCheck, ListChecks, Plus } from 'lucide-react';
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
import { formatDate } from '../../lib/crm-format';
import { isOpenStage } from '../../lib/crm-stages';

interface SectionProps {
  id: string;
  title: string;
  icon: typeof CalendarX;
  tone: 'danger' | 'default';
  items: ActivityOverview[];
  emptyTitle: string;
  emptyIcon: typeof CalendarX;
  showProject: boolean;
  headingRef?: React.Ref<HTMLHeadingElement>;
  onOpen: (oppId: string) => void;
  onComplete: (a: ActivityOverview) => void;
  onReschedule: (a: ActivityOverview) => void;
}

function ActivitySection({ id, title, icon: Icon, tone, items, emptyTitle, emptyIcon, showProject, headingRef, onOpen, onComplete, onReschedule }: SectionProps) {
  const { meta, labelOf, campaigns } = useCrm();
  return (
    <section aria-labelledby={`sec-${id}`} className="flex flex-col gap-2">
      <h2 id={`sec-${id}`} ref={headingRef} tabIndex={-1} className={`flex items-center gap-2 text-h3 font-display outline-none ${tone === 'danger' ? 'text-danger' : 'text-ink'}`}>
        <Icon aria-hidden="true" className="size-5" />
        {title}
        <Badge tone={tone === 'danger' ? 'danger' : 'neutral'}>{items.length}</Badge>
      </h2>
      {items.length === 0 ? (
        <Card padding="none"><EmptyState variant="compact" icon={emptyIcon} title={emptyTitle} headingLevel={3} /></Card>
      ) : (
        <Card padding="none">
          <ul className="divide-y divide-line">
            {items.map(o => {
              const a = o.activity;
              const Ico = ACTIVITY_ICONS[a.type] ?? ACTIVITY_ICONS.Altro;
              const camp = campaigns.find(c => c.id === o.campaignId);
              return (
                <li key={a.id} className="flex flex-col gap-2 p-3 sm:flex-row sm:items-center sm:gap-3">
                  <span aria-hidden="true" className="hidden size-9 shrink-0 items-center justify-center rounded-full bg-sunken text-ink-muted-strong sm:flex"><Ico className="size-4" /></span>
                  <div className="min-w-0 flex-1">
                    <p className="flex flex-wrap items-center gap-2">
                      <button type="button" onClick={() => onOpen(a.opportunityId)} className="rounded-sm text-left font-semibold text-ink hover:underline">{a.title}</button>
                      {showProject && <Badge tone="neutral" variant="outline">{camp?.productionTitle ?? o.campaignName}</Badge>}
                    </p>
                    <p className="text-caption text-ink-muted">{o.organizationName} · {labelOf(meta.activityTypes, a.type)}</p>
                  </div>
                  <div className="flex items-center gap-2 sm:flex-col sm:items-end sm:gap-1">
                    <DueBadge dueAt={a.dueAt} />
                    {a.dueAt && <time dateTime={a.dueAt} className="text-caption tabular-nums text-ink-muted">{formatDate(a.dueAt)}</time>}
                  </div>
                  <div className="grid grid-cols-2 gap-2 sm:flex">
                    <Button variant="secondary" size="sm" leadingIcon={Check} aria-label={`Completa: ${a.title}`} onClick={() => onComplete(o)}>Completa</Button>
                    <Button variant="ghost" size="sm" leadingIcon={CalendarClock} aria-label={`Riprogramma: ${a.title}`} onClick={() => onReschedule(o)}>Riprogramma</Button>
                  </div>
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
  const overdueRef = useRef<HTMLHeadingElement>(null);
  const weekRef = useRef<HTMLHeadingElement>(null);

  const overdue = useCrmQuery(() => crmApi.getActivitiesDue('overdue'), `act-overdue:${version}`);
  const week = useCrmQuery(() => crmApi.getActivitiesDue('week'), `act-week:${version}`);
  const actions = useActivityActions(msg => { setAnnounce(msg); invalidate(); requestAnimationFrame(() => overdueRef.current?.focus()); });

  const apply = (list: ActivityOverview[] | null) => (list ?? []).filter(o =>
    (!projectCampaignIds || projectCampaignIds.includes(o.campaignId))
    && (!type || o.activity.type === type)
    && (!qText || `${o.activity.title} ${o.organizationName}`.toLowerCase().includes(qText.toLowerCase())));
  const overdueItems = useMemo(() => apply(overdue.data), [overdue.data, projectCampaignIds, type, qText]); // eslint-disable-line react-hooks/exhaustive-deps
  const weekItems = useMemo(() => apply(week.data), [week.data, projectCampaignIds, type, qText]); // eslint-disable-line react-hooks/exhaustive-deps

  const loading = (overdue.loading && !overdue.data) || (week.loading && !week.data);
  const error = overdue.error ?? week.error;
  const filtering = qText !== '' || type !== '';
  const totalAll = (apply(overdue.data).length + apply(week.data).length);
  const title = projectId === 'tutti' ? 'Attività · Tutti i progetti' : `Attività · ${project.name}`;
  const showProject = projectId === 'tutti';

  const handlers = {
    onOpen: (id: string) => openOpportunity(id, 'attivita'),
    onComplete: (o: ActivityOverview) => actions.complete(o.activity, `${o.activity.title} · ${o.organizationName}`),
    onReschedule: (o: ActivityOverview) => actions.reschedule(o.activity, `${o.activity.title} · ${o.organizationName}`),
  };

  return (
    <PageContainer>
      <PageHeader
        title={title}
        meta={loading || error ? undefined : `${overdueItems.length + weekItems.length} da fare · ${overdueItems.length} scadute`}
        actions={<Button variant="primary" leadingIcon={Plus} onClick={() => setCreating(true)}>Nuova attività</Button>}
      />

      {error && !(overdue.data && week.data) ? (
        <Alert tone="danger" title="Non riesco a caricare le attività" action={{ label: 'Riprova', onClick: () => { overdue.reload(); week.reload(); } }}>{error}</Alert>
      ) : loading ? (
        <LoadingRegion label="Caricamento delle attività…" className="flex flex-col gap-6">
          {[0, 1].map(s => <div key={s} className="flex flex-col gap-2"><Skeleton width="10rem" height="1.5rem" />{[0, 1, 2].map(i => <Skeleton key={i} height="3.5rem" />)}</div>)}
        </LoadingRegion>
      ) : (overdue.data?.length ?? 0) + (week.data?.length ?? 0) === 0 ? (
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
            {filtering && <Button variant="ghost" size="sm" onClick={() => { setQText(''); setType(''); }}>Reimposta filtri</Button>}
          </div>
          {filtering && totalAll === 0 ? (
            <EmptyState variant="inline" live icon={ListChecks} title="Nessuna attività con questi filtri" primaryAction={{ label: 'Reimposta filtri', onClick: () => { setQText(''); setType(''); } }} />
          ) : (
            <>
              <ActivitySection id="overdue" title="Scadute" icon={CalendarX} tone="danger" items={overdueItems} headingRef={overdueRef}
                emptyTitle="Nessuna attività scaduta" emptyIcon={CircleCheck} showProject={showProject} {...handlers} />
              <ActivitySection id="week" title="Prossimi 7 giorni" icon={CalendarClock} tone="default" items={weekItems} headingRef={weekRef}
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

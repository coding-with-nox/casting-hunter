import { useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { CalendarClock, Check, Columns3, Pencil } from 'lucide-react';
import { crmApi } from '../../api/crmApi';
import type { Contact, Opportunity, StageKey } from '../../api/crmTypes';
import { opportunityOpener, useCrm, type OpportunityTab } from '../../context/crm-context';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { dayDiff, formatCurrency, formatDate } from '../../lib/crm-format';
import { opportunityToRequest } from '../../lib/crm-requests';
import { Alert } from '../ui/Alert';
import { Badge } from '../ui/Badge';
import { Button } from '../ui/Button';
import { Card, CardHeader, CardTitle } from '../ui/Card';
import { Drawer } from '../ui/Drawer';
import { EmptyState } from '../ui/EmptyState';
import { DetailSkeleton } from '../ui/Skeleton';
import { Tabs, TabsContent } from '../ui/Tabs';
import { useToast } from '../ui/toast-context';
import { ActivityFormDialog } from './ActivityFormDialog';
import { ActivityTimeline } from './ActivityTimeline';
import { DueBadge, PriorityBadge, ReliabilityBadge, StageBadge } from './badges';
import { ContactFormDialog } from './ContactFormDialog';
import { ContactsList } from './ContactsList';
import { errorMessage } from '../../lib/crm-errors';
import { OpportunityFormDialog } from './OpportunityFormDialog';
import { StageBar } from './StageBar';
import { StageChangeDialog } from './StageChangeDialog';
import { StageHistoryList } from './StageHistoryList';
import { EmailDraftDialog, EmailsTab } from './EmailsTab';
import { EngagementsTab } from './EngagementsTab';
import { MaterialsPanel } from './MaterialsPanel';
import { ProposalsTab } from './ProposalsTab';
import { useActivityActions } from './useActivityActions';

type TabKey = OpportunityTab;
const TABS: TabKey[] = ['riepilogo', 'attivita', 'proposte', 'date', 'email', 'storico'];

/** Montato una volta nel layout Distribuzione: la scheda si apre da qualsiasi pagina con `?opp=<id>`. */
export function OpportunityDrawerHost() {
  const [params, setParams] = useSearchParams();
  const id = params.get('opp');
  const rawTab = params.get('tab');
  const tab: TabKey = TABS.includes(rawTab as TabKey) ? (rawTab as TabKey) : 'riepilogo';
  if (!id) return null;
  const update = (fn: (p: URLSearchParams) => void, replace: boolean) =>
    setParams(prev => { const n = new URLSearchParams(prev); fn(n); return n; }, { replace });
  return (
    <OpportunityDrawer
      key={id}
      id={id}
      tab={tab}
      onTabChange={t => update(p => p.set('tab', t), true)}
      onClose={() => update(p => { p.delete('opp'); p.delete('tab'); }, true)}
    />
  );
}

function daysSince(iso: string | undefined): number | null {
  if (!iso) return null;
  return Math.max(0, -dayDiff(iso));
}

function Row({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="flex items-baseline justify-between gap-3 py-1">
      <dt className="text-caption text-ink-muted">{label}</dt>
      <dd className="text-right text-body text-ink">{children}</dd>
    </div>
  );
}

const TBD = <span className="text-ink-muted">Da completare</span>;

function OrganizationCard({ organizationId, name }: { organizationId: string; name: string }) {
  const q = useCrmQuery(() => crmApi.getOrganization(organizationId), `org:${organizationId}`);
  const o = q.data?.organization;
  return (
    <Card as="section" aria-labelledby="sum-org">
      <CardHeader>
        <CardTitle id="sum-org" as="h3">Organizzazione</CardTitle>
        <Link to={`/distribuzione/organizzazioni?org=${organizationId}`} className="text-body text-accent-text hover:underline">Apri scheda</Link>
      </CardHeader>
      <p className="font-semibold text-ink">{name}</p>
      {q.loading && !o ? <p role="status" className="mt-1 text-caption text-ink-muted">Caricamento…</p>
        : q.error ? <p className="mt-1 text-caption text-danger">Dettagli non disponibili</p>
        : o && (
          <div className="mt-1 flex flex-col gap-2">
            <p className="flex flex-wrap gap-1">{o.categories.map(c => <Badge key={c} tone="neutral">{c}</Badge>)}</p>
            <p className="text-caption text-ink-muted">{[o.city && (o.province ? `${o.city} (${o.province})` : o.city), o.region].filter(Boolean).join(', ') || 'Località da completare'}</p>
            <div className="flex flex-wrap items-center gap-2">
              <ReliabilityBadge value={o.reliability} />
              {o.reliability === 'DaVerificare' && <span className="text-caption text-warn-text">Dati non verificati</span>}
            </div>
            {o.verifiedAt && <p className="text-caption text-ink-muted">Verificata il {formatDate(o.verifiedAt)}{o.sourceUrl ? ` · ${o.sourceUrl}` : ''}</p>}
          </div>
        )}
    </Card>
  );
}

interface DrawerProps { id: string; tab: TabKey; onTabChange: (t: TabKey) => void; onClose: () => void }

function OpportunityDrawer({ id, tab, onTabChange, onClose }: DrawerProps) {
  const { meta, invalidate, labelOf } = useCrm();
  const { toast } = useToast();
  const q = useCrmQuery(() => crmApi.getOpportunity(id), `opp:${id}`);
  const detail = q.data?.opportunity.id === id ? q.data : null;

  const [stageDialog, setStageDialog] = useState<{ target: StageKey; allowPick?: boolean } | null>(null);
  const [editing, setEditing] = useState(false);
  const [contactDialog, setContactDialog] = useState<{ contact?: Contact } | null>(null);
  const [newActivity, setNewActivity] = useState(false);
  const [draftOpen, setDraftOpen] = useState(false);

  const refresh = () => { q.reload(); invalidate(); };
  const actions = useActivityActions(() => refresh());
  const opp = detail?.opportunity;
  const stageLabel = (k: StageKey) => labelOf(meta.stages, k);

  const saveOpp = async (o: Opportunity, patch: Parameters<typeof opportunityToRequest>[1]) => {
    const d = await crmApi.updateOpportunity(o.id, opportunityToRequest(o, patch));
    q.setData(d);
    invalidate();
  };

  const openCount = detail?.activities.filter(a => a.status === 'DaFare' || a.status === 'InCorso').length ?? 0;
  const lastEntered = detail ? [...detail.stageHistory].reverse().find(h => h.toStage === detail.opportunity.stage)?.changedAt : undefined;
  const nextActivity = detail?.activities.find(a => a.isNextAction && (a.status === 'DaFare' || a.status === 'InCorso'));
  const contacts = detail?.contacts.map(c => c.contact).filter((c): c is Contact => !!c) ?? [];

  const body = () => {
    if (q.error && !detail) {
      return q.errorStatus === 404
        ? <EmptyState tone="error" icon={Columns3} title="Trattativa non trovata" description="La trattativa non esiste più o il collegamento non è valido." primaryAction={{ label: 'Chiudi', onClick: onClose }} />
        : <div className="p-4"><Alert tone="danger" title="Non riesco a caricare la trattativa" action={{ label: 'Riprova', onClick: q.reload }}>{q.error}</Alert></div>;
    }
    if (!detail || !opp) return <div className="p-4"><DetailSkeleton /></div>;
    return (
      <>
        <StageBar
          stages={meta.stages} currentStage={opp.stage} organizationName={opp.organizationName}
          daysInStage={daysSince(lastEntered)} lossReason={opp.lossReason} disabled={q.loading}
          onAdvance={s => setStageDialog({ target: s })}
          onChangeStage={s => setStageDialog({ target: s })}
          onReopen={() => setStageDialog({ target: 'DaContattare', allowPick: true })}
        />
        <div className="@container px-4 py-4 sm:px-5">
          <Tabs
            value={tab} onValueChange={v => onTabChange(v as TabKey)} aria-label="Sezioni della trattativa"
            items={[
              { value: 'riepilogo', label: 'Riepilogo' },
              { value: 'attivita', label: 'Attività', count: openCount },
              { value: 'proposte', label: 'Proposte' },
              { value: 'date', label: 'Date' },
              { value: 'email', label: 'Email' },
              { value: 'storico', label: 'Storico fasi', count: detail.stageHistory.length },
            ]}
          >
            <TabsContent value="riepilogo">
              <div className="grid grid-cols-1 gap-4 @2xl:grid-cols-2">
                <Card as="section" aria-labelledby="sum-next">
                  <CardHeader><CardTitle id="sum-next" as="h3">Prossima azione</CardTitle></CardHeader>
                  {opp.nextAction ? (
                    <div className="flex flex-col gap-2">
                      <p className="font-semibold text-ink">{opp.nextAction}</p>
                      <p className="flex flex-wrap items-center gap-2 text-caption text-ink-muted">
                        <DueBadge dueAt={opp.nextActionDate} />
                        {opp.nextActionDate && <time dateTime={opp.nextActionDate}>{formatDate(opp.nextActionDate)}</time>}
                      </p>
                      {nextActivity && (
                        <div className="flex flex-wrap gap-2">
                          <Button size="sm" variant="secondary" leadingIcon={Check} onClick={() => actions.complete(nextActivity)}>Completa</Button>
                          <Button size="sm" variant="ghost" leadingIcon={CalendarClock} onClick={() => actions.reschedule(nextActivity)}>Riprogramma</Button>
                        </div>
                      )}
                    </div>
                  ) : (
                    <Alert tone="warn" title="Nessuna prossima azione pianificata" action={{ label: 'Pianifica azione', onClick: () => setEditing(true) }}>
                      Indica cosa fare e quando per non perdere il filo.
                    </Alert>
                  )}
                </Card>

                <Card as="section" aria-labelledby="sum-eco">
                  <CardHeader>
                    <CardTitle id="sum-eco" as="h3">Economia</CardTitle>
                    <Button size="sm" variant="ghost" leadingIcon={Pencil} onClick={() => setEditing(true)}>Modifica</Button>
                  </CardHeader>
                  <dl className="tabular-nums">
                    <Row label="Valore previsto">{formatCurrency(opp.expectedValue) ?? TBD}</Row>
                    <Row label="Costi previsti">{formatCurrency(opp.expectedCosts) ?? TBD}</Row>
                    <Row label="Margine previsto (calcolato)">
                      {opp.expectedValue === null || opp.expectedMargin === null ? <span className="text-ink-muted">Da definire</span> : formatCurrency(opp.expectedMargin)}
                    </Row>
                    <Row label="Probabilità">{opp.probability === null ? TBD : `${opp.probability}%`}</Row>
                  </dl>
                </Card>

                <OrganizationCard organizationId={opp.organizationId} name={opp.organizationName} />

                <Card as="section" aria-labelledby="sum-contacts">
                  <CardHeader><CardTitle id="sum-contacts" as="h3">Referenti ({contacts.length})</CardTitle></CardHeader>
                  <ContactsList contacts={contacts} onAdd={() => setContactDialog({})} onEdit={c => setContactDialog({ contact: c })} />
                </Card>

                <Card as="section" aria-labelledby="sum-mat" className="@2xl:col-span-2">
                  <CardHeader><CardTitle id="sum-mat" as="h3">Materiali</CardTitle></CardHeader>
                  <MaterialsPanel scope="opportunities" id={opp.id} nested emptyHint="Aggiungi i link a dossier, trailer e foto da inviare a questa organizzazione." />
                </Card>

                <Card as="section" aria-labelledby="sum-det" className="@2xl:col-span-2">
                  <CardHeader><CardTitle id="sum-det" as="h3">Dettagli</CardTitle></CardHeader>
                  <dl className="grid grid-cols-1 gap-x-6 @2xl:grid-cols-2">
                    <Row label="Primo contatto">{formatDate(opp.firstContactDate) ?? TBD}</Row>
                    <Row label="Ultimo contatto">{formatDate(opp.lastContactDate) ?? TBD}</Row>
                    <Row label="Fonte lead">{opp.leadSource ?? TBD}</Row>
                    <Row label="Priorità"><PriorityBadge priority={opp.priority} /></Row>
                    <Row label="Campagna">{opp.campaignName}</Row>
                    {opp.stage === 'Perso' && <Row label="Motivo di perdita">{opp.lossReason ?? TBD}</Row>}
                    <Row label="Note">{opp.notes ?? TBD}</Row>
                  </dl>
                </Card>
              </div>
            </TabsContent>
            <TabsContent value="attivita">
              <ActivityTimeline opportunityId={opp.id} items={detail.activities} onChanged={refresh} />
            </TabsContent>
            <TabsContent value="proposte">
              <ProposalsTab opportunityId={opp.id} onChanged={invalidate} />
            </TabsContent>
            <TabsContent value="date">
              <EngagementsTab opportunityId={opp.id} onChanged={invalidate} />
            </TabsContent>
            <TabsContent value="email">
              <EmailsTab opportunityId={opp.id} contacts={contacts} onWrite={() => setDraftOpen(true)} />
            </TabsContent>
            <TabsContent value="storico">
              <StageHistoryList history={detail.stageHistory} />
            </TabsContent>
          </Tabs>
        </div>

        {stageDialog && (
          <StageChangeDialog
            opportunityId={opp.id} organizationName={opp.organizationName} currentStage={opp.stage}
            targetStage={stageDialog.target} allowPick={stageDialog.allowPick}
            onClose={() => setStageDialog(null)}
            onDone={(d, _from, to) => {
              setStageDialog(null);
              q.setData(d);
              invalidate();
              toast({ tone: 'ok', title: `Spostata in ${stageLabel(to)}` });
            }}
          />
        )}
        {editing && (
          <OpportunityFormDialog
            opportunity={opp} linkedContactIds={detail.contacts.map(c => c.contactId)}
            onClose={() => setEditing(false)}
            onSaved={d => { setEditing(false); q.setData(d); invalidate(); toast({ tone: 'ok', title: 'Trattativa aggiornata' }); }}
          />
        )}
        {contactDialog && (
          <ContactFormDialog
            organizationId={opp.organizationId} organizationName={opp.organizationName} contact={contactDialog.contact}
            onClose={() => setContactDialog(null)}
            onSaved={async c => {
              setContactDialog(null);
              try {
                if (!detail.contacts.some(x => x.contactId === c.id)) {
                  await saveOpp(opp, { contacts: [...detail.contacts.map(x => ({ contactId: x.contactId, role: x.role })), { contactId: c.id }] });
                } else q.reload();
                toast({ tone: 'ok', title: 'Referente salvato' });
              } catch (e) { toast({ tone: 'danger', title: 'Referente salvato ma non collegato', description: errorMessage(e) }); q.reload(); }
            }}
            onDeleted={() => { setContactDialog(null); q.reload(); toast({ tone: 'ok', title: 'Referente eliminato' }); }}
          />
        )}
        {newActivity && (
          <ActivityFormDialog
            opportunityId={opp.id}
            onClose={() => setNewActivity(false)}
            onSaved={() => { setNewActivity(false); refresh(); toast({ tone: 'ok', title: 'Attività aggiunta' }); }}
          />
        )}
        {actions.dialogs}
        {draftOpen && <EmailDraftDialog opportunityId={opp.id} contacts={contacts} onClose={() => setDraftOpen(false)} />}
      </>
    );
  };

  return (
    <Drawer
      open size="xl" bare
      onOpenChange={o => { if (!o) onClose(); }}
      title={opp?.organizationName ?? 'Trattativa'}
      description={opp ? `Trattativa · ${opp.campaignName}` : undefined}
      loading={q.loading && !!detail}
      headerExtra={opp ? <><PriorityBadge priority={opp.priority} /><StageBadge stage={opp.stage} /></> : undefined}
      onCloseAutoFocus={e => {
        const el = opportunityOpener.current;
        if (el && el.isConnected) { e.preventDefault(); el.focus(); }
      }}
      footer={opp ? (
        <>
          <Button variant="secondary" className="max-sm:flex-1" onClick={() => setEditing(true)}>Modifica trattativa</Button>
          <Button variant="primary" className="max-sm:flex-1 sm:ml-auto" onClick={() => setNewActivity(true)}>Aggiungi attività</Button>
        </>
      ) : undefined}
    >
      {body()}
    </Drawer>
  );
}

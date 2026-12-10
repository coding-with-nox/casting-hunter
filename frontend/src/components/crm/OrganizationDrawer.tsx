import { useState } from 'react';
import { Landmark, Plus } from 'lucide-react';
import { crmApi } from '../../api/crmApi';
import type { Contact } from '../../api/crmTypes';
import { useCrm } from '../../context/crm-context';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { formatCurrency, formatDate } from '../../lib/crm-format';
import { organizationToRequest } from '../../lib/crm-requests';
import { Alert } from '../ui/Alert';
import { Badge } from '../ui/Badge';
import { Button, ButtonLink } from '../ui/Button';
import { Card } from '../ui/Card';
import { Drawer } from '../ui/Drawer';
import { EmptyState } from '../ui/EmptyState';
import { DetailSkeleton } from '../ui/Skeleton';
import { Tabs, TabsContent } from '../ui/Tabs';
import { useToast } from '../ui/toast-context';
import { DueBadge, NoActionBadge, ReliabilityBadge, StageBadge } from './badges';
import { ContactFormDialog } from './ContactFormDialog';
import { ContactsList } from './ContactsList';
import { errorMessage } from '../../lib/crm-errors';
import { OpportunityFormDialog } from './OpportunityFormDialog';
import { OrganizationFormDialog } from './OrganizationFormDialog';

export type OrgTab = 'dettagli' | 'referenti' | 'trattative';

interface Props {
  id: string;
  tab: OrgTab;
  onTabChange: (t: OrgTab) => void;
  onClose: () => void;
}

const TBD = <span className="text-ink-muted">Da completare</span>;

function Item({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="py-1.5">
      <dt className="text-caption text-ink-muted">{label}</dt>
      <dd className="break-words text-body text-ink">{children}</dd>
    </div>
  );
}

function SourceLink({ url }: { url: string | null }) {
  if (!url) return TBD;
  if (!/^https?:\/\//i.test(url)) return <>{url}</>;
  let host = url;
  try { host = new URL(url).hostname.replace(/^www\./, ''); } catch { /* usa url */ }
  return (
    <a href={url} target="_blank" rel="noopener noreferrer" className="text-accent-text hover:underline">
      {host}<span className="sr-only"> (si apre in una nuova scheda)</span>
    </a>
  );
}

export function OrganizationDrawer({ id, tab, onTabChange, onClose }: Props) {
  const { campaignName, version, invalidate } = useCrm();
  const { toast } = useToast();
  const q = useCrmQuery(() => crmApi.getOrganization(id), `orgd:${id}:${version}`);
  const d = q.data?.organization.id === id ? q.data : null;
  const org = d?.organization;

  const [editing, setEditing] = useState(false);
  const [contactDialog, setContactDialog] = useState<{ contact?: Contact } | null>(null);
  const [creatingOpp, setCreatingOpp] = useState(false);
  const [verifying, setVerifying] = useState(false);

  // invalidate() cambia `version`: scheda e lista sotto si ricaricano.
  const refresh = invalidate;

  const markVerified = async () => {
    if (!org) return;
    if (!org.sourceUrl && !org.sourceText) { setEditing(true); return; }
    setVerifying(true);
    try {
      await crmApi.updateOrganization(org.id, organizationToRequest(org, { reliability: 'Verificato', verifiedAt: new Date().toISOString() }));
      toast({ tone: 'ok', title: 'Segnata come verificata' });
      refresh();
    } catch (e) {
      toast({ tone: 'danger', title: 'Non riesco a segnare come verificata', description: errorMessage(e) });
    } finally { setVerifying(false); }
  };

  const body = () => {
    if (q.error && !d) {
      return q.errorStatus === 404
        ? <EmptyState tone="error" icon={Landmark} title="Organizzazione non trovata" primaryAction={{ label: 'Chiudi', onClick: onClose }} />
        : <Alert tone="danger" title="Non riesco a caricare l'organizzazione" action={{ label: 'Riprova', onClick: q.reload }}>{q.error}</Alert>;
    }
    if (!d || !org) return <DetailSkeleton />;
    return (
      <>
        <Tabs
          value={tab} onValueChange={v => onTabChange(v as OrgTab)} aria-label="Sezioni dell'organizzazione"
          items={[
            { value: 'dettagli', label: 'Dettagli' },
            { value: 'referenti', label: 'Referenti', count: d.contacts.length },
            { value: 'trattative', label: 'Trattative', count: d.opportunities.length },
          ]}
        >
          <TabsContent value="dettagli">
            <div className="@container flex flex-col gap-4">
              {org.reliability === 'DaVerificare' && (
                <Alert tone="warn" title="Dati non verificati" action={{ label: verifying ? 'Salvataggio…' : 'Segna come verificato', onClick: () => { void markVerified(); } }}>
                  Controlla la fonte prima di contattare questa organizzazione.
                </Alert>
              )}
              {org.reliability === 'NonAggiornato' && (
                <Alert tone="info" title={org.verifiedAt ? `Dati non aggiornati dal ${formatDate(org.verifiedAt)}` : 'Dati non aggiornati'} action={{ label: 'Segna come verificato', onClick: () => { void markVerified(); } }}>
                  Verifica che i recapiti siano ancora corretti.
                </Alert>
              )}
              <dl className="grid grid-cols-1 gap-x-6 @2xl:grid-cols-2">
                <Item label="Fonte"><SourceLink url={org.sourceUrl} />{org.sourceText && <span className="block text-caption text-ink-muted">{org.sourceText}</span>}</Item>
                <Item label="Data verifica">{formatDate(org.verifiedAt) ?? <span className="text-ink-muted">Mai verificata</span>}</Item>
                <Item label="Indirizzo">{[org.address, org.postalCode, org.city, org.province && `(${org.province})`].filter(Boolean).join(' ') || TBD}</Item>
                <Item label="Sito web">{org.website ? <SourceLink url={org.website} /> : TBD}</Item>
                <Item label="Email generale">{org.email ? <a className="text-accent-text hover:underline" href={`mailto:${org.email}`}>{org.email}</a> : TBD}</Item>
                <Item label="Telefono">{org.phone ? <a className="text-accent-text hover:underline" href={`tel:${org.phone.replace(/\s+/g, '')}`}>{org.phone}</a> : TBD}</Item>
                <Item label="Capienza">{org.capacity ?? TBD}</Item>
                <Item label="Programmazione">{org.programming ?? TBD}</Item>
                <Item label="Campagne collegate">{org.campaignIds.length ? org.campaignIds.map(c => campaignName(c)).join(', ') : TBD}</Item>
                <Item label="Note">{org.notes ?? TBD}</Item>
              </dl>
            </div>
          </TabsContent>
          <TabsContent value="referenti">
            <ContactsList contacts={d.contacts} addVariant="primary" onAdd={() => setContactDialog({})} onEdit={c => setContactDialog({ contact: c })} />
          </TabsContent>
          <TabsContent value="trattative">
            {d.opportunities.length === 0 ? (
              <EmptyState variant="compact" icon={Landmark} title="Nessuna trattativa" primaryAction={{ label: 'Crea trattativa', onClick: () => setCreatingOpp(true) }} />
            ) : (
              <ul className="flex flex-col gap-3">
                {d.opportunities.map(o => (
                  <Card as="li" key={o.id} padding="sm">
                    <div className="flex flex-wrap items-center gap-2">
                      <StageBadge stage={o.stage} />
                      <Badge tone="neutral" variant="outline">{o.campaignName}</Badge>
                      <span className="tabular-nums text-body text-ink">{formatCurrency(o.expectedValue) ?? <span className="text-ink-muted">Valore da definire</span>}</span>
                    </div>
                    <div className="mt-2 flex flex-wrap items-center gap-2">
                      {o.nextAction ? <><DueBadge dueAt={o.nextActionDate} /><span className="text-caption text-ink-muted">{o.nextAction}</span></> : <NoActionBadge />}
                      <ButtonLink to={`/distribuzione/pipeline?opp=${o.id}`} variant="ghost" size="sm" className="ml-auto">Apri trattativa</ButtonLink>
                    </div>
                  </Card>
                ))}
              </ul>
            )}
          </TabsContent>
        </Tabs>

        {editing && (
          <OrganizationFormDialog
            organization={org} onClose={() => setEditing(false)}
            onSaved={() => { setEditing(false); refresh(); toast({ tone: 'ok', title: 'Organizzazione aggiornata' }); }}
          />
        )}
        {contactDialog && (
          <ContactFormDialog
            organizationId={org.id} organizationName={org.name} contact={contactDialog.contact}
            onClose={() => setContactDialog(null)}
            onSaved={() => { setContactDialog(null); q.reload(); toast({ tone: 'ok', title: 'Referente salvato' }); }}
            onDeleted={() => { setContactDialog(null); q.reload(); toast({ tone: 'ok', title: 'Referente eliminato' }); }}
          />
        )}
        {creatingOpp && (
          <OpportunityFormDialog
            lockedOrganization={{ id: org.id, name: org.name, campaignIds: org.campaignIds }}
            onClose={() => setCreatingOpp(false)}
            onSaved={saved => {
              setCreatingOpp(false); refresh();
              toast({ tone: 'ok', title: 'Trattativa creata', description: saved.opportunity.campaignName });
            }}
          />
        )}
      </>
    );
  };

  return (
    <Drawer
      open size="lg" onOpenChange={o => { if (!o) onClose(); }}
      title={org?.name ?? 'Organizzazione'}
      description={org ? [org.categories[0], org.city && (org.province ? `${org.city} (${org.province})` : org.city)].filter(Boolean).join(' · ') || undefined : undefined}
      loading={q.loading && !!d}
      headerExtra={org ? <><ReliabilityBadge value={org.reliability} size="md" />{org.campaignIds.map(c => <Badge key={c} tone="neutral" variant="outline">{campaignName(c)}</Badge>)}</> : undefined}
      footer={org ? (
        <>
          <Button variant="secondary" onClick={() => setEditing(true)}>Modifica</Button>
          <Button variant="primary" leadingIcon={Plus} className="sm:ml-auto" onClick={() => setCreatingOpp(true)}>Crea trattativa</Button>
        </>
      ) : undefined}
    >
      {body()}
    </Drawer>
  );
}


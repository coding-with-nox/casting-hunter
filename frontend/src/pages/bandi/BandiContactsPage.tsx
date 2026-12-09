import { Users } from 'lucide-react';
import { ContactCard } from '../../components/bandi/ContactCard';
import { Button } from '../../components/ui/Button';
import { Card, CardTitle } from '../../components/ui/Card';
import { EmptyState } from '../../components/ui/EmptyState';
import { Field } from '../../components/ui/Field';
import { KpiCard } from '../../components/ui/KpiCard';
import { Select } from '../../components/ui/Select';
import { KpiSkeleton, LoadingRegion, Skeleton } from '../../components/ui/Skeleton';
import { useBandi } from './bandi-context';

export function BandiContactsPage() {
  const { data, contactsApi: c } = useBandi();
  const { contacts, contattiRegioni, loaded } = data;
  const visible = c.contattiRegione === 'all' ? contacts : contacts.filter(x => x.regione === c.contattiRegione);
  const scrape = c.contactScrapeResult;

  return (
    <div className="flex flex-col gap-5">
      <Card as="section" padding="lg" aria-labelledby="contatti-toolbar">
        <div className="flex flex-wrap items-end gap-4">
          <div className="min-w-52 flex-1">
            <CardTitle as="h2" id="contatti-toolbar">Contatti teatri</CardTitle>
            <p className="mt-1 text-body text-ink-muted">Scrape automatico di email, telefono e indirizzo dai siti dei teatri.</p>
          </div>
          <div className="flex items-end gap-2">
            <Field label="Regione" hideLabel>
              <Select value={c.contattiRegione} onChange={e => c.setContattiRegione(e.target.value)} wrapperClassName="min-w-48"
                options={[{ value: 'all', label: 'Tutte le regioni' }, ...contattiRegioni.map(r => ({ value: r, label: r }))]} />
            </Field>
            <Button variant="secondary" loading={c.scrapingContacts} onClick={() => { void c.handleScrapeContacts(); }}>
              {c.scrapingContacts ? 'Scraping…' : 'Scrape contatti'}
            </Button>
          </div>
        </div>
        {scrape && (
          <dl className="mt-4 flex flex-wrap gap-x-6 gap-y-1 text-body">
            <div className="flex gap-1"><dt className="text-ink-muted">Teatri scrape:</dt><dd className="font-semibold text-ink">{scrape.scraped}</dd></div>
            <div className="flex gap-1"><dt className="text-ink-muted">Con email:</dt><dd className="font-semibold text-ok">{scrape.results.filter(r => r.email).length}</dd></div>
            <div className="flex gap-1"><dt className="text-ink-muted">Con errori:</dt><dd className="font-semibold text-danger">{scrape.results.filter(r => r.error).length}</dd></div>
          </dl>
        )}
      </Card>

      {!loaded ? (
        <>
          <div className="grid grid-cols-2 gap-3 md:grid-cols-4">{Array.from({ length: 4 }).map((_, i) => <KpiSkeleton key={i} />)}</div>
          <LoadingRegion label="Caricamento contatti…" className="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-3">
            {Array.from({ length: 3 }).map((_, i) => <Skeleton key={i} height="9rem" />)}
          </LoadingRegion>
        </>
      ) : (
        <>
          <ul className="grid grid-cols-2 gap-3 md:grid-cols-4" aria-label="Riepilogo contatti">
            <li><KpiCard label="Totale" value={contacts.length} /></li>
            <li><KpiCard label="Con email" value={contacts.filter(x => x.email).length} /></li>
            <li><KpiCard label="Con telefono" value={contacts.filter(x => x.phone).length} /></li>
            <li><KpiCard label="Con indirizzo" value={contacts.filter(x => x.address).length} /></li>
          </ul>

          {contacts.length === 0 ? (
            <EmptyState
              icon={Users}
              title="Nessun contatto disponibile"
              description="Usa “Scrape contatti” per estrarre i dati dai siti dei teatri."
              primaryAction={{ label: 'Scrape contatti', onClick: () => { void c.handleScrapeContacts(); } }}
            />
          ) : visible.length === 0 ? (
            <EmptyState icon={Users} title="Nessun contatto per questa regione" description="Scegli un'altra regione." />
          ) : (
            <ul className="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-3">
              {visible.map(x => (
                <li key={x.teatroName}>
                  <ContactCard
                    contact={x}
                    editing={c.editingContact === x.teatroName}
                    editData={c.editContactData}
                    saving={c.savingContact}
                    onEdit={() => (c.editingContact === x.teatroName ? c.setEditingContact(null) : c.handleEditContact(x))}
                    onCancel={() => c.setEditingContact(null)}
                    onChange={c.setEditContactData}
                    onSave={() => { void c.handleSaveContact(x.teatroName); }}
                  />
                </li>
              ))}
            </ul>
          )}
        </>
      )}
    </div>
  );
}

import { useMemo, useState } from 'react';
import { Download } from 'lucide-react';
import { crmApi, CrmApiError } from '../../api/crmApi';
import { useCrm } from '../../context/crm-context';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { Alert } from '../ui/Alert';
import { Badge } from '../ui/Badge';
import { Button, ButtonLink } from '../ui/Button';
import { Checkbox } from '../ui/Checkbox';
import { Dialog } from '../ui/Dialog';
import { EmptyState } from '../ui/EmptyState';
import { SearchField } from '../ui/SearchField';
import { LoadingRegion, Skeleton } from '../ui/Skeleton';

export interface ImportResult { created: number; skipped: number }

interface Props {
  onClose: () => void;
  onImported: (r: ImportResult) => void;
}

function domainOf(url: string | null): string | null {
  if (!url) return null;
  try { return new URL(url.startsWith('http') ? url : `https://${url}`).hostname.replace(/^www\./, ''); } catch { return url; }
}

/** Importa contatti teatri (Bandi > Contatti teatri) come organizzazioni "Da verificare". */
export function ImportTeatroDialog({ onClose, onImported }: Props) {
  const { campaigns, projectCampaignIds } = useCrm();
  const contacts = useCrmQuery(() => crmApi.getTeatroContacts(), 'teatri');
  const [search, setSearch] = useState('');
  const [selected, setSelected] = useState<string[]>([]);
  const [campaignIds, setCampaignIds] = useState<string[]>(projectCampaignIds ?? []);
  const [campError, setCampError] = useState('');
  const [loading, setLoading] = useState(false);
  const [progress, setProgress] = useState(0);
  const [failures, setFailures] = useState<{ name: string; message: string }[]>([]);

  const visible = useMemo(() => {
    const s = search.trim().toLowerCase();
    return (contacts.data ?? []).filter(c => !s || c.teatroName.toLowerCase().includes(s) || (c.regione ?? '').toLowerCase().includes(s));
  }, [contacts.data, search]);
  const allVisibleSelected = visible.length > 0 && visible.every(c => selected.includes(c.teatroName));

  const toggleAll = (on: boolean) => {
    const names = visible.map(c => c.teatroName);
    setSelected(on ? [...new Set([...selected, ...names])] : selected.filter(n => !names.includes(n)));
  };

  const submit = async () => {
    if (campaignIds.length === 0) { setCampError('Scegli almeno una campagna da collegare.'); return; }
    setLoading(true);
    setFailures([]);
    let created = 0, skipped = 0;
    const failed: { name: string; message: string }[] = [];
    for (let i = 0; i < selected.length; i += 1) {
      const name = selected[i];
      try { await crmApi.importTeatro(name, campaignIds); created += 1; } catch (e) {
        if (e instanceof CrmApiError && e.status === 409) skipped += 1;
        else failed.push({ name, message: e instanceof Error ? e.message : 'Errore' });
      }
      setProgress(i + 1);
    }
    setLoading(false);
    setFailures(failed);
    setSelected(selected.filter(n => failed.some(f => f.name === n)));
    if (failed.length === 0) onImported({ created, skipped });
  };

  const n = selected.length;
  return (
    <Dialog
      open nested size="lg" dismissible={!loading} onOpenChange={o => { if (!o) onClose(); }}
      title="Importa da contatti teatri"
      description="Seleziona i contatti raccolti in Bandi > Contatti teatri. Verranno creati come «Da verificare», con la fonte originale."
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={loading}>Annulla</Button>
          <Button variant="primary" loading={loading} disabled={n === 0} aria-disabled={n === 0 || loading || undefined} onClick={() => { if (n > 0) void submit(); }}>
            {loading ? `Importazione ${progress}/${n}…` : n === 0 ? 'Seleziona almeno un contatto' : `Importa ${n} ${n === 1 ? 'organizzazione' : 'organizzazioni'}`}
          </Button>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        {failures.length > 0 && (
          <Alert tone="warn" title="Alcuni contatti non sono stati importati">
            <ul className="list-disc pl-5">{failures.map(f => <li key={f.name}>{f.name}: {f.message}</li>)}</ul>
          </Alert>
        )}
        {contacts.error && !contacts.data ? (
          <Alert tone="danger" title="Non riesco a caricare i contatti" action={{ label: 'Riprova', onClick: contacts.reload }}>{contacts.error}</Alert>
        ) : !contacts.data ? (
          <LoadingRegion label="Caricamento dei contatti…" className="flex flex-col gap-2">{[0, 1, 2, 3, 4].map(i => <Skeleton key={i} height="2.25rem" />)}</LoadingRegion>
        ) : contacts.data.length === 0 ? (
          <EmptyState variant="compact" icon={Download} title="Nessun contatto da importare" description="Raccogli prima i contatti in Bandi > Contatti teatri.">
            <div className="mt-3"><ButtonLink to="/bandi/contatti" variant="secondary" onClick={onClose}>Vai ai contatti teatri</ButtonLink></div>
          </EmptyState>
        ) : (
          <>
            <SearchField label="Cerca nei contatti" placeholder="Cerca nei contatti…" value={search} onChange={setSearch} />
            <div className="flex items-center justify-between gap-2">
              <Checkbox label={`Seleziona tutti i risultati visibili (${visible.length})`} checked={allVisibleSelected} onCheckedChange={toggleAll} disabled={loading || visible.length === 0} />
              <Badge tone="neutral">Selezionati: {n}</Badge>
            </div>
            <ul role="list" className="max-h-72 overflow-y-auto rounded-lg border border-line px-3">
              {visible.length === 0 && <li role="status" className="py-4 text-center text-body text-ink-muted">Nessun contatto corrisponde alla ricerca</li>}
              {visible.map(c => (
                <li key={c.teatroName} className="border-b border-line last:border-0">
                  <Checkbox
                    label={c.teatroName}
                    description={[c.regione, domainOf(c.website)].filter(Boolean).join(' · ') || undefined}
                    checked={selected.includes(c.teatroName)} disabled={loading}
                    onCheckedChange={on => setSelected(on ? [...selected, c.teatroName] : selected.filter(x => x !== c.teatroName))}
                  />
                </li>
              ))}
            </ul>
            <fieldset disabled={loading}>
              <legend className="mb-1 text-caption font-medium text-ink">Campagna da collegare <span aria-hidden="true" className="text-danger">*</span></legend>
              <div className="flex flex-wrap gap-x-4">
                {campaigns.map(c => (
                  <Checkbox key={c.id} label={c.name} checked={campaignIds.includes(c.id)}
                    onCheckedChange={on => { setCampError(''); setCampaignIds(on ? [...campaignIds, c.id] : campaignIds.filter(x => x !== c.id)); }} />
                ))}
              </div>
              {campError && <p role="alert" className="text-caption text-danger">{campError}</p>}
            </fieldset>
          </>
        )}
      </div>
    </Dialog>
  );
}

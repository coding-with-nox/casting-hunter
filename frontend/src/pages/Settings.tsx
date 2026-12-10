import { useCallback, useEffect, useState } from 'react';
import { useSearchParams } from 'react-router';
import { Tabs, TabsContent } from '../components/ui/Tabs';
import { EmailTemplatesCard, ImapSettingsCard } from '../components/crm/EmailSettings';
import { Check, LogOut, Pencil, Plus, ShieldAlert, Trash2, TriangleAlert, Globe } from 'lucide-react';
import { getAuthMode, signOutApiKey } from '../auth/apiKey';
import { DistributionSettingsPanel } from '../components/crm/DistributionSettings';
import { CalendarFeedCard } from '../components/crm/CalendarFeedCard';
import { castingApi } from '../api/castingApi';
import type { SourceStatus, UserProfile } from '../api/types';
import { PageContainer } from '../components/shell/PageContainer';
import { PageHeader } from '../components/shell/PageHeader';
import { Alert } from '../components/ui/Alert';
import { Badge } from '../components/ui/Badge';
import { Button } from '../components/ui/Button';
import { Card, CardTitle } from '../components/ui/Card';
import { ConfirmDialog } from '../components/ui/Dialog';
import { EmptyState } from '../components/ui/EmptyState';
import { Field } from '../components/ui/Field';
import { IconButton } from '../components/ui/IconButton';
import { Input } from '../components/ui/Input';
import { Select } from '../components/ui/Select';
import { LoadingRegion, Skeleton } from '../components/ui/Skeleton';
import { Switch } from '../components/ui/Switch';
import { useToast } from '../components/ui/toast-context';
import { getStoredInterval, setStoredInterval } from '../hooks/useAutoRefresh';

const REGION_OPTIONS = [
  { value: 'Italy', label: 'Italia' },
  { value: 'Europe', label: 'Europa' },
  { value: 'International', label: 'Internazionale' },
];

const errMsg = (e: unknown, fallback = 'Errore') => (e instanceof Error ? e.message : fallback);

interface SourceRowProps {
  source: SourceStatus;
  builtIn: boolean;
  editing: boolean;
  editForm: { url: string; region: string };
  editSaving: boolean;
  toggling: boolean;
  onEditFormChange: (f: { url: string; region: string }) => void;
  onToggleEdit: () => void;
  onSave: () => void;
  onToggleEnabled: (v: boolean) => void;
  onDelete?: () => void;
}

function SourceRow({ source: s, builtIn, editing, editForm, editSaving, toggling, onEditFormChange, onToggleEdit, onSave, onToggleEnabled, onDelete }: SourceRowProps) {
  const panelId = `edit-${s.name.replace(/\W+/g, '-')}`;
  return (
    <li className="overflow-hidden rounded-lg border border-line bg-canvas">
      <div className="flex items-center gap-3 px-3 py-2.5">
        <div className="min-w-0 flex-1">
          <div className="flex flex-wrap items-center gap-2">
            <span className="text-body font-medium text-ink">{s.name}</span>
            {builtIn
              ? <Badge tone="ok" icon={Check}>Integrato</Badge>
              : <Badge tone="warn" icon={TriangleAlert}>Generico</Badge>}
          </div>
          {builtIn ? (
            <p className="mt-0.5 text-caption text-ink-muted">
              {s.lastScrapedAt ? `Aggiornato: ${new Date(s.lastScrapedAt).toLocaleDateString('it-IT')}` : 'Mai aggiornato'}
            </p>
          ) : s.url ? (
            <a href={s.url} target="_blank" rel="noopener noreferrer" className="mt-0.5 block truncate text-caption text-accent-text underline">
              {s.url}
              <span className="sr-only"> (si apre in una nuova scheda)</span>
            </a>
          ) : null}
        </div>
        <div className="flex shrink-0 items-center gap-1">
          <IconButton
            label={`Modifica ${s.name}`}
            icon={Pencil}
            size="sm"
            aria-expanded={editing}
            aria-controls={panelId}
            onClick={onToggleEdit}
          />
          <Switch checked={s.isEnabled} loading={toggling} label={`Sito ${s.name} attivo`} onCheckedChange={onToggleEnabled} />
          {onDelete && <IconButton label={`Elimina ${s.name}`} icon={Trash2} size="sm" variant="danger" onClick={onDelete} />}
        </div>
      </div>
      {editing && (
        <div id={panelId} className="flex flex-col gap-3 border-t border-line bg-sunken px-3 py-3">
          <Field label={builtIn ? 'URL pagina casting (opzionale)' : 'URL'}>
            <Input type="url" value={editForm.url} onChange={e => onEditFormChange({ ...editForm, url: e.target.value })} placeholder="https://..." />
          </Field>
          {!builtIn && (
            <Field label="Zona">
              <Select value={editForm.region} onChange={e => onEditFormChange({ ...editForm, region: e.target.value })} options={REGION_OPTIONS} />
            </Field>
          )}
          <div className="flex gap-2">
            <Button size="sm" variant="primary" loading={editSaving} onClick={onSave}>{editSaving ? 'Salvo…' : 'Salva'}</Button>
            <Button size="sm" variant="ghost" onClick={onToggleEdit}>Annulla</Button>
          </div>
        </div>
      )}
    </li>
  );
}

function GeneralSettings() {
  const { toast } = useToast();
  const [profile, setProfile] = useState<UserProfile | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [form, setForm] = useState({ gender: 'female', scenicAge: '', telegramChatId: '' });

  const [refreshInterval, setRefreshIntervalState] = useState<number>(getStoredInterval);

  const [sources, setSources] = useState<SourceStatus[]>([]);
  const [togglingSource, setTogglingSource] = useState<string | null>(null);
  const [deleteTarget, setDeleteTarget] = useState<string | null>(null);
  const [editingSource, setEditingSource] = useState<string | null>(null);
  const [editForm, setEditForm] = useState({ url: '', region: 'Italy' });
  const [editSaving, setEditSaving] = useState(false);

  const [newSource, setNewSource] = useState({ name: '', url: '', region: 'Italy' });
  const [addingSource, setAddingSource] = useState(false);
  const [addError, setAddError] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      const p = await castingApi.getProfile();
      setProfile(p);
      setLoadError(null);
      setForm({ gender: p.gender, scenicAge: p.scenicAge?.toString() ?? '', telegramChatId: p.telegramChatId ?? '' });
    } catch (e) {
      setLoadError(errMsg(e, 'Errore di caricamento'));
    }
    try {
      setSources(await castingApi.getSources());
    } catch {
      /* l'elenco siti resta vuoto: lo segnala lo stato vuoto */
    }
  }, []);

  useEffect(() => { void load(); }, [load]);

  const handleSave = async () => {
    setSaving(true);
    try {
      await castingApi.updateProfile({
        gender: form.gender,
        scenicAge: form.scenicAge ? parseInt(form.scenicAge) : undefined,
        telegramChatId: form.telegramChatId || undefined,
      });
      toast({ tone: 'ok', title: 'Profilo salvato' });
    } catch (e) {
      toast({ tone: 'danger', title: 'Operazione non riuscita', description: errMsg(e) });
    } finally {
      setSaving(false);
    }
  };

  const handleSaveInterval = () => {
    const clamped = Math.max(10, Math.min(3600, refreshInterval));
    setStoredInterval(clamped);
    setRefreshIntervalState(clamped);
    toast({ tone: 'ok', title: 'Intervallo aggiornato' });
  };

  const handleToggleSource = async (name: string, enabled: boolean) => {
    setTogglingSource(name);
    try {
      await castingApi.toggleSourceEnabled(name, enabled);
      setSources(prev => prev.map(s => s.name === name ? { ...s, isEnabled: enabled } : s));
    } catch (e) {
      toast({ tone: 'danger', title: 'Operazione non riuscita', description: errMsg(e) });
    } finally {
      setTogglingSource(null);
    }
  };

  // Lancia in caso di errore: il ConfirmDialog lo mostra e resta aperto.
  const handleDeleteSource = async (name: string) => {
    await castingApi.deleteSource(name);
    setSources(prev => prev.filter(s => s.name !== name));
    toast({ tone: 'ok', title: 'Sito eliminato' });
  };

  const startEdit = (s: SourceStatus) => {
    setEditingSource(s.name);
    setEditForm({ url: s.url ?? '', region: s.region });
  };

  const handleSaveEdit = async (name: string) => {
    setEditSaving(true);
    try {
      const updated = await castingApi.updateSource(name, { url: editForm.url || undefined, region: editForm.region });
      setSources(prev => prev.map(s => s.name === name ? updated : s));
      setEditingSource(null);
    } catch (e) {
      toast({ tone: 'danger', title: 'Operazione non riuscita', description: errMsg(e) });
    } finally {
      setEditSaving(false);
    }
  };

  const handleAddSource = async () => {
    setAddError(null);
    setAddingSource(true);
    try {
      const created = await castingApi.createSource(newSource.name, newSource.url, newSource.region);
      setSources(prev => [...prev, created]);
      setNewSource({ name: '', url: '', region: 'Italy' });
    } catch (e) {
      setAddError(errMsg(e));
    } finally {
      setAddingSource(false);
    }
  };

  if (loadError && !profile) {
    return (
      <>
        <Alert tone="danger" title="Non riesco a caricare il profilo" action={{ label: 'Riprova', onClick: () => { void load(); } }}>
          {loadError}
        </Alert>
      </>
    );
  }

  if (!profile) {
    return (
      <>
        <LoadingRegion label="Caricamento impostazioni…" className="grid grid-cols-1 gap-5 lg:grid-cols-2">
          <div className="flex flex-col gap-5"><Skeleton height="16rem" /><Skeleton height="9rem" /></div>
          <div className="flex flex-col gap-5"><Skeleton height="14rem" /><Skeleton height="16rem" /></div>
        </LoadingRegion>
      </>
    );
  }

  const builtInSources = sources.filter(s => s.hasCustomScraper);
  const customSources = sources.filter(s => !s.hasCustomScraper);

  const renderRow = (s: SourceStatus, builtIn: boolean) => (
    <SourceRow
      key={s.name}
      source={s}
      builtIn={builtIn}
      editing={editingSource === s.name}
      editForm={editForm}
      editSaving={editSaving}
      toggling={togglingSource === s.name}
      onEditFormChange={setEditForm}
      onToggleEdit={() => (editingSource === s.name ? setEditingSource(null) : startEdit(s))}
      onSave={() => { void handleSaveEdit(s.name); }}
      onToggleEnabled={v => { void handleToggleSource(s.name, v); }}
      onDelete={builtIn ? undefined : () => setDeleteTarget(s.name)}
    />
  );

  return (
    <>
      <div className="grid grid-cols-1 items-start gap-5 lg:grid-cols-2">
        <div className="flex flex-col gap-5">
          <Card as="section" padding="lg" aria-labelledby="set-profile">
            <CardTitle as="h2" id="set-profile" className="mb-4">Il tuo profilo</CardTitle>
            <div className="flex flex-col gap-4">
              <Field label="Genere">
                <Select value={form.gender} onChange={e => setForm(f => ({ ...f, gender: e.target.value }))}
                  options={[{ value: 'female', label: 'Donna' }, { value: 'male', label: 'Uomo' }, { value: 'any', label: 'Qualsiasi' }]} />
              </Field>
              <Field label="Età scenica">
                <Input type="number" value={form.scenicAge} onChange={e => setForm(f => ({ ...f, scenicAge: e.target.value }))} placeholder="Es. 30" min={18} max={80} />
              </Field>
              <Field label="Telegram Chat ID" hint="Ricevi notifiche su Telegram. Ottieni l'ID con @userinfobot">
                <Input type="text" autoComplete="off" value={form.telegramChatId} onChange={e => setForm(f => ({ ...f, telegramChatId: e.target.value }))} placeholder="Es. 123456789" />
              </Field>
              <div><Button variant="primary" loading={saving} onClick={() => { void handleSave(); }}>Salva</Button></div>
            </div>
          </Card>

          <Card as="section" padding="lg" aria-labelledby="set-refresh">
            <CardTitle as="h2" id="set-refresh" className="mb-1">Aggiornamento automatico</CardTitle>
            <p className="mb-4 text-body text-ink-muted">Ogni quanti secondi cercare nuovi casting in background.</p>
            <div className="flex flex-wrap items-end gap-3">
              <Field label="Intervallo" className="w-32">
                <Input type="number" min={10} max={3600} value={refreshInterval} onChange={e => setRefreshIntervalState(Number(e.target.value))} />
              </Field>
              <span className="pb-2 text-body text-ink-muted">secondi (min 10)</span>
              <Button variant="primary" onClick={handleSaveInterval}>Applica</Button>
            </div>
            <p className="mt-3 text-caption text-ink-muted">Il timer è nella barra in alto: clicca l'icona per aggiornare subito.</p>
          </Card>
        </div>

        <div className="flex flex-col gap-5">
          <Card as="section" padding="lg" aria-labelledby="set-builtin">
            <CardTitle as="h2" id="set-builtin" className="mb-1">Siti integrati</CardTitle>
            <p className="mb-4 text-body text-ink-muted">Hanno uno scraper dedicato e funzionano al meglio.</p>
            {builtInSources.length === 0 ? (
              <EmptyState variant="compact" icon={Globe} title="Nessun sito integrato trovato"
                description="Aggiorna per la prima volta per popolare la lista." />
            ) : (
              <ul className="flex flex-col gap-2">{builtInSources.map(s => renderRow(s, true))}</ul>
            )}
          </Card>

          <Card as="section" padding="lg" aria-labelledby="set-custom">
            <CardTitle as="h2" id="set-custom" className="mb-1">Siti personalizzati</CardTitle>
            <p className="mb-4 text-body text-ink-muted">Aggiunti manualmente: i risultati dipendono dalla struttura del sito.</p>
            {customSources.length === 0 ? (
              <EmptyState variant="compact" icon={Plus} title="Nessun sito personalizzato aggiunto"
                description="Usa il modulo qui sotto per aggiungerne uno." />
            ) : (
              <ul className="mb-4 flex flex-col gap-2">{customSources.map(s => renderRow(s, false))}</ul>
            )}

            <form
              className="mt-4 flex flex-col gap-3 border-t border-line pt-4"
              onSubmit={e => { e.preventDefault(); void handleAddSource(); }}
            >
              <h3 className="text-overline text-ink-muted">Aggiungi un sito</h3>
              <Field label="Nome">
                <Input type="text" placeholder="Es. MyCasting" value={newSource.name} onChange={e => setNewSource(s => ({ ...s, name: e.target.value }))} />
              </Field>
              <Field label="URL pagina casting" error={addError ?? undefined}>
                <Input type="url" placeholder="https://..." value={newSource.url} onChange={e => setNewSource(s => ({ ...s, url: e.target.value }))} />
              </Field>
              <Field label="Zona">
                <Select value={newSource.region} onChange={e => setNewSource(s => ({ ...s, region: e.target.value }))} options={REGION_OPTIONS} />
              </Field>
              <div>
                <Button type="submit" variant="secondary" leadingIcon={Plus} loading={addingSource} disabled={!newSource.name.trim() || !newSource.url.trim()}>
                  Aggiungi sito
                </Button>
              </div>
              <p className="flex items-center gap-1.5 text-caption text-ink-muted">
                <TriangleAlert aria-hidden="true" className="size-3.5" />
                I siti aggiunti manualmente usano uno scraper generico.
              </p>
            </form>
          </Card>
        </div>
      </div>

      <ConfirmDialog
        open={deleteTarget !== null}
        onOpenChange={o => { if (!o) setDeleteTarget(null); }}
        title={`Eliminare il sito “${deleteTarget ?? ''}”?`}
        description="Il sito non verrà più controllato. L'operazione non si può annullare."
        confirmLabel="Elimina sito"
        tone="danger"
        onConfirm={() => handleDeleteSource(deleteTarget as string)}
      />
    </>
  );
}

function AccessCard() {
  const mode = getAuthMode();
  if (mode === 'keycloak') return null;
  return (
    <Card as="section" padding="lg" aria-labelledby="set-access" className="mb-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <CardTitle as="h2" id="set-access" className="mb-1">Accesso</CardTitle>
          <p className="text-body text-ink-muted">
            {mode === 'apikey' ? 'Questa sessione usa la chiave di accesso salvata nel browser.' : 'L\'accesso all\'app non richiede una chiave.'}
          </p>
        </div>
        {mode === 'apikey'
          ? <Button variant="secondary" leadingIcon={LogOut} onClick={signOutApiKey}>Esci</Button>
          : <Badge tone="warn" icon={ShieldAlert}>Accesso non protetto</Badge>}
      </div>
    </Card>
  );
}

type Sezione = 'generale' | 'email' | 'calendario' | 'distribuzione';

export function Settings() {
  const [params, setParams] = useSearchParams();
  const raw = params.get('sezione');
  const sezione: Sezione = raw === 'email' || raw === 'calendario' || raw === 'distribuzione' ? raw : 'generale';
  return (
    <PageContainer>
      <PageHeader title="Impostazioni" />
      <AccessCard />
      <Tabs value={sezione} onValueChange={v => setParams(v === 'generale' ? {} : { sezione: v }, { replace: true })} aria-label="Sezioni delle impostazioni"
        items={[{ value: 'generale', label: 'Generale' }, { value: 'email', label: 'Email' }, { value: 'calendario', label: 'Calendario' }, { value: 'distribuzione', label: 'Distribuzione' }]}>
        <TabsContent value="generale"><GeneralSettings /></TabsContent>
        <TabsContent value="email"><div className="grid grid-cols-1 items-start gap-5 lg:grid-cols-2"><ImapSettingsCard /><EmailTemplatesCard /></div></TabsContent>
        <TabsContent value="calendario"><div className="grid grid-cols-1 items-start gap-5 lg:grid-cols-2"><CalendarFeedCard /></div></TabsContent>
        <TabsContent value="distribuzione"><DistributionSettingsPanel /></TabsContent>
      </Tabs>
    </PageContainer>
  );
}

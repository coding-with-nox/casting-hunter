import { useState } from 'react';
import { Mail, Pencil, Plus, RefreshCw, Trash2 } from 'lucide-react';
import { crmApi } from '../../api/crmApi';
import type { EmailTemplate, ImapSecurity, MaterialKindKey, ImapSettings, ImapSettingsRequest, StageKey } from '../../api/crmTypes';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { errorMessage } from '../../lib/crm-errors';
import { formatDateTime } from '../../lib/crm-format';
import { Alert } from '../ui/Alert';
import { Badge } from '../ui/Badge';
import { Button } from '../ui/Button';
import { Card, CardHeader, CardTitle } from '../ui/Card';
import { ConfirmDialog, Dialog } from '../ui/Dialog';
import { EmptyState } from '../ui/EmptyState';
import { Field } from '../ui/Field';
import { IconButton } from '../ui/IconButton';
import { Input } from '../ui/Input';
import { Select } from '../ui/Select';
import { LoadingRegion, Skeleton } from '../ui/Skeleton';
import { Switch } from '../ui/Switch';
import { Textarea } from '../ui/Textarea';
import { useToast } from '../ui/toast-context';
import { AttachmentTypesPicker } from './AttachmentTypesPicker';
import { FormErrorSummary, RequiredLegend } from './form-utils';

type PasswordMode = 'keep' | 'change' | 'remove';

function ImapForm({ initial, onSaved }: { initial: ImapSettings; onSaved: (s: ImapSettings) => void }) {
  const { toast } = useToast();
  const [host, setHost] = useState(initial.host);
  const [port, setPort] = useState(String(initial.port || 993));
  const [security, setSecurity] = useState<ImapSecurity>(initial.security ?? 'SslOnConnect');
  const [username, setUsername] = useState(initial.username);
  const [pwMode, setPwMode] = useState<PasswordMode>(initial.hasPassword ? 'keep' : 'change');
  const [password, setPassword] = useState('');
  const [folder, setFolder] = useState(initial.folder || 'INBOX');
  const [sentFolder, setSentFolder] = useState(initial.sentFolder ?? '');
  const [enabled, setEnabled] = useState(initial.enabled);
  const [webmail, setWebmail] = useState(initial.webmailUrlTemplate ?? '');
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [serverError, setServerError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [testing, setTesting] = useState(false);
  const [testResult, setTestResult] = useState<{ ok: boolean; error?: string | null } | null>(null);
  const [syncing, setSyncing] = useState(false);

  const build = (): ImapSettingsRequest | null => {
    const errs: Record<string, string> = {};
    const p = Number(port);
    if (host.trim() === '') errs.host = 'Indica il server.';
    if (!Number.isInteger(p) || p < 1 || p > 65535) errs.port = 'Porta non valida (1-65535).';
    if (username.trim() === '') errs.username = 'Indica l\'utente.';
    if (webmail.trim() !== '' && !/^https:\/\//i.test(webmail.trim())) errs.webmail = 'Il modello deve iniziare con https://';
    setErrors(errs);
    if (Object.keys(errs).length) return null;
    return {
      host: host.trim(), port: p, security, username: username.trim(), folder: folder.trim() || 'INBOX',
      sentFolder: sentFolder.trim() || null, enabled, webmailUrlTemplate: webmail.trim() || null,
      // Password solo in scrittura: omessa = invariata, "" = rimossa.
      ...(pwMode === 'change' && password !== '' ? { password } : pwMode === 'remove' ? { password: '' } : {}),
    };
  };

  const test = async () => {
    const req = build();
    if (!req) return;
    setTesting(true);
    setTestResult(null);
    try { setTestResult(await crmApi.testImap(req)); }
    catch (e) { setTestResult({ ok: false, error: errorMessage(e) }); }
    setTesting(false);
  };

  const save = async () => {
    const req = build();
    if (!req) return;
    setSaving(true);
    setServerError(null);
    try {
      const s = await crmApi.saveImapSettings(req);
      setPassword('');
      setPwMode(s.hasPassword ? 'keep' : 'change');
      toast({ tone: 'ok', title: 'Casella salvata' });
      onSaved(s);
    } catch (e) { setServerError(errorMessage(e, 'Salvataggio non riuscito')); }
    setSaving(false);
  };

  const sync = async () => {
    setSyncing(true);
    try { onSaved(await crmApi.syncEmails()); toast({ tone: 'ok', title: 'Sincronizzazione richiesta', description: 'Parte al prossimo giro del Worker.' }); }
    catch (e) { toast({ tone: 'danger', title: 'Richiesta non riuscita', description: errorMessage(e) }); }
    setSyncing(false);
  };

  return (
    <form noValidate className="flex flex-col gap-4" onSubmit={e => { e.preventDefault(); void save(); }}>
      <p className="text-body text-ink-muted">Serve a collegare le email scambiate con le trattative. L'app legge soltanto: non invia mai.</p>
      <div className="flex flex-wrap items-center gap-2 text-caption text-ink-muted">
        {initial.syncPending ? <Badge tone="info">Sincronizzazione in attesa</Badge>
          : initial.lastError ? <Badge tone="danger">Errore di sincronizzazione</Badge>
          : initial.lastSyncAt ? <Badge tone="ok">Connessa</Badge> : <Badge tone="neutral">Mai sincronizzata</Badge>}
        {initial.lastSyncAt && <span>Ultima sincronizzazione: {formatDateTime(initial.lastSyncAt)}</span>}
      </div>
      {initial.lastError && <Alert tone="danger" title="Ultima sincronizzazione non riuscita">{initial.lastError}</Alert>}
      <RequiredLegend />
      <FormErrorSummary errors={errors} labels={{ host: 'Server', port: 'Porta', username: 'Utente', webmail: 'Modello webmail' }} />
      {serverError && <Alert tone="danger">{serverError}</Alert>}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
        <Field label="Server IMAP" required error={errors.host} className="sm:col-span-2"><Input name="host" value={host} onChange={e => setHost(e.target.value)} autoComplete="off" /></Field>
        <Field label="Porta" required error={errors.port}><Input name="port" inputMode="numeric" value={port} onChange={e => setPort(e.target.value)} /></Field>
        <Field label="Sicurezza" required hint="La connessione è sempre cifrata e il certificato verificato.">
          <Select value={security} onChange={e => setSecurity(e.target.value as ImapSecurity)} options={[{ value: 'SslOnConnect', label: 'SSL/TLS' }, { value: 'StartTls', label: 'STARTTLS' }]} />
        </Field>
        <Field label="Utente" required error={errors.username} className="sm:col-span-2"><Input name="username" value={username} onChange={e => setUsername(e.target.value)} autoComplete="off" /></Field>
      </div>

      <div className="flex flex-col gap-1.5">
        {pwMode === 'keep' ? (
          <>
            <p className="text-caption font-medium text-ink">Password</p>
            <div className="flex flex-wrap items-center gap-2">
              <Badge tone="ok">Password salvata</Badge>
              <Button variant="secondary" size="sm" onClick={() => setPwMode('change')}>Cambia</Button>
              <Button variant="ghost" size="sm" onClick={() => setPwMode('remove')}>Rimuovi</Button>
            </div>
            <p className="text-caption text-ink-muted">La password non viene mai mostrata: si può solo sostituirla.</p>
          </>
        ) : pwMode === 'remove' ? (
          <>
            <p className="text-caption font-medium text-ink">Password</p>
            <div className="flex flex-wrap items-center gap-2">
              <Badge tone="warn">Sarà rimossa al salvataggio</Badge>
              <Button variant="ghost" size="sm" onClick={() => setPwMode('keep')}>Annulla</Button>
            </div>
          </>
        ) : (
          <Field label="Password" hint="Con Gmail o Microsoft usa una password per app. Viene cifrata sul server.">
            <Input type="password" name="password" autoComplete="new-password" value={password} onChange={e => setPassword(e.target.value)}
              trailing={initial.hasPassword ? <Button variant="ghost" size="sm" onClick={() => { setPwMode('keep'); setPassword(''); }}>Annulla</Button> : undefined} />
          </Field>
        )}
      </div>

      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <Field label="Cartella posta in arrivo"><Input value={folder} onChange={e => setFolder(e.target.value)} /></Field>
        <Field label="Cartella posta inviata" hint="Facoltativa."><Input value={sentFolder} onChange={e => setSentFolder(e.target.value)} /></Field>
      </div>
      <Field label="Modello di link alla webmail" error={errors.webmail}
        hint="Facoltativo, per «Apri in webmail». Segnaposto: {messageId}, {subject}, {from}, {uid}. Senza modello si copia l'oggetto per cercarlo a mano.">
        <Input name="webmail" type="url" value={webmail} onChange={e => setWebmail(e.target.value)} placeholder="https://webmail.esempio.it/?_search={subject}" />
      </Field>
      <Switch checked={enabled} onCheckedChange={setEnabled} label="Sincronizzazione attiva" />

      {testResult && (
        <div role="status">
          {testResult.ok ? <Alert tone="ok" title="Connessione riuscita" />
            : <Alert tone="danger" title="Connessione non riuscita">{testResult.error ?? 'Controlla server, porta e credenziali.'}</Alert>}
        </div>
      )}
      <div className="flex flex-wrap gap-2">
        <Button type="submit" variant="primary" loading={saving}>Salva casella</Button>
        <Button variant="secondary" loading={testing} onClick={() => { void test(); }}>Verifica connessione</Button>
        <Button variant="ghost" leadingIcon={RefreshCw} loading={syncing} onClick={() => { void sync(); }}>Sincronizza ora</Button>
      </div>
    </form>
  );
}

export function ImapSettingsCard() {
  const q = useCrmQuery(() => crmApi.getImapSettings(), 'imap-settings');
  return (
    <Card as="section" padding="lg" aria-labelledby="set-imap">
      <CardHeader><CardTitle id="set-imap" as="h2">Casella email (IMAP)</CardTitle></CardHeader>
      {q.error && !q.data ? <Alert tone="danger" title="Non riesco a caricare la casella" action={{ label: 'Riprova', onClick: q.reload }}>{q.error}</Alert>
        : !q.data ? <LoadingRegion label="Caricamento impostazioni email…"><Skeleton height="14rem" /></LoadingRegion>
        : <ImapForm key={q.data.lastSyncAt ?? 'new'} initial={q.data} onSaved={s => q.setData(s)} />}
    </Card>
  );
}

function TemplateDialog({ template, stages, onClose, onSaved }: {
  template?: EmailTemplate; stages: { key: StageKey; label: string }[]; onClose: () => void; onSaved: () => void;
}) {
  const [name, setName] = useState(template?.name ?? '');
  const [subject, setSubject] = useState(template?.subject ?? '');
  const [body, setBody] = useState(template?.body ?? '');
  const [stage, setStage] = useState<string>(template?.stage ?? '');
  const [kinds, setKinds] = useState<MaterialKindKey[]>(template?.attachmentKinds ?? []);
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [serverError, setServerError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const submit = async () => {
    const errs: Record<string, string> = {};
    if (name.trim().length < 2) errs.name = 'Indica un nome.';
    if (body.trim() === '') errs.body = 'Scrivi il testo del modello.';
    if (Object.keys(errs).length) { setErrors(errs); return; }
    setErrors({});
    setLoading(true);
    setServerError(null);
    const req = { name: name.trim(), subject: subject.trim() || null, body, stage: (stage || null) as StageKey | null, attachmentKinds: kinds };
    try {
      if (template) await crmApi.updateEmailTemplate(template.id, req); else await crmApi.createEmailTemplate(req);
      onSaved();
    } catch (e) { setServerError(errorMessage(e, 'Salvataggio non riuscito')); setLoading(false); }
  };

  return (
    <Dialog
      open size="lg" dismissible={!loading} onOpenChange={o => { if (!o) onClose(); }} title={template ? 'Modifica modello' : 'Nuovo modello'}
      description="È una bozza da scaricare o copiare: l'app non invia nulla."
      footer={<><Button variant="secondary" onClick={onClose} disabled={loading}>Annulla</Button><Button type="submit" form="tpl-form" variant="primary" loading={loading}>Salva modello</Button></>}
    >
      <form id="tpl-form" noValidate className="flex flex-col gap-4" onSubmit={e => { e.preventDefault(); void submit(); }}>
        <RequiredLegend />
        <FormErrorSummary errors={errors} labels={{ name: 'Nome', body: 'Testo' }} />
        {serverError && <Alert tone="danger">{serverError}</Alert>}
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <Field label="Nome" required error={errors.name}><Input name="name" value={name} onChange={e => setName(e.target.value)} maxLength={120} disabled={loading} /></Field>
          <Field label="Fase consigliata" hint="Facoltativa.">
            <Select value={stage} onChange={e => setStage(e.target.value)} disabled={loading}>
              <option value="">Qualsiasi fase</option>
              {stages.map(s => <option key={s.key} value={s.key}>{s.label}</option>)}
            </Select>
          </Field>
        </div>
        <Field label="Oggetto"><Input value={subject} onChange={e => setSubject(e.target.value)} disabled={loading} /></Field>
        <Field label="Testo" required error={errors.body} hint="Segnaposto: {organizzazione}, {campagna}, {produzione}, {referente}, {nome}, {{materiali}}. I dati mancanti restano «[… da completare]».">
          <Textarea name="body" rows={10} value={body} onChange={e => setBody(e.target.value)} disabled={loading} />
        </Field>
        <p className="-mt-2 text-caption text-ink-muted">
          <code>{'{{materiali}}'}</code>: elenco dei link ai materiali selezionati. I materiali caricati come file vanno in allegato e non compaiono come link.
        </p>
        <AttachmentTypesPicker value={kinds} onChange={setKinds} disabled={loading} />
        {kinds.length > 0 && !body.includes('{{materiali}}') && (
          <Alert tone="info">Il testo non contiene {'{{materiali}}'}: i link non saranno inseriti nel corpo.</Alert>
        )}
      </form>
    </Dialog>
  );
}

export function EmailTemplatesCard() {
  const q = useCrmQuery(() => crmApi.getEmailTemplates(), 'email-templates-settings');
  const meta = useCrmQuery(() => crmApi.getMeta(), 'meta-for-templates');
  const { toast } = useToast();
  const [dialog, setDialog] = useState<{ template?: EmailTemplate } | null>(null);
  const [del, setDel] = useState<EmailTemplate | null>(null);
  const stages = meta.data?.stages ?? [];
  const stageLabel = (k: StageKey | null) => (k ? stages.find(s => s.key === k)?.label ?? k : null);

  return (
    <Card as="section" padding="lg" aria-labelledby="set-tpl">
      <CardHeader>
        <CardTitle id="set-tpl" as="h2">Modelli email</CardTitle>
        <Button variant="secondary" size="sm" leadingIcon={Plus} onClick={() => setDialog({})}>Nuovo modello</Button>
      </CardHeader>
      <p className="mb-3 text-body text-ink-muted">Sono bozze da copiare: l'app non invia nulla.</p>
      {q.error && !q.data ? <Alert tone="danger" title="Non riesco a caricare i modelli" action={{ label: 'Riprova', onClick: q.reload }}>{q.error}</Alert>
        : !q.data ? <LoadingRegion label="Caricamento modelli…"><Skeleton height="3rem" /><Skeleton height="3rem" /></LoadingRegion>
        : q.data.length === 0 ? <EmptyState variant="compact" icon={Mail} title="Nessun modello" description="Crea il primo modello per preparare le bozze delle email." primaryAction={{ label: 'Nuovo modello', onClick: () => setDialog({}) }} />
        : (
          <ul className="divide-y divide-line rounded-lg border border-line bg-canvas">
            {q.data.map(t => (
              <li key={t.id} className="flex flex-wrap items-center gap-2 px-3 py-2.5">
                <div className="min-w-0 flex-1">
                  <p className="flex flex-wrap items-center gap-2 font-medium text-ink">{t.name}{stageLabel(t.stage) && <Badge tone="neutral">{stageLabel(t.stage)}</Badge>}</p>
                  {t.subject && <p className="truncate text-caption text-ink-muted">{t.subject}</p>}
                </div>
                <IconButton label={`Modifica il modello ${t.name}`} icon={Pencil} size="sm" onClick={() => setDialog({ template: t })} />
                <IconButton label={`Elimina il modello ${t.name}`} icon={Trash2} size="sm" variant="danger" onClick={() => setDel(t)} />
              </li>
            ))}
          </ul>
        )}
      {dialog && <TemplateDialog template={dialog.template} stages={stages} onClose={() => setDialog(null)} onSaved={() => { setDialog(null); toast({ tone: 'ok', title: 'Modello salvato' }); q.reload(); }} />}
      {del && (
        <ConfirmDialog open onOpenChange={o => { if (!o) setDel(null); }} tone="danger" title="Eliminare il modello?" description={`«${del.name}» non sarà più disponibile per le bozze.`} confirmLabel="Elimina"
          onConfirm={async () => { await crmApi.deleteEmailTemplate(del.id); toast({ tone: 'ok', title: 'Modello eliminato' }); q.reload(); }} />
      )}
    </Card>
  );
}

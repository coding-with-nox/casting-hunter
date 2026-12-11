import { useEffect, useMemo, useState } from 'react';
import { Copy, Download, ExternalLink, Inbox, Link2, Mail, MailOpen, PenLine, Send } from 'lucide-react';
import { crmApi } from '../../api/crmApi';
import type { Contact, Email, EmailQuery, EmailTemplate, RenderedMaterial } from '../../api/crmTypes';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { errorMessage } from '../../lib/crm-errors';
import { MAX_EML_ATTACHMENTS_BYTES } from '../../lib/crm-attachments';
import { contactName, formatDateTime } from '../../lib/crm-format';
import { Alert } from '../ui/Alert';
import { Badge } from '../ui/Badge';
import { Button, ButtonExternalLink, ButtonLink } from '../ui/Button';
import { Checkbox } from '../ui/Checkbox';
import { Dialog } from '../ui/Dialog';
import { EmptyState } from '../ui/EmptyState';
import { Field } from '../ui/Field';
import { Input } from '../ui/Input';
import { Select } from '../ui/Select';
import { LoadingRegion, Skeleton } from '../ui/Skeleton';
import { Textarea } from '../ui/Textarea';
import { useToast } from '../ui/toast-context';
import { AttachmentCandidateList } from './AttachmentCandidateList';

async function copyText(text: string): Promise<boolean> {
  try { await navigator.clipboard.writeText(text); return true; } catch { return false; }
}

/** "Apri in webmail": URL risolto dal server, altrimenti si copia l'oggetto per cercarlo a mano. */
export function WebmailButton({ email }: { email: Email }) {
  const { toast } = useToast();
  if (email.webmailUrl) {
    return <ButtonExternalLink href={email.webmailUrl} variant="ghost" size="sm" aria-label={`Apri in webmail: ${email.subject}`}>Apri in webmail</ButtonExternalLink>;
  }
  return (
    <Button variant="ghost" size="sm" leadingIcon={Copy} aria-label={`Copia l'oggetto: ${email.subject}`}
      onClick={() => { void copyText(email.subject).then(ok => toast({ tone: ok ? 'ok' : 'danger', title: ok ? 'Oggetto copiato' : 'Copia non riuscita', description: ok ? 'Incollalo nella ricerca della webmail.' : email.subject })); }}>
      Copia oggetto
    </Button>
  );
}

function EmailItem({ email, onUnlink }: { email: Email; onUnlink?: (e: Email) => void }) {
  const [open, setOpen] = useState(false);
  const body = useCrmQuery(() => (open ? crmApi.getEmail(email.id) : Promise.resolve(null)), `email:${email.id}:${open}`);
  const Icon = email.direction === 'In' ? MailOpen : Send;
  return (
    <li className="flex flex-col gap-1 p-3">
      <div className="flex flex-wrap items-start gap-2">
        <Icon aria-hidden="true" className="mt-0.5 size-4 shrink-0 text-ink-muted" />
        <div className="min-w-0 flex-1">
          <p className="flex flex-wrap items-center gap-2 font-medium text-ink">
            {email.subject || '(senza oggetto)'}
            <Badge tone="neutral">{email.direction === 'In' ? 'Ricevuta' : 'Inviata'}</Badge>
            {email.linkSource === 'Manual' && <Badge tone="neutral" variant="outline">Collegata a mano</Badge>}
          </p>
          <p className="text-caption text-ink-muted">
            {email.fromName ? `${email.fromName} <${email.fromAddress}>` : email.fromAddress} · <time dateTime={email.sentAt} className="tabular-nums">{formatDateTime(email.sentAt)}</time>
          </p>
        </div>
      </div>
      <div className="flex flex-wrap items-center gap-1 pl-6">
        <Button variant="ghost" size="sm" aria-expanded={open} onClick={() => setOpen(o => !o)}>{open ? 'Nascondi testo' : 'Mostra testo'}</Button>
        <WebmailButton email={email} />
        {onUnlink && <Button variant="ghost" size="sm" onClick={() => onUnlink(email)}>Scollega</Button>}
      </div>
      {open && (
        <div className="ml-6 rounded-md bg-sunken p-3">
          {body.error ? <Alert tone="danger" action={{ label: 'Riprova', onClick: body.reload }}>{body.error}</Alert>
            : !body.data ? <p role="status" className="text-caption text-ink-muted">Caricamento…</p>
            : <p className="max-h-72 overflow-y-auto whitespace-pre-wrap break-words text-body text-ink-muted-strong">{body.data.bodyText?.trim() || 'Nessun testo: aprila in webmail.'}</p>}
        </div>
      )}
    </li>
  );
}

/** Elenco email collegate a una trattativa o a un contatto (solo testo, nessun invio). */
export function EmailList({ query, version = 0, onUnlink, empty }: {
  query: EmailQuery; version?: number; onUnlink?: (e: Email) => void; empty?: React.ReactNode;
}) {
  const q = useCrmQuery(() => crmApi.getEmails({ pageSize: 50, ...query }), `emails:${JSON.stringify(query)}:${version}`);
  if (q.error && !q.data) return <Alert tone="danger" title="Non riesco a caricare le email" action={{ label: 'Riprova', onClick: q.reload }}>{q.error}</Alert>;
  if (q.loading && !q.data) return <LoadingRegion label="Caricamento delle email…" className="flex flex-col gap-2"><Skeleton height="3.5rem" /><Skeleton height="3.5rem" /></LoadingRegion>;
  const items = q.data?.items ?? [];
  if (items.length === 0) return <>{empty ?? <EmptyState variant="compact" icon={Mail} title="Nessuna email collegata" description="Le conversazioni con i referenti compaiono qui dopo la sincronizzazione della casella." />}</>;
  return (
    <ul className="divide-y divide-line rounded-lg border border-line bg-surface">
      {items.map(e => <EmailItem key={e.id} email={e} onUnlink={onUnlink ? x => { onUnlink(x); } : undefined} />)}
    </ul>
  );
}

function LinkEmailsDialog({ opportunityId, onClose, onLinked }: { opportunityId: string; onClose: () => void; onLinked: () => void }) {
  const [text, setText] = useState('');
  const [term, setTerm] = useState('');
  useEffect(() => { const t = setTimeout(() => setTerm(text), 300); return () => clearTimeout(t); }, [text]);
  const q = useCrmQuery(() => crmApi.getEmails({ unlinked: true, q: term || undefined, pageSize: 30 }), `emails-unlinked:${term}`);
  const [selected, setSelected] = useState<string[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async () => {
    setLoading(true);
    setError(null);
    try {
      for (const id of selected) await crmApi.linkEmail(id, { opportunityId });
      onLinked();
    } catch (e) { setError(errorMessage(e)); setLoading(false); }
  };
  const items = q.data?.items ?? [];
  return (
    <Dialog
      open nested size="lg" dismissible={!loading} onOpenChange={o => { if (!o) onClose(); }} title="Collega email alla trattativa"
      description="Messaggi non ancora abbinati a nessuna trattativa."
      footer={<><Button variant="secondary" onClick={onClose} disabled={loading}>Annulla</Button><Button variant="primary" disabled={selected.length === 0} loading={loading} onClick={() => { void submit(); }}>Collega {selected.length > 0 ? `${selected.length} ` : ''}{selected.length === 1 ? 'messaggio' : 'messaggi'}</Button></>}
    >
      <div className="flex flex-col gap-3">
        {error && <Alert tone="danger">{error}</Alert>}
        <Field label="Cerca per mittente o oggetto" hideLabel><Input placeholder="Cerca per mittente o oggetto…" value={text} onChange={e => setText(e.target.value)} /></Field>
        {q.error && !q.data ? <Alert tone="danger" action={{ label: 'Riprova', onClick: q.reload }}>{q.error}</Alert>
          : q.loading && !q.data ? <LoadingRegion label="Caricamento…"><Skeleton height="3rem" /></LoadingRegion>
          : items.length === 0 ? <EmptyState variant="compact" icon={Inbox} title="Nessuna email da abbinare" />
          : (
            <ul className="divide-y divide-line">
              {items.map(e => (
                <li key={e.id}>
                  <Checkbox checked={selected.includes(e.id)} onCheckedChange={on => setSelected(s => on ? [...s, e.id] : s.filter(x => x !== e.id))}
                    label={e.subject || '(senza oggetto)'} description={`${e.fromName ?? e.fromAddress} · ${formatDateTime(e.sentAt) ?? ''}`} />
                </li>
              ))}
            </ul>
          )}
      </div>
    </Dialog>
  );
}

export function EmailsTab({ opportunityId, contacts, onWrite }: { opportunityId: string; contacts: Contact[]; onWrite: () => void }) {
  const settings = useCrmQuery(() => crmApi.getImapSettings(), 'imap-settings-tab');
  const { toast } = useToast();
  const [version, setVersion] = useState(0);
  const [linking, setLinking] = useState(false);
  const configured = !!settings.data?.host && settings.data.enabled;
  const hasContactEmail = useMemo(() => contacts.some(c => !!c.email), [contacts]);

  const unlink = async (e: Email) => {
    try { await crmApi.linkEmail(e.id, { opportunityId: null, contactId: null }); setVersion(v => v + 1); toast({ tone: 'ok', title: 'Email scollegata' }); }
    catch (err) { toast({ tone: 'danger', title: 'Operazione non riuscita', description: errorMessage(err) }); }
  };

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap justify-end gap-2">
        <Button variant="secondary" leadingIcon={Link2} onClick={() => setLinking(true)}>Collega email…</Button>
        <Button variant="primary" leadingIcon={PenLine} onClick={onWrite}>Scrivi email</Button>
      </div>
      {settings.data && !configured && (
        <Alert tone="info" title="Casella email non collegata" action={undefined}>
          Collega la casella per vedere qui le conversazioni.{' '}
          <ButtonLink to="/impostazioni?sezione=email" variant="ghost" size="sm">Impostazioni email</ButtonLink>
        </Alert>
      )}
      {settings.data?.lastError && <Alert tone="danger" title="Ultima sincronizzazione non riuscita">{settings.data.lastError}</Alert>}
      {configured && !hasContactEmail && <Alert tone="warn">Nessun referente con indirizzo email: i messaggi non possono essere abbinati in automatico.</Alert>}
      <EmailList query={{ opportunityId }} version={version} onUnlink={e => { void unlink(e); }} />
      {linking && <LinkEmailsDialog opportunityId={opportunityId} onClose={() => setLinking(false)} onLinked={() => { setLinking(false); setVersion(v => v + 1); toast({ tone: 'ok', title: 'Email collegate' }); }} />}
    </div>
  );
}

/** Bozza copiabile da modello: nessun invio, solo copia negli appunti. */
export function EmailDraftDialog({ opportunityId, contacts, onClose }: { opportunityId: string; contacts: Contact[]; onClose: () => void }) {
  const templates = useCrmQuery(() => crmApi.getEmailTemplates(), 'email-templates');
  const { toast } = useToast();
  const [templateId, setTemplateId] = useState('');
  const [contactId, setContactId] = useState(contacts.find(c => c.email)?.id ?? '');
  const [draft, setDraft] = useState<{ to: string; subject: string; body: string; missing: string[]; materials: RenderedMaterial[]; warnings: string[] } | null>(null);
  const [selected, setSelected] = useState<string[]>([]);
  const [building, setBuilding] = useState(false);
  const [emlError, setEmlError] = useState<string | null>(null);
  const [downloaded, setDownloaded] = useState(false);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const list: EmailTemplate[] = templates.data ?? [];
  const effectiveId = templateId || list[0]?.id || '';

  const render = async () => {
    setLoading(true);
    setError(null);
    try {
      const d = await crmApi.renderEmailTemplate(effectiveId, { opportunityId, contactId: contactId || null });
      setDraft({ to: d.to, subject: d.subject, body: d.body, missing: d.missingFields, materials: d.materials ?? [], warnings: d.warnings ?? [] });
      setSelected((d.materials ?? []).map(m => m.materialId));
      setEmlError(null);
      setDownloaded(false);
    } catch (e) { setError(errorMessage(e, 'Non riesco a preparare la bozza')); }
    setLoading(false);
  };
  const selectedBytes = (draft?.materials ?? []).filter(m => m.file && selected.includes(m.materialId)).reduce((n, m) => n + (m.file?.sizeBytes ?? 0), 0);
  const overLimit = selectedBytes > MAX_EML_ATTACHMENTS_BYTES;
  const buildEml = async () => {
    if (overLimit || building) return;
    setBuilding(true);
    setEmlError(null);
    try {
      await crmApi.downloadEmailEml(effectiveId, { opportunityId, contactId: contactId || null, materialIds: selected });
      setDownloaded(true);
      toast({ tone: 'ok', title: 'Bozza scaricata: aprila con il tuo programma di posta' });
    } catch (e) { setEmlError(errorMessage(e, 'Non riesco a preparare la bozza .eml')); }
    setBuilding(false);
  };
  const copy = async (what: string, text: string) => {
    const ok = await copyText(text);
    toast({ tone: ok ? 'ok' : 'danger', title: ok ? `${what} copiato` : 'Copia non riuscita' });
  };

  return (
    <Dialog
      open nested size="lg" onOpenChange={o => { if (!o) onClose(); }} title="Scrivi email"
      description="Nessun invio automatico: scarichi una bozza, la controlli e la invii dal tuo programma di posta (Outlook, Thunderbird)."
      footer={<Button variant="secondary" onClick={onClose}>Chiudi</Button>}
    >
      <div className="flex flex-col gap-4">
        {templates.error && !templates.data ? <Alert tone="danger" action={{ label: 'Riprova', onClick: templates.reload }}>{templates.error}</Alert>
          : templates.loading && !templates.data ? <LoadingRegion label="Caricamento modelli…"><Skeleton height="2.5rem" /></LoadingRegion>
          : list.length === 0 ? <EmptyState variant="compact" icon={Mail} title="Nessun modello disponibile" description="Crea un modello nelle impostazioni email." primaryAction={{ label: 'Impostazioni email', to: '/impostazioni?sezione=email' }} />
          : (
            <>
              <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                <Field label="Modello"><Select value={effectiveId} onChange={e => { setTemplateId(e.target.value); setDraft(null); }} options={list.map(t => ({ value: t.id, label: t.name }))} /></Field>
                <Field label="Destinatario">
                  <Select value={contactId} onChange={e => { setContactId(e.target.value); setDraft(null); }}>
                    <option value="">Nessuno / da completare</option>
                    {contacts.map(c => <option key={c.id} value={c.id}>{contactName(c)}{c.email ? ` (${c.email})` : ''}</option>)}
                  </Select>
                </Field>
              </div>
              <div><Button variant="secondary" loading={loading} onClick={() => { void render(); }}>{draft ? 'Rigenera bozza' : 'Prepara bozza'}</Button></div>
              {error && <Alert tone="danger">{error}</Alert>}
              {draft && (
                <div className="flex flex-col gap-3">
                  {draft.missing.length > 0 && (
                    <Alert tone="warn" title="Dati da completare">
                      Nella bozza restano dei segnaposto: {draft.missing.join(', ')}.
                    </Alert>
                  )}
                  <Field label="Destinatario (a)"><Input readOnly value={draft.to} /></Field>
                  <Field label="Oggetto"><Input value={draft.subject} onChange={e => setDraft({ ...draft, subject: e.target.value })} /></Field>
                  <Field label="Testo" hint="Le modifiche valgono solo per questa bozza."><Textarea rows={10} value={draft.body} onChange={e => setDraft({ ...draft, body: e.target.value })} /></Field>
                  {(draft.materials.length > 0 || draft.warnings.length > 0) && (
                    <AttachmentCandidateList candidates={draft.materials} selectedIds={selected} warnings={draft.warnings}
                      maxBytes={MAX_EML_ATTACHMENTS_BYTES} onToggle={(id, on) => setSelected(s => (on ? [...s, id] : s.filter(x => x !== id)))} />
                  )}
                  {emlError && <Alert tone="danger" action={{ label: 'Riprova', onClick: () => { void buildEml(); } }}>{emlError}</Alert>}
                  <div className="flex flex-wrap gap-2">
                    <Button variant="secondary" leadingIcon={Copy} onClick={() => { void copy('Oggetto', draft.subject); }}>Copia oggetto</Button>
                    <Button variant="secondary" leadingIcon={Copy} onClick={() => { void copy('Testo', draft.body); }}>Copia testo</Button>
                    <Button variant="primary" leadingIcon={Download} loading={building} aria-disabled={overLimit || building || undefined}
                      aria-describedby={overLimit ? 'eml-over' : undefined} onClick={() => { void buildEml(); }}>{building ? 'Preparazione…' : 'Prepara email (.eml)'}</Button>
                    {draft.to && <Button variant="ghost" leadingIcon={ExternalLink} onClick={() => { void copy('Destinatario', draft.to); }}>Copia destinatario</Button>}
                  </div>
                  {overLimit && <p id="eml-over" className="text-caption text-danger">Gli allegati superano il limite: deseleziona un file per scaricare la bozza.</p>}
                  {downloaded && <p role="status" className="text-caption text-ink-muted">Hai inviato l'email? Registra l'invio tra le email collegate alla trattativa.</p>}
                </div>
              )}
            </>
          )}
      </div>
    </Dialog>
  );
}

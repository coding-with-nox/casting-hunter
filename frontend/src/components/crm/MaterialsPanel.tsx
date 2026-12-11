import { useState } from 'react';
import { BadgeCheck, Copy, Download, FolderOpen, History, Link2, Lock, Paperclip, Pencil, Plus, Share2, Trash2 } from 'lucide-react';
import { crmApi } from '../../api/crmApi';
import type { Material, MaterialKindKey, MaterialRequest, MaterialVisibility } from '../../api/crmTypes';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { errorMessage } from '../../lib/crm-errors';
import { hostOf } from '../../lib/crm-engagement';
import { formatDate } from '../../lib/crm-format';
import { FILE_ACCEPT, MATERIAL_KINDS, MAX_FILE_BYTES, formatBytes, validateFile } from '../../lib/crm-attachments';
import { Alert } from '../ui/Alert';
import { Badge } from '../ui/Badge';
import { Button, ButtonExternalLink } from '../ui/Button';
import { ConfirmDialog, Dialog } from '../ui/Dialog';
import { EmptyState } from '../ui/EmptyState';
import { Field } from '../ui/Field';
import { IconButton } from '../ui/IconButton';
import { Input } from '../ui/Input';
import { Select } from '../ui/Select';
import { LoadingRegion, Skeleton } from '../ui/Skeleton';
import { Tag } from '../ui/Tag';
import { Textarea } from '../ui/Textarea';
import { useToast } from '../ui/toast-context';
import { FileUploadField } from './FileUploadField';
import { FormErrorSummary, RequiredLegend } from './form-utils';

export type MaterialScope = 'productions' | 'opportunities';
const KINDS: MaterialKindKey[] = MATERIAL_KINDS;
const VISIBILITIES: { value: MaterialVisibility; label: string }[] = [
  { value: 'Interno', label: 'Interno: solo per il team' },
  { value: 'Condivisibile', label: 'Condivisibile: si può inviare all\'esterno' },
];
const HTTP_RE = /^https?:\/\/[^\s/$.?#][^\s]*$/i;

const NEED_LINK_OR_FILE = 'Aggiungi un link o carica un file.';

function useFileDownload() {
  const { toast } = useToast();
  return (materialId: string, versionId: string, name: string) => {
    crmApi.downloadMaterialFile(materialId, versionId, name)
      .catch((e: unknown) => toast({ tone: 'danger', title: 'Download non riuscito', description: errorMessage(e) }));
  };
}

/** Icone con testo "Link" / "File · dimensione" per una versione. */
function SourceBadges({ url, file }: { url: string | null; file: { fileName: string; sizeBytes: number } | null }) {
  return (
    <>
      {url && <span className="inline-flex items-center gap-1"><Link2 aria-hidden="true" className="size-3.5" />Link</span>}
      {file && <span className="inline-flex items-center gap-1 tabular-nums"><Paperclip aria-hidden="true" className="size-3.5" />File · {formatBytes(file.sizeBytes)}</span>}
    </>
  );
}

function MaterialFormDialog({ scope, id, material, nested, onClose, onSaved }: {
  scope: MaterialScope; id: string; material?: Material; nested?: boolean; onClose: () => void; onSaved: () => void;
}) {
  const [title, setTitle] = useState(material?.title ?? '');
  const [url, setUrl] = useState(material?.url ?? '');
  const [kind, setKind] = useState<MaterialKindKey>(material?.kind ?? 'Documento');
  const [notes, setNotes] = useState(material?.notes ?? '');
  const [visibility, setVisibility] = useState<MaterialVisibility>(material?.visibility ?? 'Interno');
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [serverError, setServerError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);
  const { toast } = useToast();
  const download = useFileDownload();
  const latest = material?.versions[0];
  const existingFile = latest?.file ?? null;
  const [pending, setPending] = useState<File | null>(null);
  const [removeExisting, setRemoveExisting] = useState(false);
  const [fileError, setFileError] = useState<string | null>(null);
  const [confirmRemove, setConfirmRemove] = useState(false);
  const shown = pending ? { name: pending.name, size: pending.size }
    : existingFile && !removeExisting ? { name: existingFile.fileName, size: existingFile.sizeBytes } : null;

  const select = (f: File) => {
    const err = validateFile(f);
    setFileError(err);
    if (!err) { setPending(f); setErrors(e => ({ ...e, file: '' })); }
  };

  const submit = async () => {
    const errs: Record<string, string> = {};
    if (title.trim().length < 2) errs.title = 'Indica un nome.';
    if (url.trim() !== '' && !HTTP_RE.test(url.trim())) errs.url = 'Inserisci un indirizzo che inizi con https:// (o http://).';
    if (url.trim() === '' && !shown) errs.file = NEED_LINK_OR_FILE;
    if (Object.keys(errs).length) { setErrors(errs); return; }
    setErrors({});
    setLoading(true);
    setServerError(null);
    const req: MaterialRequest = { title: title.trim(), url: url.trim() || null, kind, notes: notes.trim() || null, visibility };
    try {
      const saved = material ? await crmApi.updateMaterial(material.id, req) : await crmApi.createMaterial(scope, id, req);
      const versionId = material ? latest?.id : saved.versions[0]?.id;
      try {
        if (versionId && pending) await crmApi.uploadMaterialFile(saved.id, versionId, pending);
        else if (versionId && removeExisting && existingFile) await crmApi.removeMaterialFile(saved.id, versionId);
      } catch (e) {
        toast({ tone: 'danger', title: 'Materiale salvato, ma il file no', description: errorMessage(e, 'Caricamento non riuscito. Riprova da «Modifica».') });
      }
      onSaved();
    } catch (e) { setServerError(errorMessage(e, 'Salvataggio non riuscito')); setLoading(false); }
  };

  return (
    <Dialog
      open nested={nested} dismissible={!loading} onOpenChange={o => { if (!o) onClose(); }}
      title={material ? 'Modifica materiale' : 'Nuovo materiale'}
      description="Aggiungi un link (Drive, YouTube…) o carica un file da allegare alle email."
      footer={<><Button variant="secondary" onClick={onClose} disabled={loading}>Annulla</Button><Button type="submit" form="material-form" variant="primary" loading={loading}>Salva</Button></>}
    >
      <form id="material-form" noValidate className="flex flex-col gap-4" onSubmit={e => { e.preventDefault(); void submit(); }}>
        <RequiredLegend />
        <FormErrorSummary errors={errors} labels={{ title: 'Nome', url: 'Link', file: 'File' }} />
        {serverError && <Alert tone="danger">{serverError}</Alert>}
        <Field label="Nome" required error={errors.title}><Input name="title" value={title} onChange={e => setTitle(e.target.value)} maxLength={200} disabled={loading} /></Field>
        <Field label="Link" error={errors.url}
          hint={material ? 'Facoltativo se c\'è un file. Corregge la versione più recente: per una nuova versione usa «Versioni».' : 'Facoltativo se carichi un file. Controlla che il link sia condiviso con chi lo riceverà.'}>
          <Input name="url" type="url" inputMode="url" value={url} onChange={e => setUrl(e.target.value)} disabled={loading} />
        </Field>
        <Field label="File" htmlFor="material-file" error={errors.file}>
          <FileUploadField id="material-file" value={shown} accept={FILE_ACCEPT} maxBytes={MAX_FILE_BYTES} error={fileError} disabled={loading}
            onSelect={select} onRemove={() => setConfirmRemove(true)}
            onDownload={!pending && existingFile && !removeExisting && material && latest ? () => download(material.id, latest.id, existingFile.fileName) : undefined} />
        </Field>
        <Field label="Tipo"><Select value={kind} onChange={e => setKind(e.target.value as MaterialKindKey)} options={KINDS.map(k => ({ value: k, label: k }))} disabled={loading} /></Field>
        <Field label="Visibilità" hint="Un materiale interno non va inviato fuori dal team.">
          <Select value={visibility} onChange={e => setVisibility(e.target.value as MaterialVisibility)} options={VISIBILITIES} disabled={loading} />
        </Field>
        <Field label="Note"><Textarea value={notes} onChange={e => setNotes(e.target.value)} maxLength={1000} disabled={loading} /></Field>
      </form>
      {confirmRemove && (
        <ConfirmDialog open nested onOpenChange={o => { if (!o) setConfirmRemove(false); }} tone="danger"
          title="Rimuovere il file?" description="Il link, se presente, resta. La rimozione avviene al salvataggio." confirmLabel="Rimuovi"
          onConfirm={() => { if (pending) setPending(null); else setRemoveExisting(true); setFileError(null); }} />
      )}
    </Dialog>
  );
}

/** Versioni di un materiale: nuovo link, approvazione (una sola) ed eliminazione. */
function MaterialVersionsDialog({ material, nested, onClose, onChanged }: {
  material: Material; nested?: boolean; onClose: () => void; onChanged: (m: Material) => void;
}) {
  const { toast } = useToast();
  const [url, setUrl] = useState('');
  const [notes, setNotes] = useState('');
  const [urlError, setUrlError] = useState('');
  const [busy, setBusy] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [newFile, setNewFile] = useState<File | null>(null);
  const [fileError, setFileError] = useState<string | null>(null);
  const download = useFileDownload();

  const run = async (key: string, action: () => Promise<Material>, ok: string) => {
    setBusy(key);
    setError(null);
    try { onChanged(await action()); toast({ tone: 'ok', title: ok }); return true; }
    catch (e) { setError(errorMessage(e, 'Operazione non riuscita')); return false; }
    finally { setBusy(null); }
  };

  const add = async () => {
    if (url.trim() !== '' && !HTTP_RE.test(url.trim())) { setUrlError('Inserisci un indirizzo che inizi con https:// (o http://).'); return; }
    if (url.trim() === '' && !newFile) { setUrlError(NEED_LINK_OR_FILE); return; }
    setUrlError('');
    const file = newFile;
    const ok = await run('new', async () => {
      const m = await crmApi.createMaterialVersion(material.id, { url: url.trim() || null, notes: notes.trim() || null });
      const created = m.versions[0];
      if (file && created) {
        try {
          const uv = await crmApi.uploadMaterialFile(m.id, created.id, file);
          return { ...m, versions: m.versions.map(v => (v.id === uv.id ? uv : v)) };
        } catch (e) {
          onChanged(m);
          throw e;
        }
      }
      return m;
    }, 'Versione aggiunta');
    if (ok) { setUrl(''); setNotes(''); setNewFile(null); setFileError(null); }
  };

  return (
    <Dialog
      open nested={nested} onOpenChange={o => { if (!o) onClose(); }} title={`Versioni: ${material.title}`}
      description="La versione approvata è quella da usare negli invii. Se ne approva una sola alla volta."
      footer={<Button variant="secondary" onClick={onClose}>Chiudi</Button>}
    >
      <div className="flex flex-col gap-4">
        {error && <Alert tone="danger">{error}</Alert>}
        {!material.approvedVersionId && <Alert tone="warn">Nessuna versione è approvata: scegline una prima di condividere il materiale.</Alert>}
        <ul className="divide-y divide-line rounded-lg border border-line">
          {material.versions.map(v => (
            <li key={v.id} className="flex flex-wrap items-center gap-2 p-3">
              <div className="min-w-0 flex-1">
                <p className="flex flex-wrap items-center gap-2 font-medium text-ink">
                  Versione {v.number}
                  {v.isApproved && <Badge tone="ok" icon={BadgeCheck}>Approvata</Badge>}
                </p>
                <p className="truncate text-caption text-ink-muted">{v.url ? `${hostOf(v.url)} · ` : ''}{formatDate(v.createdAt)}{v.notes ? ` · ${v.notes}` : ''}</p>
                <p className="flex flex-wrap items-center gap-x-3 text-caption text-ink-muted"><SourceBadges url={v.url} file={v.file} /></p>
                {v.file && <p className="truncate text-caption text-ink-muted" title={v.file.fileName}>{v.file.fileName}</p>}
              </div>
              <div className="flex items-center gap-1">
                {v.url && <ButtonExternalLink href={v.url} variant="secondary" size="sm" aria-label={`Apri la versione ${v.number}`}>Apri</ButtonExternalLink>}
                {v.file && <Button size="sm" variant="secondary" leadingIcon={Download} aria-label={`Scarica la versione ${v.number}: ${v.file.fileName}`}
                  onClick={() => download(material.id, v.id, v.file?.fileName ?? 'allegato')}>Scarica</Button>}
                {v.isApproved ? (
                  <Button size="sm" variant="ghost" loading={busy === `rm-${v.id}`} disabled={busy !== null}
                    onClick={() => { void run(`rm-${v.id}`, () => crmApi.removeMaterialApproval(material.id), 'Approvazione rimossa'); }}>Togli approvazione</Button>
                ) : (
                  <Button size="sm" variant="secondary" loading={busy === `ap-${v.id}`} disabled={busy !== null} aria-label={`Approva la versione ${v.number}`}
                    onClick={() => { void run(`ap-${v.id}`, () => crmApi.approveMaterialVersion(material.id, v.id), `Versione ${v.number} approvata`); }}>Approva</Button>
                )}
                <IconButton label={`Elimina la versione ${v.number}`} icon={Trash2} size="sm" variant="danger"
                  disabled={v.isApproved || material.versions.length <= 1 || busy !== null}
                  onClick={() => { void run(`del-${v.id}`, () => crmApi.deleteMaterialVersion(material.id, v.id), 'Versione eliminata'); }} />
              </div>
            </li>
          ))}
        </ul>
        <p className="text-caption text-ink-muted-strong">Una versione approvata o l'unica versione non si possono eliminare.</p>
        <form noValidate className="flex flex-col gap-3" onSubmit={e => { e.preventDefault(); void add(); }}>
          <h3 className="font-display text-h3 text-ink">Nuova versione</h3>
          <Field label="Link" hint="Facoltativo se carichi un file." error={urlError}><Input name="versionUrl" type="url" inputMode="url" value={url} onChange={e => setUrl(e.target.value)} disabled={busy !== null} /></Field>
          <Field label="File" htmlFor="version-file">
            <FileUploadField id="version-file" value={newFile ? { name: newFile.name, size: newFile.size } : null} accept={FILE_ACCEPT} maxBytes={MAX_FILE_BYTES}
              error={fileError} disabled={busy !== null} uploading={busy === 'new' && !!newFile}
              onSelect={f => { const err = validateFile(f); setFileError(err); if (!err) { setNewFile(f); setUrlError(''); } }}
              onRemove={() => { setNewFile(null); setFileError(null); }} />
          </Field>
          <Field label="Note sulla versione"><Input value={notes} onChange={e => setNotes(e.target.value)} maxLength={1000} disabled={busy !== null} /></Field>
          <div><Button type="submit" variant="primary" size="sm" leadingIcon={Plus} loading={busy === 'new'} disabled={busy !== null && busy !== 'new'}>Aggiungi versione</Button></div>
        </form>
      </div>
    </Dialog>
  );
}

interface Props { scope: MaterialScope; id: string; nested?: boolean; emptyHint?: string }

/** Elenco di link esterni (dossier, trailer, foto…) di una produzione o di una trattativa. */
export function MaterialsPanel({ scope, id, nested, emptyHint }: Props) {
  const [onlyShareable, setOnlyShareable] = useState(false);
  const [onlyApproved, setOnlyApproved] = useState(false);
  const filtered = onlyShareable || onlyApproved;
  const q = useCrmQuery(
    () => crmApi.getMaterials(scope, id, { visibility: onlyShareable ? 'Condivisibile' : undefined, approved: onlyApproved }),
    `materials:${scope}:${id}:${onlyShareable}:${onlyApproved}`,
  );
  const { toast } = useToast();
  const [dialog, setDialog] = useState<{ material?: Material } | null>(null);
  const [versionsId, setVersionsId] = useState<string | null>(null);
  const [del, setDel] = useState<Material | null>(null);
  const download = useFileDownload();

  const copy = async (m: Material & { url: string }) => {
    try { await navigator.clipboard.writeText(m.url); toast({ tone: 'ok', title: 'Link copiato' }); }
    catch { toast({ tone: 'danger', title: 'Non riesco a copiare', description: m.url }); }
  };

  const list = q.data ?? [];
  const versionsOf = list.find(m => m.id === versionsId) ?? null;
  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div role="group" aria-label="Filtri materiali" className="flex flex-wrap items-center gap-2">
          <Tag selected={onlyShareable} onToggle={() => setOnlyShareable(v => !v)}>Solo condivisibili</Tag>
          <Tag selected={onlyApproved} onToggle={() => setOnlyApproved(v => !v)}>Solo con versione approvata</Tag>
        </div>
        <Button variant="secondary" size="sm" leadingIcon={Plus} onClick={() => setDialog({})}>Nuovo materiale</Button>
      </div>
      {q.error && !q.data ? (
        <Alert tone="danger" title="Non riesco a caricare i materiali" action={{ label: 'Riprova', onClick: q.reload }}>{q.error}</Alert>
      ) : q.loading && !q.data ? (
        <LoadingRegion label="Caricamento dei materiali…" className="flex flex-col gap-2"><Skeleton height="3rem" /><Skeleton height="3rem" /></LoadingRegion>
      ) : list.length === 0 && filtered ? (
        <EmptyState variant="compact" live icon={FolderOpen} title="Nessun materiale con questi filtri"
          primaryAction={{ label: 'Reimposta filtri', onClick: () => { setOnlyShareable(false); setOnlyApproved(false); } }} />
      ) : list.length === 0 ? (
        <EmptyState variant="compact" icon={FolderOpen} title="Nessun materiale" description={emptyHint ?? 'Aggiungi i link a dossier, trailer e foto.'} primaryAction={{ label: 'Nuovo materiale', onClick: () => setDialog({}) }} />
      ) : (
        <ul className="divide-y divide-line rounded-lg border border-line bg-surface">
          {list.map(m => (
            <li key={m.id} className="flex flex-wrap items-center gap-2 p-3">
              <Link2 aria-hidden="true" className="size-4 shrink-0 text-ink-muted" />
              <div className="min-w-0 flex-1">
                <p className="flex flex-wrap items-center gap-2 font-medium text-ink">
                  {m.title}<Badge tone="neutral">{m.kind}</Badge>
                  {m.visibility === 'Condivisibile'
                    ? <Badge tone="info" icon={Share2}>Condivisibile</Badge>
                    : <Badge tone="neutral" variant="outline" icon={Lock}>Interno</Badge>}
                  {m.approvedVersion !== null
                    ? <Badge tone="ok" icon={BadgeCheck}>{`Approvata v${m.approvedVersion}`}</Badge>
                    : <Badge tone="warn">Da approvare</Badge>}
                </p>
                <p className="truncate text-caption text-ink-muted">{m.url ? hostOf(m.url) : ''}{m.versions.length > 1 ? ` · ${m.versions.length} versioni` : ''}{m.notes ? ` · ${m.notes}` : ''}</p>
                <p className="flex flex-wrap items-center gap-x-3 text-caption text-ink-muted"><SourceBadges url={m.url} file={m.versions[0]?.file ?? null} /></p>
              </div>
              <div className="flex flex-wrap items-center gap-1">
                {m.url && <ButtonExternalLink href={m.url} variant="secondary" size="sm" aria-label={`Apri: ${m.title}`}>Apri</ButtonExternalLink>}
                {m.versions[0]?.file && (
                  <Button size="sm" variant="secondary" leadingIcon={Download} aria-label={`Scarica: ${m.title}`}
                    onClick={() => download(m.id, m.versions[0].id, m.versions[0].file?.fileName ?? 'allegato')}>Scarica</Button>
                )}
                <IconButton label={`Versioni: ${m.title}`} icon={History} size="sm" onClick={() => setVersionsId(m.id)} />
                {m.url && <IconButton label={`Copia link: ${m.title}`} icon={Copy} size="sm" onClick={() => { void copy({ ...m, url: m.url ?? '' }); }} />}
                <IconButton label={`Modifica: ${m.title}`} icon={Pencil} size="sm" onClick={() => setDialog({ material: m })} />
                <IconButton label={`Elimina: ${m.title}`} icon={Trash2} size="sm" variant="danger" onClick={() => setDel(m)} />
              </div>
            </li>
          ))}
        </ul>
      )}
      {dialog && (
        <MaterialFormDialog scope={scope} id={id} material={dialog.material} nested={nested} onClose={() => setDialog(null)}
          onSaved={() => { setDialog(null); toast({ tone: 'ok', title: 'Materiale salvato' }); q.reload(); }} />
      )}
      {versionsOf && (
        <MaterialVersionsDialog material={versionsOf} nested={nested} onClose={() => setVersionsId(null)}
          onChanged={m => q.setData(prev => prev?.map(x => (x.id === m.id ? m : x)) ?? prev)} />
      )}
      {del && (
        <ConfirmDialog
          open nested={nested} onOpenChange={o => { if (!o) setDel(null); }} tone="danger"
          title="Eliminare il materiale?" description={`Verrà rimosso «${del.title}» con le sue versioni e gli eventuali file caricati. I file esterni al link non vengono toccati.`}
          confirmLabel="Elimina"
          onConfirm={async () => { await crmApi.deleteMaterial(del.id); toast({ tone: 'ok', title: 'Materiale eliminato' }); q.reload(); }}
        />
      )}
    </div>
  );
}

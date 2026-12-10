import { useState } from 'react';
import { Copy, FolderOpen, Link2, Pencil, Plus, Trash2 } from 'lucide-react';
import { crmApi } from '../../api/crmApi';
import type { Material, MaterialKindKey, MaterialRequest } from '../../api/crmTypes';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { errorMessage } from '../../lib/crm-errors';
import { hostOf } from '../../lib/crm-engagement';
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
import { Textarea } from '../ui/Textarea';
import { useToast } from '../ui/toast-context';
import { FormErrorSummary, RequiredLegend } from './form-utils';

export type MaterialScope = 'productions' | 'opportunities';
const KINDS: MaterialKindKey[] = ['Video', 'Audio', 'Documento', 'Immagine', 'Altro'];
const HTTP_RE = /^https?:\/\/[^\s/$.?#][^\s]*$/i;


function MaterialFormDialog({ scope, id, material, nested, onClose, onSaved }: {
  scope: MaterialScope; id: string; material?: Material; nested?: boolean; onClose: () => void; onSaved: () => void;
}) {
  const [title, setTitle] = useState(material?.title ?? '');
  const [url, setUrl] = useState(material?.url ?? '');
  const [kind, setKind] = useState<MaterialKindKey>(material?.kind ?? 'Documento');
  const [notes, setNotes] = useState(material?.notes ?? '');
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [serverError, setServerError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const submit = async () => {
    const errs: Record<string, string> = {};
    if (title.trim().length < 2) errs.title = 'Indica un nome.';
    if (!HTTP_RE.test(url.trim())) errs.url = 'Inserisci un indirizzo che inizi con https:// (o http://).';
    if (Object.keys(errs).length) { setErrors(errs); return; }
    setErrors({});
    setLoading(true);
    setServerError(null);
    const req: MaterialRequest = { title: title.trim(), url: url.trim(), kind, notes: notes.trim() || null };
    try {
      if (material) await crmApi.updateMaterial(material.id, req); else await crmApi.createMaterial(scope, id, req);
      onSaved();
    } catch (e) { setServerError(errorMessage(e, 'Salvataggio non riuscito')); setLoading(false); }
  };

  return (
    <Dialog
      open nested={nested} dismissible={!loading} onOpenChange={o => { if (!o) onClose(); }}
      title={material ? 'Modifica materiale' : 'Nuovo materiale'}
      description="Si salva solo il link: i file restano dove sono (Drive, YouTube…)."
      footer={<><Button variant="secondary" onClick={onClose} disabled={loading}>Annulla</Button><Button type="submit" form="material-form" variant="primary" loading={loading}>Salva</Button></>}
    >
      <form id="material-form" noValidate className="flex flex-col gap-4" onSubmit={e => { e.preventDefault(); void submit(); }}>
        <RequiredLegend />
        <FormErrorSummary errors={errors} labels={{ title: 'Nome', url: 'Link' }} />
        {serverError && <Alert tone="danger">{serverError}</Alert>}
        <Field label="Nome" required error={errors.title}><Input name="title" value={title} onChange={e => setTitle(e.target.value)} maxLength={200} disabled={loading} /></Field>
        <Field label="Link" required error={errors.url} hint="Controlla che il link sia condiviso con chi lo riceverà.">
          <Input name="url" type="url" inputMode="url" value={url} onChange={e => setUrl(e.target.value)} disabled={loading} />
        </Field>
        <Field label="Tipo"><Select value={kind} onChange={e => setKind(e.target.value as MaterialKindKey)} options={KINDS.map(k => ({ value: k, label: k }))} disabled={loading} /></Field>
        <Field label="Note"><Textarea value={notes} onChange={e => setNotes(e.target.value)} maxLength={1000} disabled={loading} /></Field>
      </form>
    </Dialog>
  );
}

interface Props { scope: MaterialScope; id: string; nested?: boolean; emptyHint?: string }

/** Elenco di link esterni (dossier, trailer, foto…) di una produzione o di una trattativa. */
export function MaterialsPanel({ scope, id, nested, emptyHint }: Props) {
  const q = useCrmQuery(() => crmApi.getMaterials(scope, id), `materials:${scope}:${id}`);
  const { toast } = useToast();
  const [dialog, setDialog] = useState<{ material?: Material } | null>(null);
  const [del, setDel] = useState<Material | null>(null);

  const copy = async (m: Material) => {
    try { await navigator.clipboard.writeText(m.url); toast({ tone: 'ok', title: 'Link copiato' }); }
    catch { toast({ tone: 'danger', title: 'Non riesco a copiare', description: m.url }); }
  };

  const list = q.data ?? [];
  return (
    <div className="flex flex-col gap-3">
      <div className="flex justify-end">
        <Button variant="secondary" size="sm" leadingIcon={Plus} onClick={() => setDialog({})}>Nuovo materiale</Button>
      </div>
      {q.error && !q.data ? (
        <Alert tone="danger" title="Non riesco a caricare i materiali" action={{ label: 'Riprova', onClick: q.reload }}>{q.error}</Alert>
      ) : q.loading && !q.data ? (
        <LoadingRegion label="Caricamento dei materiali…" className="flex flex-col gap-2"><Skeleton height="3rem" /><Skeleton height="3rem" /></LoadingRegion>
      ) : list.length === 0 ? (
        <EmptyState variant="compact" icon={FolderOpen} title="Nessun materiale" description={emptyHint ?? 'Aggiungi i link a dossier, trailer e foto.'} primaryAction={{ label: 'Nuovo materiale', onClick: () => setDialog({}) }} />
      ) : (
        <ul className="divide-y divide-line rounded-lg border border-line bg-surface">
          {list.map(m => (
            <li key={m.id} className="flex flex-wrap items-center gap-2 p-3">
              <Link2 aria-hidden="true" className="size-4 shrink-0 text-ink-muted" />
              <div className="min-w-0 flex-1">
                <p className="flex flex-wrap items-center gap-2 font-medium text-ink">{m.title}<Badge tone="neutral">{m.kind}</Badge></p>
                <p className="truncate text-caption text-ink-muted">{hostOf(m.url)}{m.notes ? ` · ${m.notes}` : ''}</p>
              </div>
              <div className="flex items-center gap-1">
                <ButtonExternalLink href={m.url} variant="secondary" size="sm" aria-label={`Apri: ${m.title}`}>Apri</ButtonExternalLink>
                <IconButton label={`Copia link: ${m.title}`} icon={Copy} size="sm" onClick={() => { void copy(m); }} />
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
      {del && (
        <ConfirmDialog
          open nested={nested} onOpenChange={o => { if (!o) setDel(null); }} tone="danger"
          title="Eliminare il materiale?" description={`Verrà rimosso il link «${del.title}». Il file originale non viene toccato.`}
          confirmLabel="Elimina"
          onConfirm={async () => { await crmApi.deleteMaterial(del.id); toast({ tone: 'ok', title: 'Materiale eliminato' }); q.reload(); }}
        />
      )}
    </div>
  );
}

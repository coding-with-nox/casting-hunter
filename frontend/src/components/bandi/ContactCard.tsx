import { ExternalLink, Mail, MapPin, Pencil, Phone } from 'lucide-react';
import type { TeatroContact } from '../../api/types';
import { Badge } from '../ui/Badge';
import { Button } from '../ui/Button';
import { Card, CardTitle } from '../ui/Card';
import { Field } from '../ui/Field';
import { IconButton } from '../ui/IconButton';
import { Input } from '../ui/Input';

export interface ContactFormData { website: string; email: string; phone: string; address: string; notes: string }

interface ContactCardProps {
  contact: TeatroContact;
  editing: boolean;
  editData: ContactFormData;
  saving: boolean;
  onEdit: () => void;
  onCancel: () => void;
  onChange: (d: ContactFormData) => void;
  onSave: () => void;
}

const FIELDS: { key: keyof ContactFormData; label: string; placeholder: string }[] = [
  { key: 'website', label: 'Sito web', placeholder: 'https://...' },
  { key: 'email', label: 'Email', placeholder: 'nome@teatro.it' },
  { key: 'phone', label: 'Telefono', placeholder: '+39 ...' },
  { key: 'address', label: 'Indirizzo', placeholder: 'Via, città' },
  { key: 'notes', label: 'Note', placeholder: 'Note' },
];

export function ContactCard({ contact: c, editing, editData, saving, onEdit, onCancel, onChange, onSave }: ContactCardProps) {
  return (
    <Card as="article" className="flex flex-col gap-3">
      <div className="flex items-start justify-between gap-2">
        <div className="min-w-0">
          <CardTitle className="leading-snug">{c.teatroName}</CardTitle>
          {c.regione && <Badge className="mt-1">{c.regione}</Badge>}
        </div>
        <div className="flex shrink-0 items-center gap-0.5">
          {c.website && (
            <a
              href={c.website}
              target="_blank"
              rel="noopener noreferrer"
              aria-label={`Apri sito di ${c.teatroName} (nuova scheda)`}
              className="inline-flex size-8 items-center justify-center rounded-md text-ink-muted-strong hover:bg-hover hover:text-ink pointer-coarse:size-10"
            >
              <ExternalLink aria-hidden="true" className="size-4" />
            </a>
          )}
          <IconButton label={`Modifica ${c.teatroName}`} icon={Pencil} size="sm" aria-expanded={editing} onClick={onEdit} />
        </div>
      </div>

      {editing ? (
        <form className="flex flex-col gap-3" onSubmit={e => { e.preventDefault(); onSave(); }}>
          {FIELDS.map(f => (
            <Field key={f.key} label={f.label}>
              <Input inputSize="sm" value={editData[f.key]} placeholder={f.placeholder} onChange={e => onChange({ ...editData, [f.key]: e.target.value })} />
            </Field>
          ))}
          <div className="flex gap-2">
            <Button type="submit" size="sm" variant="primary" loading={saving}>{saving ? 'Salvo…' : 'Salva'}</Button>
            <Button size="sm" variant="ghost" onClick={onCancel}>Annulla</Button>
          </div>
        </form>
      ) : (
        <div className="flex flex-col gap-1.5 text-body">
          {c.email ? (
            <a href={`mailto:${c.email}`} className="flex items-center gap-2 text-accent-text underline">
              <Mail aria-hidden="true" className="size-4 shrink-0" /> {c.email}
            </a>
          ) : <span className="flex items-center gap-2 text-ink-muted-strong"><Mail aria-hidden="true" className="size-4" /> Email non trovata</span>}
          {c.phone ? (
            <a href={`tel:${c.phone.replace(/\s/g, '')}`} className="flex items-center gap-2 text-accent-text underline">
              <Phone aria-hidden="true" className="size-4 shrink-0" /> {c.phone}
            </a>
          ) : <span className="flex items-center gap-2 text-ink-muted-strong"><Phone aria-hidden="true" className="size-4" /> Telefono non trovato</span>}
          {c.address && <p className="flex items-start gap-2 text-ink-muted-strong"><MapPin aria-hidden="true" className="mt-0.5 size-4 shrink-0" /> {c.address}</p>}
          {c.notes && <p className="italic text-ink-muted-strong">{c.notes}</p>}
          {c.scrapedAt && <p className="mt-1 text-caption text-ink-muted">Aggiornato {new Date(c.scrapedAt).toLocaleDateString('it-IT')}</p>}
        </div>
      )}
    </Card>
  );
}

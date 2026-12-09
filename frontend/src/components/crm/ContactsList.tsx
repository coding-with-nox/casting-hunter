import { Mail, Pencil, Phone, Plus, Users } from 'lucide-react';
import type { Contact } from '../../api/crmTypes';
import { contactName } from '../../lib/crm-format';
import { Badge } from '../ui/Badge';
import { Button } from '../ui/Button';
import { EmptyState } from '../ui/EmptyState';
import { IconButton } from '../ui/IconButton';

interface Props {
  contacts: Contact[];
  onAdd?: () => void;
  onEdit?: (c: Contact) => void;
  addVariant?: 'primary' | 'ghost';
}

export function ContactsList({ contacts, onAdd, onEdit, addVariant = 'ghost' }: Props) {
  if (contacts.length === 0) {
    return (
      <EmptyState
        variant="compact" icon={Users} title="Nessun referente"
        description="Aggiungi un referente con recapiti professionali pubblici."
        primaryAction={onAdd ? { label: 'Aggiungi referente', onClick: onAdd } : undefined}
      />
    );
  }
  return (
    <div className="flex flex-col gap-3">
      <ul className="flex flex-col divide-y divide-line">
        {contacts.map(c => (
          <li key={c.id} className="flex items-start justify-between gap-2 py-2 first:pt-0">
            <div className="min-w-0">
              <p className="flex flex-wrap items-center gap-2 font-semibold text-ink">
                {contactName(c)}
                {c.role && <Badge tone="neutral">{c.role}</Badge>}
              </p>
              <p className="mt-0.5 flex flex-wrap gap-x-3 gap-y-0.5 text-caption text-ink-muted">
                {c.email && (
                  <a href={`mailto:${c.email}`} aria-label={`Scrivi a ${contactName(c)}`} className="inline-flex items-center gap-1 text-accent-text hover:underline">
                    <Mail aria-hidden="true" className="size-3.5" />{c.email}
                  </a>
                )}
                {c.phone && (
                  <a href={`tel:${c.phone.replace(/\s+/g, '')}`} aria-label={`Chiama ${contactName(c)}`} className="inline-flex items-center gap-1 text-accent-text hover:underline">
                    <Phone aria-hidden="true" className="size-3.5" />{c.phone}
                  </a>
                )}
                {!c.email && !c.phone && <span>Recapiti da completare</span>}
              </p>
            </div>
            {onEdit && <IconButton label={`Modifica ${contactName(c)}`} icon={Pencil} size="sm" onClick={() => onEdit(c)} />}
          </li>
        ))}
      </ul>
      {onAdd && <div><Button variant={addVariant} size="sm" leadingIcon={Plus} onClick={onAdd}>Aggiungi referente</Button></div>}
    </div>
  );
}

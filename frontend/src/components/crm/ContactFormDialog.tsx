import { useState } from 'react';
import { crmApi } from '../../api/crmApi';
import type { Contact } from '../../api/crmTypes';
import { Alert } from '../ui/Alert';
import { Button } from '../ui/Button';
import { ConfirmDialog, Dialog } from '../ui/Dialog';
import { Field } from '../ui/Field';
import { Input } from '../ui/Input';
import { Textarea } from '../ui/Textarea';
import { errorMessage } from '../../lib/crm-errors';
import { FormErrorSummary, RequiredLegend } from './form-utils';

const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
const PHONE_RE = /^[\d\s+()\-./]{6,}$/;

interface Props {
  organizationId: string;
  organizationName: string;
  contact?: Contact;
  onClose: () => void;
  onSaved: (c: Contact) => void;
  onDeleted?: (id: string) => void;
}

export function ContactFormDialog({ organizationId, organizationName, contact, onClose, onSaved, onDeleted }: Props) {
  const [firstName, setFirstName] = useState(contact?.firstName ?? '');
  const [lastName, setLastName] = useState(contact?.lastName ?? '');
  const [role, setRole] = useState(contact?.role ?? '');
  const [email, setEmail] = useState(contact?.email ?? '');
  const [phone, setPhone] = useState(contact?.phone ?? '');
  const [source, setSource] = useState(contact?.sourceText ?? '');
  const [notes, setNotes] = useState(contact?.notes ?? '');
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [serverError, setServerError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);
  const [confirmDelete, setConfirmDelete] = useState(false);

  const submit = async () => {
    const next: Record<string, string> = {};
    if (firstName.trim() === '') next.firstName = 'Inserisci il nome del referente.';
    if (email.trim() !== '' && !EMAIL_RE.test(email.trim())) next.email = 'Inserisci un indirizzo email valido.';
    if (phone.trim() !== '' && !PHONE_RE.test(phone.trim())) next.phone = 'Inserisci un numero di telefono valido.';
    setErrors(next);
    if (Object.keys(next).length > 0) return;
    setLoading(true);
    setServerError(null);
    const req = {
      firstName: firstName.trim(), lastName: lastName.trim(), organizationId, role: role.trim() || null,
      email: email.trim() || null, phone: phone.trim() || null, sourceText: source.trim() || null, notes: notes.trim() || null,
    };
    try {
      onSaved(contact ? await crmApi.updateContact(contact.id, req) : await crmApi.createContact(req));
    } catch (e) {
      setServerError(`Non siamo riusciti a salvare. ${errorMessage(e, '')}`.trim());
      setLoading(false);
    }
  };

  return (
    <>
      <Dialog
        open nested dismissible={!loading} onOpenChange={o => { if (!o) onClose(); }}
        title={contact ? 'Modifica referente' : 'Nuovo referente'} description={organizationName}
        footer={
          <>
            {contact && onDeleted && (
              <Button variant="ghost" className="text-danger sm:mr-auto" onClick={() => setConfirmDelete(true)} disabled={loading}>Elimina referente</Button>
            )}
            <Button variant="secondary" onClick={onClose} disabled={loading}>Annulla</Button>
            <Button type="submit" form="contact-form" variant="primary" loading={loading}>{contact ? 'Salva modifiche' : 'Crea referente'}</Button>
          </>
        }
      >
        <form id="contact-form" noValidate onSubmit={e => { e.preventDefault(); void submit(); }}>
          <RequiredLegend />
          <div className="flex flex-col gap-4">
            <FormErrorSummary errors={errors} />
            {serverError && <Alert tone="danger">{serverError}</Alert>}
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
              <Field label="Nome" required error={errors.firstName}>
                <Input name="firstName" autoComplete="given-name" value={firstName} onChange={e => setFirstName(e.target.value)} maxLength={100} disabled={loading} autoFocus />
              </Field>
              <Field label="Cognome" hint="Se non lo conosci lascia vuoto.">
                <Input name="lastName" autoComplete="family-name" value={lastName} onChange={e => setLastName(e.target.value)} maxLength={100} disabled={loading} />
              </Field>
              <Field label="Ruolo" className="sm:col-span-2">
                <Input name="role" autoComplete="organization-title" value={role} onChange={e => setRole(e.target.value)} maxLength={100} disabled={loading} />
              </Field>
              <Field label="Email professionale" error={errors.email} hint="Inserisci solo recapiti professionali pubblici.">
                <Input name="email" type="email" autoComplete="email" value={email} onChange={e => setEmail(e.target.value)} disabled={loading} />
              </Field>
              <Field label="Telefono professionale" error={errors.phone}>
                <Input name="phone" type="tel" autoComplete="tel" value={phone} onChange={e => setPhone(e.target.value)} disabled={loading} />
              </Field>
              <Field label="Fonte del contatto" hint="Dove hai trovato il recapito (sito ufficiale, passaparola…)" className="sm:col-span-2">
                <Input name="source" value={source} onChange={e => setSource(e.target.value)} maxLength={500} disabled={loading} />
              </Field>
              <Field label="Note professionali" className="sm:col-span-2">
                <Textarea value={notes} onChange={e => setNotes(e.target.value)} maxLength={1000} disabled={loading} />
              </Field>
            </div>
            {email.trim() === '' && phone.trim() === '' && (
              <Alert tone="info">Senza email o telefono non potrai contattare questa persona dall'app.</Alert>
            )}
          </div>
        </form>
      </Dialog>
      {contact && onDeleted && (
        <ConfirmDialog
          nested open={confirmDelete} onOpenChange={setConfirmDelete}
          title="Eliminare il referente?" description={`${contact.firstName} ${contact.lastName}`.trim() + ' verrà rimosso dall\'organizzazione.'}
          confirmLabel="Elimina referente" tone="danger"
          onConfirm={async () => { await crmApi.deleteContact(contact.id); onDeleted(contact.id); }}
        />
      )}
    </>
  );
}

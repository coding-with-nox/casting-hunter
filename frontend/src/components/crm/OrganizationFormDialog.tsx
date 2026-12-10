import { useMemo, useState } from 'react';
import { useNavigate } from 'react-router';
import { ChevronDown, ChevronRight } from 'lucide-react';
import { crmApi, CrmApiError } from '../../api/crmApi';
import type { Organization, OrganizationRequest, ReliabilityKey } from '../../api/crmTypes';
import { useCrm } from '../../context/crm-context';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { organizationToRequest } from '../../lib/crm-requests';
import { dateInputToIso, isoToDateInput, todayInput } from '../../lib/crm-format';
import { Alert } from '../ui/Alert';
import { Button } from '../ui/Button';
import { Checkbox } from '../ui/Checkbox';
import { ConfirmDialog, Dialog } from '../ui/Dialog';
import { Field } from '../ui/Field';
import { Input } from '../ui/Input';
import { Select } from '../ui/Select';
import { Textarea } from '../ui/Textarea';
import { errorMessage } from '../../lib/crm-errors';
import { FormErrorSummary, RequiredLegend } from './form-utils';

const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
const PHONE_RE = /^[\d\s+()\-./]{6,}$/;
const URL_RE = /^https?:\/\/\S+\.\S+/i;

interface Props {
  organization?: Organization;
  /** Campagne preselezionate (dal progetto corrente). */
  defaultCampaignIds?: string[];
  onClose: () => void;
  onSaved: (o: Organization) => void;
}

export function OrganizationFormDialog({ organization: org, defaultCampaignIds, onClose, onSaved }: Props) {
  const { meta, campaigns } = useCrm();
  const navigate = useNavigate();
  const regions = useCrmQuery(() => crmApi.getTeatroRegions().catch(() => [] as string[]), 'regions');

  const [name, setName] = useState(org?.name ?? '');
  const [categories, setCategories] = useState<string[]>(org?.categories ?? []);
  const [campaignIds, setCampaignIds] = useState<string[]>(org?.campaignIds ?? defaultCampaignIds ?? []);
  const [city, setCity] = useState(org?.city ?? '');
  const [province, setProvince] = useState(org?.province ?? '');
  const [region, setRegion] = useState(org?.region ?? '');
  const [sourceUrl, setSourceUrl] = useState(org?.sourceUrl ?? '');
  const [sourceText, setSourceText] = useState(org?.sourceText ?? '');
  const [verifiedAt, setVerifiedAt] = useState(isoToDateInput(org?.verifiedAt));
  const [reliability, setReliability] = useState<ReliabilityKey>(org?.reliability ?? 'DaVerificare');
  const hasMore = !!(org && (org.address || org.postalCode || org.website || org.email || org.phone || org.capacity !== null || org.programming || org.notes));
  const [more, setMore] = useState(hasMore);
  const [address, setAddress] = useState(org?.address ?? '');
  const [postalCode, setPostalCode] = useState(org?.postalCode ?? '');
  const [website, setWebsite] = useState(org?.website ?? '');
  const [email, setEmail] = useState(org?.email ?? '');
  const [phone, setPhone] = useState(org?.phone ?? '');
  const [capacity, setCapacity] = useState(org?.capacity?.toString() ?? '');
  const [programming, setProgramming] = useState(org?.programming ?? '');
  const [notes, setNotes] = useState(org?.notes ?? '');

  const [errors, setErrors] = useState<Record<string, string>>({});
  const [serverError, setServerError] = useState<string | null>(null);
  const [duplicateId, setDuplicateId] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);
  const [confirmDiscard, setConfirmDiscard] = useState(false);
  const [dirty, setDirty] = useState(false);
  const touch = <T,>(set: (v: T) => void) => (v: T) => { set(v); setDirty(true); };

  // Categorie: prima quelle delle campagne scelte, poi le altre, poi quelle già presenti sulla scheda.
  const categoryOptions = useMemo(() => {
    const byCamp = meta.categoriesByCampaign;
    const ordered = [
      ...campaignIds.flatMap(id => byCamp[id] ?? []),
      ...Object.entries(byCamp).filter(([k]) => !campaignIds.includes(k)).flatMap(([, v]) => v),
      ...categories,
    ];
    return [...new Set(ordered)];
  }, [meta.categoriesByCampaign, campaignIds, categories]);

  const toggle = (list: string[], v: string) => (list.includes(v) ? list.filter(x => x !== v) : [...list, v]);

  const submit = async () => {
    const next: Record<string, string> = {};
    if (name.trim().length < 2) next.name = 'Inserisci il nome dell\'organizzazione.';
    if (campaignIds.length === 0) next.campaigns = 'Collega almeno una campagna.';
    if (province.trim() !== '' && !/^[A-Za-z]{2}$/.test(province.trim())) next.province = 'Usa la sigla di 2 lettere, ad esempio FI.';
    if (sourceUrl.trim() !== '' && /^https?/i.test(sourceUrl.trim()) && !URL_RE.test(sourceUrl.trim())) next.sourceUrl = 'Inserisci un indirizzo valido che inizi con https://';
    if (verifiedAt !== '' && verifiedAt > todayInput()) next.verifiedAt = 'La data di verifica non può essere futura.';
    if (reliability === 'Verificato' && (sourceUrl.trim() === '' && sourceText.trim() === '' || verifiedAt === ''))
      next.reliability = 'Per segnare come verificato indica la fonte e la data di verifica.';
    if (website.trim() !== '' && !URL_RE.test(website.trim())) next.website = 'Inserisci un indirizzo valido che inizi con https://';
    if (email.trim() !== '' && !EMAIL_RE.test(email.trim())) next.email = 'Inserisci un indirizzo email valido.';
    if (phone.trim() !== '' && !PHONE_RE.test(phone.trim())) next.phone = 'Inserisci un numero di telefono valido.';
    if (capacity.trim() !== '' && !/^\d+$/.test(capacity.trim())) next.capacity = 'Inserisci un numero intero positivo.';
    setErrors(next);
    if (Object.keys(next).length > 0) {
      if (['website', 'email', 'phone', 'capacity'].some(k => next[k])) setMore(true);
      return;
    }
    setLoading(true);
    setServerError(null);
    const base = org ? organizationToRequest(org) : { name: '' };
    const req: OrganizationRequest = {
      ...base,
      name: name.trim(), categories, campaignIds, city: city.trim() || null, province: province.trim().toUpperCase() || null,
      region: region.trim() || null, sourceUrl: sourceUrl.trim() || null, sourceText: sourceText.trim() || null,
      verifiedAt: dateInputToIso(verifiedAt), reliability, address: address.trim() || null,
      postalCode: postalCode.trim() || null, website: website.trim() || null, email: email.trim() || null,
      phone: phone.trim() || null, capacity: capacity.trim() === '' ? null : Number(capacity), programming: programming.trim() || null,
      notes: notes.trim() || null,
    };
    try {
      onSaved(org ? await crmApi.updateOrganization(org.id, req) : await crmApi.createOrganization(req));
    } catch (e) {
      setServerError(`Non siamo riusciti a salvare. ${errorMessage(e, '')}`.trim());
      if (e instanceof CrmApiError && e.status === 409) {
        setServerError(e.message);
        setDuplicateId(typeof e.body?.organizationId === 'string' ? e.body.organizationId : null);
      }
      setLoading(false);
    }
  };

  const requestClose = () => { if (dirty && !loading) setConfirmDiscard(true); else onClose(); };

  return (
    <>
      <Dialog
        open nested dismissible={!loading} onOpenChange={o => { if (!o) requestClose(); }}
        title={org ? 'Modifica organizzazione' : 'Nuova organizzazione'}
        footer={
          <>
            <Button variant="secondary" onClick={requestClose} disabled={loading}>Annulla</Button>
            <Button type="submit" form="org-form" variant="primary" loading={loading}>{org ? 'Salva modifiche' : 'Crea organizzazione'}</Button>
          </>
        }
      >
        <form id="org-form" noValidate onSubmit={e => { e.preventDefault(); void submit(); }}>
          <RequiredLegend />
          <div className="flex flex-col gap-4">
            <FormErrorSummary errors={errors} />
            {serverError && (
              <Alert tone="danger" action={duplicateId ? { label: 'Apri l\'organizzazione esistente', onClick: () => { onClose(); navigate(`/distribuzione/organizzazioni?org=${duplicateId}`); } } : undefined}>
                {serverError}
              </Alert>
            )}
            <Field label="Nome" required error={errors.name}>
              <Input name="name" value={name} onChange={e => touch(setName)(e.target.value)} maxLength={200} disabled={loading} autoFocus />
            </Field>
            <fieldset disabled={loading}>
              <legend className="mb-1 text-caption font-medium text-ink">Campagne <span aria-hidden="true" className="text-danger">*</span></legend>
              <div className="flex flex-wrap gap-x-4">
                {campaigns.map(c => (
                  <Checkbox key={c.id} label={c.name} checked={campaignIds.includes(c.id)}
                    onCheckedChange={() => touch(setCampaignIds)(toggle(campaignIds, c.id))} />
                ))}
              </div>
              {errors.campaigns && <p className="text-caption text-danger">{errors.campaigns}</p>}
            </fieldset>
            {categoryOptions.length > 0 && (
              <fieldset disabled={loading}>
                <legend className="mb-1 text-caption font-medium text-ink">Categorie</legend>
                <div className="grid grid-cols-1 gap-x-4 sm:grid-cols-2">
                  {categoryOptions.map(c => (
                    <Checkbox key={c} label={c} checked={categories.includes(c)} onCheckedChange={() => touch(setCategories)(toggle(categories, c))} />
                  ))}
                </div>
              </fieldset>
            )}
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
              <Field label="Città" hint="Serve per i filtri per zona."><Input name="city" value={city} onChange={e => touch(setCity)(e.target.value)} disabled={loading} /></Field>
              <div className="grid grid-cols-[6rem_1fr] gap-4">
                <Field label="Provincia" error={errors.province}>
                  <Input name="province" value={province} maxLength={2} className="uppercase" onChange={e => touch(setProvince)(e.target.value.toUpperCase())} disabled={loading} />
                </Field>
                <Field label="Regione">
                  <Input name="region" list="crm-regions" value={region} onChange={e => touch(setRegion)(e.target.value)} disabled={loading} />
                </Field>
              </div>
              <datalist id="crm-regions">{(regions.data ?? []).map(r => <option key={r} value={r} />)}</datalist>
              <Field label="Fonte (indirizzo)" error={errors.sourceUrl}>
                <Input name="sourceUrl" value={sourceUrl} onChange={e => touch(setSourceUrl)(e.target.value)} maxLength={500} placeholder="https://…" disabled={loading} />
              </Field>
              <Field label="Fonte (riferimento)">
                <Input name="sourceText" value={sourceText} onChange={e => touch(setSourceText)(e.target.value)} maxLength={500} disabled={loading} />
              </Field>
              <Field label="Data verifica" error={errors.verifiedAt}>
                <Input name="verifiedAt" type="date" value={verifiedAt} onChange={e => touch(setVerifiedAt)(e.target.value)} disabled={loading} />
              </Field>
              <Field label="Affidabilità" error={errors.reliability}>
                <Select name="reliability" value={reliability} onChange={e => touch(setReliability)(e.target.value as ReliabilityKey)} disabled={loading}
                  options={meta.reliabilities.map(r => ({ value: r.key, label: r.label }))} />
              </Field>
            </div>
            <div>
              <Button variant="ghost" size="sm" aria-expanded={more} leadingIcon={more ? ChevronDown : ChevronRight} onClick={() => setMore(m => !m)}>
                Altri dettagli (indirizzo, sito, email, telefono, capienza…)
              </Button>
              {more && (
                <div className="mt-3 grid grid-cols-1 gap-4 sm:grid-cols-2">
                  <Field label="Indirizzo" className="sm:col-span-2"><Input name="address" value={address} onChange={e => touch(setAddress)(e.target.value)} disabled={loading} /></Field>
                  <Field label="CAP"><Input name="postalCode" value={postalCode} onChange={e => touch(setPostalCode)(e.target.value)} maxLength={10} disabled={loading} /></Field>
                  <Field label="Capienza" error={errors.capacity}><Input name="capacity" inputMode="numeric" value={capacity} onChange={e => touch(setCapacity)(e.target.value)} disabled={loading} /></Field>
                  <Field label="Sito web" error={errors.website}><Input name="website" value={website} onChange={e => touch(setWebsite)(e.target.value)} placeholder="https://…" disabled={loading} /></Field>
                  <Field label="Email generale" error={errors.email} hint="Inserisci solo recapiti professionali pubblici."><Input name="email" type="email" value={email} onChange={e => touch(setEmail)(e.target.value)} disabled={loading} /></Field>
                  <Field label="Telefono" error={errors.phone}><Input name="phone" type="tel" value={phone} onChange={e => touch(setPhone)(e.target.value)} disabled={loading} /></Field>
                  <Field label="Programmazione"><Input name="programming" value={programming} onChange={e => touch(setProgramming)(e.target.value)} disabled={loading} /></Field>
                  <Field label="Note" className="sm:col-span-2"><Textarea value={notes} onChange={e => touch(setNotes)(e.target.value)} maxLength={2000} disabled={loading} /></Field>
                </div>
              )}
            </div>
          </div>
        </form>
      </Dialog>
      <ConfirmDialog
        nested open={confirmDiscard} onOpenChange={setConfirmDiscard}
        title="Scartare le modifiche?" description="Le modifiche non salvate andranno perse."
        confirmLabel="Scarta modifiche" cancelLabel="Continua a modificare" tone="danger"
        onConfirm={() => { onClose(); }}
      />
    </>
  );
}

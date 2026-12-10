import { NextStepSuggestion } from './NextStepSuggestion';
import { useState } from 'react';
import { TrendingDown } from 'lucide-react';
import { crmApi, CrmApiError } from '../../api/crmApi';
import type { Opportunity, OpportunityDetail, OpportunityRequest, PriorityKey } from '../../api/crmTypes';
import { useCrm } from '../../context/crm-context';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { opportunityToRequest } from '../../lib/crm-requests';
import {
  amountToInput, dateInputToIso, formatCurrency, isoToDateInput, parseAmount,
} from '../../lib/crm-format';
import { Alert } from '../ui/Alert';
import { Button } from '../ui/Button';
import { Checkbox } from '../ui/Checkbox';
import { ConfirmDialog, Dialog } from '../ui/Dialog';
import { Field } from '../ui/Field';
import { Input } from '../ui/Input';
import { RadioGroup } from '../ui/RadioGroup';
import { Select } from '../ui/Select';
import { Textarea } from '../ui/Textarea';
import { FormErrorSummary, RequiredLegend } from './form-utils';
import { OrganizationCombobox } from './OrganizationCombobox';

interface OrgRef { id: string; name: string; campaignIds?: string[] }

interface Props {
  /** In modifica: la scheda corrente (organizzazione e campagna restano bloccate). */
  opportunity?: Opportunity;
  /** Contatti già collegati alla trattativa (in modifica). */
  linkedContactIds?: string[];
  /** Organizzazione preimpostata e bloccata (dalla scheda organizzazione). */
  lockedOrganization?: OrgRef;
  onClose: () => void;
  onSaved: (d: OpportunityDetail) => void;
  onCreateOrganization?: () => void;
}

export function OpportunityFormDialog({ opportunity: opp, linkedContactIds, lockedOrganization, onClose, onSaved, onCreateOrganization }: Props) {
  const { meta, campaigns, defaultCampaignId, labelOf, openOpportunity } = useCrm();
  const editing = !!opp;
  const [org, setOrg] = useState<OrgRef | null>(
    opp ? { id: opp.organizationId, name: opp.organizationName } : lockedOrganization ?? null,
  );
  const orgLocked = editing || !!lockedOrganization;
  const initialCampaign = opp?.campaignId
    ?? (lockedOrganization?.campaignIds?.includes(defaultCampaignId ?? '') ? defaultCampaignId : lockedOrganization?.campaignIds?.[0])
    ?? defaultCampaignId ?? '';
  const [campaignId, setCampaignId] = useState(initialCampaign);
  const [priority, setPriority] = useState<PriorityKey>(opp?.priority ?? 'Media');
  const [value, setValue] = useState(amountToInput(opp?.expectedValue));
  const [costs, setCosts] = useState(amountToInput(opp?.expectedCosts));
  const [probability, setProbability] = useState(opp?.probability?.toString() ?? '');
  const [leadSource, setLeadSource] = useState(opp?.leadSource ?? '');
  const [nextAction, setNextAction] = useState(opp?.nextAction ?? '');
  const [nextDate, setNextDate] = useState(isoToDateInput(opp?.nextActionDate));
  const [contactIds, setContactIds] = useState<string[]>(linkedContactIds ?? []);
  const [notes, setNotes] = useState(opp?.notes ?? '');
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [serverError, setServerError] = useState<string | null>(null);
  const [duplicateId, setDuplicateId] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);
  const [dirty, setDirty] = useState(false);
  const [confirmDiscard, setConfirmDiscard] = useState(false);
  const touch = <T,>(set: (v: T) => void) => (v: T) => { set(v); setDirty(true); };

  const contacts = useCrmQuery(() => (org ? crmApi.getContacts(org.id) : Promise.resolve([])), `contacts:${org?.id ?? ''}`);

  const v = parseAmount(value);
  const c = parseAmount(costs);
  const margin = v !== null && c !== null && !Number.isNaN(v) && !Number.isNaN(c) ? v - c : null;

  const submit = async () => {
    const next: Record<string, string> = {};
    if (!org) next.organization = 'Scegli un\'organizzazione.';
    if (!campaignId) next.campaign = 'Scegli il progetto.';
    if (v !== null && (Number.isNaN(v) || v < 0)) next.value = Number.isNaN(v) ? 'Inserisci un importo valido, ad esempio 1200,50.' : 'L\'importo non può essere negativo.';
    if (c !== null && (Number.isNaN(c) || c < 0)) next.costs = Number.isNaN(c) ? 'Inserisci un importo valido, ad esempio 1200,50.' : 'L\'importo non può essere negativo.';
    if (probability.trim() !== '' && !(/^\d+$/.test(probability.trim()) && Number(probability) <= 100)) next.probability = 'Inserisci un numero da 0 a 100.';
    if (nextAction.trim() !== '' && nextDate === '') next.nextDate = 'Indica entro quando va fatta.';
    setErrors(next);
    if (Object.keys(next).length > 0) return;
    setLoading(true);
    setServerError(null);
    const req: OpportunityRequest = {
      ...(opp ? opportunityToRequest(opp) : { campaignId, organizationId: org!.id }),
      campaignId, organizationId: org!.id, priority,
      expectedValue: v, expectedCosts: c,
      probability: probability.trim() === '' ? null : Number(probability),
      leadSource: leadSource || null,
      nextAction: nextAction.trim() || (nextDate !== '' ? labelOf(meta.activityTypes, 'FollowUp') : null),
      nextActionDate: dateInputToIso(nextDate),
      notes: notes.trim() || null,
      contacts: contactIds.map(id => ({ contactId: id })),
    };
    try {
      onSaved(opp ? await crmApi.updateOpportunity(opp.id, req) : await crmApi.createOpportunity(req));
    } catch (e) {
      if (e instanceof CrmApiError && e.status === 409) {
        setServerError('C\'è già una trattativa per questa organizzazione in questa campagna.');
        setDuplicateId(typeof e.body?.opportunityId === 'string' ? e.body.opportunityId : null);
      } else {
        setServerError(`Non siamo riusciti a salvare. ${e instanceof Error ? e.message : ''}`.trim());
      }
      setLoading(false);
    }
  };

  const requestClose = () => { if (dirty && !loading) setConfirmDiscard(true); else onClose(); };
  const orgCampaigns = org?.campaignIds;

  return (
    <>
      <Dialog
        open nested dismissible={!loading} onOpenChange={o => { if (!o) requestClose(); }}
        title={editing ? 'Modifica trattativa' : 'Nuova trattativa'}
        footer={
          <>
            <Button variant="secondary" onClick={requestClose} disabled={loading}>Annulla</Button>
            <Button type="submit" form="opp-form" variant="primary" loading={loading}>{editing ? 'Salva modifiche' : 'Crea trattativa'}</Button>
          </>
        }
      >
        <form id="opp-form" noValidate onSubmit={e => { e.preventDefault(); void submit(); }}>
          <RequiredLegend />
          <div className="flex flex-col gap-4">
            <FormErrorSummary errors={errors} />
            {serverError && (
              <Alert tone="warn" action={duplicateId ? { label: 'Apri la trattativa esistente', onClick: () => { onClose(); openOpportunity(duplicateId, 'riepilogo'); } } : undefined}>
                {serverError}
              </Alert>
            )}
            <Field label="Organizzazione" required error={errors.organization}>
              {orgLocked
                ? <Input name="organization" value={org?.name ?? ''} readOnly />
                : (
                  <OrganizationCombobox
                    name="organization" value={org} disabled={loading}
                    onChange={o => {
                      setOrg({ id: o.id, name: o.name, campaignIds: o.campaignIds });
                      setContactIds([]);
                      setDirty(true);
                      if (o.campaignIds.length > 0 && !o.campaignIds.includes(campaignId)) setCampaignId(o.campaignIds[0]);
                    }}
                    onCreateNew={onCreateOrganization}
                  />
                )}
            </Field>
            {editing ? (
              <Field label="Campagna"><Input value={opp?.campaignName ?? ''} readOnly /></Field>
            ) : (
              <div>
                <RadioGroup
                  legend="Progetto" value={campaignId} disabled={loading}
                  onValueChange={touch(setCampaignId)}
                  options={campaigns.map(cm => ({
                    value: cm.id, label: cm.name,
                    disabled: !!orgCampaigns && orgCampaigns.length > 0 && !orgCampaigns.includes(cm.id),
                    description: !!orgCampaigns && orgCampaigns.length > 0 && !orgCampaigns.includes(cm.id) ? 'L\'organizzazione non è collegata a questa campagna' : undefined,
                  }))}
                />
                {errors.campaign && <p className="text-caption text-danger">{errors.campaign}</p>}
              </div>
            )}
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
              <Field label="Priorità">
                <Select value={priority} onChange={e => touch(setPriority)(e.target.value as PriorityKey)} disabled={loading}
                  options={meta.priorities.map(p => ({ value: p.key, label: p.label }))} />
              </Field>
              <Field label="Fonte lead">
                <Select value={leadSource} onChange={e => touch(setLeadSource)(e.target.value)} disabled={loading}>
                  <option value="">Non indicata</option>
                  {meta.leadSources.map(s => <option key={s} value={s}>{s}</option>)}
                  {leadSource && !meta.leadSources.includes(leadSource) && <option value={leadSource}>{leadSource}</option>}
                </Select>
              </Field>
              <Field label="Valore previsto (€)" error={errors.value}>
                <Input name="value" inputMode="decimal" value={value} onChange={e => touch(setValue)(e.target.value)}
                  onBlur={() => { if (v !== null && !Number.isNaN(v)) setValue(amountToInput(v)); }} disabled={loading} />
              </Field>
              <Field label="Costi previsti (€)" error={errors.costs}>
                <Input name="costs" inputMode="decimal" value={costs} onChange={e => touch(setCosts)(e.target.value)}
                  onBlur={() => { if (c !== null && !Number.isNaN(c)) setCosts(amountToInput(c)); }} disabled={loading} />
              </Field>
              <Field label="Probabilità (%)" error={errors.probability}>
                <Input name="probability" inputMode="numeric" value={probability} onChange={e => touch(setProbability)(e.target.value)} disabled={loading} />
              </Field>
              <div className="flex flex-col gap-1.5">
                <span className="text-caption font-medium text-ink">Margine previsto (calcolato)</span>
                <p className="flex h-9 items-center gap-1 text-body" aria-live="polite">
                  {margin === null ? <span className="text-ink-muted">Da definire</span>
                    : margin < 0
                      ? <span className="flex items-center gap-1 text-danger"><TrendingDown aria-hidden="true" className="size-4" />Margine negativo: {formatCurrency(margin)}</span>
                      : <span className="tabular-nums text-ink">{formatCurrency(margin)}</span>}
                </p>
              </div>
              {!editing && (
                <Field label="Prossima azione">
                  <Input name="nextAction" value={nextAction} onChange={e => touch(setNextAction)(e.target.value)} maxLength={200} disabled={loading} />
                </Field>
              )}
              <Field label="Data prossima azione" error={errors.nextDate}>
                <Input name="nextDate" type="date" value={nextDate} onChange={e => touch(setNextDate)(e.target.value)} disabled={loading} />
              </Field>
              <div className="sm:col-span-2">
                <NextStepSuggestion selected={nextDate} disabled={loading} onPick={d => touch(setNextDate)(d)} />
              </div>
            </div>
            {org && (
              <fieldset disabled={loading}>
                <legend className="mb-1 text-caption font-medium text-ink">Referenti coinvolti</legend>
                {contacts.loading ? <p role="status" className="text-caption text-ink-muted">Caricamento referenti…</p>
                  : (contacts.data ?? []).length === 0 ? <p className="text-caption text-ink-muted">Potrai aggiungerli dopo.</p>
                  : (contacts.data ?? []).map(ct => (
                    <Checkbox key={ct.id} label={`${ct.firstName} ${ct.lastName}`.trim()} description={ct.role ?? undefined}
                      checked={contactIds.includes(ct.id)}
                      onCheckedChange={on => touch(setContactIds)(on ? [...contactIds, ct.id] : contactIds.filter(x => x !== ct.id))} />
                  ))}
              </fieldset>
            )}
            <Field label="Note">
              <Textarea value={notes} onChange={e => touch(setNotes)(e.target.value)} maxLength={2000} disabled={loading} />
            </Field>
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

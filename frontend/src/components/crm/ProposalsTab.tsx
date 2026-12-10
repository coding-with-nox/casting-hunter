import { useState } from 'react';
import { Banknote, CircleCheck, CircleX, FilePen, History, MoreHorizontal, Plus, Send } from 'lucide-react';
import * as DropdownMenu from '@radix-ui/react-dropdown-menu';
import { crmApi } from '../../api/crmApi';
import type { Proposal, ProposalRequest, ProposalStatusKey } from '../../api/crmTypes';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { errorMessage } from '../../lib/crm-errors';
import { amountToInput, dateInputToIso, formatCurrency, formatDate, isoToDateInput, parseAmount } from '../../lib/crm-format';
import { Alert } from '../ui/Alert';
import { Badge } from '../ui/Badge';
import type { Tone } from '../ui/badge-styles';
import { Button } from '../ui/Button';
import { Card, CardHeader, CardTitle } from '../ui/Card';
import { Dialog } from '../ui/Dialog';
import { EmptyState } from '../ui/EmptyState';
import { Field } from '../ui/Field';
import { IconButton } from '../ui/IconButton';
import { Input } from '../ui/Input';
import { menuContent, menuItem } from '../ui/menu-styles';
import { Select } from '../ui/Select';
import { Textarea } from '../ui/Textarea';
import { useToast } from '../ui/toast-context';
import { CardSkeleton } from './CardSkeleton';
import { FormErrorSummary, RequiredLegend } from './form-utils';

const STATUSES: ProposalStatusKey[] = ['Bozza', 'Inviata', 'Accettata', 'Rifiutata', 'Sostituita'];
const STATUS_VISUAL: Record<ProposalStatusKey, { tone: Tone; variant: 'soft' | 'outline'; icon: typeof Send }> = {
  Bozza: { tone: 'neutral', variant: 'outline', icon: FilePen },
  Inviata: { tone: 'info', variant: 'soft', icon: Send },
  Accettata: { tone: 'ok', variant: 'soft', icon: CircleCheck },
  Rifiutata: { tone: 'danger', variant: 'soft', icon: CircleX },
  Sostituita: { tone: 'neutral', variant: 'soft', icon: History },
};

export function ProposalStatusBadge({ status }: { status: ProposalStatusKey }) {
  const v = STATUS_VISUAL[status];
  return <Badge tone={v.tone} variant={v.variant} icon={v.icon}>{status === 'Bozza' ? 'Bozza' : status}</Badge>;
}

interface FormProps {
  opportunityId: string;
  /** Modifica di una versione esistente. */
  proposal?: Proposal;
  /** Nuova versione precompilata dalla precedente. */
  basedOn?: Proposal;
  onClose: () => void;
  onSaved: (p: Proposal) => void;
}

function ProposalFormDialog({ opportunityId, proposal, basedOn, onClose, onSaved }: FormProps) {
  const src = proposal ?? basedOn;
  const [amount, setAmount] = useState(amountToInput(src?.amount));
  const [status, setStatus] = useState<ProposalStatusKey>(proposal?.status ?? 'Bozza');
  const [terms, setTerms] = useState(src?.terms ?? '');
  const [sentAt, setSentAt] = useState(isoToDateInput(proposal?.sentAt));
  const [validUntil, setValidUntil] = useState(isoToDateInput(src?.validUntil));
  const [notes, setNotes] = useState(src?.notes ?? '');
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [serverError, setServerError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const submit = async () => {
    const errs: Record<string, string> = {};
    const amt = parseAmount(amount);
    if (Number.isNaN(amt) || (amt !== null && amt < 0)) errs.amount = 'Inserisci un importo valido (≥ 0).';
    if (Object.keys(errs).length) { setErrors(errs); return; }
    setErrors({});
    setLoading(true);
    setServerError(null);
    const req: ProposalRequest = {
      amount: amt, status, terms: terms.trim() || null, sentAt: dateInputToIso(sentAt),
      validUntil: dateInputToIso(validUntil), notes: notes.trim() || null,
    };
    try {
      onSaved(proposal ? await crmApi.updateProposal(opportunityId, proposal.id, req) : await crmApi.createProposal(opportunityId, req));
    } catch (e) {
      setServerError(errorMessage(e, 'Salvataggio non riuscito'));
      setLoading(false);
    }
  };

  const title = proposal ? `Modifica proposta v${proposal.version}` : basedOn ? `Nuova versione (da v${basedOn.version})` : 'Nuova proposta';
  return (
    <Dialog
      open nested size="md" dismissible={!loading} onOpenChange={o => { if (!o) onClose(); }} title={title}
      description="Nessun importo è proposto in automatico: compila solo ciò che è stato concordato."
      footer={<><Button variant="secondary" onClick={onClose} disabled={loading}>Annulla</Button><Button type="submit" form="proposal-form" variant="primary" loading={loading}>Salva proposta</Button></>}
    >
      <form id="proposal-form" noValidate className="flex flex-col gap-4" onSubmit={e => { e.preventDefault(); void submit(); }}>
        <RequiredLegend />
        <FormErrorSummary errors={errors} labels={{ amount: 'Importo' }} />
        {serverError && <Alert tone="danger">{serverError}</Alert>}
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <Field label="Importo (€)" error={errors.amount} hint="Lascia vuoto se ancora da definire.">
            <Input name="amount" inputMode="decimal" value={amount} onChange={e => setAmount(e.target.value)} disabled={loading} />
          </Field>
          <Field label="Stato">
            <Select value={status} onChange={e => setStatus(e.target.value as ProposalStatusKey)} disabled={loading} options={STATUSES.map(s => ({ value: s, label: s }))} />
          </Field>
          <Field label="Inviata il">
            <Input type="date" value={sentAt} onChange={e => setSentAt(e.target.value)} disabled={loading} />
          </Field>
          <Field label="Valida fino al">
            <Input type="date" value={validUntil} onChange={e => setValidUntil(e.target.value)} disabled={loading} />
          </Field>
        </div>
        <Field label="Condizioni" hint="Cachet, ripartizione incasso, costi a carico di ciascuna parte, pagamenti, trattamento fiscale.">
          <Textarea rows={4} value={terms} onChange={e => setTerms(e.target.value)} maxLength={4000} disabled={loading} />
        </Field>
        <Field label="Note">
          <Textarea value={notes} onChange={e => setNotes(e.target.value)} maxLength={2000} disabled={loading} />
        </Field>
      </form>
    </Dialog>
  );
}

export function ProposalsTab({ opportunityId, onChanged }: { opportunityId: string; onChanged: () => void }) {
  const q = useCrmQuery(() => crmApi.getProposals(opportunityId), `proposals:${opportunityId}`);
  const { toast } = useToast();
  const [dialog, setDialog] = useState<{ proposal?: Proposal; basedOn?: Proposal } | null>(null);

  const setStatus = async (p: Proposal, status: ProposalStatusKey) => {
    try {
      await crmApi.updateProposal(opportunityId, p.id, {
        amount: p.amount, status, terms: p.terms, sentAt: status === 'Inviata' && !p.sentAt ? new Date().toISOString() : p.sentAt,
        validUntil: p.validUntil, notes: p.notes, currency: p.currency,
      });
      toast({ tone: 'ok', title: `Proposta v${p.version}: ${status.toLowerCase()}` });
      q.reload();
      onChanged();
    } catch (e) { toast({ tone: 'danger', title: 'Operazione non riuscita', description: errorMessage(e) }); }
  };

  const list = q.data ?? [];
  return (
    <div className="flex flex-col gap-4">
      <div className="flex justify-end">
        <Button variant="primary" leadingIcon={Plus} onClick={() => setDialog({})}>Nuova proposta</Button>
      </div>
      {q.error && !q.data ? (
        <Alert tone="danger" title="Non riesco a caricare le proposte" action={{ label: 'Riprova', onClick: q.reload }}>{q.error}</Alert>
      ) : q.loading && !q.data ? (
        <div role="status" aria-label="Caricamento delle proposte" className="flex flex-col gap-2"><CardSkeleton /><CardSkeleton /></div>
      ) : list.length === 0 ? (
        <EmptyState variant="compact" icon={Banknote} title="Nessuna proposta economica" description="Registra le condizioni offerte o richieste: ogni modifica crea una nuova versione." primaryAction={{ label: 'Nuova proposta', onClick: () => setDialog({}) }} />
      ) : (
        <ul className="flex flex-col gap-3">
          {list.map((p, i) => (
            <Card as="li" key={p.id} aria-labelledby={`prop-${p.id}`}>
              <CardHeader>
                <div className="flex min-w-0 flex-wrap items-center gap-2">
                  <CardTitle id={`prop-${p.id}`} as="h3">Versione {p.version}</CardTitle>
                  <ProposalStatusBadge status={p.status} />
                  {i === 0 && <Badge tone="accent">Ultima</Badge>}
                </div>
                <div className="flex items-center gap-1">
                  <Button variant="ghost" size="sm" aria-label={`Modifica la versione ${p.version}`} onClick={() => setDialog({ proposal: p })}>Modifica</Button>
                  <DropdownMenu.Root>
                    <DropdownMenu.Trigger asChild><IconButton label={`Altre azioni per la versione ${p.version}`} icon={MoreHorizontal} size="sm" /></DropdownMenu.Trigger>
                    <DropdownMenu.Portal>
                      <DropdownMenu.Content align="end" className={menuContent}>
                        {(['Inviata', 'Accettata', 'Rifiutata'] as const).filter(s => s !== p.status).map(s => (
                          <DropdownMenu.Item key={s} className={menuItem} onSelect={() => { void setStatus(p, s); }}>Segna come {s.toLowerCase()}</DropdownMenu.Item>
                        ))}
                        <DropdownMenu.Item className={menuItem} onSelect={() => setDialog({ basedOn: p })}>Nuova versione da questa</DropdownMenu.Item>
                      </DropdownMenu.Content>
                    </DropdownMenu.Portal>
                  </DropdownMenu.Root>
                </div>
              </CardHeader>
              <dl className="grid grid-cols-1 gap-x-6 gap-y-1 sm:grid-cols-2">
                <div className="flex justify-between gap-3"><dt className="text-caption text-ink-muted">Importo</dt><dd className="tabular-nums text-ink">{formatCurrency(p.amount) ?? <span className="text-ink-muted">Da definire</span>}</dd></div>
                {p.sentAt && <div className="flex justify-between gap-3"><dt className="text-caption text-ink-muted">Inviata il</dt><dd className="text-ink">{formatDate(p.sentAt)}</dd></div>}
                {p.validUntil && <div className="flex justify-between gap-3"><dt className="text-caption text-ink-muted">Valida fino al</dt><dd className="text-ink">{formatDate(p.validUntil)}</dd></div>}
                <div className="flex justify-between gap-3"><dt className="text-caption text-ink-muted">Aggiornata</dt><dd className="text-ink">{formatDate(p.updatedAt)}</dd></div>
              </dl>
              {p.terms && <p className="mt-2 whitespace-pre-line text-body text-ink-muted-strong">{p.terms}</p>}
              {p.notes && <p className="mt-2 whitespace-pre-line text-caption text-ink-muted">{p.notes}</p>}
            </Card>
          ))}
        </ul>
      )}
      {dialog && (
        <ProposalFormDialog
          opportunityId={opportunityId} proposal={dialog.proposal} basedOn={dialog.basedOn}
          onClose={() => setDialog(null)}
          onSaved={() => { setDialog(null); toast({ tone: 'ok', title: 'Proposta salvata' }); q.reload(); onChanged(); }}
        />
      )}
    </div>
  );
}

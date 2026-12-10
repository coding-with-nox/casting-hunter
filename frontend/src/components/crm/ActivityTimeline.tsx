import { useRef, useState } from 'react';
import { Check, CalendarClock, ListChecks, MoreHorizontal, Plus, Sparkles, X } from 'lucide-react';
import * as DropdownMenu from '@radix-ui/react-dropdown-menu';
import { crmApi } from '../../api/crmApi';
import type { Activity, ActivityStatusKey, ActivityTypeKey } from '../../api/crmTypes';
import { useCrm } from '../../context/crm-context';
import { ACTIVITY_ICONS, LAST_TYPE_KEY, readLastType } from '../../lib/crm-activity';
import { dateInputToIso, formatDate, todayInput } from '../../lib/crm-format';
import { Alert } from '../ui/Alert';
import { Badge } from '../ui/Badge';
import { Button } from '../ui/Button';
import { EmptyState } from '../ui/EmptyState';
import { Field } from '../ui/Field';
import { IconButton } from '../ui/IconButton';
import { Input } from '../ui/Input';
import { menuContent, menuItem } from '../ui/menu-styles';
import { RadioGroup } from '../ui/RadioGroup';
import { Select } from '../ui/Select';
import { ActivityFormDialog } from './ActivityFormDialog';
import { DueBadge } from './badges';
import { errorMessage } from '../../lib/crm-errors';
import { useActivityActions } from './useActivityActions';

function QuickAddActivity({ opportunityId, onCreated }: { opportunityId: string; onCreated: () => void }) {
  const { meta, labelOf } = useCrm();
  const [open, setOpen] = useState(false);
  const [mode, setMode] = useState<'Completata' | 'DaFare'>('Completata');
  const [type, setType] = useState<ActivityTypeKey>(readLastType() ?? 'Telefonata');
  const [title, setTitle] = useState('');
  const [date, setDate] = useState(todayInput());
  const [dateError, setDateError] = useState('');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [full, setFull] = useState(false);
  const triggerRef = useRef<HTMLButtonElement>(null);

  const reset = () => { setOpen(false); setTitle(''); setError(null); setDateError(''); requestAnimationFrame(() => triggerRef.current?.focus()); };

  const submit = async () => {
    if (date === '') { setDateError(mode === 'Completata' ? 'Indica quando è stata fatta.' : 'Indica quando va fatta.'); return; }
    setLoading(true);
    setError(null);
    const iso = dateInputToIso(date);
    try {
      await crmApi.createActivity(opportunityId, {
        type, title: title.trim() || labelOf(meta.activityTypes, type), status: mode,
        activityAt: mode === 'Completata' ? iso : null, dueAt: mode === 'DaFare' ? iso : null,
      });
      try { localStorage.setItem(LAST_TYPE_KEY, type); } catch { /* ignora */ }
      setLoading(false);
      reset();
      onCreated();
    } catch (e) {
      setError(errorMessage(e, 'Salvataggio non riuscito'));
      setLoading(false);
    }
  };

  if (!open) {
    return (
      <Button ref={triggerRef} variant="secondary" fullWidth leadingIcon={Plus} aria-expanded={false} onClick={() => setOpen(true)}>
        Aggiungi attività…
      </Button>
    );
  }
  return (
    <form
      className="flex flex-col gap-3 rounded-lg border border-line bg-surface p-3"
      aria-label="Aggiungi attività"
      onSubmit={e => { e.preventDefault(); void submit(); }}
      onKeyDown={e => { if (e.key === 'Escape') { e.stopPropagation(); reset(); } }}
    >
      {error && <Alert tone="danger">{error}</Alert>}
      <RadioGroup
        legend="Stato" value={mode} disabled={loading}
        onValueChange={v => { setMode(v as 'Completata' | 'DaFare'); setDate(v === 'Completata' ? todayInput() : ''); }}
        options={(['Completata', 'DaFare'] as const).map(k => ({ value: k, label: k === 'Completata' ? 'Già fatta' : 'Da pianificare' }))}
      />
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
        <Field label="Tipo">
          <Select value={type} onChange={e => setType(e.target.value as ActivityTypeKey)} disabled={loading}
            options={meta.activityTypes.map(t => ({ value: t.key, label: t.label }))} />
        </Field>
        <Field label="Titolo" className="sm:col-span-1">
          <Input autoFocus value={title} onChange={e => setTitle(e.target.value)} placeholder={labelOf(meta.activityTypes, type)} maxLength={200} disabled={loading} />
        </Field>
        <Field label="Quando" required error={dateError}>
          <Input type="date" value={date} onChange={e => { setDate(e.target.value); setDateError(''); }} disabled={loading} />
        </Field>
      </div>
      <div className="flex flex-wrap gap-2">
        <Button type="submit" variant="primary" size="sm" loading={loading}>Aggiungi</Button>
        <Button variant="ghost" size="sm" onClick={reset} disabled={loading}>Annulla</Button>
        <Button variant="ghost" size="sm" onClick={() => setFull(true)} disabled={loading}>Altri campi…</Button>
      </div>
      {full && (
        <ActivityFormDialog
          opportunityId={opportunityId}
          defaults={{ type, title, mode: mode === 'Completata' ? 'done' : 'todo', date }}
          onClose={() => setFull(false)}
          onSaved={() => { setFull(false); reset(); onCreated(); }}
        />
      )}
    </form>
  );
}

function TimelineItem({
  a, onComplete, onReschedule, onEdit, onCancel, onAccept, onReject,
}: {
  a: Activity;
  onComplete: () => void; onReschedule: () => void; onEdit: () => void; onCancel: () => void;
  onAccept: () => void; onReject: () => void;
}) {
  const { meta, labelOf } = useCrm();
  const [expanded, setExpanded] = useState(false);
  const Icon = ACTIVITY_ICONS[a.type] ?? ACTIVITY_ICONS.Altro;
  const open = a.status === 'DaFare' || a.status === 'InCorso';
  const text = [a.outcome && `Esito: ${a.outcome}`, a.notes].filter(Boolean).join(' · ');
  const long = text.length > 140;
  const when = open ? a.dueAt : a.activityAt ?? a.dueAt;
  return (
    <li className="relative flex gap-3 pb-4 last:pb-0">
      <span aria-hidden="true" className="relative z-0 flex size-8 shrink-0 items-center justify-center rounded-full bg-sunken text-ink-muted-strong">
        <Icon className="size-4" />
      </span>
      <div className="min-w-0 flex-1">
        <p className="flex flex-wrap items-center gap-2 font-semibold text-ink">
          {a.title}
          <Badge tone="neutral">{labelOf(meta.activityTypes, a.type)}</Badge>
          {a.status === 'Annullata' && <Badge tone="neutral" variant="outline">Annullata</Badge>}
          {a.isNextAction && open && <Badge tone="accent">Prossima azione</Badge>}
          {a.isSuggested && open && <Badge tone="gold" icon={Sparkles}>Suggerita</Badge>}
        </p>
        <p className="mt-0.5 flex flex-wrap items-center gap-2 text-caption text-ink-muted">
          {open && <DueBadge dueAt={a.dueAt} />}
          {when && <time dateTime={when} className="tabular-nums">{formatDate(when)}</time>}
        </p>
        {text && (
          <p className={`mt-1 text-body text-ink-muted-strong ${expanded ? '' : 'line-clamp-3'}`}>{text}</p>
        )}
        {long && (
          <Button variant="ghost" size="sm" className="-ml-2" aria-expanded={expanded} onClick={() => setExpanded(x => !x)}>
            {expanded ? 'Mostra meno' : 'Mostra tutto'}
          </Button>
        )}
        <div className="mt-1 flex flex-wrap items-center gap-2">
          {open && a.isSuggested && (
            <>
              <Button variant="primary" size="sm" leadingIcon={Check} aria-label={`Accetta il suggerimento: ${a.title}`} onClick={onAccept}>Accetta</Button>
              <Button variant="ghost" size="sm" leadingIcon={X} aria-label={`Rifiuta il suggerimento: ${a.title}`} onClick={onReject}>Rifiuta</Button>
            </>
          )}
          {open && !a.isSuggested && (
            <>
              <Button variant="secondary" size="sm" leadingIcon={Check} aria-label={`Completa: ${a.title}`} onClick={onComplete}>Completa</Button>
              <Button variant="ghost" size="sm" leadingIcon={CalendarClock} aria-label={`Riprogramma: ${a.title}`} onClick={onReschedule}>Riprogramma</Button>
            </>
          )}
          <DropdownMenu.Root>
            <DropdownMenu.Trigger asChild>
              <IconButton label={`Altre azioni per ${a.title}`} icon={MoreHorizontal} size="sm" />
            </DropdownMenu.Trigger>
            <DropdownMenu.Portal>
              <DropdownMenu.Content align="end" className={menuContent}>
                <DropdownMenu.Item className={menuItem} onSelect={onEdit}>Modifica</DropdownMenu.Item>
                {open && <DropdownMenu.Item className={menuItem} onSelect={onCancel}>Annulla attività</DropdownMenu.Item>}
              </DropdownMenu.Content>
            </DropdownMenu.Portal>
          </DropdownMenu.Root>
        </div>
      </div>
    </li>
  );
}

const byDue = (a: Activity, b: Activity) => (a.dueAt ?? '9999').localeCompare(b.dueAt ?? '9999');
const byDoneDesc = (a: Activity, b: Activity) => (b.activityAt ?? b.dueAt ?? b.createdAt).localeCompare(a.activityAt ?? a.dueAt ?? a.createdAt);
const isOpen = (s: ActivityStatusKey) => s === 'DaFare' || s === 'InCorso';

interface TimelineProps {
  opportunityId: string;
  items: Activity[];
  onChanged: (message: string) => void;
}

export function ActivityTimeline({ opportunityId, items, onChanged }: TimelineProps) {
  const [announce, setAnnounce] = useState('');
  const todoRef = useRef<HTMLHeadingElement>(null);
  const actions = useActivityActions(msg => { setAnnounce(msg); onChanged(msg); requestAnimationFrame(() => todoRef.current?.focus()); });
  const todo = items.filter(a => isOpen(a.status)).sort(byDue);
  const done = items.filter(a => !isOpen(a.status)).sort(byDoneDesc);

  const renderList = (list: Activity[]) => (
    <ol className="relative flex flex-col before:absolute before:bottom-4 before:left-4 before:top-4 before:w-px before:bg-line">
      {list.map(a => (
        <TimelineItem key={a.id} a={a}
          onComplete={() => actions.complete(a)} onReschedule={() => actions.reschedule(a)}
          onEdit={() => actions.edit(a)} onCancel={() => actions.cancel(a)}
          onAccept={() => { void actions.accept(a); }} onReject={() => { void actions.reject(a); }} />
      ))}
    </ol>
  );

  return (
    <div className="flex flex-col gap-5">
      <QuickAddActivity opportunityId={opportunityId} onCreated={() => { setAnnounce('Attività aggiunta'); onChanged('Attività aggiunta'); }} />
      <span role="status" className="sr-only">{announce}</span>
      {items.length === 0 ? (
        <EmptyState variant="compact" icon={ListChecks} title="Ancora nessuna attività" description="Registra il primo contatto o pianifica un follow-up." />
      ) : (
        <>
          <section aria-labelledby="tl-todo">
            <h3 id="tl-todo" ref={todoRef} tabIndex={-1} className="mb-2 text-overline text-ink-muted outline-none">Da fare ({todo.length})</h3>
            {todo.length === 0 ? <p className="text-body text-ink-muted">Niente da fare al momento.</p> : renderList(todo)}
          </section>
          {done.length > 0 && (
            <section aria-labelledby="tl-done">
              <h3 id="tl-done" className="mb-2 text-overline text-ink-muted">Storico ({done.length})</h3>
              {renderList(done)}
            </section>
          )}
        </>
      )}
      {actions.dialogs}
    </div>
  );
}

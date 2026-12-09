import { useEffect, useState } from 'react';
import * as Popover from '@radix-ui/react-popover';
import { Command } from 'cmdk';
import { ChevronDown, Plus, Search } from 'lucide-react';
import { crmApi } from '../../api/crmApi';
import type { OrganizationSummary } from '../../api/crmTypes';
import { cn } from '../../lib/cn';
import { controlStyles } from '../ui/control-styles';

interface Props {
  value: { id: string; name: string } | null;
  onChange: (org: OrganizationSummary) => void;
  /** Ultima voce "Crea nuova organizzazione…". */
  onCreateNew?: () => void;
  disabled?: boolean;
  invalid?: boolean;
  id?: string;
  name?: string;
  'aria-describedby'?: string;
  required?: boolean;
}

/** Ricerca organizzazioni lato server (nome, città) in un popover con listbox accessibile. */
export function OrganizationCombobox({ value, onChange, onCreateNew, disabled, invalid, id, name, required, ...rest }: Props) {
  const [open, setOpen] = useState(false);
  const [query, setQuery] = useState('');
  const [results, setResults] = useState<OrganizationSummary[]>([]);
  const [settled, setSettled] = useState<string | null>(null);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    if (!open) return;
    let active = true;
    const t = setTimeout(() => {
      crmApi.searchOrganizations({ q: query.trim() || undefined, pageSize: 20 }).then(
        r => { if (active) { setResults(r.items); setFailed(false); setSettled(query); } },
        () => { if (active) { setFailed(true); setSettled(query); } },
      );
    }, 200);
    return () => { active = false; clearTimeout(t); };
  }, [open, query]);

  const loading = open && settled !== query;

  return (
    <Popover.Root open={open} onOpenChange={o => { setOpen(o); if (!o) { setQuery(''); setSettled(null); } }}>
      <Popover.Trigger asChild>
        <button
          type="button"
          role="combobox"
          id={id}
          name={name}
          aria-expanded={open}
          aria-haspopup="listbox"
          aria-invalid={invalid || undefined}
          aria-required={required || undefined}
          aria-describedby={rest['aria-describedby']}
          disabled={disabled}
          className={controlStyles({ invalid, className: 'flex items-center justify-between gap-2 text-left' })}
        >
          <span className={cn('truncate', !value && 'text-ink-muted')}>{value?.name ?? 'Cerca organizzazione…'}</span>
          <ChevronDown aria-hidden="true" className="size-4 shrink-0 text-ink-muted" />
        </button>
      </Popover.Trigger>
      <Popover.Portal>
        <Popover.Content
          align="start"
          sideOffset={4}
          className="z-(--z-popover) w-(--radix-popover-trigger-width) min-w-64 overflow-hidden rounded-lg border border-line bg-surface shadow-pop data-[state=open]:animate-fade-in"
        >
          <Command shouldFilter={false} label="Organizzazioni" loop>
            <div className="flex items-center gap-2 border-b border-line px-3">
              <Search aria-hidden="true" className="size-4 shrink-0 text-ink-muted" />
              <Command.Input
                value={query}
                onValueChange={setQuery}
                aria-label="Cerca organizzazione per nome o città"
                placeholder="Nome o città…"
                className="h-10 w-full bg-transparent text-body text-ink outline-none"
              />
            </div>
            <Command.List className="max-h-64 overflow-y-auto p-1">
              {loading && <div role="status" className="px-3 py-4 text-center text-body text-ink-muted">Ricerca in corso…</div>}
              {!loading && failed && <div role="alert" className="px-3 py-4 text-center text-body text-danger">Ricerca non riuscita. Riprova.</div>}
              {!loading && !failed && results.length === 0 && (
                <div role="status" className="px-3 py-4 text-center text-body text-ink-muted">Nessuna organizzazione trovata</div>
              )}
              {!loading && results.map(o => (
                <Command.Item
                  key={o.id}
                  value={o.id}
                  onSelect={() => { onChange(o); setOpen(false); }}
                  className="flex min-h-10 cursor-pointer flex-col justify-center rounded-md px-2.5 py-1 text-body text-ink data-[selected=true]:bg-accent-soft data-[selected=true]:text-accent-text"
                >
                  <span>{o.name}</span>
                  {(o.city || o.region) && <span className="text-caption text-ink-muted">{[o.city, o.region].filter(Boolean).join(' · ')}</span>}
                </Command.Item>
              ))}
              {onCreateNew && (
                <Command.Item
                  value="__create__"
                  onSelect={() => { setOpen(false); onCreateNew(); }}
                  className="mt-1 flex min-h-10 cursor-pointer items-center gap-2 rounded-md border-t border-line px-2.5 text-body text-accent-text data-[selected=true]:bg-accent-soft"
                >
                  <Plus aria-hidden="true" className="size-4" />
                  Crea nuova organizzazione…
                </Command.Item>
              )}
            </Command.List>
          </Command>
        </Popover.Content>
      </Popover.Portal>
    </Popover.Root>
  );
}

import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { Ban, Check, ListChecks, type LucideIcon } from 'lucide-react';
import type { SearchTag, TagMode } from '../../api/tagsApi';
import { MAX_TAG_LENGTH, TAG_COUNTER_FROM, validateTagTerm } from '../../lib/tags';
import { Alert } from '../ui/Alert';
import { Button } from '../ui/Button';
import { Card } from '../ui/Card';
import { Input } from '../ui/Input';
import { Skeleton } from '../ui/Skeleton';
import { Tag } from '../ui/Tag';
import type { Tone } from '../ui/badge-styles';

const TAG_GROUPS: Record<TagMode, { label: string; rule: string; icon: LucideIcon; tone: Tone; iconClass: string }> = {
  Include: { label: 'Da includere', rule: 'Basta uno di questi tag.', icon: Check, tone: 'ok', iconClass: 'text-ok' },
  Require: { label: 'Obbligatori', rule: 'Devono esserci tutti.', icon: ListChecks, tone: 'gold', iconClass: 'text-gold-text' },
  Exclude: { label: 'Da escludere', rule: "Se compare anche solo uno, l'annuncio è nascosto.", icon: Ban, tone: 'danger', iconClass: 'text-danger' },
};

interface TagGroupEditorProps {
  mode: TagMode;
  tags: SearchTag[];
  isLoading: boolean;
  /** Rigetta con un errore che espone `status` (400/409/altro). */
  onAdd: (value: string) => Promise<void>;
  onRemove: (tag: SearchTag) => Promise<void>;
}

export function TagGroupEditor({ mode, tags, isLoading, onAdd, onRemove }: TagGroupEditorProps) {
  const group = TAG_GROUPS[mode];
  const GroupIcon = group.icon;
  const uid = useId();
  const titleId = `${uid}-title`;
  const ruleId = `${uid}-rule`;
  const errorId = `${uid}-error`;
  const inputRef = useRef<HTMLInputElement>(null);
  const listRef = useRef<HTMLUListElement>(null);
  const [value, setValue] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [serverError, setServerError] = useState(false);
  const [saving, setSaving] = useState(false);
  const [highlightId, setHighlightId] = useState<number | null>(null);

  useEffect(() => {
    if (highlightId === null) return;
    const t = setTimeout(() => setHighlightId(null), 2000);
    return () => clearTimeout(t);
  }, [highlightId]);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    if (saving) return;
    const term = value.trim();
    const problem = validateTagTerm(term);
    setServerError(false);
    if (problem) { setError(problem); inputRef.current?.focus(); return; }
    setError(null);
    setSaving(true);
    try {
      await onAdd(term);
      setValue('');
    } catch (err) {
      const status = (err as { status?: number })?.status;
      if (status === 409) {
        setError('Questo tag è già presente in questo gruppo.');
        const existing = tags.find(t => t.term.toLowerCase() === term.toLowerCase());
        if (existing) setHighlightId(existing.id);
      } else if (status === 400) {
        setError('Tag non valido. Controlla il testo e riprova.');
      } else {
        setServerError(true);
      }
    } finally {
      setSaving(false);
      inputRef.current?.focus();
    }
  };

  const handleRemove = async (tag: SearchTag, index: number) => {
    // Il focus passa al chip successivo (o precedente) oppure all'input.
    requestAnimationFrame(() => {
      const buttons = listRef.current?.querySelectorAll<HTMLButtonElement>('li button');
      const target = buttons && buttons.length > 0 ? buttons[Math.min(index, buttons.length - 1)] : inputRef.current;
      target?.focus();
    });
    await onRemove(tag);
  };

  return (
    <Card as="section" aria-labelledby={titleId} className="flex flex-col gap-3">
      <div>
        <h2 id={titleId} className="flex items-center gap-2 font-display text-h3 text-ink">
          <GroupIcon aria-hidden="true" className={`size-5 ${group.iconClass}`} />
          {group.label}
        </h2>
        <p id={ruleId} className="mt-0.5 text-caption text-ink-muted">{group.rule}</p>
      </div>

      {isLoading ? (
        <div aria-hidden="true" className="flex flex-wrap gap-2">
          {[0, 1, 2].map(i => <Skeleton key={i} width="5rem" height="2rem" className="rounded-full" />)}
        </div>
      ) : tags.length === 0 ? (
        <p className="text-body text-ink-muted">Nessun tag.</p>
      ) : (
        <ul ref={listRef} className="flex flex-wrap gap-2">
          {tags.map((t, i) => (
            <li key={t.id}>
              <Tag
                tone={group.tone}
                onRemove={() => { void handleRemove(t, i); }}
                removeLabel={`Rimuovi tag ${t.term} da ${group.label}`}
                className={highlightId === t.id ? 'ring-2 ring-accent' : undefined}
              >
                {t.term}
              </Tag>
            </li>
          ))}
        </ul>
      )}

      <form onSubmit={e => { void submit(e); }} noValidate className="mt-auto flex flex-col gap-2">
        <div className="flex flex-col gap-2 md:flex-row lg:flex-col xl:flex-row">
          <Input
            ref={inputRef}
            value={value}
            onChange={e => { setValue(e.target.value); if (error) setError(null); if (serverError) setServerError(false); }}
            aria-label={`Nuovo tag in ${group.label}`}
            aria-describedby={error ? `${ruleId} ${errorId}` : ruleId}
            invalid={!!error}
            placeholder="Aggiungi tag…"
            autoComplete="off"
            wrapperClassName="flex-1"
          />
          <Button type="submit" variant="secondary" loading={saving}>Aggiungi</Button>
        </div>
        {value.trim().length >= TAG_COUNTER_FROM && (
          <p className="text-caption tabular-nums text-ink-muted">{value.trim().length}/{MAX_TAG_LENGTH}</p>
        )}
        {error && <p id={errorId} role="alert" className="text-caption text-danger">{error}</p>}
        {serverError && <Alert tone="danger">Impossibile salvare. Riprova.</Alert>}
      </form>
    </Card>
  );
}

import type { BandoKeywordExclusion } from '../../api/types';
import { Button } from '../ui/Button';
import { Field } from '../ui/Field';
import { Input } from '../ui/Input';
import { Tag } from '../ui/Tag';

interface Props {
  exclusions: BandoKeywordExclusion[];
  word: string;
  saving: boolean;
  onWordChange: (v: string) => void;
  onAdd: () => void;
  onDelete: (word: string) => void;
}

export function KeywordExclusions({ exclusions, word, saving, onWordChange, onAdd, onDelete }: Props) {
  return (
    <div>
      <form className="mb-4 flex items-end gap-2" onSubmit={e => { e.preventDefault(); onAdd(); }}>
        <Field label="Nuova parola da escludere" className="flex-1">
          <Input value={word} onChange={e => onWordChange(e.target.value)} placeholder="Es. informatico, developer, hr…" />
        </Field>
        <Button type="submit" variant="primary" loading={saving} disabled={!word.trim()}>{saving ? 'Aggiunta…' : 'Aggiungi'}</Button>
      </form>
      {exclusions.length === 0 ? (
        <p className="text-body text-ink-muted">Nessuna parola esclusa.</p>
      ) : (
        <ul className="flex flex-wrap gap-2">
          {exclusions.map(e => (
            <li key={e.word}>
              <Tag tone="danger" onRemove={() => onDelete(e.word)} removeLabel={`Rimuovi “${e.word}”`}>{e.word}</Tag>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

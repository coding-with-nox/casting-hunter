import { Button } from '../ui/Button';
import { Checkbox } from '../ui/Checkbox';
import { Field } from '../ui/Field';
import { Input } from '../ui/Input';

interface Props {
  name: string; baseUrl: string; international: boolean; saving: boolean;
  onNameChange: (v: string) => void;
  onBaseUrlChange: (v: string) => void;
  onInternationalChange: (v: boolean) => void;
  onSubmit: () => void;
}

export function CuratedSourceForm({ name, baseUrl, international, saving, onNameChange, onBaseUrlChange, onInternationalChange, onSubmit }: Props) {
  return (
    <form className="rounded-lg border border-line bg-sunken p-4" onSubmit={e => { e.preventDefault(); onSubmit(); }}>
      <h3 className="text-body font-semibold text-ink">Aggiungi fonte curata P3</h3>
      <p className="mt-0.5 text-caption text-ink-muted-strong">Whitelist manuale: nessun crawling libero.</p>
      <div className="mt-3 grid grid-cols-1 gap-3 md:grid-cols-[1fr_1.4fr_auto] md:items-end">
        <Field label="Nome ente"><Input value={name} onChange={e => onNameChange(e.target.value)} placeholder="Nome ente" /></Field>
        <Field label="URL"><Input value={baseUrl} onChange={e => onBaseUrlChange(e.target.value)} placeholder="https://sito.it/bandi" /></Field>
        <Button type="submit" variant="primary" loading={saving}>{saving ? 'Salvataggio…' : 'Registra'}</Button>
      </div>
      <Checkbox className="mt-2" checked={international} onCheckedChange={onInternationalChange} label={'Fonte internazionale (regione = "International")'} />
    </form>
  );
}

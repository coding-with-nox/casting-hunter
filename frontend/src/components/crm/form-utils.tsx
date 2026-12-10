import { Alert } from '../ui/Alert';

/** Riepilogo errori di un form: ogni voce sposta il focus sul campo (cercato per `name`). */
export function FormErrorSummary({ errors, labels }: { errors: Record<string, string>; labels?: Record<string, string> }) {
  const keys = Object.keys(errors);
  if (keys.length === 0) return null;
  const focusField = (name: string) => {
    const el = document.querySelector<HTMLElement>(`[name="${name}"]`);
    el?.focus();
  };
  return (
    <Alert tone="danger" title={keys.length === 1 ? 'Controlla 1 campo' : `Controlla ${keys.length} campi`}>
      <ul className="mt-1 list-disc pl-5">
        {keys.map(k => (
          <li key={k}>
            <button type="button" onClick={() => focusField(k)} className="text-left underline underline-offset-2">
              {labels?.[k] ? `${labels[k]}: ` : ''}{errors[k]}
            </button>
          </li>
        ))}
      </ul>
    </Alert>
  );
}

export function RequiredLegend() {
  return <p className="mb-3 text-caption text-ink-muted">* campo obbligatorio</p>;
}

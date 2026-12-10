import { useEffect, useRef, useState, type FormEvent } from 'react';
import { KeyRound } from 'lucide-react';
import { getAuthMode, setApiKey, verifyApiKey } from '../auth/apiKey';
import { Button } from '../components/ui/Button';
import { Field } from '../components/ui/Field';
import { Input } from '../components/ui/Input';

/** Pagina di accesso con chiave API (fuori dalla shell, nessuna chiamata dati prima della verifica). */
export function AccessPage() {
  const [key, setKey] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const inputRef = useRef<HTMLInputElement>(null);

  useEffect(() => { inputRef.current?.focus(); }, []);

  // Accesso non protetto: la pagina non serve, si torna all'app.
  useEffect(() => {
    if (getAuthMode() === 'none') window.location.replace('/');
  }, []);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    const value = key.trim();
    if (!value) {
      setError('Inserisci la chiave di accesso.');
      inputRef.current?.focus();
      return;
    }
    setBusy(true);
    setError(null);
    const result = await verifyApiKey(value);
    if (result === 'ok') {
      setApiKey(value);
      window.location.replace('/');
      return;
    }
    setBusy(false);
    setError(result === 'invalid' ? 'Chiave non valida. Controlla e riprova.' : 'Non riesco a contattare il server. Riprova tra poco.');
    inputRef.current?.focus();
    inputRef.current?.select();
  };

  return (
    <div className="flex min-h-dvh flex-col bg-canvas">
      <div aria-hidden="true" className="curtain-strip shrink-0" />
      <main className="flex flex-1 items-center justify-center px-4 py-10">
        <div className="w-full max-w-sm rounded-lg border border-line bg-surface p-6 shadow-card">
          <div className="mb-6 flex items-center gap-3">
            <span
              aria-hidden="true"
              className="flex size-[30px] shrink-0 items-center justify-center rounded-md bg-linear-to-br from-curtain-a to-curtain-b font-display text-body-lg font-semibold text-accent-ink"
            >
              C
            </span>
            <span className="font-display text-h3 text-ink">CastingRadar</span>
          </div>
          <h1 className="mb-1 font-display text-h2 text-ink">Accesso</h1>
          <p className="mb-5 text-body text-ink-muted">Inserisci la chiave di accesso per entrare.</p>
          <form onSubmit={e => { void submit(e); }} noValidate className="flex flex-col gap-4">
            <Field label="Chiave di accesso" error={error ?? undefined}>
              <Input
                ref={inputRef}
                type="password"
                autoComplete="current-password"
                leadingIcon={KeyRound}
                value={key}
                onChange={e => { setKey(e.target.value); if (error) setError(null); }}
              />
            </Field>
            <div role="status" aria-live="polite" className="sr-only">{busy ? 'Verifica in corso…' : ''}</div>
            <Button type="submit" variant="primary" loading={busy}>{busy ? 'Verifico…' : 'Entra'}</Button>
          </form>
        </div>
      </main>
    </div>
  );
}

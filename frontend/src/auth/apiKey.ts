// Autenticazione con chiave API (modalità "apikey" del backend).
// La chiave sta in localStorage (con fallback in memoria se non disponibile).

export type AuthMode = 'none' | 'apikey' | 'keycloak';

export const LOGIN_PATH = '/accesso';
const STORAGE_KEY = 'cr.apiKey';

let memoryKey: string | null = null;
let authMode: AuthMode = 'none';

export function getApiKey(): string | null {
  try {
    const v = localStorage.getItem(STORAGE_KEY);
    if (v) return v;
  } catch { /* localStorage non disponibile: uso la memoria */ }
  return memoryKey;
}

export function setApiKey(key: string): void {
  memoryKey = key;
  try { localStorage.setItem(STORAGE_KEY, key); } catch { /* resta in memoria */ }
}

export function clearApiKey(): void {
  memoryKey = null;
  try { localStorage.removeItem(STORAGE_KEY); } catch { /* ignora */ }
}

export function getAuthMode(): AuthMode {
  return authMode;
}

/** Header di autenticazione per la chiave API (vuoto se non salvata). */
export function apiKeyHeaders(): Record<string, string> {
  const key = getApiKey();
  return key ? { 'X-Api-Key': key } : {};
}

/** Da chiamare su ogni risposta 401: con chiave API rimuove la chiave e porta a /accesso. */
export function handleUnauthorized(): void {
  if (authMode !== 'apikey') return;
  clearApiKey();
  if (window.location.pathname !== LOGIN_PATH) window.location.assign(LOGIN_PATH);
}

/** Esce: cancella la chiave e torna alla pagina di accesso. */
export function signOutApiKey(): void {
  clearApiKey();
  window.location.assign(LOGIN_PATH);
}

/** Legge la modalità dal backend all'avvio; se serve la chiave e manca, reindirizza a /accesso. */
export async function initApiKeyAuth(): Promise<void> {
  try {
    const res = await fetch('/api/auth/status');
    if (res.ok && (res.headers.get('content-type') ?? '').includes('json')) {
      const body = (await res.json()) as { mode?: string };
      if (body.mode === 'apikey' || body.mode === 'keycloak' || body.mode === 'none') authMode = body.mode;
    }
  } catch { /* backend non raggiungibile: nessuna schermata di accesso */ }
  if (authMode === 'apikey' && !getApiKey() && window.location.pathname !== LOGIN_PATH) {
    window.history.replaceState(null, '', LOGIN_PATH);
  }
}

export type VerifyResult = 'ok' | 'invalid' | 'unreachable';

/** Verifica la chiave con una chiamata leggera, senza toccare lo stato salvato. */
export async function verifyApiKey(key: string): Promise<VerifyResult> {
  try {
    const res = await fetch('/api/crm/meta', { headers: { 'X-Api-Key': key } });
    if (res.ok) return 'ok';
    return res.status === 401 ? 'invalid' : 'unreachable';
  } catch {
    return 'unreachable';
  }
}

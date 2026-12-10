// Keycloak auth — abilitato tramite VITE_KEYCLOAK_ENABLED=true
// Quando disabilitato non importa nulla e tutte le funzioni sono no-op.
// Per abilitare: installare keycloak-js e impostare VITE_KEYCLOAK_ENABLED=true

export const KEYCLOAK_ENABLED = import.meta.env.VITE_KEYCLOAK_ENABLED === 'true';

// eslint-disable-next-line @typescript-eslint/no-explicit-any
let _keycloak: any = null;
let _token: string | undefined;

export async function initAuth(): Promise<void> {
  if (!KEYCLOAK_ENABLED) return;
  // Dynamic import — keycloak-js deve essere installato quando abilitato
  // La variabile impedisce al type-checker di risolvere staticamente il modulo
  const mod = 'keycloak-js';
   
  const { default: Keycloak } = await import(/* @vite-ignore */ mod);
   
  _keycloak = new Keycloak({
    url: import.meta.env.VITE_KEYCLOAK_URL ?? 'http://localhost:8080',
    realm: import.meta.env.VITE_KEYCLOAK_REALM ?? 'myrealm',
    clientId: import.meta.env.VITE_KEYCLOAK_CLIENT_ID ?? 'actoring-app',
  });
   
  const authenticated = await _keycloak.init({ onLoad: 'login-required', checkLoginIframe: false });
   
  if (!authenticated) { _keycloak.login(); return; }
   
  _token = _keycloak.token as string;
}

export function getAuthToken(): string | undefined {
  return KEYCLOAK_ENABLED ? _token : undefined;
}

export async function refreshAuthToken(): Promise<void> {
  if (!KEYCLOAK_ENABLED || !_keycloak) return;
  try {
     
    const refreshed = await _keycloak.updateToken(30) as boolean;
     
    if (refreshed) _token = _keycloak.token as string;
  } catch {
     
    _keycloak.login();
    throw new Error('Session expired');
  }
}

/** Nome da mostrare nel menu utente (solo con Keycloak abilitato). */
export function getUserDisplayName(): string | undefined {
  if (!KEYCLOAK_ENABLED || !_keycloak) return undefined;
   
  const parsed = _keycloak.tokenParsed as { name?: string; preferred_username?: string } | undefined;
  return parsed?.name ?? parsed?.preferred_username;
}

export async function logoutAuth(): Promise<void> {
  if (!KEYCLOAK_ENABLED || !_keycloak) return;
   
  await _keycloak.logout({ redirectUri: window.location.origin });
}

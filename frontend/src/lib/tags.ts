export const MAX_TAG_LENGTH = 60;
export const TAG_COUNTER_FROM = 50;

/** Validazione client, stessa lista del server. Restituisce il messaggio d'errore o null. */
export function validateTagTerm(raw: string): string | null {
  const term = raw.trim();
  if (!term) return 'Scrivi almeno una parola.';
  if (term.length > MAX_TAG_LENGTH) return `Massimo ${MAX_TAG_LENGTH} caratteri.`;
  const star = term.indexOf('*');
  if (star !== -1 && (star !== term.length - 1 || term.indexOf('*') !== term.lastIndexOf('*'))) {
    return "L'asterisco può stare solo alla fine, ad esempio attri*.";
  }
  if (term === '*') return "L'asterisco può stare solo alla fine, ad esempio attri*.";
  return null;
}

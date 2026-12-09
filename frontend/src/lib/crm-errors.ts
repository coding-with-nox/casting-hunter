export function errorMessage(e: unknown, fallback = 'Operazione non riuscita'): string {
  return e instanceof Error ? e.message : fallback;
}

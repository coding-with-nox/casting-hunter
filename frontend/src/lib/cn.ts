export type ClassValue = string | false | null | undefined;

/** Unisce classi condizionali (niente dipendenze esterne). */
export function cn(...values: ClassValue[]): string {
  return values.filter(Boolean).join(' ');
}

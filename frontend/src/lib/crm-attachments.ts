import type { MaterialKindKey } from '../api/crmTypes';

/** Limiti e tipi consentiti per i file dei materiali (il server resta l'autorità). */
export const MAX_FILE_BYTES = 15 * 1024 * 1024;
export const MAX_EML_ATTACHMENTS_BYTES = 20 * 1024 * 1024;
export const FILE_ACCEPT = '.pdf,.png,.jpg,.jpeg,.webp,.docx';
export const FILE_TYPES_LABEL = 'PDF, PNG, JPEG, WEBP, DOCX';
export const MATERIAL_KINDS: MaterialKindKey[] = ['Video', 'Audio', 'Documento', 'Immagine', 'Altro'];

const ALLOWED: Record<string, string[]> = {
  pdf: ['application/pdf'],
  png: ['image/png'],
  jpg: ['image/jpeg'],
  jpeg: ['image/jpeg'],
  webp: ['image/webp'],
  docx: ['application/vnd.openxmlformats-officedocument.wordprocessingml.document'],
};

const nf = new Intl.NumberFormat('it-IT', { maximumFractionDigits: 1 });

export function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${nf.format(bytes / 1024)} KB`;
  return `${nf.format(bytes / (1024 * 1024))} MB`;
}

/** Messaggio d'errore in italiano, o null se il file è accettabile. */
export function validateFile(file: File): string | null {
  const ext = file.name.includes('.') ? file.name.split('.').pop()!.toLowerCase() : '';
  const types = ALLOWED[ext];
  if (!types || (file.type !== '' && !types.includes(file.type))) {
    return `«${file.name}»: tipo non consentito. Usa PDF, PNG, JPEG, WEBP o DOCX.`;
  }
  if (file.size > MAX_FILE_BYTES) {
    return `«${file.name}» pesa ${formatBytes(file.size)}: il limite è ${formatBytes(MAX_FILE_BYTES)}.`;
  }
  return null;
}

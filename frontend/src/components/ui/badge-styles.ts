export type Tone = 'neutral' | 'accent' | 'gold' | 'ok' | 'warn' | 'danger' | 'info';

export const toneSoft: Record<Tone, string> = {
  neutral: 'bg-sunken text-ink-muted-strong',
  accent: 'bg-accent-soft text-accent-text',
  gold: 'bg-gold-soft text-gold-text',
  ok: 'bg-ok-soft text-ok',
  warn: 'bg-warn-soft text-warn-text',
  danger: 'bg-danger-soft text-danger',
  info: 'bg-info-soft text-info',
};

export const toneOutline: Record<Tone, string> = {
  neutral: 'border border-line-strong text-ink-muted-strong',
  accent: 'border border-accent text-accent-text',
  gold: 'border border-gold text-gold-text',
  ok: 'border border-ok text-ok',
  warn: 'border border-warn text-warn-text',
  danger: 'border border-danger text-danger',
  info: 'border border-info text-info',
};

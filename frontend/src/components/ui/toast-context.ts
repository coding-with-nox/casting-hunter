import { createContext, useContext } from 'react';

export interface ToastOptions {
  tone?: 'info' | 'ok' | 'warn' | 'danger';
  title: string;
  description?: string;
  action?: { label: string; onClick: () => void };
  /** Default 5000; 0 = persistente (default per `danger`). */
  durationMs?: number;
}

export interface ToastContextValue {
  toast: (options: ToastOptions) => string;
  dismiss: (id: string) => void;
}

export const ToastContext = createContext<ToastContextValue | null>(null);

export function useToast(): ToastContextValue {
  const ctx = useContext(ToastContext);
  if (!ctx) throw new Error('useToast fuori da ToastProvider');
  return ctx;
}

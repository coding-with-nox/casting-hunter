import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { CircleAlert, CircleCheck, Info, TriangleAlert, X } from 'lucide-react';
import { cn } from '../../lib/cn';
import { Button } from './Button';
import { IconButton } from './IconButton';
import { ToastContext, type ToastOptions } from './toast-context';
import { TooltipProvider } from './Tooltip';

interface ToastEntry extends ToastOptions { id: string }

const icons = { info: Info, ok: CircleCheck, warn: TriangleAlert, danger: CircleAlert };
const borders = { info: 'border-l-info', ok: 'border-l-ok', warn: 'border-l-warn', danger: 'border-l-danger' };
const iconColors = { info: 'text-info', ok: 'text-ok', warn: 'text-warn-text', danger: 'text-danger' };

function ToastItem({ entry, onDismiss }: { entry: ToastEntry; onDismiss: (id: string) => void }) {
  const tone = entry.tone ?? 'info';
  const Icon = icons[tone];
  const duration = entry.durationMs ?? (tone === 'danger' ? 0 : 5000);
  const [paused, setPaused] = useState(false);

  useEffect(() => {
    if (duration <= 0 || paused) return;
    const t = setTimeout(() => onDismiss(entry.id), duration);
    return () => clearTimeout(t);
  }, [duration, paused, entry.id, onDismiss]);

  return (
    <div
      role={tone === 'danger' || tone === 'warn' ? 'alert' : 'status'}
      aria-live={tone === 'danger' || tone === 'warn' ? 'assertive' : 'polite'}
      onMouseEnter={() => setPaused(true)}
      onMouseLeave={() => setPaused(false)}
      onFocus={() => setPaused(true)}
      onBlur={() => setPaused(false)}
      className={cn(
        'pointer-events-auto flex items-start gap-3 rounded-lg border border-l-4 border-line bg-surface p-3 shadow-pop animate-pop-in',
        borders[tone],
      )}
    >
      <Icon aria-hidden="true" className={cn('mt-0.5 size-5 shrink-0', iconColors[tone])} />
      <div className="min-w-0 flex-1 text-body text-ink">
        <p className="font-semibold">{entry.title}</p>
        {entry.description && <p className="mt-0.5 text-ink-muted">{entry.description}</p>}
        {entry.action && (
          <Button size="sm" variant="secondary" className="mt-2" onClick={() => { entry.action?.onClick(); onDismiss(entry.id); }}>
            {entry.action.label}
          </Button>
        )}
      </div>
      <IconButton label="Chiudi notifica" icon={X} size="sm" onClick={() => onDismiss(entry.id)} />
    </div>
  );
}

export function ToastProvider({ children }: { children: ReactNode }) {
  const [entries, setEntries] = useState<ToastEntry[]>([]);
  const counter = useRef(0);
  const viewportRef = useRef<HTMLOListElement>(null);

  const dismiss = useCallback((id: string) => setEntries(prev => prev.filter(e => e.id !== id)), []);
  const toast = useCallback((options: ToastOptions) => {
    counter.current += 1;
    const id = `toast-${counter.current}`;
    setEntries(prev => [...prev, { ...options, id }]);
    return id;
  }, []);

  // F8: porta il focus sulla zona notifiche.
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'F8') { e.preventDefault(); viewportRef.current?.focus(); }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, []);

  const value = useMemo(() => ({ toast, dismiss }), [toast, dismiss]);
  const visible = entries.slice(0, 3);

  return (
    <ToastContext.Provider value={value}>
      {children}
      {/* Il viewport sta fuori dall'AppShell: serve un TooltipProvider proprio per gli IconButton delle notifiche. */}
      <TooltipProvider>
      <ol
        ref={viewportRef}
        tabIndex={-1}
        aria-label="Notifiche (F8 per raggiungerle)"
        className="pointer-events-none fixed inset-x-0 bottom-0 z-(--z-toast) m-0 flex list-none flex-col gap-2 p-4 pb-[max(1rem,env(safe-area-inset-bottom))] outline-none md:inset-x-auto md:right-0 md:w-96"
      >
        {visible.map(entry => (
          <li key={entry.id}><ToastItem entry={entry} onDismiss={dismiss} /></li>
        ))}
      </ol>
      </TooltipProvider>
    </ToastContext.Provider>
  );
}

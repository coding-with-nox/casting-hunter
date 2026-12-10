import type { ReactNode } from 'react';
import * as RadixDialog from '@radix-ui/react-dialog';
import { ArrowLeft, X } from 'lucide-react';
import { cn } from '../../lib/cn';
import { IconButton } from './IconButton';
import { overlayClass } from './Dialog';

interface DrawerProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  title: string;
  description?: string;
  side?: 'right' | 'left' | 'bottom';
  size?: 'sm' | 'md' | 'lg' | 'xl';
  headerExtra?: ReactNode;
  children?: ReactNode;
  footer?: ReactNode;
  loading?: boolean;
  dismissible?: boolean;
  /** Nasconde l'intestazione visibile (il titolo resta per gli screen reader). */
  hideHeader?: boolean;
  /** Corpo senza padding (es. menu di navigazione). */
  bare?: boolean;
  /** Elemento a cui restituire il focus alla chiusura (default: trigger). */
  onCloseAutoFocus?: (e: Event) => void;
}

const widths = { sm: 'sm:max-w-drawer-sm', md: 'sm:max-w-drawer-md', lg: 'sm:max-w-drawer-lg', xl: 'sm:max-w-drawer-xl' };

const sideClass = {
  right: 'inset-y-0 right-0 h-dvh w-full data-[state=open]:animate-slide-in-right data-[state=closed]:animate-slide-out-right sm:rounded-l-xl',
  left: 'inset-y-0 left-0 h-dvh w-[min(18rem,85vw)] data-[state=open]:animate-slide-in-left data-[state=closed]:animate-slide-out-left',
  bottom: 'inset-x-0 bottom-0 max-h-[85dvh] w-full rounded-t-xl data-[state=open]:animate-slide-in-bottom data-[state=closed]:animate-slide-out-bottom',
};

export function Drawer({
  open, onOpenChange, title, description, side = 'right', size = 'md', headerExtra, children, footer,
  loading, dismissible = true, hideHeader, bare, onCloseAutoFocus,
}: DrawerProps) {
  const guard = dismissible ? undefined : (e: Event) => e.preventDefault();
  return (
    <RadixDialog.Root open={open} onOpenChange={o => { if (dismissible || o) onOpenChange(o); }}>
      <RadixDialog.Portal>
        <RadixDialog.Overlay className={overlayClass} />
        <RadixDialog.Content
          aria-busy={loading || undefined}
          {...(description || hideHeader ? {} : { 'aria-describedby': undefined })}
          onEscapeKeyDown={guard}
          onPointerDownOutside={guard}
          onInteractOutside={guard}
          onCloseAutoFocus={onCloseAutoFocus}
          className={cn(
            'fixed z-(--z-modal) flex flex-col border-line bg-surface shadow-overlay',
            side === 'right' && cn('border-l', widths[size]),
            side === 'bottom' && 'border-t',
            side === 'left' && 'border-r',
            sideClass[side],
          )}
        >
          {hideHeader ? (
            <>
              <RadixDialog.Title className="sr-only">{title}</RadixDialog.Title>
              <RadixDialog.Description className="sr-only">{description ?? title}</RadixDialog.Description>
            </>
          ) : (
            <header className="sticky top-0 z-10 border-b border-line bg-surface px-4 py-3 sm:px-5">
              <div className="flex items-start gap-2">
                {side === 'right' && (
                  <RadixDialog.Close asChild>
                    <IconButton label="Chiudi dettaglio" icon={ArrowLeft} size="sm" className="-ml-2 sm:hidden" />
                  </RadixDialog.Close>
                )}
                <div className="min-w-0 flex-1">
                  <RadixDialog.Title className="font-display text-h3 text-ink">{title}</RadixDialog.Title>
                  {description
                    ? <RadixDialog.Description className="mt-0.5 text-body text-ink-muted">{description}</RadixDialog.Description>
                    : null}
                </div>
                {dismissible && (
                  <RadixDialog.Close asChild>
                    <IconButton label="Chiudi" icon={X} size="sm" className={cn(side === 'right' && 'max-sm:hidden')} />
                  </RadixDialog.Close>
                )}
              </div>
              {headerExtra && <div className="mt-2 flex flex-wrap gap-1.5">{headerExtra}</div>}
              {loading && (
                <div role="status" className="mt-2">
                  <div aria-hidden="true" className="skeleton h-0.5 rounded-full" />
                  <span className="sr-only">Aggiornamento…</span>
                </div>
              )}
            </header>
          )}
          <div className={cn('min-h-0 flex-1 overflow-y-auto', !bare && 'px-4 py-4 sm:px-5')}>{children}</div>
          {footer && (
            <footer className="sticky bottom-0 flex flex-wrap gap-2 border-t border-line bg-surface px-4 py-3 sm:px-5">{footer}</footer>
          )}
        </RadixDialog.Content>
      </RadixDialog.Portal>
    </RadixDialog.Root>
  );
}

import { useRef, useState, type ReactNode } from 'react';
import * as RadixDialog from '@radix-ui/react-dialog';
import { X } from 'lucide-react';
import { cn } from '../../lib/cn';
import { Alert } from './Alert';
import { Button } from './Button';
import { IconButton } from './IconButton';

export const overlayClass =
  'fixed inset-0 z-(--z-overlay) bg-scrim data-[state=open]:animate-fade-in data-[state=closed]:animate-fade-out';
export const nestedOverlayClass =
  'fixed inset-0 z-(--z-overlay-nested) bg-scrim data-[state=open]:animate-fade-in data-[state=closed]:animate-fade-out';

interface DialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  title: string;
  description?: string;
  size?: 'sm' | 'md' | 'lg';
  children?: ReactNode;
  footer?: ReactNode;
  dismissible?: boolean;
  role?: 'dialog' | 'alertdialog';
  onOpenAutoFocus?: (e: Event) => void;
  onCloseAutoFocus?: (e: Event) => void;
  /** Dialog aperto sopra un Drawer: usa gli z-index annidati. */
  nested?: boolean;
}

const sizes = { sm: 'max-w-sm', md: 'max-w-lg', lg: 'max-w-3xl' };

export function Dialog({
  open, onOpenChange, title, description, size = 'md', children, footer, dismissible = true, role, onOpenAutoFocus, onCloseAutoFocus, nested,
}: DialogProps) {
  const guard = dismissible ? undefined : (e: Event) => e.preventDefault();
  return (
    <RadixDialog.Root open={open} onOpenChange={o => { if (dismissible || o) onOpenChange(o); }}>
      <RadixDialog.Portal>
        <RadixDialog.Overlay className={nested ? nestedOverlayClass : overlayClass} />
        <RadixDialog.Content
          {...(role ? { role } : {})}
          {...(description ? {} : { 'aria-describedby': undefined })}
          onEscapeKeyDown={guard}
          onPointerDownOutside={guard}
          onInteractOutside={guard}
          onOpenAutoFocus={onOpenAutoFocus}
          onCloseAutoFocus={onCloseAutoFocus}
          className={cn(
            'fixed inset-0 m-auto flex h-fit max-h-[85dvh] w-[calc(100%-2rem)] flex-col rounded-lg border border-line bg-surface shadow-overlay',
            'data-[state=open]:animate-pop-in data-[state=closed]:animate-fade-out',
            nested ? 'z-(--z-modal-nested)' : 'z-(--z-modal)',
            sizes[size],
          )}
        >
          <div className="flex items-start justify-between gap-3 px-5 pt-5">
            <div className="min-w-0">
              <RadixDialog.Title className="font-display text-h3 text-ink">{title}</RadixDialog.Title>
              {description
                ? <RadixDialog.Description className="mt-1 text-body text-ink-muted">{description}</RadixDialog.Description>
                : null}
            </div>
            {dismissible && (
              <RadixDialog.Close asChild>
                <IconButton label="Chiudi" icon={X} size="sm" />
              </RadixDialog.Close>
            )}
          </div>
          {children && <div className="min-h-0 flex-1 overflow-y-auto px-5 py-4">{children}</div>}
          {footer && (
            <div className="flex flex-col-reverse gap-2 px-5 pb-5 pt-1 sm:flex-row sm:justify-end">{footer}</div>
          )}
        </RadixDialog.Content>
      </RadixDialog.Portal>
    </RadixDialog.Root>
  );
}

interface ConfirmDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  title: string;
  description: string;
  confirmLabel: string;
  cancelLabel?: string;
  tone?: 'danger' | 'default';
  nested?: boolean;
  onConfirm: () => void | Promise<void>;
}

/** Conferma distruttiva: focus iniziale su "Annulla", chiusura inibita durante l'operazione. */
export function ConfirmDialog({
  open, onOpenChange, title, description, confirmLabel, cancelLabel = 'Annulla', tone = 'default', nested, onConfirm,
}: ConfirmDialogProps) {
  const cancelRef = useRef<HTMLButtonElement>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleConfirm = async () => {
    setLoading(true);
    setError(null);
    try {
      await onConfirm();
      onOpenChange(false);
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Operazione non riuscita');
    } finally {
      setLoading(false);
    }
  };

  return (
    <Dialog
      open={open}
      onOpenChange={o => { if (!loading) { setError(null); onOpenChange(o); } }}
      title={title}
      description={description}
      size="sm"
      nested={nested}
      role="alertdialog"
      dismissible={!loading}
      onOpenAutoFocus={e => { e.preventDefault(); cancelRef.current?.focus(); }}
      footer={
        <>
          <Button ref={cancelRef} variant="secondary" onClick={() => onOpenChange(false)} disabled={loading}>{cancelLabel}</Button>
          <Button variant={tone === 'danger' ? 'danger' : 'primary'} loading={loading} onClick={handleConfirm}>{confirmLabel}</Button>
        </>
      }
    >
      {error ? <Alert tone="danger">{error}</Alert> : null}
    </Dialog>
  );
}

import { forwardRef, type AnchorHTMLAttributes, type ButtonHTMLAttributes } from 'react';
import { Link, type LinkProps } from 'react-router';
import { ExternalLink, Loader2, type LucideIcon } from 'lucide-react';
import { buttonStyles, type ButtonSize, type ButtonVariant } from './button-styles';

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: ButtonVariant;
  size?: ButtonSize;
  loading?: boolean;
  leadingIcon?: LucideIcon;
  trailingIcon?: LucideIcon;
  fullWidth?: boolean;
}

export const Button = forwardRef<HTMLButtonElement, ButtonProps>(function Button(
  { variant, size, loading, leadingIcon: Leading, trailingIcon: Trailing, fullWidth, className, children, onClick, type = 'button', ...rest },
  ref,
) {
  return (
    <button
      ref={ref}
      type={type}
      className={buttonStyles({ variant, size, fullWidth, className })}
      aria-busy={loading || undefined}
      aria-disabled={loading || undefined}
      onClick={loading ? e => e.preventDefault() : onClick}
      {...rest}
    >
      {loading ? <Loader2 aria-hidden="true" className="size-4 animate-spin motion-reduce:animate-none" />
        : Leading ? <Leading aria-hidden="true" className="size-4" /> : null}
      {children}
      {Trailing && !loading ? <Trailing aria-hidden="true" className="size-4" /> : null}
    </button>
  );
});

interface CommonLinkProps {
  variant?: ButtonVariant;
  size?: ButtonSize;
  leadingIcon?: LucideIcon;
  trailingIcon?: LucideIcon;
  fullWidth?: boolean;
}

/** Link esterno con stile bottone: si apre in una nuova scheda e lo annuncia. */
export function ButtonExternalLink({
  variant, size, leadingIcon: Leading, trailingIcon: Trailing = ExternalLink, fullWidth, className, children, ...rest
}: CommonLinkProps & AnchorHTMLAttributes<HTMLAnchorElement>) {
  return (
    <a
      target="_blank"
      rel="noopener noreferrer"
      className={buttonStyles({ variant, size, fullWidth, className })}
      {...rest}
    >
      {Leading && <Leading aria-hidden="true" className="size-4" />}
      {children}
      <span className="sr-only"> (si apre in una nuova scheda)</span>
      {Trailing && <Trailing aria-hidden="true" className="size-4" />}
    </a>
  );
}

/** Link di navigazione interna con stile bottone. */
export function ButtonLink({
  variant, size, leadingIcon: Leading, trailingIcon: Trailing, fullWidth, className, children, ...rest
}: CommonLinkProps & LinkProps) {
  return (
    <Link className={buttonStyles({ variant, size, fullWidth, className })} {...rest}>
      {Leading && <Leading aria-hidden="true" className="size-4" />}
      {children}
      {Trailing && <Trailing aria-hidden="true" className="size-4" />}
    </Link>
  );
}

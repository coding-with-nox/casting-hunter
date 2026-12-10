import { useEffect, type ReactNode } from 'react';
import { ArrowLeft } from 'lucide-react';
import { Link } from 'react-router';

interface PageHeaderProps {
  title: string;
  description?: string;
  meta?: ReactNode;
  actions?: ReactNode;
  backTo?: { to: string; label: string };
  /** Titolo del documento, se diverso dal titolo visibile. */
  documentTitle?: string;
}

export function PageHeader({ title, description, meta, actions, backTo, documentTitle }: PageHeaderProps) {
  const docTitle = documentTitle ?? title;
  useEffect(() => { document.title = `${docTitle} · CastingRadar`; }, [docTitle]);

  return (
    <div className="mb-5">
      {backTo && (
        <Link to={backTo.to} className="mb-2 inline-flex items-center gap-1 text-body text-accent-text hover:underline">
          <ArrowLeft aria-hidden="true" className="size-4" />
          {backTo.label}
        </Link>
      )}
      <div className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between">
        <div className="min-w-0">
          <h1 className="font-display text-h1-compact text-ink sm:text-h1">{title}</h1>
          {description && <p className="mt-1 text-body text-ink-muted">{description}</p>}
          {meta && <div className="mt-1 text-body text-ink-muted">{meta}</div>}
        </div>
        {actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
      </div>
    </div>
  );
}

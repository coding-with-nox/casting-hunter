import { ChevronLeft, ChevronRight } from 'lucide-react';
import { Button } from './Button';

interface PaginationProps {
  page: number;
  pageSize: number;
  total: number;
  onPageChange: (p: number) => void;
}

/** Paginazione semplice: "da-a di N" + Precedente / Successiva. */
export function Pagination({ page, pageSize, total, onPageChange }: PaginationProps) {
  const pages = Math.max(1, Math.ceil(total / pageSize));
  const from = total === 0 ? 0 : (page - 1) * pageSize + 1;
  const to = Math.min(total, page * pageSize);
  return (
    <nav aria-label="Paginazione" className="flex flex-wrap items-center justify-between gap-2">
      <p className="text-body text-ink-muted tabular-nums">{from}–{to} di {total}</p>
      <div className="flex items-center gap-2">
        <Button variant="secondary" size="sm" leadingIcon={ChevronLeft} disabled={page <= 1} onClick={() => onPageChange(page - 1)}>Precedente</Button>
        <span className="text-caption text-ink-muted tabular-nums">Pagina {page} di {pages}</span>
        <Button variant="secondary" size="sm" trailingIcon={ChevronRight} disabled={page >= pages} onClick={() => onPageChange(page + 1)}>Successiva</Button>
      </div>
    </nav>
  );
}

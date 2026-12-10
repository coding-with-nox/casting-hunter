import { useRef } from 'react';
import { Search, X } from 'lucide-react';
import { cn } from '../../lib/cn';
import { IconButton } from './IconButton';
import { Input } from './Input';

interface SearchFieldProps {
  value: string;
  onChange: (v: string) => void;
  label?: string;
  placeholder?: string;
  onSubmit?: () => void;
  autoFocus?: boolean;
  className?: string;
}

/** Campo di ricerca controllato: filtra a ogni digitazione (come prima del restyling). */
export function SearchField({ value, onChange, label = 'Cerca', placeholder, onSubmit, autoFocus, className }: SearchFieldProps) {
  const inputRef = useRef<HTMLInputElement>(null);
  return (
    <div role="search" className={cn('min-w-0', className)}>
      <Input
        ref={inputRef}
        type="search"
        aria-label={label}
        value={value}
        placeholder={placeholder}
        autoFocus={autoFocus}
        leadingIcon={Search}
        onChange={e => onChange(e.target.value)}
        onKeyDown={e => { if (e.key === 'Enter') onSubmit?.(); }}
        className="[&::-webkit-search-cancel-button]:appearance-none"
        trailing={value !== '' ? (
          <IconButton
            label="Cancella ricerca"
            icon={X}
            size="sm"
            noTooltip
            onClick={() => { onChange(''); inputRef.current?.focus(); }}
          />
        ) : undefined}
      />
    </div>
  );
}

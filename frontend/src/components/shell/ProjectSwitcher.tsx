import { useRef, useState, type KeyboardEvent } from 'react';
import * as DropdownMenu from '@radix-ui/react-dropdown-menu';
import { Check, ChevronDown } from 'lucide-react';
import { cn } from '../../lib/cn';
import type { Project } from '../../context/project-context';
import { menuContent, menuItem } from '../ui/menu-styles';

interface ProjectSwitcherProps {
  projects: Project[];
  value: string;
  onChange: (id: string) => void;
  variant?: 'segmented' | 'menu';
  className?: string;
}

export function ProjectSwitcher({ projects, value, onChange, variant = 'segmented', className }: ProjectSwitcherProps) {
  const [announce, setAnnounce] = useState('');
  const refs = useRef<(HTMLButtonElement | null)[]>([]);

  const select = (id: string) => {
    if (id === value) return;
    onChange(id);
    setAnnounce(`Progetto: ${projects.find(p => p.id === id)?.name ?? id}`);
  };

  const onKeyDown = (e: KeyboardEvent<HTMLDivElement>) => {
    const idx = projects.findIndex(p => p.id === value);
    let next = idx;
    if (e.key === 'ArrowRight' || e.key === 'ArrowDown') next = (idx + 1) % projects.length;
    else if (e.key === 'ArrowLeft' || e.key === 'ArrowUp') next = (idx - 1 + projects.length) % projects.length;
    else if (e.key === 'Home') next = 0;
    else if (e.key === 'End') next = projects.length - 1;
    else return;
    e.preventDefault();
    select(projects[next].id);
    refs.current[next]?.focus();
  };

  const status = <span role="status" className="sr-only">{announce}</span>;

  if (variant === 'menu') {
    const current = projects.find(p => p.id === value);
    return (
      <>
        <DropdownMenu.Root>
          <DropdownMenu.Trigger
            aria-label={`Progetto: ${current?.name ?? ''}`}
            className={cn('inline-flex h-9 items-center gap-2 rounded-md border border-line-strong bg-surface px-3 text-body font-medium text-ink hover:bg-sunken pointer-coarse:h-10', className)}
          >
            {current?.name}
            <ChevronDown aria-hidden="true" className="size-4 text-ink-muted" />
          </DropdownMenu.Trigger>
          <DropdownMenu.Portal>
            <DropdownMenu.Content align="start" sideOffset={6} className={menuContent}>
              <DropdownMenu.RadioGroup value={value} onValueChange={select}>
                {projects.map(p => (
                  <DropdownMenu.RadioItem key={p.id} value={p.id} className={menuItem}>
                    <span className="flex-1">{p.name}</span>
                    <DropdownMenu.ItemIndicator><Check aria-hidden="true" className="size-4 text-accent-text" /></DropdownMenu.ItemIndicator>
                  </DropdownMenu.RadioItem>
                ))}
              </DropdownMenu.RadioGroup>
            </DropdownMenu.Content>
          </DropdownMenu.Portal>
        </DropdownMenu.Root>
        {status}
      </>
    );
  }

  return (
    <>
      <div
        role="radiogroup"
        aria-label="Progetto"
        onKeyDown={onKeyDown}
        className={cn('inline-flex gap-0.5 rounded-md bg-sunken p-0.5', className)}
      >
        {projects.map((p, i) => {
          const checked = p.id === value;
          return (
            <button
              key={p.id}
              ref={el => { refs.current[i] = el; }}
              type="button"
              role="radio"
              aria-checked={checked}
              tabIndex={checked ? 0 : -1}
              onClick={() => select(p.id)}
              className={cn(
                'h-8 rounded-sm px-3 text-body transition-colors duration-(--duration-fast) pointer-coarse:h-9',
                checked ? 'bg-surface font-semibold text-ink shadow-card' : 'font-medium text-ink-muted-strong hover:text-ink',
              )}
            >
              {p.name}
            </button>
          );
        })}
      </div>
      {status}
    </>
  );
}

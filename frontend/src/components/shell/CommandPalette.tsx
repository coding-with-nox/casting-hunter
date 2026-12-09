import { Command } from 'cmdk';
import { CornerDownLeft, Search, type LucideIcon } from 'lucide-react';

export interface CommandItemDef {
  id: string;
  label: string;
  keywords?: string[];
  icon?: LucideIcon;
  group: 'Navigazione' | 'Azioni' | 'Progetto' | 'Tema';
  shortcut?: string;
  perform: () => void;
  disabled?: boolean;
}

interface CommandPaletteProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  items: CommandItemDef[];
  placeholder?: string;
}

const GROUPS: CommandItemDef['group'][] = ['Navigazione', 'Azioni', 'Progetto', 'Tema'];

export function CommandPalette({ open, onOpenChange, items, placeholder = 'Cerca pagine e azioni…' }: CommandPaletteProps) {
  return (
    <Command.Dialog
      open={open}
      onOpenChange={onOpenChange}
      label="Palette comandi"
      overlayClassName="fixed inset-0 z-(--z-overlay) bg-scrim data-[state=open]:animate-fade-in"
      contentClassName="fixed left-1/2 top-[12vh] z-(--z-modal) w-[calc(100%-2rem)] max-w-xl -translate-x-1/2 overflow-hidden rounded-lg border border-line bg-surface shadow-overlay data-[state=open]:animate-fade-in"
      loop
    >
      <div className="flex items-center gap-2 border-b border-line px-3">
        <Search aria-hidden="true" className="size-4 shrink-0 text-ink-muted" />
        <Command.Input
          placeholder={placeholder}
          aria-label="Cerca pagine e azioni"
          className="h-12 w-full bg-transparent text-body text-ink outline-none"
        />
      </div>
      <Command.List className="max-h-[60dvh] overflow-y-auto p-2">
        <Command.Empty className="px-3 py-6 text-center text-body text-ink-muted" role="status">
          Nessun risultato
        </Command.Empty>
        {GROUPS.map(group => {
          const groupItems = items.filter(i => i.group === group);
          if (groupItems.length === 0) return null;
          return (
            <Command.Group
              key={group}
              heading={group}
              className="[&_[cmdk-group-heading]]:px-2 [&_[cmdk-group-heading]]:py-1.5 [&_[cmdk-group-heading]]:text-overline [&_[cmdk-group-heading]]:text-ink-muted"
            >
              {groupItems.map(({ id, label, keywords, icon: Icon, shortcut, perform, disabled }) => (
                <Command.Item
                  key={id}
                  value={`${group} ${label}`}
                  keywords={keywords}
                  disabled={disabled}
                  onSelect={() => { onOpenChange(false); perform(); }}
                  className="group flex min-h-10 cursor-pointer items-center gap-3 rounded-md px-2.5 text-body text-ink data-[disabled=true]:opacity-50 data-[selected=true]:bg-accent-soft data-[selected=true]:text-accent-text"
                >
                  {Icon && <Icon aria-hidden="true" className="size-4 shrink-0" />}
                  <span className="flex-1">{label}</span>
                  {shortcut && <kbd className="rounded-sm border border-line bg-sunken px-1.5 text-caption text-ink-muted-strong">{shortcut}</kbd>}
                  <CornerDownLeft aria-hidden="true" className="hidden size-4 group-data-[selected=true]:block" />
                </Command.Item>
              ))}
            </Command.Group>
          );
        })}
      </Command.List>
      <div aria-hidden="true" className="flex gap-4 border-t border-line px-3 py-2 text-caption text-ink-muted">
        <span>↑↓ naviga</span><span>↵ apri</span><span>Esc chiudi</span>
      </div>
    </Command.Dialog>
  );
}

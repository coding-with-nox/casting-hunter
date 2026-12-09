import * as DropdownMenu from '@radix-ui/react-dropdown-menu';
import { Check, Monitor, Moon, Sun } from 'lucide-react';
import type { ResolvedTheme, ThemePreference } from '../../context/theme-context';
import { IconButton } from '../ui/IconButton';
import { menuContent, menuItem } from '../ui/menu-styles';

const OPTIONS: { value: ThemePreference; label: string; icon: typeof Sun }[] = [
  { value: 'light', label: 'Chiaro', icon: Sun },
  { value: 'dark', label: 'Scuro', icon: Moon },
  { value: 'system', label: 'Sistema', icon: Monitor },
];

interface ThemeToggleProps {
  value: ThemePreference;
  resolved: ResolvedTheme;
  onChange: (v: ThemePreference) => void;
}

export function ThemeToggle({ value, resolved, onChange }: ThemeToggleProps) {
  const current = OPTIONS.find(o => o.value === value)!;
  return (
    <DropdownMenu.Root>
      <DropdownMenu.Trigger asChild>
        <IconButton label={`Tema: ${current.label}`} icon={resolved === 'dark' ? Moon : Sun} tooltipSide="bottom" />
      </DropdownMenu.Trigger>
      <DropdownMenu.Portal>
        <DropdownMenu.Content align="end" sideOffset={6} aria-label="Scegli tema" className={menuContent}>
          <DropdownMenu.RadioGroup value={value} onValueChange={v => onChange(v as ThemePreference)}>
            {OPTIONS.map(({ value: v, label, icon: Icon }) => (
              <DropdownMenu.RadioItem key={v} value={v} className={menuItem}>
                <Icon aria-hidden="true" className="size-4" />
                <span className="flex-1">{label}</span>
                <DropdownMenu.ItemIndicator><Check aria-hidden="true" className="size-4 text-accent-text" /></DropdownMenu.ItemIndicator>
              </DropdownMenu.RadioItem>
            ))}
          </DropdownMenu.RadioGroup>
        </DropdownMenu.Content>
      </DropdownMenu.Portal>
    </DropdownMenu.Root>
  );
}

import * as DropdownMenu from '@radix-ui/react-dropdown-menu';
import { LogOut, User } from 'lucide-react';
import { getUserDisplayName, logoutAuth } from '../../auth/keycloak';
import { IconButton } from '../ui/IconButton';
import { menuContent, menuItem } from '../ui/menu-styles';

/** Menu utente: renderizzare solo quando Keycloak è abilitato. */
export function UserMenu() {
  const name = getUserDisplayName();
  return (
    <DropdownMenu.Root>
      <DropdownMenu.Trigger asChild>
        <IconButton label={name ? `Menu utente: ${name}` : 'Menu utente'} icon={User} tooltipSide="bottom" />
      </DropdownMenu.Trigger>
      <DropdownMenu.Portal>
        <DropdownMenu.Content align="end" sideOffset={6} className={menuContent}>
          {name && <DropdownMenu.Label className="px-2.5 py-1.5 text-caption text-ink-muted">{name}</DropdownMenu.Label>}
          <DropdownMenu.Item className={menuItem} onSelect={() => { void logoutAuth(); }}>
            <LogOut aria-hidden="true" className="size-4" />
            Esci
          </DropdownMenu.Item>
        </DropdownMenu.Content>
      </DropdownMenu.Portal>
    </DropdownMenu.Root>
  );
}

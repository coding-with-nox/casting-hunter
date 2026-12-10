import { Fragment, type ReactNode } from 'react';
import * as DropdownMenu from '@radix-ui/react-dropdown-menu';
import { Check, MoreHorizontal } from 'lucide-react';
import type { CrmLabel, StageKey } from '../../api/crmTypes';
import { isTailStage } from '../../lib/crm-stages';
import { IconButton } from '../ui/IconButton';
import { menuContent, menuItem } from '../ui/menu-styles';

interface Props {
  stages: CrmLabel<StageKey>[];
  currentStage: StageKey;
  organizationName: string;
  onSelect: (stage: StageKey) => void;
  onOpen?: () => void;
  onAddActivity?: () => void;
  /** Elemento trigger personalizzato (default: IconButton "Azioni per {org}"). */
  trigger?: ReactNode;
  className?: string;
}

/** Menu "Sposta in fase" (radio): alternativa da tastiera al drag and drop. */
export function MoveToStageMenu({ stages, currentStage, organizationName, onSelect, onOpen, onAddActivity, trigger, className }: Props) {
  const firstTail = stages.findIndex(s => isTailStage(s.key));
  return (
    <DropdownMenu.Root>
      <DropdownMenu.Trigger asChild>
        {trigger ?? <IconButton label={`Azioni per ${organizationName}`} icon={MoreHorizontal} size="sm" className={className} />}
      </DropdownMenu.Trigger>
      <DropdownMenu.Portal>
        <DropdownMenu.Content align="end" sideOffset={4} className={`${menuContent} max-h-[min(24rem,var(--radix-dropdown-menu-content-available-height))] overflow-y-auto`}>
          {onOpen && <DropdownMenu.Item className={menuItem} onSelect={onOpen}>Apri scheda</DropdownMenu.Item>}
          {onAddActivity && <DropdownMenu.Item className={menuItem} onSelect={onAddActivity}>Aggiungi attività…</DropdownMenu.Item>}
          {(onOpen || onAddActivity) && <DropdownMenu.Separator className="my-1 h-px bg-line" />}
          <DropdownMenu.Label className="px-2.5 py-1 text-overline text-ink-muted">Sposta in fase</DropdownMenu.Label>
          <DropdownMenu.RadioGroup value={currentStage} onValueChange={v => { if (v !== currentStage) onSelect(v as StageKey); }}>
            {stages.map((s, i) => (
              <Fragment key={s.key}>
                {i === firstTail && <DropdownMenu.Separator className="my-1 h-px bg-line" />}
                <DropdownMenu.RadioItem value={s.key} className={menuItem}>
                  <span className="w-5 text-caption tabular-nums text-ink-muted">{i + 1}</span>
                  <span className="flex-1">{s.label}</span>
                  <DropdownMenu.ItemIndicator>
                    <Check aria-hidden="true" className="size-4 text-accent-text" />
                    <span className="sr-only">fase attuale</span>
                  </DropdownMenu.ItemIndicator>
                </DropdownMenu.RadioItem>
              </Fragment>
            ))}
          </DropdownMenu.RadioGroup>
        </DropdownMenu.Content>
      </DropdownMenu.Portal>
    </DropdownMenu.Root>
  );
}

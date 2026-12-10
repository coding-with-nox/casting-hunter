import { NavLink } from 'react-router';
import { PanelLeftClose, PanelLeftOpen, ShieldAlert, X, type LucideIcon } from 'lucide-react';
import { getAuthMode } from '../../auth/apiKey';
import { cn } from '../../lib/cn';
import { NAV_GROUPS } from '../../lib/nav';
import { NotificationBadge } from '../NotificationBadge';
import { IconButton } from '../ui/IconButton';
import { Tooltip } from '../ui/Tooltip';

export interface SidebarCounts { castingNew: number; favorites: number }

interface SidebarItemProps {
  to: string;
  label: string;
  icon: LucideIcon;
  end?: boolean;
  count?: number;
  countLabel?: string;
  collapsed: boolean;
  onNavigate?: () => void;
}

function SidebarItem({ to, label, icon: Icon, end, count, countLabel, collapsed, onNavigate }: SidebarItemProps) {
  const link = (
    <NavLink
      to={to}
      end={end}
      onClick={onNavigate}
      className={cn(
        'relative flex min-h-10 items-center gap-3 rounded-md px-3 text-body font-medium text-ink-muted-strong transition-colors duration-(--duration-fast)',
        'hover:bg-hover hover:text-ink focus-visible:outline-offset-[-2px]',
        'aria-[current=page]:bg-accent-soft aria-[current=page]:font-semibold aria-[current=page]:text-accent-text',
        'before:absolute before:inset-y-1.5 before:left-0 before:w-[3px] before:rounded-full aria-[current=page]:before:bg-accent',
        collapsed && 'justify-center px-0',
      )}
    >
      <Icon aria-hidden="true" className="size-5 shrink-0" />
      <span className={cn(collapsed && 'sr-only', 'flex-1 truncate')}>{label}</span>
      {collapsed ? (
        count ? (
          <>
            <span aria-hidden="true" className="absolute right-2 top-1.5 size-2 rounded-full bg-gold" />
            <span className="sr-only">{countLabel ? `${count} ${countLabel}` : count}</span>
          </>
        ) : null
      ) : (
        <NotificationBadge count={count ?? 0} label={countLabel} />
      )}
    </NavLink>
  );
  return collapsed ? <Tooltip content={label} side="right" delayMs={300}>{link}</Tooltip> : link;
}

interface SidebarProps {
  collapsed: boolean;
  onToggleCollapsed?: () => void;
  counts: SidebarCounts;
  onNavigate?: () => void;
  /** Mostra il pulsante di chiusura (drawer mobile). */
  onClose?: () => void;
}

export function Sidebar({ collapsed, onToggleCollapsed, counts, onNavigate, onClose }: SidebarProps) {
  return (
    <div className="flex h-full min-h-0 flex-col bg-surface">
      <div className={cn('flex h-14 shrink-0 items-center gap-3 px-4', collapsed && 'justify-center px-0')}>
        <span
          aria-hidden="true"
          className="flex size-[30px] shrink-0 items-center justify-center rounded-md bg-linear-to-br from-curtain-a to-curtain-b font-display text-body-lg font-semibold text-accent-ink"
        >
          C
        </span>
        {!collapsed && <span className="flex-1 font-display text-h3 text-ink">CastingRadar</span>}
        {onClose && <IconButton label="Chiudi menu" icon={X} size="sm" onClick={onClose} />}
      </div>

      <nav aria-label="Principale" className="min-h-0 flex-1 overflow-y-auto px-2 pb-4">
        {NAV_GROUPS.map((group, i) => (
          <div key={group.id} className={cn(i > 0 && (collapsed ? 'mt-3 border-t border-line pt-3' : 'mt-5'))}>
            <h2 id={`nav-${group.id}`} className={cn('px-3 pb-1.5 text-overline text-ink-muted', collapsed && 'sr-only')}>{group.label}</h2>
            <ul aria-labelledby={`nav-${group.id}`} className="flex flex-col gap-0.5">
              {group.items.map(item => (
                <li key={item.to}>
                  <SidebarItem
                    to={item.to}
                    label={item.label}
                    icon={item.icon}
                    end={item.end}
                    count={item.countKey ? counts[item.countKey] : undefined}
                    countLabel={item.countLabel}
                    collapsed={collapsed}
                    onNavigate={onNavigate}
                  />
                </li>
              ))}
            </ul>
          </div>
        ))}
      </nav>

      {getAuthMode() === 'none' && (
        <div className={cn('shrink-0 px-3 pb-2', collapsed && 'flex justify-center px-0')}>
          <span
            title="Accesso non protetto"
            className="inline-flex items-center gap-1 rounded-full bg-warn-soft px-2 py-0.5 text-caption font-medium text-warn-text"
          >
            <ShieldAlert aria-hidden="true" className="size-3.5 shrink-0" />
            <span className={cn(collapsed && 'sr-only')}>Accesso non protetto</span>
          </span>
        </div>
      )}

      {onToggleCollapsed && (
        <div className="shrink-0 border-t border-line p-2">
          <button
            type="button"
            onClick={onToggleCollapsed}
            aria-expanded={!collapsed}
            aria-label={collapsed ? 'Espandi barra laterale' : 'Comprimi barra laterale'}
            className={cn(
              'flex min-h-10 w-full items-center gap-3 rounded-md px-3 text-body font-medium text-ink-muted-strong hover:bg-hover hover:text-ink',
              collapsed && 'justify-center px-0',
            )}
          >
            {collapsed ? <PanelLeftOpen aria-hidden="true" className="size-5" /> : <PanelLeftClose aria-hidden="true" className="size-5" />}
            {!collapsed && <span aria-hidden="true">Comprimi</span>}
          </button>
        </div>
      )}
    </div>
  );
}

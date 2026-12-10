import type { ReactNode } from 'react';
import { Menu, Search } from 'lucide-react';
import { KEYCLOAK_ENABLED } from '../../auth/keycloak';
import { PROJECTS } from '../../context/project-context';
import type { ResolvedTheme, ThemePreference } from '../../context/theme-context';
import { RefreshTimer } from '../RefreshTimer';
import { IconButton } from '../ui/IconButton';
import { ProjectSwitcher } from './ProjectSwitcher';
import { ThemeToggle } from './ThemeToggle';
import { UserMenu } from './UserMenu';

interface TopbarProps {
  navOpen: boolean;
  onOpenNav: () => void;
  onOpenSearch: () => void;
  showProjectSwitcher: boolean;
  projectId: string;
  onProjectChange: (id: string) => void;
  timer: { secondsLeft: number; totalSeconds: number; refreshing: boolean; onClick: () => void };
  theme: { preference: ThemePreference; resolved: ResolvedTheme; onChange: (v: ThemePreference) => void };
  /** Slot per l'azione primaria della pagina (vuoto nelle pagine attuali). */
  primaryAction?: ReactNode;
}

const isMac = typeof navigator !== 'undefined' && /mac/i.test(navigator.platform);

export function Topbar({
  navOpen, onOpenNav, onOpenSearch, showProjectSwitcher, projectId, onProjectChange, timer, theme, primaryAction,
}: TopbarProps) {
  return (
    <header className="z-(--z-sticky) shrink-0 border-b border-line bg-canvas/85 backdrop-blur">
      <div className="flex h-14 items-center gap-2 px-3 md:px-6">
        <IconButton
          label="Apri menu di navigazione"
          icon={Menu}
          className="md:hidden"
          aria-expanded={navOpen}
          aria-controls="nav-drawer"
          aria-haspopup="dialog"
          onClick={onOpenNav}
        />
        {showProjectSwitcher && (
          <ProjectSwitcher projects={PROJECTS} value={projectId} onChange={onProjectChange} className="max-md:hidden" />
        )}

        <button
          type="button"
          onClick={onOpenSearch}
          aria-label="Cerca pagine e azioni"
          className="ml-auto hidden h-9 w-full max-w-md flex-1 items-center gap-2 rounded-md border border-line-strong bg-surface px-3 text-left text-body text-ink-muted hover:border-ink-muted md:flex"
        >
          <Search aria-hidden="true" className="size-4" />
          <span className="flex-1">Cerca pagine e azioni…</span>
          <kbd className="rounded-sm border border-line bg-sunken px-1.5 text-caption text-ink-muted-strong">{isMac ? '⌘K' : 'Ctrl K'}</kbd>
        </button>
        <div className="ml-auto flex items-center gap-1 md:ml-0">
          <IconButton label="Cerca" icon={Search} className="md:hidden" tooltipSide="bottom" onClick={onOpenSearch} />
          <RefreshTimer {...timer} />
          <ThemeToggle value={theme.preference} resolved={theme.resolved} onChange={theme.onChange} />
          {KEYCLOAK_ENABLED && <UserMenu />}
          {primaryAction}
        </div>
      </div>
      {showProjectSwitcher && (
        <div className="border-t border-line px-3 py-2 md:hidden">
          <ProjectSwitcher projects={PROJECTS} value={projectId} onChange={onProjectChange} variant="menu" />
        </div>
      )}
    </header>
  );
}

import { Suspense, useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Outlet, useLocation, useNavigate } from 'react-router';
import { Folder, Moon, Monitor, RefreshCw, Sun } from 'lucide-react';
import { castingApi } from '../../api/castingApi';
import { PROJECTS, useProject } from '../../context/project-context';
import { useTheme } from '../../context/theme-context';
import { useAutoRefresh } from '../../hooks/useAutoRefresh';
import { useCastingCalls } from '../../hooks/useCastingCalls';
import { cn } from '../../lib/cn';
import { EXTRA_NAV, NAV_GROUPS, isDistribuzione } from '../../lib/nav';
import { useMediaQuery } from '../../lib/useMediaQuery';
import { Drawer } from '../ui/Drawer';
import { LoadingRegion, Skeleton } from '../ui/Skeleton';
import { PageContainer } from './PageContainer';
import { TooltipProvider } from '../ui/Tooltip';
import { CommandPalette, type CommandItemDef } from './CommandPalette';
import { Sidebar } from './Sidebar';
import { Topbar } from './Topbar';

const SIDEBAR_KEY = 'cr.sidebar';

function readSidebarPref(): 'expanded' | 'collapsed' | null {
  try {
    const v = localStorage.getItem(SIDEBAR_KEY);
    if (v === 'expanded' || v === 'collapsed') return v;
  } catch { /* ignora */ }
  return null;
}

/** Conta i casting degli ultimi 24 h; l'ora di riferimento si aggiorna ogni minuto. */
function useNewCount(scrapedAts: string[]): number {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const t = setInterval(() => setNow(Date.now()), 60_000);
    return () => clearInterval(t);
  }, []);
  return useMemo(() => {
    const oneDayAgo = now - 24 * 60 * 60 * 1000;
    return scrapedAts.filter(s => new Date(s).getTime() > oneDayAgo).length;
  }, [scrapedAts, now]);
}

export function AppShell() {
  const location = useLocation();
  const navigate = useNavigate();
  const theme = useTheme();
  const { projectId, setProjectId } = useProject();

  const isMd = useMediaQuery('(min-width: 768px)');
  const isLg = useMediaQuery('(min-width: 1024px)');
  const [sidebarPref, setSidebarPref] = useState(readSidebarPref);
  const [navOpenRaw, setNavOpen] = useState(false);
  const [paletteOpen, setPaletteOpen] = useState(false);
  const navOpen = navOpenRaw && !isMd; // si chiude da solo oltre il breakpoint md

  const collapsed = sidebarPref ? sidebarPref === 'collapsed' : !isLg;
  const toggleCollapsed = () => {
    const next = collapsed ? 'expanded' : 'collapsed';
    setSidebarPref(next);
    try { localStorage.setItem(SIDEBAR_KEY, next); } catch { /* ignora */ }
  };

  // Dati per badge, refresh automatico (logica invariata rispetto a App.tsx)
  const { calls, refetch } = useCastingCalls();
  const scrapedAts = useMemo(() => calls.map(c => c.scrapedAt), [calls]);
  const castingNew = useNewCount(scrapedAts);
  const favorites = calls.filter(c => c.isFavorite).length;

  const handleRefresh = async () => {
    await castingApi.scrapeAll();
    await refetch();
  };
  // Il timer ricarica solo i dati: lo scraping è pianificato dal Worker. Lo scrape completo
  // (rate limit 3/10 min) parte solo su richiesta esplicita.
  const reloadOnly = async () => { await refetch(); };
  const { secondsLeft, interval, refreshing, triggerNow } = useAutoRefresh(reloadOnly, handleRefresh);

  // Annuncio cambio pagina: focus su <main>, titolo letto dalla live region
  const mainRef = useRef<HTMLElement>(null);
  const liveRef = useRef<HTMLDivElement>(null);
  const prevPath = useRef(location.pathname);
  useEffect(() => {
    if (prevPath.current === location.pathname) return;
    prevPath.current = location.pathname;
    mainRef.current?.scrollTo({ top: 0 });
    mainRef.current?.focus({ preventScroll: true });
    const h1 = mainRef.current?.querySelector('h1')?.textContent;
    if (liveRef.current) liveRef.current.textContent = h1 ?? '';
  }, [location.pathname]);

  // Ctrl/Cmd + K
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        setPaletteOpen(o => !o);
      }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, []);

  const go = useCallback((to: string) => { void navigate(to); }, [navigate]);

  const paletteItems = useMemo<CommandItemDef[]>(() => {
    const nav: CommandItemDef[] = [
      ...NAV_GROUPS.flatMap(g => g.items.map(i => ({
        id: `nav-${i.to}`, label: i.label, icon: i.icon, group: 'Navigazione' as const, keywords: [g.label, ...(i.keywords ?? [])], perform: () => go(i.to),
      }))),
      ...EXTRA_NAV.map(i => ({
        id: `nav-${i.to}`, label: i.label, icon: i.icon, group: 'Navigazione' as const, keywords: i.keywords, perform: () => go(i.to),
      })),
    ];
    return [
      ...nav,
      { id: 'act-refresh', label: 'Aggiorna fonti ora', icon: RefreshCw, group: 'Azioni', keywords: ['scrape', 'refresh'], perform: () => { void triggerNow(); }, disabled: refreshing },
      ...PROJECTS.map(p => ({
        id: `prj-${p.id}`, label: `Progetto: ${p.name}`, icon: Folder, group: 'Progetto' as const, perform: () => setProjectId(p.id),
      })),
      { id: 'theme-light', label: 'Tema chiaro', icon: Sun, group: 'Tema', perform: () => theme.setPreference('light') },
      { id: 'theme-dark', label: 'Tema scuro', icon: Moon, group: 'Tema', perform: () => theme.setPreference('dark') },
      { id: 'theme-system', label: 'Tema di sistema', icon: Monitor, group: 'Tema', perform: () => theme.setPreference('system') },
    ];
  }, [go, refreshing, setProjectId, theme, triggerNow]);

  const counts = { castingNew, favorites };

  return (
    <TooltipProvider>
      <div className="flex h-dvh flex-col bg-canvas">
        <a
          href="#contenuto"
          className="sr-only focus:not-sr-only focus:fixed focus:left-2 focus:top-2 focus:z-(--z-toast) focus:rounded-md focus:border focus:border-focus focus:bg-surface focus:px-3 focus:py-2 focus:text-ink"
          onClick={e => { e.preventDefault(); mainRef.current?.focus(); }}
        >
          Vai al contenuto
        </a>
        <div aria-hidden="true" className="curtain-strip shrink-0" />
        <div className="flex min-h-0 flex-1">
          <aside
            className={cn(
              'z-(--z-sidebar) hidden shrink-0 border-r border-line transition-[width] duration-(--duration-slow) ease-out-soft md:block',
              collapsed ? 'w-(--sidebar-w-collapsed)' : 'w-(--sidebar-w)',
            )}
          >
            <Sidebar collapsed={collapsed} onToggleCollapsed={toggleCollapsed} counts={counts} />
          </aside>

          <div className="flex min-w-0 flex-1 flex-col">
            <Topbar
              navOpen={navOpen}
              onOpenNav={() => setNavOpen(true)}
              onOpenSearch={() => setPaletteOpen(true)}
              showProjectSwitcher={isDistribuzione(location.pathname)}
              projectId={projectId}
              onProjectChange={setProjectId}
              timer={{ secondsLeft, totalSeconds: interval, refreshing, onClick: () => { void triggerNow(); } }}
              theme={{ preference: theme.preference, resolved: theme.resolved, onChange: theme.setPreference }}
            />
            <main id="contenuto" ref={mainRef} tabIndex={-1} className="min-h-0 flex-1 overflow-y-auto outline-none">
              <Suspense fallback={<RouteFallback />}>
                <Outlet />
              </Suspense>
            </main>
          </div>
        </div>

        <div ref={liveRef} role="status" aria-live="polite" className="sr-only" />

        <Drawer
          open={navOpen}
          onOpenChange={setNavOpen}
          side="left"
          title="Menu di navigazione"
          hideHeader
          bare
        >
          <div id="nav-drawer" className="h-full">
            <Sidebar collapsed={false} counts={counts} onNavigate={() => setNavOpen(false)} onClose={() => setNavOpen(false)} />
          </div>
        </Drawer>

        <CommandPalette open={paletteOpen} onOpenChange={setPaletteOpen} items={paletteItems} />
      </div>
    </TooltipProvider>
  );
}

function RouteFallback() {
  return (
    <PageContainer>
      <LoadingRegion label="Caricamento pagina…" className="flex flex-col gap-4">
        <Skeleton width="40%" height="2rem" />
        <Skeleton height="6rem" />
        <Skeleton height="16rem" />
      </LoadingRegion>
    </PageContainer>
  );
}

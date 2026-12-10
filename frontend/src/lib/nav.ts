import {
  CalendarDays, ChartColumn, Columns3, FolderOpen, Database, FileText, Globe, Landmark, ListChecks, Radar, Repeat, Settings, SlidersHorizontal, Star, Tags, Users,
  type LucideIcon,
} from 'lucide-react';

export interface NavItemDef {
  to: string;
  label: string;
  icon: LucideIcon;
  end?: boolean;
  /** Chiave del contatore mostrato come badge. */
  countKey?: 'castingNew' | 'favorites';
  countLabel?: string;
  /** Parole chiave aggiuntive per la palette comandi. */
  keywords?: string[];
}

export interface NavGroupDef { id: string; label: string; items: NavItemDef[] }

export const NAV_GROUPS: NavGroupDef[] = [
  {
    id: 'radar',
    label: 'Radar',
    items: [
      { to: '/casting', label: 'Casting', icon: Radar, end: true, countKey: 'castingNew', countLabel: 'nuovi' },
      { to: '/casting/preferiti', label: 'Preferiti', icon: Star, end: true, countKey: 'favorites', countLabel: 'preferiti' },
      { to: '/bandi', label: 'Bandi', icon: FileText },
      { to: '/tag', label: 'Tag di ricerca', icon: Tags, keywords: ['filtri', 'parole chiave', 'includi', 'escludi', 'obbligatori'] },
    ],
  },
  {
    id: 'distribuzione',
    label: 'Distribuzione',
    items: [
      { to: '/distribuzione/pipeline', label: 'Pipeline', icon: Columns3 },
      { to: '/distribuzione/organizzazioni', label: 'Organizzazioni', icon: Landmark },
      { to: '/distribuzione/attivita', label: 'Attività', icon: ListChecks },
      { to: '/distribuzione/calendario', label: 'Calendario', icon: CalendarDays },
      { to: '/distribuzione/materiali', label: 'Materiali', icon: FolderOpen },
      { to: '/distribuzione/report', label: 'Report', icon: ChartColumn },
    ],
  },
  {
    id: 'sistema',
    label: 'Sistema',
    items: [
      { to: '/fonti', label: 'Fonti dati', icon: Database, keywords: ['salute', 'licenze', 'run', 'cambi pagina'] },
      { to: '/impostazioni', label: 'Impostazioni', icon: Settings },
    ],
  },
];

export const BANDI_TABS = [
  { to: '/bandi', label: 'Archivio', icon: FileText, end: true },
  { to: '/bandi/internazionali', label: 'Internazionali', icon: Globe },
  { to: '/bandi/contatti', label: 'Contatti', icon: Users },
  { to: '/bandi/call-ricorrenti', label: 'Call ricorrenti', icon: Repeat },
  { to: '/bandi/impostazioni', label: 'Impostazioni', icon: SlidersHorizontal },
];

/** Voci extra per la palette comandi (sotto-sezioni Bandi). */
export const EXTRA_NAV: { to: string; label: string; icon: LucideIcon; keywords?: string[] }[] = [
  { to: '/bandi/internazionali', label: 'Bandi internazionali', icon: Globe, keywords: ['bandi', 'estero'] },
  { to: '/bandi/contatti', label: 'Contatti teatri', icon: Users, keywords: ['bandi', 'email', 'telefono'] },
  { to: '/bandi/call-ricorrenti', label: 'Call ricorrenti', icon: Repeat, keywords: ['bandi', 'ricorrenti', 'scadenze', 'aperture'] },
  { to: '/bandi/impostazioni', label: 'Impostazioni bandi', icon: SlidersHorizontal, keywords: ['bandi', 'scrape', 'fonti'] },
];

export function isDistribuzione(pathname: string): boolean {
  return pathname === '/distribuzione' || pathname.startsWith('/distribuzione/');
}

import {
  BellRing, Banknote, CalendarCheck, CircleEllipsis, ClipboardCheck, FileText, Handshake, Mail, MapPin, Megaphone,
  MessageCircle, Phone, Search, Send, ShieldCheck, Users, Video, type LucideIcon,
} from 'lucide-react';
import type { ActivityTypeKey } from '../api/crmTypes';

export const LAST_TYPE_KEY = 'cr.crm.lastActivityType';

export function readLastType(): ActivityTypeKey | null {
  try { return localStorage.getItem(LAST_TYPE_KEY) as ActivityTypeKey | null; } catch { return null; }
}

export const ACTIVITY_ICONS: Record<ActivityTypeKey, LucideIcon> = {
  RicercaInterlocutore: Search,
  VerificaDati: ShieldCheck,
  EmailIniziale: Mail,
  Telefonata: Phone,
  MessaggioSocial: MessageCircle,
  FollowUp: BellRing,
  InvioDossier: FileText,
  InvioTrailerVideo: Video,
  Incontro: Users,
  Sopralluogo: MapPin,
  InvioPropostaEconomica: Banknote,
  Negoziazione: Handshake,
  CandidaturaBando: Send,
  ConfermaData: CalendarCheck,
  PromozioneEvento: Megaphone,
  ConsuntivoPostEvento: ClipboardCheck,
  Altro: CircleEllipsis,
};

/** Giorni lavorativi suggeriti per il follow-up dopo un'attività completata (default di spec §6.3). */
export const FOLLOW_UP_BUSINESS_DAYS = 5;

export function addBusinessDays(from: Date, days: number): Date {
  const d = new Date(from);
  let left = days;
  while (left > 0) {
    d.setDate(d.getDate() + 1);
    const wd = d.getDay();
    if (wd !== 0 && wd !== 6) left -= 1;
  }
  return d;
}

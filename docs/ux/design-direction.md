# Direzione visiva — approvata dal product owner il 2026-12-08

Riferimento visivo: `docs/ux/mockup-teatrale.html` (schermata Pipeline, tema chiaro + toggle scuro).

## Stile "teatrale, caldo"
- Palette chiara: fondo crema `#f7f1e8`, superfici `#fffaf3` / `#f1e7d8`, bordi `#e3d5c1`,
  testo `#2b1d1a`, testo secondario `#7a6558`, accento bordeaux `#8c1c2c`, oro antico `#b0813a`,
  successo `#3f6b46`, avviso `#a2611a`.
- Palette scura: fondo `#160f10`, superfici `#1f1517` / `#2a1d20`, bordi `#3a2a2d`, testo `#f3e9dc`,
  testo secondario `#b29d90`, accento `#d4566a`, oro `#d7a95b`, successo `#8cc095`, avviso `#e3a35a`.
- Tipografia: titoli Fraunces (serif, 600), testo Inter (400/500/600), self-hosted con @fontsource.
- Raggi 8–14px, ombre morbide calde; sottile striscia "sipario" a righe bordeaux in cima.
- Icone lucide-react (niente emoji). Badge a pillola per priorità/stato.

## Struttura
- Sidebar con gruppi: Radar (Casting, Bandi) · Distribuzione (Pipeline, Organizzazioni, Attività, Calendario) · Sistema (Fonti dati, Impostazioni).
- Barra in alto: selettore progetto (Le mani | Penelope | Tutti) dove pertinente, ricerca Ctrl+K, toggle tema, azione primaria.
- Un URL per pagina (react-router).

I valori esadecimali sopra sono la fonte dei design token: nel codice vanno usati solo tramite token.

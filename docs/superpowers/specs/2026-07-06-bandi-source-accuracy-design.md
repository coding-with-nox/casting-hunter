# Bandi source accuracy fix — design

## Problem

International/EU curated Bandi sources return generic or out-of-scope results (wrong PDFs, unrelated links) instead of real casting/audition opportunities. Root causes:

1. Seed URLs for 6 `BandoSources` point at homepages instead of the actual open-calls/opportunities listing page.
2. Matching keyword lists (title + subpaths) are Italian-only. English-language institutional sites never match, or match on stray unrelated text.
3. No verification step: a link is accepted as a `Bando` purely because its anchor text contains a keyword — no check that the detail page actually has a deadline or application document.

## Fix

### 1. Correct seed URLs

Add a migration correcting `BaseUrl` for these `BandoSources` (ids from `20260624110000_AddNationalEuropeanBandoSources.cs`):

| Id | Name | Old BaseUrl | New BaseUrl |
|----|------|-------------|-------------|
| 112 | Perform Europe | `https://performeurope.eu/` | `https://performeurope.eu/open-call` |
| 113 | On the Move - Cultura | `https://on-the-move.org/` | `https://on-the-move.org/news` |
| 115 | Culture Moves Europe | `https://www.culturemoveseurope.eu/` (does not resolve) | `https://culture.ec.europa.eu/culture-moves-europe` |
| 116 | ISPA - Performing Arts | `https://www.ispa.org/` | `https://www.ispa.org/networking/opening_search.asp` |
| 117 | ITI - International Theatre Institute | `https://www.iti-worldwide.org/` | `https://www.iti-worldwide.org/news/` |
| 118 | EACEA - Education Audiovisual Culture | `https://www.eacea.ec.europa.eu/` | `https://www.eacea.ec.europa.eu/calls-proposals_en` |

Sources 105–111, 114 already point at correct listing pages — untouched. The 4 `Sources` casting-network rows (StarNow, Spotlight, Casting Networks, Actors Access) belong to the separate `CastingCall` feature — out of scope.

### 2. Multilingual matching

Add English signal keywords alongside existing Italian ones, used in:
- `GenericTeatroBandoScraper.TitleKeywords` — add: `open call`, `call for`, `audition`, `casting`, `submission`, `apply by`, `deadline`, `residency`, `grant`, `funding`, `mobility`.
- `GenericTeatroBandoScraper.SubPaths` — add: `/open-calls`, `/opportunities`, `/calls`, `/news`, `/grants`.
- `ScrapeBandiPhaseOneHandler.ScrapeCuratedSourceAsync` / `LooksCuratedAndArtistic` — same English keyword additions.

Add an English deadline extractor (sibling to `BaseBandoScraper.ExtractItalianDateFromText`) recognizing patterns like `deadline: 12 January 2027`, `apply by 12/01/2027`, `closes on...`. Both extractors run on detail-page text; first match wins.

### 3. Verification gate

Before creating a `ScrapedBandoItem` (and therefore before it reaches `Bando.Create`), require at least one of:
- an extractable deadline date (IT or EN pattern), or
- an application/PDF link (`ApplicationUrl` non-null).

Applies in:
- `GenericTeatroBandoScraper.ScrapeForSourceAsync` — after fetching detail page, skip candidate if both `deadline` and `pdfUrl` are null.
- `ScrapeBandiPhaseOneHandler.ScrapeCuratedSourceAsync` — same gate after detail-page fetch.

Items that only match by title keyword but carry no deadline/PDF signal are dropped silently (not saved, not counted as "Da rivedere" noise).

## Out of scope

- P1 official Italian scrapers (Gazzetta, inPA, MiC) — already reliable, untouched.
- `CastingCall`/`Sources` casting-network feature — separate pipeline.
- No UI changes.

## Testing

- Unit tests for new English date extractor (valid/invalid formats).
- Unit tests for verification gate (candidate with keyword-only match → dropped; candidate with deadline or PDF → kept).
- Manual: run Bandi Phase 1 scrape for P3/EU sources against corrected URLs, confirm results are on-topic castings/opportunities, not generic homepage links.

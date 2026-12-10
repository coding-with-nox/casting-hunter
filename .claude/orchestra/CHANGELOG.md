# Changelog configurazione .claude

## 2026-12-08 — Installazione iniziale (install-orchestrator-web, adattata)
- **Cosa:** POLICY.md, agenti (backend-dev, frontend-dev, test-engineer, software-architect,
  documenter, ux-designer, security-guardian, scout, runner), hook quality-gate dotnet/frontend,
  skill project-analysis, CLAUDE.md di progetto.
- **Perché:** richiesta del product owner; stack misto .NET + React.
- **Deviazioni dal template:** hook nel progetto (`.claude/hooks/`) invece di
  `$CLAUDE_TEAM_CONFIG/hooks/` (cartella assente in L:\skynet-team-config); proprietà file
  adattate a `src/`, `frontend/`, `tests/`; aggiunto `ux-designer` (dalla libreria locale,
  frontmatter allineato alla policy) per il rifacimento UX; nessun `planner`.
- **Come annullare:** eliminare `.claude/` e `CLAUDE.md` dalla radice della repo.

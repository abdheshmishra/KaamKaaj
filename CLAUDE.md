# CLAUDE.md

Worker Marketplace (internal name `WorkerMarketplace`, folder `D:\KaamKaaj`).

## Every session
1. Read `Documentation/00_Project_Baseline/SESSION_HANDOVER.md`, then `PROJECT_CONTEXT.md`, `ROADMAP.md`,
   `PROGRESS_LOG.md`, `DECISIONS.md`, `KNOWN_ISSUES.md` in the same folder. The baseline PDF is there too.
2. Work only on the current phase / agreed task. Do not jump ahead or add unapproved technologies.
3. Never mark work DONE without evidence (exact commands + results).
4. Do not silently change a recorded decision — add a new `D-NNN` entry.
5. At session end update PROGRESS_LOG (newest first), ROADMAP checkboxes/status, KNOWN_ISSUES, DECISIONS
   if changed, and rewrite SESSION_HANDOVER.md.

## Environment notes
- Windows; PowerShell is blocked by group policy — use Git Bash.
- No secrets in Git: backend uses `dotnet user-secrets`, frontend `.env.local`.

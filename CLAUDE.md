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

## Commit messages (owner rule)
The owner reads commit history to understand what changed, so every commit message must be plain English:
- **Title** (first line, under ~70 characters): says *what changed* in everyday words, e.g.
  "Add database design: 76 tables with diagrams (waiting for approval)". No internal codes alone
  (not "M02", "SRS v1.1", "D-031") — if a code helps, put it in brackets after the plain words.
- **Body**: a short "What changed" list naming the files/areas and what each change means for the project,
  then "Why" in one line, then anything not done or still waiting ("Not done yet: …").
- One topic per commit; never mention only the commit hash when telling the owner about a commit — give the title.
- No `Co-Authored-By: Claude` line (or any Claude attribution) in commits or PRs — the author is abdheshmishra only.

## Environment notes
- Windows; PowerShell is blocked by group policy — use Git Bash.
- No secrets in Git: backend uses `dotnet user-secrets`, frontend `.env.local`.

# SESSION_HANDOVER — Worker Marketplace

Paste/attach this (plus the baseline PDF) at the start of a new conversation.

Last updated: 2026-11-30

## Baseline
Nepal-first service marketplace (Kathmandu Valley pilot). Customers book verified individual workers and
registered companies. Fixed-price + quotation-based jobs; cash + online payments. Android/iOS (Expo),
web (React + Vite + TS), ASP.NET Core modular monolith (.NET 10 target), SQL Server + EF Core.
Full truth: `PROJECT_CONTEXT.md`.

## Current phase
**Phase 0 — Project control and setup: IN REVIEW.**
Phase 1 (Requirements & UX, incl. ERD and API contracts): NOT STARTED.

## Done this session (with evidence)
- Folder structure, living documents, README, CLAUDE.md, .gitignore/.gitattributes/.editorconfig created.
- Git repo initialised on `main`. **Not yet committed.**
- Environment inventory recorded (`07_Deployment/ENVIRONMENT_SETUP.md`).

## Not done / not verified
- Initial commit and `develop` branch.
- .NET 10 SDK not installed (KI-001). SQL Server not working (KI-002).
- No application code, schema, API or UI exists.

## Next 3 actions (in order)
1. Review Phase 0 files → initial commit on `main` → create `develop`.
2. Install .NET 10 SDK + SQL Server 2022 Developer + SSMS; update ENVIRONMENT_SETUP.md.
3. Phase 1: write `Documentation/01_Requirements/SRS.md` (requirement IDs, role matrix, stories,
   acceptance criteria, open decisions), then screen inventory / UX specs.

## Suggested first message for the next session
"Continue the Worker Marketplace project in D:\KaamKaaj. Read Documentation/00_Project_Baseline/
SESSION_HANDOVER.md and the other control files, summarise current state, then continue with the next
unfinished task only."

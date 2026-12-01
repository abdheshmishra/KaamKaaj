# SESSION_HANDOVER — Worker Marketplace

Paste/attach this (plus the baseline PDF) at the start of a new conversation.

Last updated: 2026-12-01 (Phase 2 step 1)

## Baseline
Nepal-first service marketplace (Kathmandu Valley pilot). Customers book verified individual workers and
registered companies. Fixed-price + quotation-based jobs; cash + online payments. Android/iOS (Expo),
web (React + Vite + TS), ASP.NET Core modular monolith (.NET 9 via global.json, D-031), SQL Server + EF Core.
Full truth: `PROJECT_CONTEXT.md`.

## Current phase
- Phase 0 — Project control and setup: **DONE** (2026-11-30).
- Phase 1 — Requirements and UX design: **DONE** (2026-12-01, D-038). Everything approved by the owner:
  - Requirements: `01_Requirements/SRS.md` **v1.3** (D-027, D-029, D-034…D-036).
  - Screens: 88 screen specs v0.2 + screen inventory, design system v0.2, visual design of 13 key screens
    (canvas https://claude.ai/artifact/85KLYoQ2UsyaUiyPg64gHk; offline copy `03_UX_Design/visual_design/static/index.html`) — D-038.
  - Database design (M02): `04_Database/DATABASE_SCHEMA.md` + `SCHEMA_TABLES.md` **v1.1**, 77 tables — D-034/D-035.
  - API design (M03): `05_API/API_CONTRACT.md` + 3 detail files **v1.0**, 274 endpoints, 20 SignalR events — D-037.
- Phase 2 — Backend foundation and identity: **IN PROGRESS** (started 2026-12-01).
  - Step 1 DONE: `Backend/WorkerMarketplace.sln` (Core, Application, Infrastructure, API, Tests) with error handling,
    logging, correlation IDs, health checks, Swagger, `/api/v1` versioning (D-039). Build clean, 35 tests pass,
    `/health/ready` Healthy against the dev database. How to run: `07_Deployment/ENVIRONMENT_SETUP.md`.

## Done (with evidence)
- GitHub (private): https://github.com/abdheshmishra/KaamKaaj — `main` = Phase 0, `develop` = all Phase 1 work, pushed.
- Checks: every inventory screen has one spec with all 11 template fields; all 231 screen endpoints are covered by the
  API files; every table the API uses exists in the schema; all 7 database diagrams render.
- SQL Server 192.168.9.85 (CCOMS-UAT, SQL 2016 SP3): database `WorkerMarketplace_Dev` created, still empty (KI-006).

## Not done / not verified
- No business endpoints and no database tables yet.
- Open decisions for later phases: OD-01, OD-03b, OD-04b, OD-06b (before Phase 4), OD-09, OD-15; follow-ups
  F-01…F-11 (`UX_OPEN_ISSUES.md`), G-01…G-11 (`API_OPEN_QUESTIONS.md` Part 3).
- Risks: KI-001 (.NET 9 support window), KI-006 (shared UAT server, sysadmin login — ask the DBA for a project-only login).

## Next 3 actions (in order) — Phase 2
1. Migration spike: repo-local `dotnet-ef` 9 (global one is v10, KI-008); first migration with `idn` + `geo` tables;
   export SQL to `Database/Scripts/`, review, apply to `WorkerMarketplace_Dev`. Then the other modules in DATABASE_SCHEMA §8 order.
2. Identity: users, roles, permissions seed, OTP provider abstraction, login, refresh-token rotation.
3. Policies + account-status checks; clean-database test (Phase 2 exit).

## Suggested first message for the next session
"Continue the Worker Marketplace project in D:\KaamKaaj (branch develop). Read
Documentation/00_Project_Baseline/SESSION_HANDOVER.md and the other control files, summarise current state,
then continue with the next unfinished Phase 2 task only."

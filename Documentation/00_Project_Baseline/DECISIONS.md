# DECISIONS — Worker Marketplace

Architecture and business decisions with reasons. Do not silently reverse a decision; add a new entry
that supersedes it.

Format: `D-NNN | date | status (ACCEPTED / PROPOSED / SUPERSEDED / REJECTED / DEFERRED)`

---

### D-001 | 2026-11-29 | ACCEPTED — Baseline from roadmap PDF v1.0
Product scope, roles, both booking types, cash + online payments, Kathmandu Valley launch, individual
workers + companies. Source: `WorkerMarketplace_Project_Roadmap_and_Progress_Tracker.pdf`.

### D-002 | 2026-11-29 | ACCEPTED — Modular monolith
One ASP.NET Core API with separately organised modules. Reason: simpler to build, test, deploy and operate
for a solo developer / small team. Extract services only when scale justifies it.

### D-003 | 2026-11-29 | ACCEPTED — Stack
React + Vite + TS (web), React Native + Expo + TS (mobile), ASP.NET Core on .NET LTS (target .NET 10),
SQL Server + EF Core, SignalR, GitHub Actions.

### D-004 | 2026-11-30 | ACCEPTED — Repository location and internal name
Repository lives at `D:\KaamKaaj` (the PDF suggested `C:\WorkerMarketplace`; the working folder was already
created here). Code, solution and namespaces use the internal name `WorkerMarketplace`. "KaamKaaj" is only
the folder name and is **not** an approved public brand (brand still undecided, see D-007).

### D-005 | 2026-11-30 | ACCEPTED — Canonical phase numbering
The PDF has roadmap Phases 0–11, prompt Phases 0–14 and milestones M00–M12. ROADMAP.md uses roadmap Phases
0–11 as canonical. Phase 1 covers PDF prompts 1–4 (SRS, UI/UX, database design, API contracts), i.e.
milestones M01–M03, because these must all be approved before backend coding starts.

### D-006 | 2026-11-30 | ACCEPTED — Project-control files location
All living control files live in `Documentation/00_Project_Baseline/`, except `DATABASE_SCHEMA.md`
(`Documentation/04_Database/`) and `API_CONTRACT.md` (`Documentation/05_API/`). A root `CLAUDE.md` points
AI assistants to them.

### D-007 | 2026-11-29 | DEFERRED — Public product name and domain
Decide after shortlisting; check company registry, trademark and domain availability before public branding.

### D-008 | 2026-11-29 | DEFERRED — Payment provider and fund flow
Evaluate eSewa / Khalti etc. Any hold-and-release (escrow-like) model requires legal/compliance advice and an
authorized partner. No informal wallet.

### D-009 | 2026-11-29 | DEFERRED — Maps/geocoding provider
Selected during integration planning (Phase 8).

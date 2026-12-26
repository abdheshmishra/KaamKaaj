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

---
## Phase 1 business decisions — answered by the owner on 2026-11-30
These resolve SRS open decisions (OD-nn). Still open: OD-01, OD-03b, OD-04b, OD-06b, OD-09, OD-15 (see SRS §13.2). OD-06b answered later by D-060.

### D-010 | 2026-11-30 | ACCEPTED — Payments (OD-03)
One online payment provider in the MVP (eSewa or Khalti, chosen after merchant onboarding: OD-03b). Customers
pay online only **after** confirming completion. Reason: the platform never holds customer money before the work,
which avoids escrow-like legal issues and refund complexity.

### D-011 | 2026-11-30 | ACCEPTED — Fixed-price pricing (OD-04, part)
Admin sets a min/max price per fixed-price service; each provider sets their own rate within it.
Reason: price transparency plus fair room for experienced providers.

### D-012 | 2026-11-30 | ACCEPTED — Cancellation and response windows (OD-06, part)
Customer cancels free until the provider taps "Start travel"; after that the service's visit fee applies.
Provider response window: 30 min for same-day, 4 h for scheduled requests (admin-configurable).
Provider penalties only after review. Rejecting a post-inspection quote is still open (OD-06b) — answered by D-060.

### D-013 | 2026-11-30 | ACCEPTED — Verification standard (OD-02)
Workers and company members: citizenship certificate or national ID card (front/back) + live selfie, compared by
an admin. "Skill checked" label only after a separate interview/trade check, which is not required for approval.
Companies: registration certificate, PAN/VAT certificate, representative's authority letter.

### D-014 | 2026-11-30 | ACCEPTED — Commission (OD-05)
Commission % per category, same for individuals and companies; rule at booking time applies.
Cash jobs: provider owes commission; deducted from online earnings or settled weekly. Weekly payouts.

### D-015 | 2026-11-30 | ACCEPTED — No auto-completion (OD-07)
Bookings are never completed automatically. Reminders to the customer; support follows up after 48 h; an admin
can complete manually with a recorded, audited reason.

### D-016 | 2026-11-30 | ACCEPTED — Company member scope (OD-10)
Members see and update only jobs assigned to them; they cannot quote or see company earnings.
A person is either an individual worker or a member of one company, not both.

### D-017 | 2026-11-30 | ACCEPTED — Phone number sharing (OD-11)
Customer and provider see each other's phone numbers from `Accepted` until the booking is completed or cancelled,
then numbers are hidden again. Never shown in search or before acceptance. In-app chat still provided.
Note: this departs from the in-app-only suggestion; accepted trade-off is practicality over stronger privacy and
some risk of off-platform deals (see KI-005).

### D-018 | 2026-11-30 | ACCEPTED (default, not explicitly chosen) — Support access to chat
Support agents can read a booking's chat only for a dispute/complaint case assigned to them; access is audited.
This was part of the OD-11 suggestion and is applied as the default; change it here if you disagree.

### D-019 | 2026-11-30 | ACCEPTED — Mobile apps (OD-12)
One Expo/React Native codebase producing two store apps: a customer app and a provider app.

### D-020 | 2026-11-30 | ACCEPTED — Maps in MVP (OD-13)
Optional map pin on customer addresses only. Matching by service areas/wards, not distance. No live location in MVP.

### D-021 | 2026-11-30 | ACCEPTED — Launch area (OD-08)
Launch across the whole Kathmandu Valley (Kathmandu, Lalitpur, Bhaktapur districts). Areas stay admin-toggleable.
Risk: thinner provider coverage per area (KI-005).

### D-022 | 2026-11-30 | ACCEPTED — Search ranking (OD-14)
"Recommended" = soonest availability → rating (only after 3+ reviews) → completed jobs, with rotation of new
providers into top results. Unverified complaint counts never used.

### D-023 | 2026-11-30 | ACCEPTED — Support hours and targets (OD-16)
Support 9:00–18:00 every day; first response within 4 support hours; disputes resolved within 3 working days.

### D-024 | 2026-11-30 | ACCEPTED — Dates (OD-17)
Nepali mode shows Bikram Sambat dates with AD alongside; English mode shows AD. Storage always UTC.

### D-025 | 2026-11-30 | ACCEPTED — Minimum age (OD-18)
All users must be 18+. Self-declared at sign-up; provider age checked against ID during KYC.

### D-026 | 2026-11-30 | ACCEPTED — SRS v0.1 [PROPOSED] defaults
All accepted as written, including: fine-grained admin permissions; one account with several roles and one active
role context; admin/support login with password + OTP; public provider name as first name + last initial;
max 5 providers notified per quote request; request expiry 7 days; no-show grace 30 min; chat open 7 days after
completion; review window 14 days; exact address hidden until accepted; company accept → Assigned → Accepted;
no cancelling during InProgress/WorkSubmitted (dispute instead); admin portal English-only for MVP;
NFR targets (RPO 24 h / RTO 8 h, p95 < 500 ms reads / < 1 s writes, 99.5% uptime, Android 9+ / iOS 16+).

### D-027 | 2026-11-30 | ACCEPTED — SRS v1.0 approved; MVP scope frozen
Owner reviewed SRS v0.2 and instructed to move on to the next phase. SRS is now v1.0 and the MVP scope is frozen.
Any scope change from here goes through a new DECISIONS entry ("When scope changes" rule in the baseline PDF).
Still-open items (OD-01, OD-03b, OD-04b, OD-06b, OD-09, OD-15) are resolved before the phase that needs them.

### D-028 | 2026-11-30 | ACCEPTED — Next step is UI/UX design (PDF prompt "Phase 2 — UI/UX design")
Within roadmap Phase 1, the work order is: design system + screen specifications → ERD/schema (M02) →
API contracts (M03). Backend coding (roadmap Phase 2) waits for these and for KI-001 (.NET 10).
Visual mockups are produced only when requested; specifications are text.

### D-029 | 2026-11-30 | ACCEPTED — UX gap resolutions UX-01…UX-42
While specifying the 80 screens, 42 business-rule gaps were found (`03_UX_Design/UX_OPEN_ISSUES.md` Part 1).
Owner explicitly chose the recommended answer for UX-01/02 (inspection offers create a booking; selecting a quote
= approval once provider confirms), UX-08 (cancellation visit fee is a payable item; unpaid fees block new
bookings) and UX-34 (browse without login; login to book), and accepted all other recommendations as written.
Notable: UX-20 moves member reassignment (before WorkerEnRoute) into MVP; UX-11 adds payout screens AD-19 and P-21;
UX-25 adds a general "Contact support" case; UX-22 sets a 7-day dispute window after completion; UX-30 adds
permission `cases.assign`. Applied to the SRS as v1.1 (§15 amendments).
Implementation details added while applying D-029 (no new business rule): permission `payouts.manage` for running
payouts (AD-19); default reason lists in DESIGN_SYSTEM §5.7 (admin-editable); new screens C-28…C-30, P-21…P-24,
AD-19 (88 screens total).

### D-030 | 2026-11-30 | ACCEPTED — Dev database and visual design tool
- Owner asked to create a separate database: `WorkerMarketplace_Dev` created on 192.168.9.85 (CCOMS-UAT, SQL Server 2016)
  using the owner-supplied login. KI-006 concerns (shared server, sysadmin login, SQL 2016 support) remain open.
- Owner asked for Figma designs. No Figma connection was available, so the owner chose a Claude design canvas instead:
  https://claude.ai/artifact/85KLYoQ2UsyaUiyPg64gHk (13 key screens, sample data). Source backed up in `Documentation/03_UX_Design/visual_design/`.

### D-031 | 2026-11-30 | ACCEPTED — Use the installed .NET 9 SDK instead of .NET 10 (supersedes the .NET 10 target in D-003)
Owner does not want to install .NET 10 on the office PC because other .NET projects run there. The backend will be
built with the installed SDK 9.0.101 (target framework `net9.0`, EF Core 9). `global.json` in the repo root pins the
SDK so this repo always uses 9.0.x.
Facts recorded for the owner: SDKs install side by side, and each project builds with the SDK its own `global.json`
or target framework selects, so a .NET 10 install would not change other projects. Risk accepted: .NET 9 is a
short-term-support release and its support window is ending/ended in Nov 2026 (check Microsoft's support page), so
it receives no further security fixes. The installed SDK 9.0.101 is also an early patch level. Plan: move to .NET 10
LTS later (change `global.json` + target framework) when the PC or a CI/build server allows it — tracked as KI-001.

### D-032 | 2026-11-30 | ACCEPTED — GitHub repository and commit author
- Remote: https://github.com/abdheshmishra/KaamKaaj (private), branches `main` and `develop` pushed 2026-11-30. Sign-in through Git Credential
  Manager on this PC (owner signed in; no password or token stored in the repo).
- Commit author for this repo: `abdheshmishra <abdheshmishraa@gmail.com>` (repo-local git config). The three
  earlier commits were rewritten to this author before the first push, so their IDs changed:
  71c6d15 → 7b16e51 (Phase 0), cfe75c3 → 0c1f08c (Phase 1 in progress), 595e9aa → 2c61078 (design export).
- Keep the repository private: docs name the office database server and login (not its password).

### D-033 | 2026-11-30 | ACCEPTED — Plain-language commit messages; existing commits renamed
Owner could not tell what a commit changed from titles like "M02: database ERD…". Rule added to `CLAUDE.md`:
every commit has a plain-English title saying what changed and a body with what changed / why / not done yet.
The 5 existing commits were renamed and force-pushed to GitHub (owner approved). New commit numbers:
7b16e51 → da68665 (project set-up), 0c1f08c → 7717ea1 (requirements and screen designs),
2c61078 → 7972c5a (offline design pages), d07245f → ce12066 (GitHub link), 3d8af39 → 655d2dc (database design).

### D-034 | 2026-11-30 | ACCEPTED — Database design approved
Owner approved `04_Database/DATABASE_SCHEMA.md` and `SCHEMA_TABLES.md` (76 tables, 11 SQL schemas) as v1.0,
including design choices DB-01…DB-10 and the company booking capacity rule DR-01, now SRS FR-COM-019 (SRS v1.2).
DR-03 (dedicated database login) remains a recommendation for the owner to raise with the DBA before Phase 2.
Next step: API contracts (M03).

### D-035 | 2026-11-30 | ACCEPTED — Answers to the API-work questions
Writing the API contracts raised 70 questions (`05_API/API_OPEN_QUESTIONS.md`). Owner explicitly chose:
Q-07 (unassigned company booking cancelled automatically at slot start, no customer fee), Q-23/Q-24 (fault-based
refunds; price reduction before payment), Q-25 (commission only on inspection fees, not cancellation/visit fees), and
accepted all other recommendations and the 17 technical fixes as written.
Applied to: SRS v1.3 (§16), database design v1.1 (PublicIds on 16 tables, `idn.StaffPasswordLinks`, new columns,
statuses, settings, receipt numbers), and the three API detail files.

### D-036 | 2026-11-30 | ACCEPTED — Two money follow-ups from the API work
G-12: an inspection fee charged because an inspection booking was cancelled after travel started is treated as a
cancellation fee — no commission. G-13: in a dispute, cash the provider has recorded counts as paid even before the
customer confirms it, so money back is a refund (not a price reduction). Both match the API files as written.

### D-037 | 2026-11-30 | ACCEPTED — API design approved
Owner approved the API contracts: `05_API/API_CONTRACT.md` (rules) and the three detail files (274 endpoints,
20 SignalR events) as v1.0. Backend and app work implement against them; changes need a new decision entry.
Follow-ups G-01…G-11 (`API_OPEN_QUESTIONS.md` Part 3) are handled in the phases named there.

### D-038 | 2026-12-01 | ACCEPTED — Screens and design approved; Phase 1 complete
Owner signed off the screen inventory and 88 screen specs (v0.2), the design system (v0.2) and the visual design of
13 key screens. With the requirements (D-027…D-036), database design (D-034) and API design (D-037) already approved,
Phase 1 is DONE. Screens are built from these files; changes need a new decision entry. Follow-ups F-01…F-11,
G-01…G-11 and OD-01/03b/04b/06b/09/15 stay scheduled in the later phases named in their files.

### D-039 | 2026-12-01 | ACCEPTED — Backend foundation: project layout and libraries
Backend lives in `Backend/WorkerMarketplace.sln`: `src/` Core (rules, no dependencies) → Application (use cases)
→ Infrastructure (EF Core, outside services) → API (web); `tests/WorkerMarketplace.Tests` (one test project for
unit + API tests). Shared settings in `Directory.Build.props` (nullable on, warnings are errors, code analysis);
all package versions in one file, `Directory.Packages.props`.
Libraries (all common, free, open source): EF Core 9.0.15 (SQL Server, compatibility level 130); Serilog.AspNetCore 9
(structured logs; readable in Development, JSON elsewhere); Swashbuckle 9 (Swagger UI, Development only);
Asp.Versioning 8.1 (version in the URL, `/api/v1`); xUnit 2.9 + Microsoft.AspNetCore.Mvc.Testing (tests).
FluentValidation (named in API_CONTRACT §5) is added with the first endpoints that validate input.
Errors follow API_CONTRACT §4 exactly (Problem Details with `code` and `traceId`); unknown JSON fields are rejected.

### D-040 | 2026-12-01 | ACCEPTED — How database changes are made (first migration applied)
- Tool: repo-local `dotnet-ef` 9.0.15 (`.config/dotnet-tools.json`; run `dotnet tool restore` once per PC). The global v10 tool is not used (KI-008).
- Every migration is exported as a numbered, reviewable script in `Database/Scripts/NNN_<Name>.sql`
  (`--idempotent`), reviewed, then applied to `WorkerMarketplace_Dev` with `sqlcmd -I -b -i`. Applied migrations are never edited.
- Append-only triggers: the table/column lists live in `AppendOnlyTables.cs`; each migration contains the trigger SQL
  written out in full (wrapped in `EXEC` so the idempotent script is valid). A test checks both stay identical.
- Tables arrive with the phase that uses them (identity + locations now; catalog/providers in the next phase, etc.),
  in the DATABASE_SCHEMA §8 module order.
- Small choices the schema left open: temporal period columns are named `ValidFromUtc` / `ValidToUtc` (hidden);
  unique indexes are named `UX_…`; staff/non-staff phone uniqueness uses two filtered indexes as designed (T-18).
- Location data (provinces, districts, municipalities, wards) is **not** seeded yet: it must come from a verified
  official list (DATABASE_SCHEMA §8 step 4), not typed from memory.
- Code-analysis rule CA1711 is switched off because entity names follow the approved table names (`Permission`).
- Real-database tests only run when `WM_TEST_DB` is set; each runs inside a rolled-back transaction.

### D-041 | 2026-12-01 | ACCEPTED — How phone sign-in is built
- Use cases live in Application and use the database through `IAppDbContext` (EF Core abstractions, no SQL Server
  types); Infrastructure's `AppDbContext` implements it. Input rules use FluentValidation (D-039).
- OTP: 6 random digits; only HMAC-SHA256(key, purpose|phone|code) is stored, so a code works only for its phone and
  purpose. Single use and attempt counting are done with conditional database updates (safe under parallel requests).
  Limits are counted from `idn.OtpRequests`: 1 per 60 s and 5 per hour per phone, 20 per hour per IP (API_CONTRACT §13),
  and 10 per hour per device (the contract named a device limit without a number). The "30 verify attempts per hour per
  user" limit is already implied (5 codes × 5 attempts = 25).
- Tokens: 15-minute JWT (HMAC-SHA256) with `sub`, `sid`, `role`, `lang` (+ `perm` for staff later); the internal user
  Id is never in a token. Refresh tokens are random 256-bit values (`rt_…`), stored as SHA-256 only, rotated on every
  use; reusing a used token ends the whole session. Web apps get the refresh token only as an HttpOnly, Secure,
  SameSite=Strict cookie on `/api/v1/auth`.
- Secrets (`Auth:SigningKey`, `Otp:HashKey`, ≥ 32 characters) come from user-secrets / environment; the app refuses to
  start without them.
- SMS: `ISmsSender`. Development writes messages to `%TEMP%\WorkerMarketplace\dev-sms.txt` (outside the repository,
  never to the log, refused outside Development). Other environments answer 503 until the gateway is chosen (OD-15).
- Temporary gaps (KI-010): SMS is sent directly, not through the outbox (that table comes with the communication
  module); no `cus.CustomerProfiles` row yet (customer tables come next phase); SMS text is English only; `/auth/me`
  returns empty lists for bookings/payments/cases until those modules exist.
- Expected business errors are logged as information, not as crashes (ASP.NET's duplicate "unhandled exception"
  log line is switched off; real crashes are still logged as errors by our handler).

### D-042 | 2026-12-01 | ACCEPTED — How staff sign-in is built
- Step 1 `POST /auth/staff/login` (work email + password, ASP.NET Core Identity v3 hash) → code to the staff phone →
  step 2 `POST /auth/verify-otp` with `StaffLogin` + `challengeId` + `AdminWeb` only. The challenge is the user Id +
  expiry (5 min) signed with the server key, so it can't be forged; resend uses it too.
- Every step-1 failure (unknown email, wrong password, customer email, closed account, password not set / reset pending)
  gives the same 422 `INVALID_CREDENTIALS`; unknown emails still run a password check so timing gives nothing away.
  5 wrong passwords → locked 15 min (429 + Retry-After, even with the right password).
- Staff sessions end 12 hours after sign-in; refreshing does not extend them. Permissions (`perm` claims) are re-read
  at every refresh.
- Password links: random token, SHA-256 stored, 24 h, single use, and only the newest link of a person works.
  Setting a password unlocks the account and ends all that person's sessions; it never signs anyone in.
- Audit: `ops.AuditLogs` was created now (migration 002), ahead of the rest of the `ops` schema, because staff sign-in
  must be audited. Its link to `ops.ReasonCodes` is added when that table is created. Entries: `auth.staff-password-check`,
  `auth.staff-login`, `staff.password-set`, `staff.bootstrap` — never with passwords, codes or tokens.
- First admin: the command `create-first-admin --name --email --phone` works only while no active staff member holds
  `staff.manage`. It grants all 25 permissions. Because a grant must name a different granting user (UX-32), the first
  grants are made by a built-in "System (first-time setup)" account that is Deactivated, has no password or phone,
  and can never sign in. The set-up token is printed once on the operator's screen (no email sending exists yet).
- Logs: secret parts of URLs (password-link and invitation tokens) are hidden in every log entry, including the request
  path ASP.NET Core attaches automatically. Real-database tests now run one class at a time.

### D-043 | 2026-12-01 | ACCEPTED — How access rules are built
- Policies from API_CONTRACT §3: Customer, Provider, ProviderApplicant, ProviderWorker, CompanyAdmin, CompanyMember,
  `Staff:<permission>` (built on demand) and Support (= `Staff:cases.assigned`). Every controller action that names no
  policy still requires sign-in; anonymous endpoints say `[AllowAnonymous]`. Unknown addresses still answer 404.
- Account status on every signed-in request: Suspended → 403 `ACCOUNT_SUSPENDED` except endpoints marked
  `[AllowWhenSuspended]` (`/auth/me`, logout; later: paying outstanding amounts, contacting support). Restricted →
  403 `ACCOUNT_RESTRICTED` only on endpoints marked `[BlockWhenRestricted]` (creating bookings, accepting jobs, quoting).
- Checks use the user's CURRENT status, roles and staff permissions from the database (cached ≤ 60 s per API_CONTRACT §2);
  code that changes them calls `IUserAccessCache.Forget` so the change applies on the next request. The token's own
  `perm` list is not trusted for decisions.
- 403 answers carry the most useful code: ACCOUNT_SUSPENDED, ACCOUNT_RESTRICTED, FORBIDDEN, PROVIDER_NOT_APPROVED.
- Provider/company facts (approved provider, active membership, can do jobs) come from `IProviderAccess`. Until the
  provider tables exist (next phase) the default answers "no", so provider and company actions are closed.
- Role switching (`PUT /auth/me/active-role`): role must be held, not a staff role, usable (CompanyMember needs an active
  membership) and allowed in the app (customer app ↔ provider roles is a hand-off, D-019); same session, refresh token
  rotated in the same family.
- `Idempotency-Key` header: endpoints marked "required" now refuse requests without it (428). Storing keys and
  replaying the first response (`ops.IdempotencyRecords`) is added with the first endpoints that create records;
  the only such endpoint so far (session revoke) is naturally repeat-safe.

### D-044 | 2026-12-01 | ACCEPTED — Phase 2 exit check passed; Phase 2 complete
With the owner's permission, a temporary database `WorkerMarketplace_ExitCheck` was created on 192.168.9.85, built from
zero twice (reviewed scripts run twice; then `dotnet ef database update`), tested (122/122) and deleted. All Phase 2
exit criteria are met, so Phase 2 is DONE. Items deliberately carried forward: real first admin (owner's details),
idempotency-key storage, provider/company access facts, SMS gateway (OD-15), ward list (KI-009) — see KI-009/KI-010.

### D-045 | 2026-12-01 | ACCEPTED — Phase 3 step plan and how the catalog is built
- Phase 3 is built in six tested steps: 3.1 catalog and pricing, 3.2 files and secure uploads, 3.3 provider sign-up and
  identity checks (KYC) with the admin review queue, 3.4 provider services/rates/areas/hours (needs the ward list, KI-009),
  3.5 companies (profile, members, invitations, isolation), 3.6 provider search + Phase 3 exit check.
- Catalog tables: migration 003 adds `fil.Files` (needed because categories link to an icon; upload endpoints come in
  3.2), `cat.ServiceCategories` and `cat.Services` (history kept by SQL Server, rowversion for ETags), and
  `cat.CommissionRules` (append-only except the end time).
- The 6 MVP categories (D-027) are seeded **Inactive with English names only**; an admin adds Nepali names and activates
  them (the database refuses activation without a Nepali name). No Nepali text was invented.
- Edits use ETags (`If-Match`; base64 rowversion). Reorder uses one ETag for the whole list. Commission uses
  `rule-<id>`, and `If-None-Match: *` for a category's first rule.
- Name uniqueness (per category / per language) is checked by the application, not by a database index (not in the
  approved schema).
- Not available yet, answered safely: category icons (`iconUploadId` must be empty until uploads exist); "affected
  providers" in price previews and provider-rate counts are 0 until provider rates exist (3.4); "active bookings
  continuing" on deactivation is 0 until bookings exist (Phase 4); customer notifications on deactivation come with the
  notification module.
- Public catalog language comes from `Accept-Language` (`ne` → Nepali with English fallback).

### D-046 | 2026-12-01 | ACCEPTED — How files and uploads are built (step 3.2)
- Storage: behind `IFileStorage`. For now a private folder on the server's own disk
  (`Files:LocalRoot`, default `%LOCALAPPDATA%\WorkerMarketplace\files`), outside the repository and any web folder. A cloud
  object store can replace it later by configuration (provider not chosen yet — KI-012).
- Links: `GET /files/{id}/view-link` returns a signed link to `/api/v1/files/content/{token}`; the token is file id + expiry
  signed with `Files:LinkSigningKey` (user-secrets). 5 minutes for private/restricted files, 24 h (rounded to the hour,
  cacheable) for public images. Link tokens are hidden in logs like other secret URL parts.
- Uploads: type decided by the file's first bytes (JPEG/PNG/WebP ≤ 8 MB; PDF ≤ 10 MB only for identity documents);
  EXIF/XMP/IPTC/text metadata removed by our own small code (no new library), pixels untouched.
- Virus scanning behind `IFileScanner`, run during the upload. Development uses a stand-in that rejects the EICAR test file;
  with no scanner configured files stay Pending and can't be viewed (safe default). A real scanner is needed before launch
  (KI-012). Rejected files are recorded but their bytes are never stored.
- Access to view links: public images → anyone; identity documents → uploader or `Staff:kyc.review` (every link audited);
  other private files → uploader only until bookings/chat/cases add their parties. Not allowed = 404.
- Idempotency store built now (`ops.IdempotencyRecords`, migration 004): every endpoint marked "Idempotency: required"
  stores its first answer (status < 500) for 24 h per user; same key + same request → same answer, different request →
  422 IDEMPOTENCY_KEY_REUSED. For uploads the comparison uses form fields and file contents (the multipart separator is
  random per attempt). The stored answer is saved right after the action (not in the same transaction).
- Category icons: `iconUploadId` now attaches a clean `CategoryIcon` upload; the public catalog returns a 24 h icon link.

### D-047 | 2026-12-01 | ACCEPTED — Provider sign-up (step 3.3a) and the 3.3 split
- Step 3.3 is split: 3.3a = applicant side (this), 3.3b = admin review queue, decisions and what approval does.
- Migration 005 adds the provider tables needed for sign-up: Providers, WorkerProfiles, CompanyProfiles, CompanyMembers,
  ProviderApplications, KycDocuments, ApplicationChecks (append-only), ProviderBadges, ProviderServices (history kept),
  ProviderServiceAreas, AvailabilityRules. A trigger keeps company details on company providers only. Days off, payout
  accounts and invitations come with their steps. `DecisionReasonCodeId` gets its link to ops.ReasonCodes later.
- Endpoints: start, my applications, detail, 8 step saves (any order, ETag), submit (Idempotency-Key).
- First-time rounds write the live rows (not public until approval); re-review rounds (ID change; a new round on an
  approved company) keep step data in `DraftJson` (T-06). Experience years are kept in `DraftJson` until submit because
  the worker profile may not exist yet when the services step is saved.
- Submit re-checks every step (incl. 18+, current price ranges, enabled areas). Resubmitting after "changes requested"
  makes a new round linked to the old one, carrying its documents (rejected ones become Pending again).
- Not yet: the provider agreement text/version (setting `Terms:ProviderAgreementVersion`, placeholder `draft-1`, KI-013);
  notifications on submit (outbox comes with the notification module); a company member's own photo (no column until
  the customer profile table exists); pending company invitations (3.5).
- `Database/Tools/add_append_only_triggers.py` (moved into the repository) inserts append-only trigger SQL into a migration.

### D-048 | 2026-12-01 | ACCEPTED (owner) — Stored times in Nepal time; hide instead of delete everywhere
Supersedes the "Time: UTC storage" convention of DATABASE_SCHEMA §1 (database design v1.2).
- **Nepal time in the database.** Every stored date-time (created, updated, expiry, decision times…) is saved in Nepal
  time (UTC+05:45, fixed — Nepal has no daylight saving). Column names drop the `Utc` ending (`CreatedAtUtc` → `CreatedAt`);
  new rows default to `DATEADD(MINUTE, 345, SYSUTCDATETIME())`. Existing rows were converted by migration 006.
- **Code and API stay UTC.** Inside the application times are UTC; EF Core converts at the database boundary, so
  payment/SMS/sign-in logic works on one clock. The API still sends ISO 8601 UTC (`…Z`), as the approved API design says;
  apps show Nepal time (D-024). C# property names keep `Utc` because in code they are UTC.
- **Exception:** SQL Server's own history-period columns (`ValidFromUtc` / `ValidToUtc`, hidden, in temporal tables) must
  stay UTC by SQL Server's rule. Dates of birth and weekly hours were already local (date / time) and are unchanged.
- **Hide instead of delete** (owner chose per-table flags over a uniform DEL_FLG): users (Status), roles and staff
  permissions (RevokedAt), wards (IsEnabled), company members (Status), categories/services (IsActive), files (DeletedAt),
  badges (RevokedAt). Migration 006 adds `IsActive` to provider service areas, weekly hours and KYC documents, so a
  provider's removed areas, replaced hours and replaced document links are kept as hidden history instead of deleted.
  Only technical records (expired idempotency keys) are ever removed.
- Migration 006's Down step is not meant for real use (it would not restore the old triggers); fixes are new migrations.

### D-049 | 2026-12-01 | ACCEPTED — Verification review (step 3.3b)
- Endpoints (`Staff:kyc.review`): queue (filters, oldest first, no personal details), free-text search in the POST body,
  detail (audited `kyc.view`), start review (one reviewer wins, the other gets 409 with who has it), checklist results
  (append-only), approve / reject / request changes (If-Match, Idempotency-Key, reason text 10–1,000), skill check per
  category and label revocation with a reason.
- Approval effects: documents Accepted; person types get `IdVerifiedAtUtc` and lose the "ID change pending" pause;
  Member / ID-change approval makes an active company membership assignable (company admins too, FR-COM-016);
  Individual/Company → provider Approved (+ ApprovedAt, MemberSince); labels only for checks done: individuals
  `IdVerified` (+ `PhoneVerified` when the sign-in phone is verified), companies `BusinessVerified`; re-review drafts are
  copied to the live rows (ID change: name, address…, public name "First L."; company: details, services, rates, areas,
  hours). Reject → first rounds get the 30-day wait (`Providers:ReapplyDays`); re-review drafts are dropped; a rejected
  ID change leaves the old verified ID in force (bookable again).
- Provider access is now real (`ProviderAccess`, replaces the deny-all default): approved and not suspended, not waiting
  on an ID-document change; company admins of approved companies; members assignable only with a verified ID.
- Not yet: the admin reason-code list (`ops.ReasonCodes`) — a reason's text is stored, its code goes to the audit entry;
  notifications to applicants (notification module).

### D-050 | 2026-12-01 | ACCEPTED — Provider settings after approval (step 3.4)
- Endpoints under `/api/v1/provider`: profile (bio, photo; shows labels and a "bookability" list of reasons such as
  OffDuty, NoActiveRates, NoAreas, NoHours, IdChangePending), services and experience, rates, service areas, weekly
  hours (`scope=Provider` for the individual or company, `Self` for a member; a member without own hours follows the
  company), days off (own, or company closed days for company admins; up to 30 days per entry, not in the past) and
  duty status (individual or per member). Every edit needs If-Match; adding days off needs an Idempotency-Key.
- New table `prv.DaysOff` (migrations 007, 008), one row per date. Removing a day off **hides** it (`IsActive = 0`)
  and adding it again re-uses the row. This replaces the API design's "row deleted" wording, following D-048.
- Admin price-range changes now use real provider rates: the preview names the providers whose rates fall outside the
  new range; saving requires the previewed count (PREVIEW_OUTDATED if it changed) and marks those rates OutOfRange until
  the provider fixes them. New services or areas must be inside the range / enabled; an area the admin later switched off
  may be kept.
- Deferred: public provider preview (step 3.6, with search); `overlappingBookingCount` is always 0 until bookings exist
  (Phase 4).

### D-051 | 2026-12-01 | ACCEPTED — Code and names written in an ordinary, hand-written style (owner)
- Owner's rule: code, database column names, backend and frontend structure and design must look like careful
  hand-written work, so the owner can follow, debug and change it later.
- Names in code match the database: entity properties use the column names (`CreatedAt`, `ApprovedAt`, `JoinedAt`…);
  the old automatic rule that dropped a `Utc` ending from property names is removed. In C# these values are always UTC;
  the database stores Nepal time (D-048) and the conversion happens in one place (`AppDbContext.ConfigureConventions`).
  API field names stay as approved (`createdAtUtc`…), because the API sends UTC.
- Five columns renamed to plainer names (migration 009): `StartTime`/`EndTime` (weekly hours), `OffDate` (days off),
  `ConfirmedOver18` (terms), `IdChangePendingReview` (worker profiles).
- Code layout follows `Documentation/02_Architecture/CODING_GUIDE.md`: one class per file, ordinary services named
  for what they do (no split `partial` classes), contracts and validators in `Contracts/` and `Validators/`
  subfolders with namespaces that follow folders, no document codes in code comments, tests written as clear
  arrange / act / assert steps. No behaviour, route, error code or JSON name changed.

### D-052 | 2026-12-01 | ACCEPTED — Companies: details, team and invitations (step 3.5)
- Endpoints: `GET/PUT /company/profile`, `GET /company/members`, `POST /company/members/{id}/deactivate`,
  `POST /company/invitations`, `POST /company/invitations/{id}/revoke`, `GET /company/invitations/{token}` (open to
  anyone with the link, 30 per minute per IP), `POST /company/invitations/{token}/accept`,
  `POST /me/company-invitations/{id}/accept`; `GET /provider-applications/me` now fills `pendingInvitation`.
- New table `prv.CompanyInvitations` (migration 010): only a SHA-256 of the link token is stored; at most one pending
  invitation per company and phone (filtered unique index); an invitation past its expiry is shown and stored as
  `Expired` when next read.
- Company edits: contact details, address, trade name and logo save at once (audited); a different legal name,
  registration number or PAN/VAT answers 409 `REVIEW_REQUIRED` and saves nothing.
- Joining: the invitee's phone must match; not an individual worker or member of another company
  (`PROVIDER_IDENTITY_CONFLICT`); creates the membership (off duty, not assignable), the `CompanyMember` role and a
  draft `Member` ID check. A person whose ID is already verified becomes assignable at once and gets no new check.
- Removing a member: never the owner or oneself; the company role is taken away and every session using it is signed
  out (refresh tokens stop working), so access ends at once. The reason goes to the audit log.
- Isolation: another company's member or invitation answers 404 and writes `company.cross-company-denied` to the
  audit log. Invite refusals use one generic `INVITEE_NOT_ELIGIBLE`, never naming another company.
- SMS is sent directly through the SMS sender for now (no outbox yet). The link is
  `Companies:InvitationLinkBaseUrl` + `/invite/{token}` (falls back to the API address while no web app exists).
- Deferred to Phase 4 (bookings): `forBookingId` eligibility (404 for now), `MEMBER_HAS_ACTIVE_JOBS`, job counts and
  ratings in the team list (0 / null). Deferred to the notification module: telling admins someone joined and
  telling a removed member.
- Tidy-up in passing: one shared `InputText.TrimOrNull` and one `BeginTransactionIfNoneAsync` (the parallel tidy had
  left two copies of each); role grant/revoke moved to `UserRoleWriter`; badge and logo lookups shared.

### D-053 | 2026-12-01 | ACCEPTED — Provider search and public pages (step 3.6)
- Endpoints (no sign-in): `GET /providers/search`, `GET /providers/{id}`, `GET /providers/{id}/availability`,
  `GET /catalog/services/{id}/slots`, `GET /geo/areas`; signed-in provider: `GET /provider/public-preview`.
  Search, slots and free times are limited to 60 requests a minute per IP address.
- Who is listed: approved provider, owner's account active, the service offered with an active in-range rate, the
  ward covered and enabled, the time inside weekly hours and not a day off; individuals on duty and not waiting for an
  ID change; companies need at least one member on duty, assignable, ID checked, account active, free at that time
  (own hours, or the company's when the member has none; no member day off; no company closed day).
- Times start on the hour or half hour, Kathmandu time; slot length = the service's usual duration, longer for
  per-hour jobs. Customers can pick today and the next 13 days.
- Order: recommended = soonest free time → rating (only with 3+ reviews) → completed jobs; one of the top 5 places
  goes to a new provider when none is there (the cursor keeps a seed so pages agree). Also `rating` and `price`.
  The badge filter needs all chosen labels; a skill label counts only for the service's category.
- The bookability check moved into `ProviderBookability`, shared by the provider's own profile and the public profile;
  companies now also show `NoAssignableMembers` when no member can take jobs.
- Settings in a new "Discovery" section (review threshold 3, one new provider in the top 5, 14 days ahead, 12 hours
  maximum per-hour job, response windows 30 / 240 minutes) — the approved design keeps these in `ops.SystemSettings`,
  which does not exist yet.
- Not yet (see KI-015): booking clashes (Phase 4), public reviews (reviews module), search/profile view events
  (`ops.ProductEvents`).

### D-054 | 2026-12-02 | ACCEPTED — Phase 3 complete
- All Phase 3 steps (3.1–3.6) are done and every exit rule is met (ROADMAP), including a rebuild of a throwaway
  database from zero, approved by the owner and deleted afterwards.
- Carried into later phases: KI-009 ward list, KI-011 catalog content, KI-012 storage and virus scanner, KI-013 legal
  texts, KI-014 invitation link and booking parts, KI-015 search parts waiting for bookings, reviews and events.
- Next: Phase 4 (booking and quotation engine), started only on the owner's go-ahead.

### D-055 | 2026-12-07 | ACCEPTED — Phase 4 step plan
- Phase 4 is built in six tested steps:
  - 4.1 customer account and booking groundwork: finishing a new account (name + terms), profile, saved addresses,
    reason lists. Needed first: until now a new customer could never become Active, and bookings need an address.
  - 4.2 fixed-price bookings: price preview, sending a request, accept / reject, the response timer, booking lists and
    detail for customer, provider and company, status history.
  - 4.3 assignment and clashes: company assign / reassign, the unassigned-at-slot-start rule, no double booking for
    individuals and members (database rules + a concurrent-accept test), booked times taken out of search (KI-015).
  - 4.4 doing the job: start travel, arrival code, start work, work photos, completion code or in-app confirmation.
  - 4.5 quotations: job requests, quotes with items and versions, inspection offers, approval, expiry, extra work.
    What happens when a customer rejects a quote after an inspection waits for the owner (OD-06b).
  - 4.6 cancellation (reasons, visit fee rule), problem reports into `Disputed`, then the Phase 4 exit check.
- Booking actions write their events to `com.OutboxMessages` in the same transaction; sending them (push, SMS,
  SignalR) is Phase 8. Timers (response window, assignment reminder) run as a background job in the API.
- Settings stay in configuration (as D-053) until `ops.SystemSettings` is built with the admin pages.

### D-056 | 2026-12-07 | ACCEPTED — Customer account, addresses and reason lists (step 4.1)
- New endpoints: `GET/PUT /me/profile` (any signed-in user), `POST /me/terms-acceptances`, and
  `GET/POST /me/addresses`, `GET/PUT/DELETE /me/addresses/{id}` (customer role).
- A new account becomes Active once it has a name, the current Terms and Privacy versions are accepted and the age is
  confirmed — in either order. `GET /auth/me` now returns `terms.requiredVersions`, and `acceptanceRequired` is true
  until the current versions are accepted. Versions come from the "Terms" settings (`draft-1` until the owner's legal
  texts, KI-013).
- Migration 011: `cus.CustomerProfiles` (new sign-ups get one; existing customers were given one by the migration),
  `cus.Addresses` (one default per customer, pin both-or-neither, deleting hides the row), `ops.ReasonCodes` with the
  six lists from the design system (35 reasons, English only, "other" always needs text). The foreign keys that were
  waiting for this table were added: `ops.AuditLogs.ReasonCodeId` (changed from smallint to int to match) and
  `prv.ProviderApplications.DecisionReasonCodeId`.
- Small tidy: the terms versions moved to `Application/Identity/TermsOptions`; "find a file that passed the virus
  scan" moved to `Application/Files/FileQueries`; one shared `TERMS_VERSION_OUTDATED` error.
- Not built in this step (not needed for bookings): account deletion, notification settings, push device tokens.

### D-057 | 2026-12-09 | ACCEPTED — Fixed-price bookings (step 4.2)
- New endpoints: `POST /bookings/price-preview`, `POST /bookings` (201; 10 per hour per customer), `GET /bookings`
  (`group=upcoming|past|cancelled`), `GET /bookings/{id}`, `GET /bookings/{id}/timeline`, `POST /bookings/{id}/accept`,
  `POST /bookings/{id}/reject`, `GET /provider/jobs` (`view=inbox|today|upcoming|past`), `GET /provider/jobs/{id}`,
  `GET /company/jobs` (`view=new|needs-action|active|past`).
- Migration 012: `bkg.Bookings`, `bkg.BookingStatusHistory` (append-only), `bkg.BookingFiles`, `com.OutboxMessages`,
  booking numbers `WM-10001`, `WM-10002`, ... from a database sequence.
- New reason list `system-cancel` (`provider-no-response`, `company-unassigned-at-slot-start`): reasons the system
  records itself, never offered as a choice. Needed because every cancelled booking must have a reason.
- Rules:
  - Requests and answers for the same provider take turns (a database lock per provider), so two can't both take one
    time.
  - An individual worker can't hold two overlapping requests or jobs (`SLOT_TAKEN`).
  - A company can take a job when it has more free members at that time than accepted jobs still waiting for a member
    (checked when the request is sent and again on accept; `COMPANY_NO_AVAILABLE_MEMBER`). Requests not yet accepted
    don't count.
  - The provider has 30 minutes to answer a same-day request and 4 hours otherwise, but never past the start time.
    A background job (every 60 seconds) cancels unanswered requests (`ActorRole` System). Late accepts get
    `RESPONSE_WINDOW_EXPIRED`.
  - Company accept → `Assigned`, a member to be picked 120 minutes before the start; individual accept → `Accepted`.
  - The price, visit fee, commission and address are copied into the booking when it is made. With no commission rule
    the commission is 0.
- What each side sees: phones only from acceptance until the work is submitted; the street and pin only after
  acceptance; customers' first names only; commission never to company members.
- `allowedActions` only offers buttons whose endpoints exist, so customers get none until cancelling and the payment
  method change are built.
- Small differences from the API file: a company that is open but has no free member answers
  `COMPANY_NO_AVAILABLE_MEMBER` (not `PROVIDER_UNAVAILABLE`); a time that is off the half-hour grid, in the past or the
  wrong length is a 422 on `slotStartUtc` / `slotEndUtc`; a quantity sent for a fixed-price service is 422 `NOT_ALLOWED`.
- Type names: `BookingPricePreview` and `BookingPreviewRequest`, because the catalog already has `PricePreview`
  types (Swagger needs unique names).
- Left for later steps and modules: KI-017.

### D-058 | 2026-12-09 | ACCEPTED — Assigning jobs and stopping double bookings (step 4.3)
- New table `bkg.BookingAssignments` (migration 013): who does each job and when. An individual's job gets its row
  when accepted; a company job gets one when the admin picks a member. Rows are never deleted: a reassigned row is
  kept with `IsActive = 0`, `EndedAt` and `EndReason = Reassigned`.
- The database is the last guard against double booking: three filtered unique indexes allow only one current
  assignment per booking, one job per start time for an individual worker and one per start time for a member.
  Jobs that overlap but start at different times are refused by the application, which works under the provider's
  lock (`sp_getapplock`).
- One class decides availability for search, booking, accept and assign (`ProviderCalendar`). It now loads the
  provider's booked times (requests waiting for an answer, accepted jobs and the member doing each one):
  - an individual is not free while a request or job overlaps;
  - a company has room when its free members (working then, no day off, no other job then) outnumber its accepted jobs
    still waiting for a member. Requests not yet accepted don't use up a member.
  - So booked times now leave search, bookable times and free times (KI-015).
- `POST /bookings/{id}/assign` and `/reassign` (company admin, idempotency key). Assigning moves the job from
  `Assigned` to `Accepted`; allowed until the start time, also after the "assign by" time (`assignmentOverdue: true`).
  Reassigning keeps the status and works until the member starts travelling. Errors as in the API file:
  `ALREADY_ASSIGNED`, `MEMBER_NOT_ELIGIBLE` with `reason` (`ID_NOT_APPROVED`, `DEACTIVATED`, `OFF_DUTY`, `DAY_OFF`,
  `OUTSIDE_HOURS`), `SLOT_TAKEN` for a member with another job then, 404 for someone outside the company,
  422 `SAME_MEMBER` on `memberUserId` when reassigning to the same person.
- Timers (same background job, every 60 seconds): once the "assign by" time passes, one reminder per job is queued in
  the outbox (`booking.assignment-overdue`); at the start time a company job with no member is cancelled — the company
  counts as the side that cancelled (`CancelledByRole` Provider, policy `company-unassigned-at-slot-start`, no fee),
  history action `cancel-unassigned` by System.
- Members see the jobs assigned to them in `/provider/jobs` (today / upcoming / past), the job detail (no commission)
  and the timeline; a job moved to someone else disappears for the first member (404). The member's first name shows
  in the customer's and company's views, and the member's phone in the customer's contact details while the job is
  under way.
- Concurrent accept: the test set-up shares one database transaction, so two truly parallel requests can't be run
  in tests. The test instead proves the database refuses a second job for the same worker at the same start time,
  which is what two racing accepts would hit after the lock.

### D-059 | 2026-12-09 | ACCEPTED — Doing the job: travel, codes, work and completion (step 4.4)
- New table `bkg.BookingOtps` (migration 014). Each code is 6 digits, tied to one booking and one purpose (arrival or
  completion), lasts 300 seconds and allows 5 wrong tries (the same `Otp` settings as sign-in codes).
- How codes are kept: an AES-GCM encrypted copy, so the customer's app can show the code again, and an HMAC, to check
  what the worker types. Both keys are made from the existing server secret `Otp:HashKey`, one key per use, so no new
  secret is needed. Codes are never logged and never shown to the provider side; code answers are sent with
  `Cache-Control: no-store`.
- Endpoints (all for fixed-price jobs; inspection and quote jobs come with step 4.5):
  - `start-travel` (Accepted → WorkerEnRoute; issues the arrival code).
  - `verify-arrival` (code → Arrived).
  - `start-work` (Arrived → InProgress). Refused for a "starting from" service until on-site quotes exist; this uses
    the service's current price basis because bookings don't store it.
  - `submit-work` (InProgress → WorkSubmitted): up to 10 work photos (kept as evidence) and/or notes. Issues the
    completion code.
  - `verify-completion` (completion code → Completed, method CustomerCodeViaProvider).
  - `confirm-completion` (customer in the app → Completed, method CustomerApp; the live code stops working).
  - `GET /bookings/{id}/otp/{purpose}` and `POST …/regenerate` for the customer.
- Who may act: the individual worker, or in a company the member (or admin) on the current assignment. In a company:
  - an admin who isn't assigned gets 403, or 409 `MEMBER_NOT_ASSIGNED` when nobody is assigned yet;
  - a member who never had the job gets 404, and a member who had it before gets 403.
- Wrong codes are counted straight away, outside the booking's transaction, so the count stays even though the request
  fails. The 5th wrong try locks the code: `OTP_ATTEMPTS_EXCEEDED`, even for the right code, until the customer gets a
  new one. A code is used up in the same transaction as the status change, so two requests can't both use it.
- Completing a job: `CompletedAt`, `CompletionMethod`, `FinalAmount` = the estimated total, the assignment ends with
  `EndReason = Completed`, and the provider's `CompletedJobCount` goes up by 1.
- Code checks and new codes are limited to 30 per hour per user (`RateLimits.BookingCodeChecks`).
- Differences from the API file:
  - Work notes are kept in the status history note, which holds 500 characters, so notes are limited to 500 (not
    1000).
  - The "need evidence" error is `EVIDENCE_REQUIRED` on `notes`.
  - `cashAmountConfirmed` must be left out until cash recording exists (payments) — 422 `NOT_ALLOWED`.

### D-060 | 2026-12-09 | ACCEPTED (owner) — Rejected quotes and provider cancellation penalties (OD-06b)
- **A customer rejects the main price (after an inspection, or an on-site quote for a "starting from" service).**
  When rejecting, the customer chooses:
  - **"End the job"** → the booking is `Cancelled`, counted as the customer's choice (not against the provider). The
    inspection fee is due for an inspection booking; for an on-site quote the service's visit fee is due. Fee amounts
    stay open under OD-04b; until payments exist the fee is only recorded on the booking.
  - **"Ask for a better price"** → the booking goes back to where it was before the price: `Inspection` (inspection
    booking) or `Arrived` (on-site quote). The provider must send a new price within 24 hours or withdraw.
- The booking is `Cancelled`, with the fee due as above and not counted against the provider, when:
  - the provider withdraws;
  - no new price arrives within 24 hours (a timer);
  - the customer rejects a third price.
- The customer can still end the job at any point before work starts, with the same fee.
- Rejecting an **extra-work** price is unchanged (S-1): the booking stays `InProgress` and the provider finishes only
  the original work.
- **Provider cancellation penalties:** no automatic penalties in the pilot. Every provider cancellation is recorded
  with its reason, time and how close to the start it was, and goes on the admin review list. An admin may take no
  action, warn, or suspend for a time. Automatic thresholds may be added later from real data (new decision then).
- Settings (24 hours, 3 prices) are configuration values until `ops.SystemSettings` exists.
- Why: lets the customer and provider agree a price without the booking hanging open, keeps fees fair for an
  inspection the provider already did, and avoids automatic punishment before there is real data.

### D-061 | 2026-12-09 | ACCEPTED — Step 4.5 split in two; part 1 = asking for quotes and choosing one
- Step 4.5 (quotations) is too big for one checked step, so it is split:
  - **4.5a (done):** a customer asks for prices; up to 5 providers are invited; each answers once (a price, an
    inspection offer or "not interested"); prices are changed only by sending a new version; the customer compares
    and chooses one, which makes a booking request at the provider's proposed time; the provider accepts or declines
    as usual; if that booking falls through before acceptance the customer gets the request back.
  - **4.5b (next):** prices on a booking — after an inspection, on site for "starting from" services and extra work —
    with approve / reject (D-060) / withdraw, the 24-hour new-price timer and extra-work flags.
- New tables (migration 015): `bkg.JobRequests`, `bkg.JobRequestRecipients`, `bkg.InspectionOffers`, `bkg.Quotes`,
  `bkg.QuoteVersions` and `bkg.QuoteItems`, plus links from `bkg.Bookings` and `bkg.BookingFiles`. A database trigger
  refuses any change to a sent price (amounts, lines, validity, terms, proposed time); only its status and the
  customer's decision can change. Line amounts are worked out by the database.
- Who is invited: the same rules as search (approved, account active, offers the service in the ward, rate not out of
  range, individuals on duty), except that no fixed rate is needed because the price comes from the quote. Best
  rated, then most completed jobs, first. Zero invitations is allowed (the app shows an empty state).
- The customer's preferred dates are required (the API file had them optional), because a quote's proposed time must
  fall inside them.
- Accepting a booking chosen from quotes: a price → `QuotationApproved` and the chosen version becomes `Approved`;
  an inspection visit → `Accepted`. For a company these have no team member yet; the admin assigns one as for
  fixed-price jobs (the status stays the same), the "assign by" reminder and the cancel-at-start timer cover them
  too, and they show in the company's "needs action" list.
- After a quoted job's arrival the worker can start work straight away (the price is already approved). Inspection
  bookings stop at `Arrived` until step 4.5b adds the inspection steps.
- When a chosen booking is declined or not answered in time, the request reopens (if not expired); the other
  providers' prices and offers can be chosen again (expired ones become `Expired`). A provider who already had a
  booking from the request doesn't come back.
- Differences from the API file:
  - Open requests appear in the provider inbox (and the company "new" list) as a separate `jobRequests` list on the
    first page, not mixed into the booking items.
  - A provider's decline note is not stored (the table has no column for it); the reason is.
  - Who decided a quote is always shown as `Customer` (only customers decide).
- Settings (`Quotes` section): request open 7 days, 5 invitations, price valid 7 days by default and 30 at most,
  50 lines, 5 photos.
- Why: lets the owner check the request-and-choose flow on its own before the harder on-booking price changes.

### D-062 | 2026-12-10 | ACCEPTED — Step 4.5b: prices on a booking
- Built per the API file and D-060: the inspection step (`start-inspection`), prices on a booking
  (`POST /bookings/{id}/quotes` with purpose `AfterInspection`, `Initial` = on-site price for a "starting from"
  service, or `ExtraWork`), new versions of those prices, the customer's approve / turn down, the provider taking a
  price back, `GET /bookings/{id}/quotes`, and extra-work flags from company members.
- New table `bkg.ExtraWorkFlags` and column `bkg.Bookings.NewPriceDueAt` (migration 016). Three new system cancel
  reasons: `customer-ended-after-price`, `no-new-price`, `third-price-rejected`.
- The on-site price is sent as `Initial` (as the API file says) but stored and shown as `OnSite`, so it can't be
  mixed up with a first quote on a request.
- Turning down a price: the customer's reason is **optional** while the `quote-reject` list is empty (KI-016); a
  reason sent must come from that list. For the main price the customer must choose `end` or `ask-new-price`.
  `end` → `Cancelled` as the customer's choice with the inspection fee (inspection job) or visit fee (on-site job)
  recorded as the fee; `ask-new-price` → back to `Inspection` (or `Arrived` for on site) with 24 hours for a new
  price; the third turned-down price ends the job. A changed price on a job whose price was already approved, when
  turned down, leaves the approved price in force (the API file does not cover this case).
- No new price within 24 hours → the job is cancelled on the **provider's** side, no fee for the customer.
- Taking a price back: after-inspection price → back to `Inspection` with 24 hours for a new one; any other main price
  (a changed quoted price, an on-site price) → cancelled by the provider, fee 0, reason from the provider-cancel list
  required. Extra work or a request-stage price is just withdrawn.
- Approving a changed price marks the one approved before as `Superseded` (it never changes otherwise). Approved extra
  work adds to the booking's estimated total; a changed extra-work price replaces the earlier one in the total.
- `submit-work` answers 409 `EXTRA_WORK_QUOTE_PENDING` while an extra-work price waits for the customer. A flag alone
  holds nothing back. Jobs with an open flag show in the company's "needs action" list as `extra-work-flagged`.
- Found while testing: a job cancelled after acceptance kept the worker's time slot held. Every cancellation after
  acceptance (these new ones and the timers) now ends the job's assignment, so the time is free again.
- Booking messages for actions that can repeat on one booking (sending, changing, approving, turning down a price)
  now carry the quote and version in their key, so a second one is not taken for a duplicate.
- Settings added to `Quotes`: new price due within 24 hours, job ends at the 3rd turned-down price.
- Why: completes quotation jobs end to end — inspection, on-site pricing and extra work — as agreed in D-060.

### D-063 | 2026-12-11 | ACCEPTED — Step 4.6 split in two; part 1 = cancellation
- Step 4.6 is split like 4.5 (D-061):
  - **4.6a (done):** `GET /bookings/{id}/cancel-preview` and `POST /bookings/{id}/cancel` for the customer and the
    provider side, and the `cancel` button in `allowedActions`.
  - **4.6b (next):** problem reports into `Disputed` (`POST /bookings/{id}/report-problem`), which needs the support
    case tables (`trs.Cases`, `trs.CaseMessages`), then the Phase 4 exit check.
- Who can cancel: the customer and the provider side (individual worker, company admin — also while the provider is
  suspended), from `Requested` up to `QuotationApproved` (never once work has started; report a problem instead).
  Company members get 403 and ask their admin.
- Customer fee: free until the worker sets off; after that the booking's visit fee, or the inspection fee for an
  inspection visit. The customer sends the fee shown in the preview; if it has changed (the worker set off in
  between) the answer is 409 `CANCELLATION_FEE_CHANGED` with the new preview.
- Provider side: no fee; reason from `provider-cancel` (company admins may also use `company-member-unavailable`,
  which is still empty — KI-016); `CancelledByRole` = `Provider` (the history row says `CompanyAdmin` when the admin
  did it). The preview says the cancellation is recorded and reviewed (D-060).
- Every cancel ends the job's assignment (the time is free again), ends live arrival / completion codes, takes back
  prices still waiting for the customer (`Withdrawn`), and reopens the request for a booking chosen from quotes that
  was still `Requested`.
- Not built yet (no payments module): the fee is only recorded (`feeStatus` `Unpaid`); taking payment, the `pay`
  button and `UNPAID_FEE_BLOCKS_BOOKING` come with payments. Chat read-only after cancel comes with chat.
- Existing tests now expect `cancel` in `allowedActions` where a booking can be cancelled.
- Why: cancellation is self-contained and needed by every booking type; disputes need a new module's tables.

### D-064 | 2026-12-13 | ACCEPTED — Step 4.6b: problem reports open a dispute case
- New endpoint `POST /bookings/{id}/report-problem` and the `report-problem` button in `allowedActions`.
- Who and when: the customer instead of confirming handed-in work (`WorkSubmitted`); the customer or the provider side
  (individual worker, company admin) up to 7 days after `CompletedAt`. Company members get 403 and tell their admin.
  Provider at `WorkSubmitted` → 403; after 7 days → 422 `DISPUTE_WINDOW_CLOSED`; other statuses → 409.
- Effects, in one transaction: booking → `Disputed`, `HasOpenDispute = 1` (holds payout/refund once payments exist),
  live completion code ended, a `trs.Cases` row (`Dispute`, `Open`, number `CS-1001` upwards from the sequence
  `trs.CaseNumberSeq`), the description and each photo as `trs.CaseMessages` rows (`Parties`, append-only trigger),
  a status-history row (`report-problem`, the category as reason) and an outbox row `booking.disputed`.
- The case is "against" the other side: the provider's owner (individual worker or company owner) when the customer
  reports, the customer when the provider reports.
- Due dates (D-023 support 9:00–18:00 Kathmandu every day): first answer 4 support hours after the report; settled
  within 3 support days = 27 support hours. Support works every day, so "working days" are support days.
- Photos: up to 5, uploaded with purpose `CaseEvidence`; a photo can be on only one case.
- At `WorkSubmitted` the worker's assignment stays current; the outcome (admin module) finishes or ends it.
- Only `trs.Cases` and `trs.CaseMessages` are built now (migration 017). Reading cases (`GET /cases`, case detail),
  `POST /cases` for complaints / no-shows / support contacts, recommendations and resolutions come with the support
  and admin work (Phase 10). The C# class for `trs.Cases` is `SupportCase` because `Case` is a reserved word in
  other .NET languages (analyzer rule CA1716).
- Why: completes the booking state machine's dispute entry so Phase 4 can be closed.

### D-065 | 2026-12-13 | ACCEPTED — Development database on this PC is a local SQL Server 2022 Express (adds to D-030)
- The project moved to a new PC. The owner restored `WorkerMarketplace_Dev` into the local instance
  `localhost\SQLEXPRESS` (SQL Server 2022 Express, database compatibility level 130 kept from the backup).
- The connection uses Windows sign-in (`Integrated Security=True`), so there is no password; it is still kept in
  `dotnet user-secrets`, not in Git. New random signing keys were generated for this PC (old sign-in tokens from
  the other PC no longer work, which is fine for development).
- The shared UAT server 192.168.9.85 (D-030, KI-006) is no longer used from this PC.

### D-066 | 2026-12-15 | ACCEPTED — Phase 4 complete
- All Phase 4 steps (4.1–4.6b) are done and every exit rule is met (ROADMAP), including a rebuild of a throwaway local
  database from zero, two ways, deleted afterwards.
- "Concurrent accept can't double-assign" rests on the provider calendar lock and the database's unique rules, each
  tested; a test that sends two accepts at the very same moment is not possible in the current test set-up (one
  database connection per test) and is planned for the QA phase (KI-023).
- Carried into later phases: KI-009, KI-011…KI-020, KI-022, KI-023.
- Next: Phase 5 (customer web application), started only on the owner's go-ahead.

### D-067 | 2026-12-15 | ACCEPTED (D-068) — Phase 5 (customer web) step plan and frontend tools
**Where the code goes.** One web app in `Frontend/web` (React + Vite + TypeScript, as agreed in the baseline).
Customer screens now; provider and company screens join the same app in Phase 6, because one person can switch
between customer and provider mode (screen A-04). The admin portal stays a separate app later. Design tokens live in
`Frontend/web/src/styles/tokens.css` (CSS custom properties, as the design system says) so the mobile app can copy
the same names in Phase 7.

**Frontend tools to approve** (none are decided yet; all free and widely used):
| Need | Proposal | Why |
|---|---|---|
| Node.js on this PC | Node 22 LTS (this PC has 18, which is out of support and too old for current Vite) | Owner installs it, like the .NET SDK |
| Pages and links | React Router | Standard router for React |
| Data from the API | TanStack Query | Caching, retries, and ready-made loading / error states every screen needs |
| Forms | React Hook Form | Field checks and error messages without much code |
| English / Nepali | i18next + react-i18next | Translation files per screen, as the design system requires |
| Nepali (BS) dates | A small BS↔AD converter package, chosen in step 5.1 after a licence check | Nepali mode shows BS dates with AD |
| API types | openapi-typescript (types generated from the backend's Swagger) | Web types can't drift from the API |
| Styling | Plain CSS modules + the design tokens; no UI kit | Matches the approved visual design; nothing to fight |
| Tests | Vitest + React Testing Library (screens); Playwright (end-to-end booking in a real browser) | The exit rule asks for an end-to-end web booking |

**Sign-in on the web** uses what the backend already does: the access token is kept in memory only, and the refresh
token is an HttpOnly cookie. In development Vite forwards `/api` to the local API, so no CORS set-up is needed.

**Sample data for development.** The catalog is inactive and the ward list is empty (KI-009, KI-011), so nothing can
be booked by hand. Step 5.1 adds a `seed-dev-data` command (like `create-first-admin`) that fills the dev database with
clearly fake areas, services and providers. It refuses to run outside Development and is never used for launch data.

**Steps**
- 5.1 Foundation: Node 22, the Vite app, routing, layout (bottom nav on phones, top nav on wide screens), tokens,
  English/Nepali switch, API client with sign-in refresh, generated API types, test set-up, dev sample data.
- 5.2 Sign-in and account: A-01 phone, A-02 code, A-03 finish profile, A-04 role switch, A-06 restricted notice,
  C-01 welcome/language, C-12 profile, C-11 addresses, C-28 account hub (devices signed in).
- 5.3 Finding a service: C-02 home, C-03 services in a category, C-04 service detail, C-06 provider results,
  C-07 provider profile (reviews shown from step 5.6).
- 5.4 Fixed-price booking: C-05 booking details, C-08 review and confirm, C-25 my bookings, C-15 booking detail and
  timeline (arrival code), C-22 cancel, C-18 confirm completion or report a problem.
- 5.5 Quotes: C-09 ask for quotes, C-10 request status, C-16 compare, C-17 approve or turn down a price.
- 5.6 Reviews (backend + web): write a review, a provider's reviews, my reviews (C-21, C-30, reviews on C-07).
- 5.7 Complaints (backend + web): raise a complaint, my cases, case detail with messages (C-23, C-24).
- 5.8 Exit check: Playwright end-to-end booking, phone / tablet / desktop checks, loading / empty / error / offline
  states on every screen, permission checks.

**Not in Phase 5** (their backend comes later; the web shows nothing for them until then): chat and the messages list
(C-26, C-29) and notifications (C-13, C-27) — Phase 8; payment and receipt (C-19, C-20) — Phase 9; account deletion
(C-14) — Phase 10, with the data-retention decision (OD-09).

### D-068 | 2026-12-15 | ACCEPTED — Owner handed the Phase 5 approval to Claude
- The owner was at the office and asked Claude to check the D-067 plan itself and go ahead. Claude reviewed it again
  and accepted it as written: it stays inside the approved stack (React + Vite + TypeScript) and adds only small,
  free, widely used libraries.
- Node 22 LTS: the normal installer needs a Windows admin prompt that nobody could answer, so the official portable
  zip (v22.24.0, checked against the nodejs.org SHA-256 list) is unpacked in `C:\Users\ACER\tools\node22`. Commands
  add it to `PATH` for the session. Installing it properly later changes nothing in the project.
- The owner should still look over D-067 when back; any change becomes a new decision.

### D-069 | 2026-12-15 | ACCEPTED — Nepali date library chosen; step 5.3 includes choosing place and time
- **Nepali (BS) dates:** `nepali-date-converter` 3.4.2 (MIT licence, no dependencies of its own, updated 2026-10).
  It turns AD dates into Bikram Sambat for Nepali mode (D-024), e.g. 15 Dec 2026 → २९ मंसिर २०८३. It is chosen in
  step 5.3, not 5.4 as KI-024 said, because the day picker and provider free times already show dates here. Other
  candidates: `bikram-sambat` (Apache-2.0, one extra dependency), `nepali-datetime` (GPL-3.0, not suitable for a
  closed app).
- **Step 5.3 scope:** the provider results (C-06) need a place, a time and, for per-hour or per-unit services, how
  many. So 5.3 also builds the first part of C-05: where (saved address, or area for visitors), day and time (14
  days, slots marked when nobody is free) and quantity. The problem description, photos, choosing a provider and
  confirming (C-05 rest, C-08) stay in 5.4. Nothing is sent to the server before confirming; the choices live in the
  browser tab only.
- **Bundle size:** the booking and provider pages load on demand, so the first download stays under Vite's 500 kB
  warning line (main file 492 kB, 152 kB compressed).

### D-070 | 2026-12-15 | ACCEPTED — Step 5.4 details: file split, short problem report, sample-worker role
- **Build:** libraries (React, router, query, i18next) go into their own `vendor` file, so the app file stays small
  (48.6 kB) and browsers keep the libraries between releases. The Nepali date converter is left out of it and still
  loads only with the booking pages. This replaces the "main file under 500 kB" note in D-069; no new tool.
- **Report a problem in 5.4:** C-18 links to "Report a problem", so 5.4 has a short page that calls the existing
  `report-problem` endpoint (category, what happened, photos → case number). The categories come from the seeded
  "problem-report" list, copied in the web app because no endpoint lists them (KI-025). Reading and following cases
  (My cases, messages) stays in step 5.7.
- **Sample data:** sample workers had no provider role, so they could not act on bookings in a dev check. The
  development-only `seed-dev-data` now gives them the individual-worker role, and gives it to existing sample data.
  Development only; no migration.

### D-071 | 2026-12-16 | ACCEPTED — Step 5.5 details: where quotes start, one budget figure, where quotes are read
- **Service choice:** the quote form opens from a service page ("Get quotes"), so the service is fixed by where the
  customer came from; C-09 has no separate service search. Searching stays on the home page (5.3).
- **Budget:** the form asks for one optional "budget up to" figure and sends it as `budgetMax`; the API's lower
  figure is not asked.
- **Reading a quote:** quote rows on C-10 are not separate pages; the full quote and its versions open on the compare
  page (C-16) and on the booking's price page (C-17). Same information, fewer pages.
- **Turning down a price:** no reason picker yet, because the quote reject reason list is empty (KI-016); the note box
  is optional. The result message from the server is shown as it comes (English).
- **Prices on a booking** have their own page (`/bookings/:id/quotes`) reached from the booking detail.
- No new tools or libraries.

### D-072 | 2026-12-16 | ACCEPTED — Step 5.6 details: reviews backend and web
- **Customer side only now:** writing a review, my reviews, reviews waiting, and a provider's public reviews. The
  provider's own review list and public reply (`GET /provider/reviews`, `POST /provider/reviews/{id}/reply`, P-19,
  P-24) come with the provider web (Phase 6); hiding and showing reviews with the admin tools. The reply table exists
  already so the customer pages show replies when they come.
- **Never changed:** reviews and replies are append-only tables; only the three "hidden" columns can change, so they
  have no "updated at" columns (same rule as other append-only tables).
- **Rating:** worked out again from all visible reviews whenever a review is added (two decimals). The public review
  summary follows the search and profile rule: no average while the provider has fewer than 3 reviews (D-022).
- **Window:** 14 days after completion is a code constant (like the 7-day problem window), not a database setting.
- **Booking detail and list:** `reviewDueAtUtc`, `reviewed` and a `review` action on the detail; the list's
  `actionNeeded` is now "review-available" for such jobs.
- **Tests on a used dev database:** tests must look only at the rows they make. Three quote-request tests counted
  whole tables and broke after real browser checks; they were fixed, not the data.
- **Tooling on this PC:** Python is not installed, so the append-only trigger step
  (`Database/Tools/add_append_only_triggers.py`) was done by a Node copy of the same steps; the result is the same
  frozen SQL, checked by the existing trigger test. No new project tool.

### D-073 | 2026-12-16 | ACCEPTED — Step 5.7 details: cases for the people involved
- **Who raises now:** customers. Providers and company admins raise cases with the provider web (Phase 6); company
  admins seeing all cases about their company's jobs comes then too. Already now the other side of a booking case
  (the provider's owner) can list it as "about me", read it and reply.
- **Due dates:** complaints, no-shows and support contacts use the same support-hour targets as disputes (first
  answer within 4 support hours, settled within 3 support days, D-023).
- **No-show:** 30 minutes after the booked time is a code constant (like the 7-day and 14-day windows), not a setting.
  The booking does not change; support decides.
- **Photos on a case:** the case answer carries short-lived signed links for the photos the reader may see, so the
  general file access rule (uploader only) is not widened.
- **Steps on a case:** worked out from the case row (opened, first answer, information asked, settled). A full status
  history and the outcome card come with the support tools (Phase 10).
- **Extra endpoint:** `GET /cases/categories` lists the problem and support topics (KI-025). The app shows its own
  words for known codes because the server has no Nepali labels yet (KI-016).

### D-074 | 2026-12-17 | ACCEPTED — Short grace period when renewing a sign-in
- **Problem (found by the step 5.8 browser checks):** refresh tokens change on every use and using an old one ends
  the whole session (D-041). When a page reloads or closes while the renewal is on its way, the server has already
  replaced the token but the browser never gets the new one. On the next visit the browser sends the old token, which
  looks stolen, and the customer is signed out. Two tabs renewing at the same moment hit the same thing.
- **Change:** a token that was replaced less than 30 seconds ago can be swapped once more for new tokens; the session
  goes on. After 30 seconds, using it again still ends the whole session, as before. Setting
  `Auth:RefreshReuseGraceSeconds` (0–60, 0 turns it off). Common practice in sign-in services ("reuse interval").
- **What it costs:** someone who stole a token and uses it within those 30 seconds also gets a session; once the
  real device or the thief uses an older token after the 30 seconds, the whole session ends. Revoked tokens, expired
  tokens and ended sessions are refused as before.
- **Tests:** new test for the grace period; the reuse test and the role-switch test now step past it.

### D-075 | 2026-12-17 | ACCEPTED — Phase 5 (customer web) done; Playwright in use
- **Exit rule met** (evidence PROGRESS_LOG session 42): end-to-end booking on the web; every customer screen at
  phone, tablet and desktop size; permissions enforced by the API; loading, empty, error and offline states.
- **Playwright** (`@playwright/test`, Apache-2.0) is now installed as D-067 planned: development only, Chromium
  only, tests in `Frontend/web/e2e`. They run against the real API and dev database, so each run adds one
  completed booking and review marked "E2E check". The provider's steps go through the API until the provider web
  (Phase 6), when they move into the browser too. Sign-ins are reused between runs (`e2e/.auth`, not in Git)
  because the API sends at most 5 codes per number per hour.
- **Phase scope items moved out of Phase 5** as D-067 planned: notifications and chat (Phase 8), payment and
  receipt (Phase 9), account deletion (Phase 10). Provider and company screens are Phase 6.

### D-076 | 2026-12-17 | ACCEPTED (owner handed approval to Claude, as D-068) — Phase 6 step plan: provider web and company portal
**Where:** the same web app (`Frontend/web`), as D-067 planned. A person with a provider role switches to provider
mode (A-04); provider pages live under `/work/…` with their own menu (Jobs · Schedule · Profile · Account; company
admins also Team). Same tools as Phase 5; nothing new to install.

**Most of the backend exists** (Phase 3 sign-up, settings, companies; Phase 4 jobs, quotes, work steps). Phase 6 adds
only what the screens still miss, each in the step that needs it: the provider inbox of quote requests, reviews
received and replies (`GET /provider/reviews`, `POST /provider/reviews/{id}/reply`, P-19, P-24), and providers
raising cases (D-073 left this for Phase 6).

**Steps**
- 6.1 Look and provider-mode foundation: the refreshed colours and style (D-077, owner asked for an attractive
  look), switching to provider mode in the web, the provider layout and menu, a provider home with duty on/off and
  application status (P-09, P-10 header).
- 6.2 Becoming a provider: P-01 choose Individual / Company, P-02 personal details, P-03 ID and selfie, P-04
  services, P-05 rates, P-06 areas, P-07 hours, P-08 review and submit, P-09 status; company CO-01, CO-02.
- 6.3 Provider settings after approval: P-18 profile and public preview, services, rates (approved price ranges
  only), areas, weekly hours and days off.
- 6.4 Job inbox and answers: P-10 inbox and today's jobs, P-11 request detail (accept / turn down booking requests;
  decline, quote or offer an inspection for quote requests), P-12 create and revise quotes, prices on a booking.
- 6.5 Doing the job: P-13 active job, P-14 start travel and arrival code, P-15 start work, photos, notes, hand in
  and completion code; P-20 provider cancel, report a problem, contact support.
- 6.6 Company portal: CO-03 members, CO-04 invite, P-22 accept an invitation, CO-05 company inbox, CO-06 assign and
  reassign, P-23 company preview; members see only their own jobs.
- 6.7 Reviews received: P-19 with public reply, P-24 member view (backend + web).
- 6.8 Exit check: Playwright — a worker takes a request through to hand-in in the browser while the customer side runs
  in a second browser; company boundaries; a worker can't change approved prices or skip status steps; all provider
  screens at 3 sizes with loading / empty / error / offline states.

**Not in Phase 6:** cash received (P-16), earnings (P-17, CO-07) and payout details (P-21) need the payments ledger —
Phase 9; chat and notifications — Phase 8; the admin KYC screens — Phase 10.

### D-077 | 2026-12-17 | ACCEPTED (owner asked for an attractive look with the best colour combination) — Brand colours and style refresh
Answers the colour part of OD-01 for now; a later brand (name, logo) changes tokens only.
- **Primary: royal indigo `#3448C5`** (trust, calm, stands out from the many red/green apps; 7:1 contrast on white,
  white text on it 7:1). Hover `#2A3AA3`, soft `#EEF1FF`.
- **Accent: marigold `#F59E0B`** — the flower of Nepali festivals and garlands; warm highlights only (stars, the
  brand mark, small badges), never for text on white.
- **Brand gradient** indigo → violet (`#3448C5` → `#6D4BD8`) for the home welcome band and the brand mark only.
- **Neutrals** slightly cool and lighter: page `#F5F6FB`, cards white with a soft border `#E3E6F0` and a soft
  shadow, text `#141A2E`, secondary text `#566079` (5.9:1). Status colours stay the same meaning (green success,
  amber warning, red danger), retuned to sit with the new primary; status never by colour alone.
- **Style:** rounder cards (12 px), service tiles each with their own soft colour, a welcome band on the home page,
  a pill highlight on the active menu item, buttons with a soft shadow. Every text colour pair checked for WCAG AA
  (4.5:1 body text) by a script before use.
- DESIGN_SYSTEM §2.1 updated to these values.

### D-078 | 2026-12-17 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 6.1: how provider mode works on the web
- **One app, two modes.** The same header and layout serve both; provider mode has its own menu (Home · Jobs ·
  Account for now) and a marigold "Provider" badge. Customer pages need customer mode and `/work` pages need provider
  mode; in the wrong mode the page shows a card to switch instead of an error. The role screen (A-04) works in both.
- **Switching** uses `PUT /auth/me/active-role`; all cached answers are dropped after a switch (they belong to the
  old role). A-04 offers only roles the person holds (plus the current one). After sign-in, a person with a provider
  role goes to A-04 to choose, unless they were on their way to a page.
- **Who sees what:** individual workers get the New tab and duty switch; team members get the duty switch but no
  New tab (their company hands out jobs, API rule); company admins see neither until the company portal (6.6).
- Why: one codebase, no new tools, and nobody hits a dead end when they open a page in the wrong mode.

### D-079 | 2026-12-17 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 6.2: how becoming a provider works on the web
- **Where:** `/work-with-us` (P-01, any signed-in person) chooses individual worker or company and starts the
  application; the role is granted at once and the page switches to provider mode and opens the first step.
  The steps live at `/work/apply/<step>` and the list, review, send and status page (P-08, P-09) at `/work/apply`.
  Customer account, role screen and the "not a provider" card link to `/work-with-us`.
- **Steps:** individual — personal, documents, services, rates, areas, hours; company — company (CO-01), business
  documents (CO-02), services, rates, areas, hours. Each step has "Save and continue" and "Save draft"; each save
  sends the version it read (If-Match). Files upload as soon as they are picked; a step saved again resends the
  stored file. While the application is being checked the steps are read-only.
- **Before approval** the provider home shows the application progress instead of duty and jobs; the Jobs page
  says jobs come after approval. A re-check of an approved provider keeps the normal home.
- **Agreement version:** the application answer now carries `providerAgreementVersion` (from
  `Terms:ProviderAgreementVersion`), and sending the application accepts that version — the web does not hard-code it.
- **No separate 18+ tick on P-01:** age is checked from the date of birth on the personal step (server rule).
- **Left out for now (KI-027):** experience evidence uploads on the services step; Nepali (BS) date picker for the
  date of birth (a normal date field is used).
- Why: reuses the Phase 3 endpoints as they are, one backend addition only, and each step can be left and resumed.

### D-080 | 2026-12-17 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 6.3: provider settings on the web
- **Where:** a new "Profile" tab in the provider menu (Home · Jobs · Profile · Account). `/work/profile` (P-18) has
  two views: **Edit** — whether customers can book you and a "Fix this" link for each reason (off duty, no rates,
  no areas, no hours, rates outside a new range), photo and "about you" in English and Nepali, labels, and links to
  the settings pages; **Public view** — exactly what customers see, using the same view as the customer page C-07.
- **Settings pages:** `/work/profile/services` (services and rates on one page: add from the open catalog, remove,
  rates inside the allowed range, experience years for individual workers; a service the platform closed is dropped
  on save), `/work/profile/areas`, `/work/profile/hours` and `/work/profile/days-off` (up to 30 days at a time;
  says how many bookings fall on those days — they are not cancelled). Each save sends the version it read; if
  another device saved first, the page says so and loads the latest.
- **Who sees what:** individual workers and company admins get all of it (company admins set company hours and
  closed days). Team members get only their own hours (or "use my company's hours") and days off.
- **Shared parts:** the ward picker and weekly hours editor are now shared by sign-up (6.2) and settings, so both
  behave the same.
- **Not here:** changing name or ID document (an ID-change application) — the page points to support for now
  (KI-028); experience evidence stays an application-only field in the API, so settings can't add it (KI-027).
- Why: uses the Phase 3 settings endpoints as they are; no backend change.

### D-081 | 2026-12-20 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 6.4: answering requests and sending prices on the web
- **Opening a job:** every card in "My jobs" now opens it. `/work/jobs/{id}` (P-11 for a booking) shows when, where
  (area only until accepted; then the street, and the customer's phone while the job is under way — D-026, D-017),
  the customer's words and photos, money (price, visit fee, platform fee, roughly what the provider keeps — D-014)
  and the answer: **accept** (after a confirm step; for a chosen quote it says "Confirm time" and the quote becomes the
  approved price) or **turn down** (reason from the provider-reject list; "Other" needs a note).
- **Quote requests:** `/work/requests/{id}` shows the request without the address or phone, then one answer:
  **Create quote** (P-12), **Offer inspection** (terms and a visit time inside the customer's dates; the fee is the
  service's, never typed) or **Not interested** (reason optional). After answering it shows the provider's own
  quote or offer (an offer can be taken back) and never other providers' answers.
- **Quote form (P-12):** lines (type, description, quantity, unit, unit price), discount, time needed, valid until
  (default 7 days, at most 30), terms, and for a quote request a proposed visit time. The total is a preview; the
  server works out the real one. Every send is confirmed with "v{n} for about Rs. …"; a change is always a new
  version (`?quote=` on a booking, "Change price" on a request).
- **Prices on a booking:** listed with all versions on the job page; a waiting price can be changed or taken back
  (taking back the on-site price cancels the booking, so it needs a cancel reason). The page to send the price after
  inspection, the on-site price or extra work is `/work/jobs/{id}/price`; its buttons appear at those job steps, which
  the web reaches with step 6.5.
- **Safety:** every answer carries an idempotency key; a key is kept after a network error (so a retry can't send
  twice) and renewed after the server turns an answer down. A conflict (already taken, time over, request closed)
  shows a plain message and reloads the page.
- Why: uses the Phase 4 booking and quote endpoints as they are; no backend change. Company admins' member
  assignment (CO-06) stays with step 6.6.

### D-082 | 2026-12-20 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 6.5: doing the job on the web
- **Next step card (P-13):** the job page shows one main action for where the job is: **Start travel** (after a
  confirm step; it tells the provider the customer then pays the visit fee if they cancel — D-012) → **arrival code**
  → **Start inspection** or **Start work** → **Hand in work** → **completion code**. Waiting steps say who the job
  waits on. The web never sends a status; each step is its own call, as the API offers (FR-BKS-004).
- **Codes (P-14, P-15):** the provider types the 6 digits the customer reads out; English or Nepali digits both work.
  A wrong code says how many tries are left and clears the box; expired or locked codes say to ask the customer for a
  new one. Codes are never shown or kept on the provider side.
- **"Starting from" services:** the API's allowed actions at "Arrived" don't say a fixed job still needs its on-site
  price, so the web reads the service's price basis; for "starting from" it hides Start work and offers "Send on-site
  price" until the customer approves it.
- **Hand in (P-15):** `/work/jobs/{id}/submit` — up to 10 work photos (upload purpose WorkEvidence) and notes up to
  500 characters; at least one photo or 10 characters of notes; confirm step. Blocked with a plain message while an
  extra work price waits for the customer.
- **Cancel, report, support (P-20):** `/work/jobs/{id}/cancel` uses the reasons from the cancel preview (provider list;
  company admins also get "team member unavailable"); a note when the reason needs one; no fee is sent (providers
  never pay one). `/work/jobs/{id}/report` after completion, with provider problem types (customer did not pay, rude or
  unsafe, damage or accident, something else — codes from the existing problem list) and photos. "Contact support" and
  "My support cases" use the existing support pages, which now open in either mode.
- **Company members:** "More work needed? Tell your company admin" (`/work/jobs/{id}/flag`) sends an extra-work flag.
- **History:** the job page shows the booking history in the provider's words ("You" for the provider side).
- Why: uses the Phase 4 job-step endpoints as they are; no backend change.


### D-083 | 2026-12-20 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 6.6: company portal on the web
- **Team (CO-03):** `/work/team` — tabs All · Can take jobs · Waiting for ID · Invited · Removed. Each member shows
  phone, role (owner / admin / member), whether they can be given jobs and why not, ID check status, upcoming and
  done job counts, and when they joined. Removing needs a reason and a confirm step; owners and yourself can't be
  removed. Open invitations can be cancelled or sent again.
- **Invite (CO-04):** `/work/team/invite` — mobile number (+977) and an optional name. If the number already has an
  open invitation the page offers to send a new link.
- **Accept an invitation (P-22):** `/invite/{token}` (the SMS link) opens without sign-in: company name, badges, how
  long the link works and what joining means. Signed-out visitors sign in and come back to the same page. Joining has a
  confirm step, switches to member mode and opens the member's ID check application. A pending invitation on "Work
  with us" can be accepted in the app the same way.
- **Company inbox (CO-05):** a company admin's "My jobs" has New · Needs action · Active · Past (company lists), with a
  line saying what each job needs (choose a member, time nearly up, extra work asked for). Home shows New, Needs action
  and Today tiles and a "Your team" link; Today lists the company's active jobs that start today.
- **Assign / reassign (CO-06):** `/work/jobs/{id}/assign` lists active members; those who can't take the job are shown
  but can't be picked, with the reason. Confirm step; a reassign can carry a note. The job page has "Choose team
  member" as its next step and "Change team member" afterwards. Refusals from the server (off duty, day off, outside
  hours, ID not approved, slot taken) are shown in plain words.
- **Company preview (P-23):** the 6.3 Profile "Public view" already shows the company page as customers see it.
- **Backend changes (small, found while building):**
  - The team list now fills each member's upcoming and done job counts (they were always 0).
  - A member who still holds active jobs can't be removed: `MEMBER_HAS_JOBS` (409) lists those jobs; the page links them.
  - `GET /company/jobs/{id}` (CompanyAdmin): the job detail for an admin who doesn't do jobs; `GET /provider/jobs/{id}`
    needs a worker who can take jobs, so an admin-only account was refused. Other companies' jobs answer "not found".
  - The job detail carries `openExtraWorkFlags` (note, who, when) for company jobs, so the admin can read what the
    member asked for. A new extra-work price sent from the website answers the oldest open note.
  - Development sample data adds an approved sample company ("Sample Cleaners (sample)", cleaning only): admin
    +9779800000111, member +9779800000112 (ID checked, can take jobs), member +9779800000113 (ID not checked).
- **Website sign-in:** if renewing the sign-in gets a server error (API restarting or being updated) the website stays
  signed in, as for a network failure; only the server refusing the renewal signs the person out.
- Why: completes the company admin's day on the website with the Phase 3–4 company endpoints, adding only what the
  browser check showed was missing.

### D-084 | 2026-12-21 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 6.7: reviews received on the web
- **One page for both screens:** `/work/reviews`, reached from Profile ("Reviews" for workers and company admins,
  "Reviews of my jobs" for members). It shows P-19 or P-24 from what the server says the caller is (`scope`).
- **P-19 (individual worker, company admin):** a summary card (the average, or "New" below 3 reviews as everywhere
  else, the count, and a bar for each number of stars), then every review newest first with stars, comment, the
  customer's first name, service and booking number (links to the job). Company admins also see "Done by {member}".
  Hidden reviews are listed with "This review was hidden by our team" and no comment, and are not counted. "Reply"
  opens a box (2–500 characters, counter, "public and can't be changed" note), then a confirm step; once sent the
  reply shows under the review and the button goes. A hidden reply is marked, with the reason where one was given.
- **P-24 (company member):** only visible reviews of the member's own jobs, the company's reply if any, figures for
  their own jobs only, "These reviews count for {company}"; no reply.
- **Backend:** `GET /provider/reviews` and `POST /provider/reviews/{id}/reply` as API_BOOKINGS_COMMUNICATION §11 drafts.
  - New access rule `ProviderReviews` for the list: approved individual workers and company admins, or company
    members with an active membership. (The draft said "ProviderWorker or CompanyAdmin"; ProviderWorker would shut
    out a member who can't take jobs right now, and reading one's reviews doesn't need that.)
  - Reply uses the `Provider` rule (workers and company admins). Another provider's review answers "not found".
    `REPLY_EXISTS` (409) for a second reply; `REPLY_NOT_ALLOWED` (422) for a hidden review (not in the draft). The
    reply is trimmed and stored as written; it is never changed (append-only table).
  - The summary is worked out from the visible reviews each time, so it always matches the list.
- **Found in the browser check and fixed:**
  - A completed company job said "Not assigned yet — choose a team member by …": completion ends the member's
    assignment, and the job views looked only at open assignments. They now name the member whose assignment
    finished the job (company admin and customer views); the "choose by" reminder never shows on finished jobs.
  - Opening the website while the API was restarting left the page on "Loading…" for good (since D-083 kept the
    session on a server error, nothing tried again). On page load the website now tries again after 1, 2, 4 and 8
    seconds; if the API is still unreachable it continues signed out, and the cookie is kept for the next reload.
- No new tools or libraries. Why: P-19 and P-24 are the last provider screens Phase 6 plans before the exit check.


### D-085 | 2026-12-21 | ACCEPTED (owner handed approval to Claude, as D-068) — Phase 6 (provider web and company portal) done
- **Exit rule met** (evidence PROGRESS_LOG session 50): a worker takes a request through to hand-in in the browser
  while the customer follows and confirms in a second browser; company boundaries; a worker can't set a rate outside
  the approved range or skip a job step; every provider screen at phone, tablet and desktop with loading, empty,
  error and offline states.
- **Browser tests** (`Frontend/web/e2e`, same Playwright as D-075, nothing new installed):
  - `provider-job.spec.ts`: Sita S. (sample) accepts, starts travel, enters the customer's arrival code (a wrong code
    is refused first), starts work and hands in with notes; the customer, in a second browser, sees each step, reads
    the notes on "Check the work" and confirms; the job ends under Past for the worker.
  - `provider-rules.spec.ts` (through the API, as signed in on the website): an individual worker gets 403 on company
    pages and "not found" on company jobs; a company admin gets "not found" on another provider's job; a member gets
    403 on team and assigning and sees only jobs given to them; reviews stay with their provider. Rates above or below
    the approved range get `RATE_OUT_OF_RANGE` and nothing changes. Before accepting nothing can happen, and the
    customer can't accept; after accepting, arrival, start work, hand-in and completion are all refused (409) until
    their turn; a fixed-price job takes no new price; the job page offers only the next step. The test job is then
    cancelled by the worker.
  - `provider-screens.spec.ts`: 11 worker screens and 10 company admin screens (with a real job, price request and
    assign page) at 3 sizes, slowed, failing and offline; empty job tabs, reviews, days off and team.
  - The size and state checks moved to `e2e/screen-checks.ts`, shared by customer and provider tests. Each run adds a
    completed booking for Sita and a cancelled one, both marked "E2E check".
  - Sign-ins: the setup keeps three saved sign-ins (customer; Sita in provider mode; Ramesh as company admin) and
    reuses them while they work, as D-075 did for the customer.
- **Found by the tests and fixed:**
  - "Check the work" (C-18) did not show the provider's notes or when the work was handed in, which the screen spec
    asks for. The customer booking detail now has `workNotes` (from the hand-in in the status history) and
    `workSubmittedAtUtc`; the page shows "Notes from {name}" and "Handed in {time}".
- **KI-031 items planned for 6.8:** "Switch to provider mode" now stays on the page that asked for it; the dev-data
  test looks for a free hour over three days instead of only tomorrow 10:00.
- Why: D-076 sets this as the Phase 6 exit. Next is Phase 7 (mobile apps), which gets its own step plan first.

### D-086 | 2026-12-21 | ACCEPTED (owner handed approval to Claude, as D-068) — Phase 7 step plan: the mobile apps
**Where.** One Expo app in `Frontend/mobile` (React Native + Expo + TypeScript + Expo Router, as the baseline and
D-019 say). It builds two store apps from the same code: a **customer app** and a **provider app**, chosen at build
time by `APP_VARIANT=customer|provider` in `app.config.ts` (own name, app id and icon each; final names and icons wait
for the brand, OD-01). The apps sign in as `CustomerApp` / `ProviderApp`, which the API already supports.
**Expo SDK 58** (the current stable release on 2026-12-21); Node 22 as for the web.

**Same tools as the web where they run on phones** (approved in D-067): TanStack Query, i18next + react-i18next,
React Hook Form, nepali-date-converter. **Expo's own modules** (part of the approved Expo stack): expo-router,
expo-secure-store, expo-image-picker (camera and photo library), expo-notifications, expo-linking, expo-font with the
Noto Sans fonts (OFL, as the design system says). **Icons:** lucide-react-native + react-native-svg (design system
§2.5). **Tests:** jest-expo + React Native Testing Library for screens. **Device tests (from step 7.7):** Maestro
(Apache-2.0) flows on an Android emulator. **Development checks:** Expo can also show the app in a browser
(react-native-web), used only to look at screens quickly on this PC; real checks are on Android.

**Design.** `src/theme.ts` holds the design tokens with the same names as the web's `tokens.css` (design system §2:
"mobile as a TypeScript theme object"); a unit test compares the two files so the colours can't drift apart. Base
components (Text, Button, TextField, Card, Banner, Chip, and one screen frame with loading / empty / error / offline
states) follow the web's look (D-077).

**Sign-in and storage** (exit rule "tokens not in plain storage"): the refresh token is kept only in the phone's
secure storage (Keychain on iOS, Keystore on Android, via expo-secure-store); the access token only in memory. Nothing
sensitive goes to plain storage. Renewal uses one shared request at a time (rotation, as on the web), and happens
again when the app comes back to the foreground.

**Permissions** (exit rule "asked only when needed and explained"): camera / photos only when the person taps
"Add photo", after a short explanation; notifications after a first booking or job, with an explanation first, and
the app keeps working if refused. **No location permission in Phase 7:** MVP has no live location (D-020) and the
optional map pin on an address comes with maps in Phase 8, so the apps don't ask for location at all yet.

**Steps**
- 7.1 Foundation: the Expo app and its two variants, theme and base components, English / Nepali, API client with
  secure token storage and renewal, sign-in (A-01 phone, A-02 code, A-03 finish profile), sign-out, the tab layout of
  each app, session restore on start and on return to the app. Development-only CORS on the API for the browser view.
  Install the Android tools on this PC (JDK 17, Android SDK command-line tools, emulator) for native checks.
- 7.2 Customer finding and booking: home, categories, service, where and when, providers, provider profile, booking
  with description and photos, saved addresses, profile and account, language.
- 7.3 Customer bookings and after: my bookings, booking detail with codes and history, cancel, check the work and
  confirm, report a problem, reviews, quotes (ask, compare, choose, prices on a booking), cases.
- 7.4 Provider app — jobs: role choice, home with on / off duty, job lists, accept / turn down, travel, arrival code,
  start work, hand in with camera photos and notes, completion code, cancel, answer quote requests, reviews received;
  company admins: jobs, assign, team list; members: their jobs.
- 7.5 Provider app — becoming a provider and settings: the application steps with ID photos and selfie by camera,
  status; profile, services and rates, areas, hours, days off.
- 7.6 Push and deep links: backend `PUT /me/device-tokens` and `POST /me/device-tokens/disable` as the API contract
  drafts (sign-out turns off push for that phone); the app registers its Expo push token after permission; a
  development command sends a test notification through Expo's push service; tapping a notification or a
  `workermarketplace://` link opens the booking, job or invitation. Real notification events stay in Phase 8.
- 7.7 Device checks: Maestro flows on the Android emulator (sign-in, booking, worker job); permission allowed /
  refused; app sent to the background, killed and reopened, offline; an iOS build through Expo's cloud build (EAS).
- 7.8 Exit check, as the tracker lists: Android and iOS builds install and complete core flows; push works in a test
  set-up; tokens in secure storage; permissions only when needed and explained.

**Needs the owner (before 7.6 / 7.7; Android work goes ahead without them):** a free Expo account (cloud builds and
push), a free Firebase project for Android push, and an Apple Developer account (paid, yearly) for any iPhone build
and iPhone push. Without the Apple account the iOS part of the exit can't be met; that will be recorded, not skipped.

Why: the tracker's Phase 7 work items and exit rules, in the same small-step way as Phases 5 and 6.

### D-087 | 2026-12-21 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 7.2: finding and booking in the customer app
**What the app does, the same as the website (Phase 5) unless said here.** Home with a search box and the category
tiles → category (C-03) → service (C-04) → where and when (C-05) → providers (C-06) → provider profile (C-07) →
review and send (C-08) → "request sent". Saved addresses (list, add, edit, delete with a confirm step), edit profile,
and the language switch are under Account. Texts are the website's (copied into the app's `en.json` / `ne.json`)
plus a few app-only ones; a test checks both languages have the same texts.
**Visitors can look before signing in.** Without an account the customer picks an area (district → municipality →
ward; a level with one choice fills itself in) instead of a saved address. Sign-in is asked for when they choose a
provider; after the code they come straight back to "Review and send" with everything they chose. Account screens
show a sign-in card instead of an error when nobody is signed in.
**Photos** (exit rule "asked only when needed and explained"): "Add photos" first explains why, then offers
"Take a photo" or "Choose photos". The camera permission is asked only when "Take a photo" is chosen; if refused, the
app says so and offers the phone's settings. Photos are made smaller (quality 0.7), must be JPEG / PNG / WebP up to
8 MB, at most 5, and upload as soon as they are picked; the request can't be sent until they have finished. They can
be added on "Where and when" (signed in) or on "Review and send" (so visitors who sign in at the provider step can
still add them).
**Sending** uses one request key per attempt and sends the price the customer saw; if the price, the time, or the
provider changed meanwhile the app explains and lets them choose again (same codes as the website). A new key is used
after a refused attempt.
**Left for step 7.3:** the Bookings tab and booking detail, reviews on the provider profile, and quotes — a service
that needs a quote shows a note pointing to the website until then.

Why: D-086 step 7.2, reusing the website's flow so both behave the same.

### D-088 | 2026-12-22 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 7.3: bookings and after in the customer app
**What the app does, the same as the website (Phase 5) unless said here.** Bookings tab (C-25), booking detail
(C-15) with codes and history, cancel, check the work and confirm, report a problem, reviews (write, mine, on the
provider profile), quotes (ask, my requests, request detail, compare and choose, prices on a booking) and cases (mine,
detail with messages, new). The website's texts are copied into the app, as in D-087.
**Phone layout.** Compare shows one card per quote (provider, rating, total, breakdown, "View full quote", choose)
instead of the website's side-by-side table. Confirm steps sit in the bottom bar. Quotes moved into the app, so the
"use the website" note from D-087 is gone.
**After a step the app goes back to the booking** and shows a one-time message there (kept in memory until the
booking screen reads it), instead of the website's page-to-page message.
**Staying current.** The booking screen refreshes every 20 seconds while the booking is active (the provider's steps
appear by themselves); the Bookings tab re-loads when it is opened again; pull down to refresh everywhere.
**Small changes on the way (both apps):** cancel shows "free — the provider is on the way, but this booking has no
visit fee" when travel started and there is no fee; bottom tab labels follow a language switch at once.

Why: D-086 step 7.3, reusing the website's flows so both behave the same.


### D-089 | 2026-12-22 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 7.4: provider jobs and company in the provider app
**What the app does, the same as the website (Phase 6) unless said here.** Home (P-10) with greeting, on / off duty
(saved with the version read, If-Match) and count tiles that open the matching Jobs tab; Jobs (New · Today · Upcoming
· Past for individual workers; Today · Upcoming · Past for team members; New · Needs action · Active · Past for
company admins) with quote requests and booking requests; job screen (P-11 / P-13) with accept / turn down (reason
list, "Other" needs a note), the one "Next step" (start travel, arrival code, start inspection / work, hand in,
completion code; codes accept English or Nepali digits), money with the platform fee and "you get about", prices on
the booking (send, change, take back), history in the provider's words ("You" / "Customer"), cancel, report a
problem, contact support; hand in with up to 10 photos (camera or gallery) and notes; a member's "extra work needed"
note; quote request screen with quote, inspection offer or "not interested"; the quote form; company admin: choose /
change the team member, team list; reviews received with one public reply. The website's texts are copied into the
app, as in D-087.
**Phone layout.** Quote lines are cards (one per line) instead of the website's grid; dates in the quote and visit
forms are picked from a day list (today … 30 days, or the customer's dates) instead of a calendar field.
**Team in the app is a list only.** Members with ID check, whether they can take jobs and job counts, and
invitations; inviting and removing stay on the website for now (a note says so). The assign screen shows members who
can't take jobs greyed out with the reason.
**Role choice.** Account (and the "not a provider" screen) offers "Continue as …" for the person's other provider
roles; switching gets new tokens, clears what was loaded and opens that role's home. Switching to the customer role
is done in the customer app.
**Staying current.** The job screen refreshes every 20 seconds while the job is active; Home and Jobs re-load when
opened again.
**Small change on the way (both apps' shared parts):** the history and price versions can be shown from the
provider's side (`viewer="provider"`), as on the website.

Why: D-086 step 7.4, reusing the website's flows so both behave the same.


### D-090 | 2026-12-22 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 7.5: becoming a provider and provider settings in the provider app
**What the app does, the same as the website (D-079, D-080) unless said here.** "Work with us" (P-01) for someone
signed in to the provider app without a provider role: what you need, individual worker or company, start (the app
then switches to the new role and opens step 1), continue an application already started, join a company that
invited you, or "Continue as …" another provider role. The steps (P-02…P-07, CO-01, CO-02) with "Step n of N", Save
and continue / Save draft, the reviewer's reason when changes were asked for, and read-only while being checked;
review and send (P-08) with the confirmation and the agreement version the API asks for; status (P-09). Until the
application is approved, Home and the Profile tab show it (a re-review round of an approved provider keeps the normal
home, as on the website). After approval the Profile tab (P-18): whether customers can book you and a "Fix this" for
each reason, photo and about text (English and Nepali), labels, Edit / Public view (exactly what customers see),
services and rates, service areas, working hours (team members: own hours or the company's), days off (company
admins: company closed days), reviews received. Team members see only hours, days off and reviews.
**Photos by camera.** Each ID photo, the selfie, the profile photo and the company documents is one photo slot:
take a photo (the selfie and profile photo open the front camera) or choose one from the gallery; uploaded straight
away, private on the server. The camera permission is asked only when "Take a photo" is chosen (as D-086).
**Company documents are photos in the app.** There is no file picker for PDFs in the app (it would be a new
library); the screen says PDFs can be sent from the website.
**Phone layout.** Date of birth is three lists (day, month, year) instead of a date field; days off are a first day
from a list (the next 180 days) and "how many days" (1–30) instead of two date fields; wards are ticked two per row.
**Shared parts.** The customer app's provider profile layout is now one shared piece, so "Public view" in the
provider app shows the same thing customers see.
**Fixed on the way (both apps):** an account call made while the app is still restoring the saved sign-in at start
(a screen opened straight from a link) now waits for it instead of going out without the token; screens no longer
draw an empty text outside a text box (a crash risk on phones) when an optional value is empty.

Why: D-086 step 7.5, reusing the website's flows so both behave the same.


### D-091 | 2026-12-22 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 7.6: push notifications and links into the apps
**Server.** `PUT /me/device-tokens` and `POST /me/device-tokens/disable` as the API contract drafts (no new table:
`idn.DeviceTokens` exists since migration 001). One change from the draft: the app stored with the address is the
session's app, not the `app` sent in the body (the body value is still checked), so a phone can't sign up for the
other app's messages. Signing out already turned the session's addresses off; a test now proves it.
**Sending.** One sender for Expo's push service (which passes messages on to Google for Android and Apple for
iPhone), in batches of 100; an address Expo calls "DeviceNotRegistered" (app removed from the phone) is turned off.
An optional Expo access token goes in user-secrets (`Push:ExpoAccessToken`), never in Git. A development-only
command, `dotnet run --project src/WorkerMarketplace.API -- send-test-push <phone> [link]`, sends one test message to
every phone of that person. Real notification events (booking accepted, new job, …) stay in Phase 8.
**When the app asks.** Never at start. An explanation card comes first ("Get told when something changes", why, "you
can change this in Account"), with "Turn on notifications" and "Not now": in the customer app after a booking
request is sent, in the provider app on the worker's Home. Only "Turn on" shows the phone's own question. "Not now"
is remembered on that phone. Account has a Notifications card: on; off with "Turn on"; or refused, with "Open phone
settings". The app works the same without notifications.
**Keeping the server right.** After every sign-in and app start the phone's address is registered again (so it moves
to whoever is signed in on that phone); if the permission was taken away in the phone's settings, the address is
turned off on the server.
**Links.** A notification carries a `url`. Tapping it (also when the tap starts the app) opens that screen. The
customer app's links start `workermarketplace://` and the provider app's `workermarketplace-provider://` (the
schemes set in step 7.1, so a link opens the right app). Only these screens open from a notification: a booking
(and its review, prices, check), a quote request (and compare), a help case, a provider job, a quote request sent to a
provider, "Work with us" (invitations) and the team. Anything else is ignored rather than guessed.
**Waits for the owner.** The app gets a push address only when it belongs to an Expo project (`EAS_PROJECT_ID` at
build time, from the owner's free Expo account); Android push also needs the owner's free Firebase project. Until
then the apps simply don't offer notifications. No extra library: expo-notifications only (named in D-086); the
"is this a real phone" check is left out (asking for a push address on an emulator just fails quietly).

Why: D-086 step 7.6.


### D-092 | 2026-12-22 | ACCEPTED (owner asked for it: "Also use lazy loading, loading dialog, progress bar if required") — Loading in the apps: lists that load by themselves, a "Please wait" dialog, upload bars
**Lists load by themselves.** The long lists in the apps (bookings, provider jobs, quote requests, help cases,
reviews, "choose a provider") still load 20 at a time; the next 20 now come when the list is scrolled to within about
600 points of the end, with a "Loading more…" row and spinner. The "Load more" button stays as a fallback (and for
screen readers).
**"Please wait" dialog.** Actions that change something important block the screen until the server answers, so they
can't be tapped twice or left half-done: sending a booking, quote request, quote or application; accepting or
turning down a job, the job's next step, hand-in, assigning; cancelling; checking and confirming, prices, reviews;
switching role. Each such action is marked in code (`meta.blocking` on the mutation, with the message to show); one
dialog for the whole app shows a spinner, the message, "Please keep the app open." and a moving bar. It appears only
if the answer takes longer than 350 ms, so quick saves don't flash. Smaller actions keep the busy button they had.
**Upload bars.** Every photo upload (bookings, reports, cases, hand-in, application, profile photo) shows a bar
filling with the bytes sent. For this the app sends photos with the phone's built-in request object, which reports
progress; everything else (signing in again on 401, error messages) works as before.
No new library: React Native's own parts and TanStack Query (already in use). Texts in English and Nepali.

Why: owner's request during step 7.7; long lists, slow mobile networks and large photos are normal for the people
using the apps.

### D-093 | 2026-12-22 | ACCEPTED (owner handed approval to Claude, as D-068; Google's Android SDK licence accepted by the owner in chat) — Step 7.7: device checks on an Android emulator with Maestro
**Tools (named in D-086).** Java 17 (Microsoft OpenJDK), the Android SDK (platform 37, build-tools 37, NDK 27.1,
emulator, Android 16 system image with Google APIs) and Maestro 2.14, all as portable copies under
`C:\Users\ACER\tools` (no admin rights). The owner accepted Google's Android SDK licence on 22 Dec 2026. Usage data
is off for Google's command-line tool and for Maestro. Emulator `wm_pixel` (Pixel 7, Android 16) set to Nepal time.
**Building from a short folder.** Windows' 260-character path limit breaks one C++ file of the gesture library when
the apps are built from `C:\KaamKaaj\Frontend\mobile`; only an administrator can lift that limit. So the apps are
built from a copy at `C:\wm` (same code; `Frontend/mobile/maestro/README.md` has the commands). The `android` folder
is generated by Expo each time and stays out of Git (as decided in step 7.1). Both apps are development builds, each
loading its code from its own code server (customer on port 8082, provider on 8083), so they can be installed side
by side.
**What the checks cover** (`Frontend/mobile/maestro/`, run with `bash maestro/run.sh`): signing in with the code from
the development SMS file; a customer booking from service to "request sent"; the worker's job opened from its link
(`workermarketplace-provider://work/job/<id>`), accepted, travelling, arrival code, work, hand-in; the camera refused
in Android's own dialog (the app explains and offers the gallery) and allowed (the phone's camera opens); a photo
from the gallery uploaded; a booking link (`workermarketplace://booking/<id>`); the app sent to the background and
back, closed and reopened (still signed in); no internet and back. Links were also opened with
`adb shell am start -d …` with each app closed first.
**Found and fixed.** A link to a screen the app doesn't have showed Expo Router's developer page ("Unmatched Route",
with a site map). The apps now have their own screen: "We couldn't find this" and "Go to home" (existing texts, both
languages).
**Not possible here.** The "Please wait" dialog (D-092) never appeared on the emulator: the API answers in less than
350 ms, and the emulator's network-delay setting did not slow the app's requests. It stays covered by the app tests.
iPhone needs the owner's Apple account and a cloud build (EAS); real push needs the owner's Expo account and Firebase
project (KI-034). Both are recorded, not skipped.

Why: D-086 step 7.7.

### D-094 | 2026-12-22 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 7.8: Phase 7 exit check — met for Android; iPhone and real push wait for the owner's accounts
The exit in the roadmap has four parts. Result on the Android emulator (`wm_pixel`, Android 16):
- **Builds install and complete core flows: met for Android.** Besides the development builds of both apps (step 7.7),
  a standalone customer build (release, the app's code inside, no code server; 42.7 MB) was installed fresh and passed
  sign-in, a booking, the camera refused and allowed, a gallery upload, a link, background / closed / reopened and
  offline. The provider app's whole job flow passed in step 7.7 the same day. **iPhone: not met** — needs the owner's
  Apple Developer account for a cloud build (EAS).
- **Push works in a test set-up: partly.** Server side, Expo's real push service and the app side are built and
  tested (D-091), but no message can reach a phone until the owner's Expo account and Firebase project exist.
- **Tokens in secure storage: met.** On the phone the refresh token is stored only encrypted (Android Keystore,
  AES-GCM) in secure storage; the access token stays in memory; no token in plain text in either app's files; secure
  storage is left out of cloud backup and phone-to-phone transfer.
- **Permissions only when needed and explained: met.** A fresh install asks nothing at start; camera and notifications
  are the only permissions the phone can ask for, both "not granted" until the person chooses a photo by camera or
  presses "Turn on notifications" after the explanation card. Found and fixed: libraries added the microphone,
  fingerprint and "draw over other apps" permissions, which the apps never use — now removed in `app.config.ts`
  (`microphonePermission: false` for the image picker, `blockedPermissions`); the iPhone permission texts for camera
  and photos now say why ("…photos of the job to show the problem or the finished work").
**Decision.** Phase 7 is closed for Android. The iPhone build and a real push message are not dropped: they stay in
KI-034 and are done as soon as the owner's Apple, Expo and Firebase accounts exist (push again in Phase 8, which
brings the real notification events). The next phase is Phase 8 (real-time, maps and notifications).
**Local-only build changes.** The standalone check needed a short C++ build folder and plain-http permission for the
development API, put only into the generated `android` folder (not in Git; `Frontend/mobile/maestro/README.md`).

Why: D-086 step 7.8.

### D-095 | 2026-12-23 | ACCEPTED (owner handed approval to Claude, as D-068) — Phase 8 step plan: notifications, live updates, chat and the map pin
**Starting point (checked 2026-12-23).** Every booking, quote and case change already writes a row to
`com.OutboxMessages` in the same transaction (311 rows, 32 kinds in the dev database), but nothing reads them yet.
`com.Notifications`, `com.Conversations`, `com.ConversationMembers` and `com.Messages` are designed (SCHEMA_TABLES §8)
but not created. The API design is ready: notifications §10, chat §9, SignalR hub and event catalog §13 of
`API_BOOKINGS_COMMUNICATION.md`. Push to phones exists (D-091). Matching by service area exists (D-053), so the
roadmap's "service-area search" is already done.

**Scope settled against earlier decisions.** Live worker location (FR-TRS-005, priority L) is **not** built: D-020
says "No live location in MVP". The roadmap's "booking-scoped location sharing" therefore means, for this phase, the
optional address map pin (D-020, FR-CUS-002): set only by the customer, shown to the provider side only inside the
booking's contact window (§0.5), and the phone's location asked only when the person taps "Use my current location".
The exit's "location scoped / consented / time-limited" is checked on that pin.

**New tools.** Server: ASP.NET Core SignalR (part of ASP.NET Core; named in the baseline stack). Website and apps:
`@microsoft/signalr` (Microsoft's official client, MIT). Website map: Leaflet (BSD-2) with OpenStreetMap tiles for
development; a production tile provider (or the owner's key) is chosen before launch (this answers D-009 for the
MVP: no paid geocoding, pin only). Apps: `expo-location` (Expo module) for "Use my current location", and "Open in
maps" hands the pin to the phone's own maps app through a link — no map library or key in the apps.

**Steps.**
- **8.1 Notification engine (server).** Migration 019: `com.Notifications` (+ UNIQUE (`OutboxMessageId`, `UserId`) so
  a retry can't make a second row). One outbox worker (like the booking timer worker) claims due rows, works out who
  must hear about the event (customer, worker / company admins / assigned member, case parties), writes their
  notifications with title and body in each person's language (English / Nepali texts in one catalogue, lock-screen
  safe: first name and service only, never phones, addresses, codes, chat text or amounts), then delivers push
  (existing Expo sender). Retries with growing waits; after 8 tries a row is `Dead` and logged. Event names are made
  to match the §10 list (e.g. `booking.assign` → `booking.member-assigned`). Endpoints: `GET /notifications` (+ unread
  count), `POST /notifications/{id}/read`, `POST /notifications/read-all`. Tests: who gets what, language, no
  personal data in push, a crash between "notification written" and "row marked sent" doesn't duplicate anything.
- **8.2 Live updates (server).** Hub `/hubs/realtime` with the normal access token; `user:{id}` group on connect;
  `JoinBooking` / `LeaveBooking` with the booking-party check (others get `NOT_FOUND`); removal on reassign; the
  outbox worker also sends the §13.2 events (ids and status only). Tests with the SignalR test client: a stranger
  can't join, a reassigned member stops receiving, payloads have no personal fields, `OtpIssued` never reaches the
  provider side.
- **8.3 Website.** Connects to the hub when signed in (reconnects by itself; falls back to the current refresh
  timers when offline); events refresh the matching pages (booking, job, inbox, quotes, cases) through TanStack Query;
  bell with unread count and the notifications list (C-27); notification settings page (C-13: transactional ones
  can't be turned off; there are no marketing messages yet).
- **8.4 Apps.** The same in both apps: live updates while the app is open, the notifications list and badge, real
  push for every event (once the owner's Expo / Firebase accounts exist, KI-034); the tapped push opens its screen
  (D-091 links).
- **8.5 Chat.** Migration 020: `com.Conversations`, `com.ConversationMembers`, `com.Messages`. Chat endpoints §9 with
  its rules: one chat per booking from acceptance; members customer, worker or assigned member, company admins;
  read-only right after cancellation and 7 days after completion; text up to 2000 characters or one photo; a retried
  send can't duplicate (`ClientMessageId`); report a message (kept as evidence); sending limited per minute; grouped
  "new messages" notification. Chat screens on the website (C-26) and in both apps (P-13 chat).
- **8.6 Critical SMS.** Through the same outbox, SMS for a short list of critical events (proposed: booking accepted,
  cancelled by the other side, worker on the way, dispute opened), using the existing `ISmsSender` (development:
  the dev SMS file). The real Nepal SMS gateway is still the owner's decision (OD-15); until then other
  environments keep answering 503 as today.
- **8.7 Map pin.** Address form on the website: optional pin on a Leaflet map (drag or "Use my current location");
  apps: "Use my current location" (permission asked on tap, explained first). The provider side sees the pin with
  "Open in maps" only inside the contact window; never in search or before acceptance.
- **8.8 Exit check.** Backend tests; Playwright with two browsers (customer and worker see each other's changes live,
  chat both ways, a stranger refused); Maestro on the emulator (notification list, chat, pin, location refused); an
  offline person signs in later and finds the notifications; a delivery made to fail is retried without a second
  notification or business action.

**Needs the owner (not blocking the build):** OD-15 SMS gateway; the Expo account and Firebase project for real push
(KI-034); a production map tile provider before launch.

Why: ROADMAP Phase 8; FR-NOT-001…006, FR-COMM-001…004, FR-CUS-002, D-020.

### D-096 | 2026-12-23 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 8.1: the notification engine
**Table (migration 019).** `com.Notifications` as designed (SCHEMA_TABLES §8) plus three columns: `Side`
(Customer / Provider — the app that shows the entry and gets its push; one person can be both a customer and a worker),
`OutboxMessageId` (with `UserId` unique, so a retried event can never add a second entry) and `DeliveredAt` (the push
step is done). The 311 events saved before this step are closed as `Sent` with a note instead of being sent weeks late.
**Outbox worker.** A background worker (every 5 s; off in tests) claims due events one at a time (a conditional
update, so two servers never take the same event; a claim left by a crash is taken again after 2 minutes). For each:
write its notifications if they aren't there yet, push each one not yet delivered, mark the event `Sent`. Any error
leaves the event `Failed` with waits of 30 s, 1 min, 2 min … up to an hour; after 8 tries it is `Dead` and logged as
an error. The business change was saved long before, so a retry never repeats it (FR-NOT-003). Push errors for single
phone addresses are logged, not retried (they won't get better).
**Who hears what.** One catalogue (`Application/Notifications/NotificationCatalog.cs`) maps every saved event to its
audience, English and Nepali texts and screen (API §10). The person who caused an event is never told about it.
"Provider side" means the individual worker, or a company's active admins plus the member who has the job; new
requests, expiries, the "choose a worker" reminder and extra-work notes go to the worker or the admins only. People
are worked out when the event is sent, not when it happened (normally seconds apart). Texts use only the other
person's first name (or the company name), the service and a case number — lock-screen safe (DESIGN_SYSTEM §5.5) —
in the person's language when the entry is written; later language changes don't rewrite old entries (FR-NOT-004).
Staff-only case notes tell nobody; a dispute is announced once (`booking.disputed`), not again as a case.
**Event names.** Booking history now names assign / reassign `booking.member-assigned` (customer: "worker chosen";
new member: `booking.assigned-to-you`; old member: `booking.reassigned-away`), the inspection start
`booking.inspecting`, and the system cancellations `booking.cancelled`. The status marks of price steps and problem
reports keep their action names and make no notification (their own events carry the news). `booking.assignment-overdue`
keeps its saved name (the reminder timer looks it up) and appears as `assignment.overdue`.
**Bug found and fixed.** Moving a company job to another member a second time crashed (500): both moves saved the same
event key. Each assignment now has its own key.
**Endpoints.** `GET /notifications` (newest first, cursor pages, `unreadOnly`, unread count), `POST
/notifications/{id}/read` (first read time kept; someone else's → 404), `POST /notifications/read-all` (optionally
up to one entry, so ones arriving meanwhile stay unread). Added: `?side=customer|provider`; without it the customer app
sees customer entries, the provider app provider entries, and the website both. `deepLink` is the website path; the
push carries the app link (`workermarketplace://booking/…`, `workermarketplace-provider://work/job/…`) and goes only
to phones of that side's app.
**Not in this step.** Live updates (`NotificationCreated` etc.) come with the hub in 8.2; SMS in 8.6; chat
notifications in 8.5. Marketing notifications don't exist yet, so there is nothing to turn off (FR-NOT-005).

Why: D-095 step 8.1; FR-NOT-001…004.

### D-097 | 2026-12-23 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 8.2: live updates (SignalR hub)
**Hub.** `/hubs/realtime` (API §13), signed-in people only, with the normal access token — sent as the
`access_token` query value, accepted on the hub path only (browsers can't put headers on WebSockets). SignalR is part
of ASP.NET Core, so the server needs no new package; the test project adds Microsoft's SignalR client
(`Microsoft.AspNetCore.SignalR.Client` 9.0.15) to connect like an app would.
**Who may follow a booking.** `JoinBooking` uses the booking-party rule (API §0.3): the customer, the individual
worker, the company's active admins and the member on the active assignment — never staff. Anyone else gets
`NOT_FOUND`, the same answer as for a booking that doesn't exist. After a booking ends (cancelled / completed) the
member who had it still counts (they can still open it); a member the job was moved away from doesn't, and their open
screens are taken off the booking at once.
**Groups kept by the server.** Who is connected and which bookings each connection follows are kept in the API's
memory rather than in SignalR groups, so an event for "the booking's watchers and these people" reaches each screen
once (a customer watching their booking used to get it twice) and a moved-away member can be removed. Right for one
server; more servers need a shared store (KI-035).
**Sending.** The outbox worker (D-096) sends the §13.2 events right after an event's notifications: booking status
and assignment changes, provider inbox in / out, request and quote changes, inspection offers, extra-work notes,
reviews, cases, `NotificationCreated`, and `OtpIssued`. Payloads hold ids, status words and times only (a test fails
on any other field). Unlike notifications, the person who made a change gets the update too, so their other open
screens refresh. Repeating an update after a retry is harmless (screens just reload).
**New saved event.** Issuing an arrival or completion code now saves `booking.code-issued` (booking, purpose, expiry —
never the code), sent as `OtpIssued` to the customer only; it makes no notification.
**Booking events** now also save the previous status (`previousStatus`), as §13.2 asks.
**Not in this step** (KI-035): cutting off a suspended user's open connections, a rate limit on `JoinBooking`, the
file / payment / chat events (chat in 8.5), `NotificationsRead`.

Why: D-095 step 8.2; FR-NOT-003, NFR real-time updates.

### D-098 | 2026-12-23 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 8.3: live updates and notifications on the website
**Live connection.** While someone is signed in, the website keeps one connection to `/hubs/realtime` with
Microsoft's `@microsoft/signalr` (9.0.19, MIT — approved in D-095). The access token is passed as SignalR asks and is
refreshed first when it is about to run out. It reconnects by itself (after 0, 2, 5, 10, 30 s), then every 30 s; after
a break everything on screen reloads, as events may have been missed. The pages' own refresh timers stay as the
fallback. The library loads only after sign-in (its own 55 kB file; the shared library file stays at 412 kB), and
Vite forwards `/hubs` with WebSockets in development.
**What refreshes.** Each event marks the matching cached data stale (`src/realtime/events.ts`): booking and job pages,
both sides' lists, provider inbox, quote requests and prices, the customer's arrival / completion code, cases,
reviews received, and the bell. A booking's page (customer and provider) follows that booking (`JoinBooking`) while
open.
**Bell and list (C-27).** A bell with the unread count in the header (customer mode shows customer notifications,
provider mode provider ones); `/notifications` and `/work/notifications` list them newest first, 20 at a time
("Show older"), with "5 min ago" for the last day and the date (BS first in Nepali) after that. Opening one marks it
read and goes to its page; "Mark all as read" stops at the newest one shown, so ones that arrive meanwhile stay unread.
**Settings (C-13, and the provider twin).** `/account/notifications` and `/work/account/notifications`: the
language — now saved on the profile from here, because notifications are written in it (the header switch still
changes the screen only) — and the booking updates listed as always on (FR-NOT-005). Changed from the C-13 design:
there is **no "offers and news" switch** — no such messages exist and the `/me/notification-settings` endpoints aren't
built, so the page says there is nothing to turn off; the phone-alerts row is a note pointing to the app (the website
sends no browser push).

Why: D-095 step 8.3; FR-NOT-001, FR-NOT-004, FR-NOT-005.

### D-099 | 2026-12-23 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 8.4: live updates and notifications in the apps
**Live connection.** Both apps keep one connection to `/hubs/realtime` while someone is signed in **and the app is on
screen**, with the same library as the website (`@microsoft/signalr` 9.0.19, approved in D-095; WebSockets only,
loaded after sign-in). When the app goes to the background the connection is closed (Android and iOS would cut it
anyway, and it saves battery); when it comes back it reconnects and everything on screen reloads, since events may
have been missed. Token, reconnect timing and the event → data map are the website's (D-098; `src/realtime`). The
booking screen (customer) and the job screen (provider) follow their booking while open. The screens' own refresh
timers stay as the fallback.
**Bell and list.** A bell with the unread count sits at the top right of both home screens; `/notifications` lists
the side's notifications newest first, 20 at a time, "5 min ago" for the last day; tapping one marks it read and
opens its screen (the website path in the notification is turned into the app screen, e.g. `/work/jobs/X` →
`/work/job/X`; unknown paths open nothing); "Mark all as read" stops at the newest one shown. A link in Account opens
the list. A push tap already opened the right screen since step 7.6 (D-091); unchanged.
**Language.** The app's English / नेपाली switch now also saves the language on the profile when signed in, because
notifications and texts are written in the profile's language (FR-NOT-004). Best effort: offline, the phone keeps
the choice. Changed from the website (D-098): the apps have no separate notification-settings screen — booking
updates are always on and phone alerts are the phone's own setting (already shown in Account, step 7.6).

Why: D-095 step 8.4; FR-NOT-001, FR-NOT-003, FR-NOT-004.

### D-100 | 2026-12-23 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 8.5: booking chat
**Who is in a chat.** Membership is not stored: every request checks the booking's parties (customer; individual
worker or the company's active admins; the assigned member until the job is moved), so a reassigned member or a new
admin is in or out at once. `com.ConversationMembers` rows are written only to keep each person's read pointer. The
conversation row is made with the first message.
**When it is open.** Worked out from the booking each time, not stored: `NotOpen` while `Requested` (never
accepted), read-only straight after cancellation and from completion + 7 days, otherwise open. So
`com.Conversations.ReadOnlyFrom` from the schema was dropped. Read-only chats stay readable.
**Messages.** Text up to 2000 characters and/or one photo (`ChatPhoto` upload, each file used once); a retry with
the same `clientMessageId` returns the first message (200) instead of a second one; 60 messages a minute per person
(429 `RATE_LIMITED`); never edited or deleted (database trigger, `com.Messages` append-only except the report
columns). Messages use `CreatedAt` (house rule) instead of `SentAt`. The photo is returned with a signed view link
(as on cases) instead of only a file id.
**Reporting.** Someone else's message, once, with a reason from the new `message-report` list (asks to pay outside
the app, abusive or rude, harassment or threats, spam or scam, other — note required); reason and note are kept on
the message (`ReportReasonCodeId`, `ReportNote`, new columns). An outbox event `message.reported` is written for
the support tools (Phase 10); nobody is notified now. The reporter's name is never shown to the other side.
**Notifications.** Every message pushes the other side's apps (no message text, lock-screen safe); the notification
list keeps one unread "new messages" entry per booking and person ("3 new messages"); reading the chat marks it read;
someone who has already read everything (chat open on screen) gets no push.
**Live.** `MessageCreated` and `MessagesRead` are sent straight from the request (instant), not through the outbox;
`ChatStateChanged` goes with the booking's accepted / cancelled / completed events; `NotificationsRead` goes to the
reader's other screens. No event is sent when the 7 days after completion run out (the chat simply refuses new
messages; KI-035).
**API additions to §9.** `GET /messages/report-reasons`; `GET /messages/threads?side=customer|provider` (someone
with both roles sees one side at a time, as notifications); the messages page also returns `readByOthersUpTo` (for
"Seen"), `readOnlyFromUtc`, `bookingNumber` and `counterpart`. Staff accounts get 403 on all chat endpoints (new
`Marketplace` access rule); support reads chats only through cases (Phase 10).
**Screens.** Website: chat at `/bookings/{id}/chat` and `/work/jobs/{id}/chat` (C-26 / P-13), "Messages" menu
item with the list at `/messages` and `/work/messages` (C-29), "Message" button on the booking and job pages from
acceptance. Apps: chat screens `/booking/{id}/chat` and `/work/job/{id}/chat` (opening at the newest message, a
compact message box), a new "Messages" tab in both apps, "Message" on the booking / job screens; notification and
outside links open the chat. A message being sent shows at once; one that fails shows "Not sent · Retry" with the same
message id.

Why: D-095 step 8.5; FR-COMM-001…004, FR-NOT-006, UX-35, UX-36.

### D-101 | 2026-12-23 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 8.6: critical SMS
**Which events.** Four notification types also go by SMS (FR-NOT-002): `booking.accepted` (to the customer),
`booking.cancelled` (to the other side only — the person who cancelled is never told, as for pushes),
`booking.en-route` (to the customer) and `booking.disputed` (to the provider side). The list is one set in code
(`NotificationCatalog.SmsTypes`); nothing else is sent by SMS, because every SMS costs money. People can't turn them
off (transactional, FR-NOT-005).
**Text.** The notification's own body in the person's language at the time, after "Worker Marketplace: ", e.g.
"Worker Marketplace: Sita accepted your Tap repair booking." So the SMS follows the same lock-screen rules: first
name and service only; never codes, addresses, phone numbers, amounts or chat text. No link yet (no public web
address until OD-15 / deployment).
**How it is sent.** When the outbox worker writes the notifications for an event, it adds, in the same save, one
outbox row per critical notification with `Channel = Sms` and key `sms:<notificationId>` (unique, so a retried event
never queues a second SMS). The payload holds only the notification id — the phone number is read when sending.
Each worker round handles events first, then SMS rows, so a text normally goes out in the same round (seconds).
An SMS row is retried on its own with the usual growing waits and becomes Dead after the usual tries; a gateway that
is down never holds up the push, the notification list or live updates. No phone number or removed account → the
row is closed without sending. The message text is never logged.
**No gateway.** `ISmsSender.IsConfigured` (new; false for the "None" sender used everywhere but Development until
OD-15): SMS rows are then not queued at all, so nothing piles up as Dead. Setting `Notifications:CriticalSms` to
false turns the feature off too. No database change.
**Screens.** The website notification settings and the apps' notification screen now say which updates also come by
SMS (accepted or cancelled, worker on the way, problem reported) instead of the vaguer "may also come by SMS".

Why: D-095 step 8.6; FR-NOT-002, FR-NOT-003, API §10.0.

### D-102 | 2026-12-23 | ACCEPTED (owner handed approval to Claude, as D-068) — Step 8.7: map pin on addresses
**Where it is set.** Only by the customer, on the address form, and always optional (D-020). Website: a "Map pin
(optional)" box; "Add a pin on the map" opens a Leaflet map of Kathmandu (tap to place, drag to move), "Use my current
location" asks the browser, "Remove pin". Apps: no map (D-095) — "Use my current location" (permission asked on tap,
the text above says why first; only while the app is open, never in the background), "Check it in maps" and "Remove
pin". The pin is saved with the address (existing `Latitude`/`Longitude` columns, 6 decimals) and copied onto each
booking made from it, as before. Never used for search or matching.
**Who sees it, and when.** The customer always sees their own. The provider side sees it only inside the contact window,
the same statuses as phone numbers (§0.5: from acceptance until completed, cancelled, refunded or disputed). This
narrows the as-built rule (shown from acceptance, forever) to what D-095 asked for: "location scoped / time-limited".
The street and landmark keep the §0.5 rule (from acceptance onward). Job page: small map with the pin and "Open in
maps" (website: a maps link; apps: the phone's own maps app — Android `geo:` link, Apple Maps on iPhone).
**New check.** A pin must be inside a box around Nepal (latitude 26.3–30.5, longitude 80.0–88.3):
422 `PIN_OUTSIDE_NEPAL` on `latitude` / `longitude`. Both apps check the same box first, so a phone that is abroad
says so instead of saving a wrong pin.
**Tools.** Leaflet 1.9 on the website (D-095), loaded only with a map (its own file, 150 kB, not in the shared library
file); OpenStreetMap tiles in development, a production tile provider before launch (D-095, KI-036). `expo-location`
in the apps (D-095) — a native module, so the development builds were rebuilt. The app asks for the position without
Google's extra "Location Accuracy" prompt (`mayShowUserSettingsDialog: false`): declining that prompt made the request
fail even with GPS working. The "Open in maps" link on the website
goes to Google Maps search with only the two numbers (no key, nothing about the customer).

Why: D-095 step 8.7; FR-CUS-002, D-020, D-026.

### D-103 | 2026-12-23 | ACCEPTED (owner handed approval to Claude, as D-068) — Phase 8 exit check passed
**What was checked (D-095 step 8.8), each against the real API and the dev database:**
- *Backend tests:* 403 server tests pass. New: someone with no phone registered for push and no screen open finds
  the booking's notifications (requested, cancelled — newest first, each once, both unread) when they sign in later
  on a new phone. Already there from step 8.1 and still passing: a push made to fail is tried again later and sent
  once, with one notification row and one booking (no second notification or business action); an event that keeps
  failing is given up after the last try.
- *Two browsers (Playwright, `e2e/live.spec.ts`):* customer and worker (Sita) side by side; the worker accepts and
  starts travel and the customer's open page changes by itself (no reload — the test fails on any reload), the bell
  count changes; chat both ways with "Seen"; another company's admin gets "We couldn't find this" for the chat and
  403/404 from the API for the messages, the job and the booking. The booking is cancelled at the end.
- *Emulator (Maestro):* new flows for chat both ways between the two apps (checked as stored on the server too),
  the customer's notification list, and the address pin from the phone's location — refused first (address unchanged,
  no pin), then allowed once (pin 27.7008, 85.318798 saved). The provider build was rebuilt with `expo-location`.
**Found and fixed:**
- *Apps — keyboard covered the bottom of every screen.* The apps are drawn edge to edge, so Android no longer shrinks
  the window for the keyboard: the chat's message box and Send (and any form's bottom button) sat behind the
  keyboard. `Screen` now wraps its content in `KeyboardAvoidingView` (padding), so the screen ends above the
  keyboard. Checked on the emulator.
- *Server tests:* two SMS tests counted every SMS row since the test began, including one for an event the real
  server had left unsent in the dev database; they now count only rows for the people the test made.
- *Maestro flows (7.7 and new):* Maestro's `launchApp` allows every permission unless told otherwise; the React
  Native development warning bar can cover bottom buttons (closed by `dismiss-dev-warning.yaml`); a typed text also
  matches its own input box (the chat flows wait for the box to empty); on the now longer booking form the photo
  choices open below the screen's edge (scrolled to first); a link sent while a development build is loading is lost.
**Not checked here (unchanged):** a real phone push and the iPhone build (owner's Expo, Firebase and Apple accounts,
KI-034); a real SMS gateway (OD-15); production map tiles (KI-036).

Why: D-095 step 8.8; ROADMAP Phase 8 exit.

### D-104 | 2026-12-23 | ACCEPTED (owner handed approval to Claude, as D-068) — Phase 9 step plan: payments, ledger and reconciliation
**Starting point (checked 2026-12-23).** Bookings already keep what money needs: the commission percent in force at
booking time, the final amount, cash or online, the visit / inspection fee and any cancellation fee — but nothing is
charged, recorded or paid out yet. The design is ready and approved: tables `pay.*` and `prv.PayoutAccounts`
(SCHEMA_TABLES §7, §4), the 11 ledger postings L-1…L-11 with a worked example (API_PAYMENTS_ADMIN_SUPPORT §2), the
customer / provider endpoints (§1, §3) and the admin money endpoints (§11 refunds, payments, payouts). None of these
tables exist yet.

**Rules kept (no change):** online payment only **after** the customer confirms completion, so the platform never
holds money before the work (D-010, FR-PAY-005); a payment is Paid only after the server checks it with the payment
company — a browser or app redirect is never trusted (FR-PAY-003); duplicate callbacks never make duplicate records
(FR-PAY-004); every money movement is an append-only, balanced ledger journal, corrections are reversals
(FR-PAY-007); commission only on job price and inspection fees, never on cancellation / visit fees (FR-PAY-018);
fault-based refunds (FR-PAY-017); weekly payouts Friday–Thursday, accounts reviewed before the first payout
(FR-PAY-020/022); admins never record payments, they resolve mismatches (FR-PAY-023).

**Open items and how this plan handles them.**
- *eSewa or Khalti (OD-03b)* needs the owner's merchant account. The online part is built behind one
  `IPaymentGateway` (start, verify, check callback, refund, daily report). Development and tests use a **test
  gateway** inside the API (a fake checkout page that can succeed, fail, be abandoned or change the amount — only in
  Development). The real eSewa or Khalti adapter is one step (9.9) done once the owner chooses and has sandbox keys;
  until then every other part is complete and tested.
- *Inspection-fee timing and fee amounts (OD-04b):* amounts are the admin-set values already on each service; an
  inspection fee is collected with the job payment at completion, or alone if the booking ends after inspection
  (FR-PAY-025). No VAT; receipts are not tax invoices (OD-04).
- *Legal review before any fund-holding (roadmap exit):* online money lands in the platform's merchant account until
  the weekly payout. That is collecting for providers, which needs the legal review and an authorised payment
  partner (PROJECT_CONTEXT, D-008) **before real money is taken**. Recorded as an owner gate (KNOWN_ISSUES); the code
  never takes real money while only the test gateway exists.
- *Receipts as PDF:* no PDF library is approved; receipts are JSON for the apps plus a printable website page (the
  browser's "Save as PDF"). A PDF file can come later if needed.
- *Admin screens* belong to Phase 10 (admin portal). This phase builds and tests the admin money **API**
  (refunds, mismatches, payouts, settlements, account review); the screens follow in Phase 10.

**New tools.** None. Payout account numbers are encrypted with .NET's built-in AES-GCM, key in `dotnet user-secrets`
(`Payments:AccountKey`), only the last 4 digits stored in clear.

**Steps.**
- **9.1 Money tables and the ledger (server).** Migration 021: `pay.Payments`, `PaymentTransactions`,
  `LedgerAccounts` (+ platform accounts), `LedgerEntries` (append-only trigger), `Commissions`, `Refunds`,
  `PayoutRuns`, `Payouts`, `CashCommissionSettlements`, `ReconciliationExceptions`, `pay.ReceiptNumberSeq`,
  `prv.PayoutAccounts`. One posting service that refuses an unbalanced journal, reversals that point at the lines
  they undo, and a nightly check that flags any unbalanced journal. Tests: every L-row of §2 sums to zero, the worked
  example, reversal + correction gives the corrected balance, the nightly check finds an injected bad journal.
- **9.2 What is owed, and cash (server).** When a booking is Completed a Pending `BookingPayment` item, the
  commission row and journal L-1 are written in the same save; a cancellation fee makes a `CancellationFee` item and
  L-1v. `GET /bookings/{id}/payment`, `PUT /bookings/{id}/payment-method`, `POST …/cash/record` (provider, from
  WorkSubmitted), `POST …/cash/confirm` (customer, when confirming completion) → Paid (L-3) or CashMismatch;
  receipt numbers `RC-10001…`, `GET /bookings/{id}/receipt`; notifications `payment.*`; open dispute → 409.
- **9.3 Online payment flow (server).** `IPaymentGateway` + test gateway; `POST /payments/initiate` (amount never
  from the client), `POST /payments/{id}/verify`, `POST /payments/webhook/{provider}` (signature check, unique
  provider reference); Paid only after verify (L-2); amount differs → not Paid + reconciliation exception; the
  Failed rule (FR-PAY-024); "try again" and "pay in cash instead". Tests include the same callback ten times → one
  journal, and a redirect saying "success" while verify says failed → not Paid.
- **9.4 Provider and company money (server).** Earnings per booking (gross, commission, net, payment and payout
  status), summary with commission owed, payouts and their bookings, payout account (encrypted, masked, PendingReview,
  payouts held meanwhile), company earnings and simple reports.
- **9.5 Refunds and mismatches (admin API).** Refund list / detail / approve / decline / record manual transfer, fault
  rules L-6a / L-6c / L-6b / L-7, online refunds through the gateway; cash mismatch resolution (accepted amount,
  L-11 re-basing); payment list / search / detail with transactions and ledger. Permission-checked and audited.
- **9.6 Weekly payouts and settlements (admin API).** Prepare a Friday–Thursday run (Draft), approve, record each
  transfer (L-9, cash commission deducted L-8), mark failed (L-11), close; disputed bookings and accounts under
  review held; cash commission settlements (L-10); balances and per-provider statements; payout-account review.
- **9.7 Reconciliation (server).** Daily job compares the platform's online payments with the gateway's report
  (the test gateway gives one) and records MissingOnPlatform / MissingAtProvider / AmountMismatch / StatusMismatch;
  cash mismatches listed too; admin list and resolve (§11).
- **9.8 Website and apps.** Customer: what is owed on the booking, pay online (test gateway in development) with
  "still checking" / "try again" / "pay in cash instead", cash amount confirmed with completion, receipts (printable
  page on the website). Provider: record cash received, earnings, payouts, payout account. Both apps the same where
  the screen exists (C-19, C-20, P-20, P-21).
- **9.9 Real payment company (waits for OD-03b).** eSewa or Khalti adapter against its sandbox with the owner's test
  keys (secrets in `dotnet user-secrets`), checked end to end. Skipped, and listed as not done, if the owner has not
  chosen by the exit check.
- **9.10 Exit check.** Backend tests; duplicate callbacks / verify / cash record don't duplicate the ledger; success
  only after verification; a full week: cash and online bookings, a refund, a payout run, reconciliation with no
  unexplained difference and every journal balanced; Playwright (pay, receipt, earnings) and Maestro (pay, cash,
  earnings). The legal-review gate stays open for the owner.

Why: ROADMAP Phase 9; FR-PAY-001…025, D-010, D-014; owner's hand-over of approvals (D-068).

## D-105 — Money tables and the ledger (step 9.1 done)
Date: 2026-12-23. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- Migration 021 (`Database/Scripts/021_Payments.sql`) adds the `pay` schema as designed in SCHEMA_TABLES §7 and
  `prv.PayoutAccounts` (§4), with these small changes from the design:
  - The payment company column is called `Gateway` (with `GatewayReference` for its reference) and also allows
    `TestGateway`, the development stand-in of D-104; eSewa and Khalti stay the real choices (OD-03b).
  - `pay.Payouts.PayoutAccountId` may be empty, but only on a Held line (a provider with no accepted account yet,
    FR-PAY-020) — a check rule enforces it.
  - Extra check rules: online items name their company and cash items never have a "verified" time; recorded and
    confirmed cash come with who / when; a paid item has a receipt number and paid time; a payout's amount is gross
    less deductions; a paid payout has its transfer reference; a payout run is exactly 7 days; a settlement taken
    from a payout is linked to it; a ledger line can be reversed only once (filtered unique index).
  - The six platform ledger accounts (PaymentClearing, CustomerReceivable, PlatformCommission, RefundsPayable,
    PlatformBank, PlatformRefundExpense) are added by the migration; a provider's three accounts are made on first
    use by one SQL statement (`ILedgerAccounts`).
- `Ledger` (Application/Payments) writes journals: lines are added to the caller's pending changes and saved with
  the business change in one save; a journal is refused unless debits equal credits, every line is positive with at
  most 2 decimals, and provider accounts name a provider (platform ones don't). Corrections are `ReverseAsync`
  (mirror lines pointing at the originals) followed by the right posting; a second reversal is refused.
  `pay.LedgerEntries` and `pay.PaymentTransactions` are append-only (triggers).
- `LedgerCheck` finds journals whose debits and credits differ and logs each as critical; `LedgerCheckWorker` runs
  it every 24 hours (settings `Payments:LedgerCheckEnabled`, `Payments:LedgerCheckIntervalHours`).
- The repo's Python trigger tool could not run on this PC (no Python installed); the same trigger SQL was added by a
  one-off script and `DatabaseModelTests` confirm it matches `AppendOnlyTables.cs`.

Why: D-104 step 9.1; FR-PAY-007 (double entry, no edits), API_PAYMENTS_ADMIN_SUPPORT §2.

## D-106 — What is owed, and cash (step 9.2 done)
Date: 2026-12-23. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- The server makes payment items only from the booking's own amounts (`BookingCharges`):
  - Completed (code, app confirmation): a `BookingPayment` item for the final price and, for an inspection booking,
    a separate `InspectionFee` item — both with commission at the booking's saved percent; one `pay.Commissions`
    row for the booking (gross = both items); journal L-1 per item. Nothing for a free follow-up (price 0).
  - Cancelled with a fee the customer caused (customer cancel after travel; turning down a price after inspection /
    on-site): a `CancellationFee` item, no commission (FR-PAY-018, FR-PAY-025), journal L-1v. Free cancellations and
    provider / system cancellations owe nothing.
  - Items are saved inside the booking's transaction before their journal so ledger lines point at them. Each item has
    a server-made key `{booking}-{purpose}-{try}` (unique), so the same item can't be made twice.
- Cash (`CashPayments`): the worker records from hand-in (the item is made then if needed) or for a fee on a
  cancelled booking; the customer confirms once the job is complete (with `confirm-completion`'s
  `cashAmountConfirmed` for the job price, or `POST …/cash/confirm`). Equal amounts → Paid, receipt number
  `RC-10001…` (sequence) and journal L-3; otherwise CashMismatch, an Open `ReconciliationExceptions` row, no ledger,
  nobody penalised. An inspection fee's cash is recorded and confirmed with its own purpose.
- `PUT /bookings/{id}/payment-method` changes the booking's choice and any unpaid item (and how commission is
  collected); refused when paid, when cash is already recorded, or while an online try is waiting for its check.
- Endpoints: `GET /bookings/{id}/payment`, `PUT …/payment-method`, `POST …/cash/record` (worker), `POST …/cash/confirm`,
  `GET …/receipt` (JSON; the website prints it — no PDF library, D-104). Open dispute → 409 `DISPUTE_OPEN`.
- Notifications: `payment.cash-recorded` (customer), `payment.paid` (both sides), `payment.cash-mismatch` (both),
  `payment.method-changed` (provider). As for every event, the person who did it is not told.
- Not in this step: the fraud flag for repeated cash mismatches (FR-TRS-004, needs the Phase 10 fraud-flag table);
  admin cancellations marked customer-caused (Phase 10 admin booking tools) — both listed in KI-039.

Why: D-104 step 9.2; FR-PAY-001/002/008/016/018/021/025, API_PAYMENTS_ADMIN_SUPPORT §1–2.

## D-107 — Paying online with the test gateway (step 9.3 done)
Date: 2026-12-23. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- `IPaymentGateway` (start a checkout, the company's own check, read a signed callback). The only one is
  `TestPaymentGateway`: works only in Development, keeps checkouts in memory, signs callbacks (HMAC-SHA256, header
  `X-Signature`) with a key made fresh at each start — no key in Git or settings. Its fake checkout page
  (`/api/v1/test-gateway/checkout/{id}`) offers: pay, payment fails, cancel, pay a different amount. eSewa / Khalti
  replace it in step 9.9 (OD-03b).
- `POST /payments/initiate` (amount never from the client — unknown fields are refused), `POST /payments/{id}/verify`,
  `POST /payments/webhook/{provider}` (anonymous, signature checked). Return addresses must start with a configured
  prefix (`Payments:ReturnUrlPrefixes`; set for localhost and the app links in Development only).
- An item is Paid only when the company's check says Completed with exactly the amount due: receipt number, journal
  L-2, `payment.paid`. Whatever comes second (verify after callback, callback after verify, repeats) finds it Paid
  and writes nothing. Completed references are stored once per kind (unique index); a repeated callback is answered
  200 and ignored; all changes happen under the provider's lock.
- Failed at the company → item stays Pending (try again / pay cash). Cancelled at the checkout → item Failed
  (FR-PAY-024); the payment screen shows it with "try again" and "pay in cash", and either makes a new item (key
  `…-2`). A different amount → not Paid, one AmountMismatch reconciliation exception. A callback for an unknown
  checkout → 200 and one MissingOnPlatform exception.
- A try is "open" (no second checkout, no switch to cash) until the company answers or `Payments:CheckoutMinutes`
  (15) pass. Company unreachable → 503 `PAYMENT_PROVIDER_UNAVAILABLE`, nothing recorded.
- No database change (tables from 9.1).

Why: D-104 step 9.3; FR-PAY-003/004/005/013/024, API_PAYMENTS_ADMIN_SUPPORT §1 and §11.

## D-108 — Provider and company money views (step 9.4 done)
Date: 2026-12-23. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- `GET /provider/earnings`, `/provider/earnings/summary`, `/provider/payouts`, `/provider/payouts/{id}`,
  `GET|PUT /provider/payout-account` (policy Provider: individual workers and company admins; members 403, D-016);
  `GET /company/earnings` (with the member, `memberId` filter, summary) and `/company/reports` (CompanyAdmin).
- Rows: one per completed booking from `pay.Commissions` (gross / commission / net at the booking's commission) and
  one per cancellation fee (commission 0). Dates are Nepal dates, both ends included; default the last 30 days; more
  than a year or backwards → 422 `DATE_RANGE_INVALID`.
- Payout status per row: online → `IncludedInPayout` once a payout's L-9 line on ProviderPayable carries the
  booking, else `OnHoldDispute` (open dispute), else `OnHoldAccountReview` (no accepted account, or a change waiting
  for review), else `Pending`. Cash → `Pending` until the cash is confirmed, then `CommissionOwed` until the cash
  commission is settled, then `Settled` (new word; also cash cancellation fees, which owe nothing). **Step 9.6 must
  post L-9 per booking with `BookingId` and `PayoutId`** so this and the payout detail lines work.
- Summary: totals of the range's rows; `cashCommissionOwed` = ledger balance of ProviderCashCommissionDue (all
  time); next payout = the Friday after the current Friday–Thursday week; estimate = online paid nets not yet paid
  out and not held, minus cash commission owed (never below 0); held = disputed or account-review nets.
- Refunds taken back from the provider appear as deductions from their ProviderPayable debits with a refund (step 9.5
  posts them). Payout detail deductions come from the payout's cash-commission and refund-recovery amounts.
- Payout account: account number digits only (6–20), encrypted with AES-256-GCM (.NET built in) using
  `Payments:AccountKey` (32-byte base64 in user-secrets; a test-only key in the test factory), only the last 4 shown;
  every save is a new PendingReview row (an earlier waiting one becomes Replaced; the Active one stays); If-None-Match
  `*` for the first, If-Match (list ETag of Active + PendingReview rows) after; holder name compared with the verified
  worker / company legal name — a mismatch saves with a warning; audit `payout-account.change` with last 4 only.
  Bank transfer only until the wallet choice (OD-03b).
- Company report: completed jobs per member, company-side cancellations, rating (hidden reviews left out), median
  minutes to accept and median hours between first assignment and the slot.
- No database change.

Why: D-104 step 9.4; FR-PAY-008/009/011/014/015/020, D-014, D-016, API_PAYMENTS_ADMIN_SUPPORT §3.

## D-109 — Refunds and payment exceptions for staff (step 9.5 done)
Date: 2026-12-23. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- Refund requests are made by `RefundService.RequestAsync` (paid item, amount ≤ what is left after earlier
  requested / approved / processed / failed refunds, fault Provider or Platform). The dispute resolution screen
  (Phase 10) will call it; until then nothing in the API creates a request. Online items → `ProviderReversal`, cash →
  `ManualTransfer`. Nothing is posted while a refund is only requested.
- `GET /admin/refunds` (status, faultParty filters), `GET /admin/refunds/{id}` (ETag, payment, refund transactions,
  ledger lines, what is still to recover), `POST …/approve` (online only, else 409 `WRONG_REFUND_METHOD`),
  `…/decline` (Requested only), `…/record-manual` (cash only; amount must equal the refund; date not in the future;
  reference only, no account numbers). All with If-Match, idempotency keys and audit rows; open dispute → 409
  `DISPUTE_OPEN`. Permissions: `payments.view` to read, `refunds.approve` to act.
- Fault split: Cr = round(C × R / F, 2) where C is the item's commission. Provider fault L-6a (ProviderPayable R − Cr,
  PlatformCommission Cr), platform fault L-6c (PlatformRefundExpense R − Cr, PlatformCommission Cr); then L-6b
  (online, after the company confirms) or L-7 (manual, from PlatformBank). The item becomes PartiallyRefunded /
  Refunded; the customer is told (`refund.processed`).
- Online refunds use the refund's public id as the company's idempotency key. A refusal or an unreachable company
  reverses the approval journal (L-11) and leaves the refund Failed (503 when unreachable); approving again sends the
  same key, so the money goes back once.
- The `pay.Commissions` row keeps what the booking earned; refunds show as ledger-based deductions in provider
  earnings (D-108), so nothing is counted twice. (The design's "Commissions reduced" is met by the ledger's
  commission reversal.) Booking status → Refunded is set by the dispute resolution (Phase 10), not here.
- `GET /admin/payments` (status list, method, purpose), `POST /admin/payments/search` (booking number, receipt,
  company reference, customer name / phone), `GET /admin/payments/{id}` (transactions, ledger, refunds).
- `POST /admin/payments/reconciliation/{id}/resolve` (`payments.reconcile`): `MatchedNoChange` (no ledger) or
  `AcceptCashAmount` (cash mismatch only): different from what was due → L-11 reverses the item's due journal, L-1
  (or L-1v) is posted on the accepted amount with commission on it, the item and the commission row are re-based; then
  L-3 and a receipt. Resolved twice → 409 `ALREADY_IN_STATE`. `CorrectWithReversal` → 422 until step 9.7. No If-Match
  here yet (the exception table has no row version; the provider lock and the Open check stop double resolving).
- No database change.

Why: D-104 step 9.5; FR-PAY-010/014/017/019/023, API_PAYMENTS_ADMIN_SUPPORT §2, §9, §11.

## D-110 — Weekly payouts, settlements and payout-account review for staff (step 9.6 done)
Date: 2026-12-23. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- A payout run covers one Friday–Thursday week that has ended (Nepal date), else 422 `PAYOUT_PERIOD_INVALID`; one run
  per week (409 `PAYOUT_RUN_EXISTS`). Payout date = the Friday after. The money is sent outside the platform (bank
  transfer); the platform records it. Permissions: `payments.view` to read, `payouts.manage` to act.
- `POST /admin/payouts/runs` builds a Draft from the ledger (`PayoutMath`): per booking, what is still owed on
  ProviderPayable (not counting refund lines). A booking counts when its online item was paid before the week ended and
  nothing on it is still pending or in a cash mismatch. Each provider gets one line: gross, cash commission taken off
  (up to the gross), refund recovery taken off, amount. Lines are Held for an open dispute (only disputed money), an
  account under review, or no account.
- `POST …/approve` needs If-Match and `confirmTotal` equal to the stored total and to freshly worked-out figures,
  else 409 `TOTAL_CHANGED`. `…/lines/{id}/record-transfer` (If-Match on the line, reference and date): checked again
  first — account under review / missing or a newly disputed booking → the line is saved as Held and 409
  `PAYOUT_ACCOUNT_UNDER_REVIEW` / `PAYOUT_ACCOUNT_MISSING` / `DISPUTE_OPEN`. Then L-8 (cash commission, with a
  `DeductedFromPayout` settlement row), L-9 per booking (BookingId + PayoutId, Dr ProviderPayable / Cr PaymentClearing),
  and one L-9 line keeping the deductions (Dr PaymentClearing / Cr ProviderPayable). The line becomes Paid; cash
  commission rows are marked Settled oldest first, as far as settlements in the ledger cover them.
- `…/mark-failed` (reason): Pending → Failed with no ledger; Paid → its journals are reversed (L-11) and it becomes
  Failed, so the money is owed again and the next run carries it. `…/mark-paid` closes the run: 409
  `LINES_PENDING` while any line is pending; else Paid, or PartlyFailed when a line failed.
- Provider earnings count a booking as paid out only while its payout journals are not reversed.
- `GET /admin/payouts/balances` (online unpaid, cash commission owed, recovery pending, held, account status, net) and
  `/balances/{providerId}` (the same rows the provider sees). `GET/POST /admin/payouts/settlements`: cash commission
  received at the office, by bank or wallet; more than owed → 422 `AMOUNT_EXCEEDS_OWED`; posts L-10.
- `GET /admin/payout-accounts` (default PendingReview, oldest first, masked number, held amount),
  `…/{id}/accept` and `…/reject` (If-Match, reason). Accept: the old Active account becomes Replaced and held lines of
  draft runs move to Pending on the new one. Reject: an earlier Active account stays in use (held lines move to it);
  the reason is shown to the provider on their payout-account page (`lastRejected.rejectionReason`, kept in the
  audit row).
- No database change (the payout tables were made in step 9.1).

## D-111 — Daily reconciliation with the payment company's report (step 9.7 done)
Date: 2026-12-23. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- `IPaymentGateway.ReportAsync(day)` gives the company's completed payments for one Nepal day, or null when the
  report is not ready. The test company builds it from its in-memory checkouts and reports only days that began
  after it started (a restart must not make earlier payments look missing); tests can change, drop or add lines.
- `ReconciliationService.RunAsync(day)` matches report lines to online items marked paid that day, by the company's
  transaction id (from the verify / callback rows): equal amount → matched; different → AmountMismatch; platform paid
  but not in the report → MissingAtProvider; in the report but unpaid on the platform (found by transaction or
  checkout id) → StatusMismatch; unknown → MissingOnPlatform. A line paid on the platform on another day counts as
  matched. At most one exception per payment (or per company reference without a payment), so running again adds
  nothing twice. Future days → 422; today is allowed for a "run now".
- Each run is kept as an audit row `reconciliation.run` (reportReceived, matched, differences), because schema
  v1.1 has no run table; the list's `run.matched` comes from it. No database change.
- `ReconciliationWorker` wakes every 6 hours (`Payments:ReconciliationIntervalHours`) and runs each day of the last
  7 (`ReconciliationLookBackDays`) that has no run with a report made after the day ended. Off in tests.
- `GET /admin/payments/reconciliation` (`payments.view`; date, status, type, paging): run summary and items with
  booking number, company reference, both amounts, difference, age and an ETag. Added beyond the API design:
  `POST /admin/payments/reconciliation/run` (`payments.reconcile`, date) to compare a day again now.
- Resolving now needs If-Match (428 without, 412 if changed). The ETag is built from the exception's status, last
  change and id (the table has no row version).
- `CorrectWithReversal` (exceptions with a payment, not cash mismatches; else 422 `RESOLUTION_NOT_ALLOWED`): the
  chosen journal must belong to that payment, not be a reversal and not be reversed already. L-11 reverses it, then
  the same lines are posted again scaled to `correctAmount` (rounded per side, the rounding cent on the largest
  line); the same amount → 422 `NO_CHANGE`. Item amounts and the commission row are not changed by a correction.


## D-112 — Payment screens on the website and both apps (step 9.8 done)
Date: 2026-12-23. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- Customer (website and customer app): the check-work page says what comes next — "pay online next" or the worker's
  recorded cash amount with "is this right? / I paid a different amount" (the amount goes with the confirmation);
  online jobs go to the pay page (C-19) after confirming. The pay page shows what is owed with its lines, lets the
  customer switch between online and cash while allowed, opens the payment company's page, checks the payment on
  return ("still checking" / "check again", "try again", "pay in cash instead") and goes to the receipt (C-20). The
  booking page shows a payment card with the next step and the receipt link.
- Provider: the job page shows each payment with "record cash" (P-16) where allowed; earnings (P-17 / CO-07: this
  week, last week, this month, custom dates; Friday–Thursday weeks), payout details (P-21: payout account add /
  change with the "being checked" state, cash commission owed, payout history). Provider account pages link to both.
- Added beyond the API design: the provider job detail has `payments` (purpose, method, status, amount due, cash
  recorded / confirmed, `canRecordCash`), so the job page needs no extra call. No database change.
- Apps pay in the phone's browser and come back through the app link (`workermarketplace://booking/<id>/pay`); a
  payment page given as a path on the server gets the API host in front. Companies that need a posted form (eSewa)
  are handled in step 9.9; until then the app says to use the website. The app shares the receipt as text (no PDF);
  the website prints it or saves it as PDF with the browser.
- Website header: Earnings is a top tab on wide screens only; on phones it is under Account. Between 1024 and 1279 px
  the header is tighter and the word "Language" is hidden (still read out by screen readers).
- Bug fixed on the server: earnings, the payout cutoff and reconciliation day windows used the computer's time zone
  for the Nepal-day edges, so on a PC not set to Nepal time jobs finished late in the evening fell out of the day.
  They now use `NepalCalendar.StartOfDayUtc`; a test finishes a job at 23:30 and 00:30 Nepal time.
- New error message for `PAYMENT_VERIFICATION_PENDING` ("we're still checking an online payment you started").

## D-113 — Phase 9 exit check passed with the test payment company; real eSewa / Khalti (step 9.9) waits for the owner
Date: 2026-12-23. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- Phase 9 is DONE for everything that does not need a real payment company. Step 9.9 (the eSewa or Khalti adapter)
  is put off until the owner has a merchant / sandbox account and API keys (OD-03b stays open; the owner said on
  2026-12-23 there are no eSewa / Khalti keys yet). Until then online payments use the Development-only test gateway.
  Step 9.9 then only adds an adapter behind the existing gateway interface and repeats the online checks against the
  company's sandbox; the ledger, cash, refunds, payouts and reconciliation do not change.
- The legal-review gate stays open for the owner: no real money is taken before it (KI-038).
- Exit check (D-104 step 9.10), with evidence in PROGRESS_LOG session 76:
  - Duplicates: existing server tests show repeated signed callbacks, repeated verify calls and repeated or
    wrong-time cash steps write to the books once; "paid" only after the payment company's own check.
  - A full week in one server test: two online jobs and one cash job for one worker, a Platform-fault refund of
    Rs. 100, reconciliation for the day with no difference on our payments, last week's payout run (Rs. 1,080 earned,
    Rs. 60 refund share, Rs. 1,020 paid) approved and transferred, cash commission settled; provider balances end at
    0 and every journal balances.
  - Browser tests (Playwright, `e2e/payments.spec.ts`): pay online → receipt; worker records cash → customer
    confirms the amount → earnings and payout details. Phone app flows (Maestro, `maestro/payments.sh`): pay online,
    record cash, confirm cash, earnings, then the server confirms both jobs are Paid.
- Fixed during the check:
  - Apps: after confirming cash (customer) or recording cash (worker) from a link or notification, "back" could land
    on an unrelated screen (another booking's receipt). Both now return to that booking's page (`router.dismissTo`).
  - Website: leaving a page while its map was still zooming threw an error (map zoom animation turned off).
  - Website: on 360 px phones the provider header (name with the Provider badge, bell, language) was 26 px too wide;
    the header items sit closer together on phones.
  - Website: the "get quotes" form loads the service and the saved addresses at the same time (was one after the
    other).
  - Test scripts: the worker screen sweep waits for the job list itself instead of a quiet network, and covers the
    new Earnings and Payout details pages; the slowed-down loading check allows 20 seconds for pages with chained calls.


## D-114 — Phase 10 step plan: admin, trust and support
Date: 2026-12-23. Status: ACCEPTED (approved on the owner's behalf, D-068). Work starts on the owner's "start".

**Starting point (checked 2026-12-23).** The design is ready and approved: 19 admin screens and 2 support screens
(SCREEN_SPECS_ADMIN_SUPPORT, AD-01…AD-19, SP-01, SP-02, with the permission map), the admin and support endpoints
(API_PAYMENTS_ADMIN_SUPPORT §4–§16) and the tables (SCHEMA_TABLES §9, §11). Already built on the server: staff sign-in
(email + password + phone code) and the first-admin setup, the audit log table (`ops.AuditLogs`, written by existing
admin actions), the KYC queue and decisions (§5), catalog, pricing and commission (§6), payments, refunds,
reconciliation, payouts, settlements and payout-account review (§11, §12), and customer dispute cases (`trs.Cases`).
Not built: users / providers / bookings oversight, case handling by staff and support (what is left of KI-022), fraud
flags and restrictions, review moderation, settings and areas, reason codes, dashboard, reports, audit search, staff
management, and **no admin website at all**.

**Rules kept (no change):** every admin action needs a named permission and the server checks it (the website only
hides buttons); every sensitive action asks for a reason and is written to the audit log with who, when, what record
and IP (NFR-SEC-004); support agents see only cases assigned to them, with limited booking details (FR-ADM-006);
staff read booking chat only through a dispute or complaint case (FR-ADM-011, D-018); penalties come from resolved
outcomes, never raw complaint counts, and automatic rules only raise flags for a person to look at (FR-TRS-003/004);
suspending a provider stops new bookings, existing ones continue unless an admin cancels them (FR-TRS-007/008);
timer changes apply to new items only (FR-ADM-012); free-text searches go in a POST body, never in a URL; admin
website in English only (D-026).

**Where the code goes.** The admin website is a separate web app, `Frontend/admin`, as D-067 planned, so staff
sessions and screens never ship with the customer / provider site. Same tools as `Frontend/web` (React + Vite +
TypeScript, TanStack Query, React Router, vitest, oxlint, Playwright); the design tokens are copied, as the phone apps
did. Pages load lazily with skeleton loaders. Desktop-first (`lg`, sidebar), usable at tablet width (`md`). CSV
exports are written by the server as plain text. **No new tools.**

**Open items and how this plan handles them.**
- *Raising a case for a user (I-03)*: not designed, so not built; staff can add notes and request information.
- *Retention periods (OD-09), SMS gateway (OD-15), payment company (OD-03b), fee amounts (OD-04b)*: the settings page
  shows them as read-only "decided later" fields; nothing waits on them.
- *Real staff accounts*: the owner creates the first admin with the existing first-admin setup; development uses a
  seeded test admin and a test support agent (never in production data).

**Steps.**
- **10.1 Staff, permissions and audit (server).** Staff list / create / edit permissions / deactivate / reactivate /
  reset-password link (§15), permission catalogue, `cases.assign` (FR-ADM-010); audit log list, search and detail
  (§13). Test: a sweep over every admin and support action checks it is refused without its permission and leaves
  one audit row with it.
- **10.2 Users, providers and bookings (server).** Migration 022 (`trs.AccountRestrictions`, `trs.FraudFlags`,
  `trs.CaseRecommendations`, `trs.DisputeResolutions`, `trs.DisputeOutcomes`, `ops.SystemSettings`,
  `ops.ProductEvents`). User search / detail / reveal phone once / restrict / suspend (optional safety cancel) /
  reactivate; provider and whole-company suspend / reactivate (FR-ADM-014); skill-check badges and revoke
  (FR-TRS-009); admin booking list / search / detail (timeline, quotes, payments) / cancel with reason / complete
  manually (§7, §8).
- **10.3 Cases, disputes and support (server).** Admin case queue, search, detail, evidence, chat through the case,
  notes, request info, start review, reject, close, assign (single and bulk), resolution preview and resolve with
  combined outcomes (rework, refund through the existing refund service, price reduction, back to Completed, release
  of payout holds) (§9). Support: my cases, limited case view, notes, request info, recommend, escalate (§16). Finish
  the rest of KI-022 (case notifications, the 48-hour completion follow-up case).
- **10.4 Trust and safety (server).** Fraud flags: manual flags with notes and close; basic automatic rules (many
  cancellations, repeated cash mismatches, many failed sign-in codes) that raise a flag only (FR-TRS-004). Review
  moderation: list, search, detail, hide / unhide reviews and provider replies (§10).
- **10.5 Settings, dashboard and reports (server).** Settings with history (timers, sign-in limits, response windows;
  new items only) wired into the existing places that use them; areas enable / disable (no new bookings in a disabled
  area, FR-TRS-007); reason codes (also Nepali labels, KI-016); dashboard (needs-action queues, KPIs, active bookings
  by status; FR-ADM-001); reports with CSV export (bookings, revenue and commission, cash vs online, refunds, provider
  performance, pilot metrics; FR-ADM-008); first-party product events (FR-ADM-013, no third-party trackers).
- **10.6 Admin website: shell and first screens.** `Frontend/admin`: staff sign-in (A-05), sidebar by permission,
  "You don't have access" page, sensitive-action dialog (reason, logged notice, If-Match, Idempotency-Key), data
  tables; dashboard (AD-01), KYC queue and decision (AD-02, AD-03), catalog, pricing and commission (AD-04…AD-06).
- **10.7 Admin website: people, bookings, cases and trust.** Users / providers / companies (AD-07), bookings (AD-08),
  cases, disputes and resolution (AD-09…AD-11), fraud flags (AD-12), review moderation (AD-18), support screens
  (SP-01, SP-02).
- **10.8 Admin website: money, reports and settings.** Payments and reconciliation (AD-17), payouts, settlements and
  payout accounts (AD-19), refunds (in AD-11 / AD-17), reports (AD-13), audit log (AD-14), settings and areas (AD-15),
  staff and permissions (AD-16).
- **10.9 Exit check.** Sensitive actions refused without permission and audited (the 10.1 sweep over every action);
  a support agent cannot open an unassigned case or see more than the limited fields; one dispute traced end to end
  (problem report → case → resolution → refund → payout hold released → ledger balanced); dashboard and report totals
  equal what the bookings and ledger say; Playwright on the admin website (every screen at desktop and tablet size,
  loading / error / offline / no-access states, one KYC approval, one dispute resolution, one restriction with its
  audit row). Phone apps: only what changes for users (restriction notice A-06, case status) is checked on the
  emulator.

**Order and size.** 10.1–10.5 are server steps (each with its tests and the API contract kept), 10.6–10.8 the
website, 10.9 the check. Roughly 2–3 weeks, as the roadmap says. Each step is committed and recorded as it finishes.

## D-115 — Staff management, permission catalogue and audit log search (step 10.1 done)
Date: 2026-12-23. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- Built as designed (§13 audit log, §15 staff): permission catalogue (25 codes with group and role), staff list /
  detail with permission history and open cases / create / edit / deactivate / reactivate / reset-password link, audit
  log list (Kathmandu date range required, at most 92 days), search by IP or text in a POST body, and detail. No
  database change: the tables already existed.
- Safeguards: a staff member can't edit, deactivate or reset their own account (the whole edit is refused, not only
  permission changes); support agents get exactly the three support permissions, admins at least one admin permission
  and none of those; the last active holder of `staff.manage` can't lose it (through the API this can't happen,
  because the caller always holds it too — the check stays as a guard).
- Small differences from the API design: create and edit answers put the staff member under `staff`
  (`{ staff: {...}, setupLinkSentTo, ... }`, `{ staff: {...}, added, removed }`); `audit.view` rows record which
  filters were used but never the IP address or words searched for; lists show `103.10.x.x`, the detail the full IP;
  phone numbers inside before / after summaries are masked (`98XX-XXX-678`).
- Staff emails: set-up and reset links go out through the outbox as their own rows (channel Email) and the row's text
  is wiped once sent, so the token is never kept. No email service is chosen yet: in Development emails go to
  `%TEMP%\WorkerMarketplace\dev-email.txt`; elsewhere creating, reactivating or resetting staff answers 503 until
  one is set up (KI-046). The link points at the admin website, setting `Staff:AdminSiteUrl`
  (`http://localhost:5174` for now; the site comes in step 10.6). The first admin is still made with the setup
  command, which prints the link.
- Sweep test (`AdminAccessSweepTests`): every admin and support endpoint must name a staff permission and answer 403
  to staff who have every permission but that one; every admin action that changes something must be listed with the
  audit entry it writes, and that entry must be written somewhere in the application code. New endpoints in steps
  10.2–10.5 must be added to that list.

## D-116 — Admin users, providers and bookings; migration 022 (step 10.2 done)
Date: 2026-12-23. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- Built as designed (§7, §8): user search (POST body; phone in any format, public id, name or last digits; staff
  never listed), user detail (`include=cases,payments,flags`; payments only with `payments.view`, flags only with
  `fraud.manage`), show a phone once (reason, `Cache-Control: no-store`, the audit row never holds the number),
  restrict / suspend / reactivate an account, provider and company search / detail (money only with
  `payments.view`, no KYC documents) / suspend / reactivate, admin booking list (non-personal filters in the URL,
  including "waiting for confirmation ≥ N hours" and "company job unassigned within N hours"), booking search (POST
  body), booking detail (timeline, quotes, price, payments, cancellation, related cases / bookings / reviews / flags,
  photos; address only once accepted; no chat), admin cancel and manual completion. Viewing a user, provider or
  booking writes an audit row. Skill-check badges already existed (step 3.3b) and are unchanged.
- Migration 022 (`Database/Scripts/022_TrustAndSettings.sql`, applied to dev): `trs.AccountRestrictions`,
  `trs.FraudFlags`, `trs.CaseRecommendations` (append-only), `trs.DisputeResolutions`, `trs.DisputeOutcomes`,
  `ops.SystemSettings` (SQL Server keeps every past value), `ops.ProductEvents` (append-only); 7 `restriction` and 8
  `admin-cancel` reasons. Small additions to the table design: `AccountRestrictions.PublicId` (the API returns a
  restriction id) and a filtered unique index so only one restriction is in force per account. Setting value types
  are stored as the design says (`int`, `decimal`, `bool`, `string`). Only the restriction table and the reasons are
  used now; the others are for steps 10.3–10.5.
- Rules: an admin can't act on their own account, nor on their own customer account with the same phone (T-18).
  Restrict only from Active; suspend from Active or Restricted (the restriction is lifted and a suspension row
  started); reactivate only from Restricted / Suspended. Suspending ends the person's sessions; afterwards their
  calls answer 403 `ACCOUNT_SUSPENDED` except paying and support (as before). The person is told with the reason
  unless "tell user" is off; reactivation always tells them. These account notices are written straight into the
  person's notification list (not through the booking notification rules).
- Safety suspension (reason `safety-concern`) must cancel the person's or provider's active bookings (422
  `SAFETY_CANCEL_REQUIRED` otherwise) and needs `bookings.cancel` (403). Bookings that can still be cancelled
  (before work starts) are cancelled with no fee for anyone, reason "provider / customer suspended for safety", one
  `booking.cancel` audit row each; bookings already in progress, handed in or disputed carry on and are counted as
  "continuing" (an admin cannot cancel work in progress — a dispute handles it).
- **Changed (FR-TRS-008):** a suspended provider takes no new work (out of search, can't accept, quote or answer
  requests — unchanged) but can now still do the job steps of bookings it already has (travel, codes, work, hand-in,
  cash). Before, the job steps also required "Approved". Member and owner accounts are not changed.
- Admin cancel: allowed until work starts; once the worker has set off the admin must say whether the customer caused
  it (422 `customerCaused` REQUIRED); only then is a fee due (visit fee, or inspection fee) with the existing
  CancellationFee item and L-1v journal; otherwise no fee and no ledger lines. `CancelledByRole = Admin`.
- Manual completion: only `WorkSubmitted`, no open dispute, at least 48 hours after hand-in (409
  `MANUAL_COMPLETE_NOT_ALLOWED`), with this booking's completion follow-up case (422 `FOLLOW_UP_CASE_REQUIRED`). It
  runs the same completion steps as a customer confirming (commission, L-1, payment item Pending, job counted,
  `booking.completed` notifications), history action `complete-manual`. The 48 hours are a constant until the settings
  page (step 10.5) wires in `completion.followup-hours`; the follow-up case itself is created in step 10.3.
- All eight new changing endpoints are in `AdminAccessSweepTests` (permission and audit).

## D-117 — Admin and support case handling; migration 023 (step 10.3 done)
Date: 2026-12-24. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- Built as designed (§9, §16): admin case queue (tabs, filters, sorts), search (POST body), detail (activity with
  internal notes, SLA, recommendations, payment summary with the money outcomes that apply, allowed actions), evidence
  (booking timeline, quotes, payments, cancellation, photos; not for support contacts), chat through a dispute or
  complaint (audit row `chat.access`, notice shown), internal notes, request information (status "awaiting
  information", answer due 18:00 Kathmandu time on the chosen day), start review, reject, close (support contacts and
  completion follow-ups only — a dispute is settled with resolve, 422 `WRONG_CASE_TYPE`), assign one or up to 50
  cases (the agent must be active staff with `cases.assigned`, 422 `NOT_A_SUPPORT_AGENT`), resolution preview and
  resolve. Support agents: their own cases only (another agent's case is 404), limited booking view (no phone, address
  or documents), chat with `chat.read-for-assigned-case`, notes, request information, recommend
  (`trs.CaseRecommendations`), escalate. Every changing action writes an audit row and is in `AdminAccessSweepTests`.
- Migration 023 (`Database/Scripts/023_SupportEscalationReasons.sql`, applied to dev): 5 `support-escalation`
  reasons. No table changes.
- Resolve and reject need the booking to have ended (Disputed, Completed, Refunded or Cancelled; 409
  `BOOKING_STILL_ACTIVE` otherwise). Ending a dispute on handed-in work runs the normal completion steps (commission,
  L-1, payment item Pending, history action `resolve-dispute`, `CompletionMethod = AdminManual`); a booking
  disputed after completion goes back to Completed. `HasOpenDispute` is cleared, which releases the payout holds.
- Outcomes combine: NoAction alone; FullRefund or PartialRefund (through the existing refund service, refund
  Requested, linked to the case, then approved on the refund screen as before); PriceReduction (only before any
  money is paid); Rework; provider / customer penalties are recorded in the resolution note. A refund or reduction
  needs a fault party. A booking that was Completed and refunded becomes Refunded; a refund on a Cancelled booking
  leaves it Cancelled.
- Price reduction: complete first (L-1 on the full price), then reverse that journal (L-11) and post L-1p (provider
  fault: the provider's share falls by the reduction less the commission on it) or L-1q (platform fault: the provider
  keeps the full-price share, the platform bears the difference as refund expense). Nothing is edited; the commission
  row and the payment item show the reduced price.
- Rework is a free follow-up booking request to the same provider at the same address, linked to the original
  booking (`ParentBookingId`), on the chosen day at the original time; the provider accepts it like any request.
- Case notifications: a new `case.updated` event tells the case's customer / provider about requests for
  information, decisions and closing (and the live `CaseUpdated` event). Staff get no in-app notifications yet.
- Completion follow-up case: the booking timer opens one system case per handed-in, undisputed booking 48 hours after
  hand-in; it is against the customer, who sees it once support writes to them. Admin manual completion uses it.
  A party's reply to a case waiting for information puts it back to "under review".

## D-118 — Fraud flags and review moderation; migration 024 (step 10.4 done)
Date: 2026-12-24. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- Built as designed (§10): fraud flag list (filters by status, source, type, target, severity, dates; with the open
  count for the dashboard card), flag detail (targets, evidence, notes, history, account status), manual flag
  (person, provider and / or booking; type in lower-case-hyphen form, severity, reason), notes (kept in the audit log
  as `fraud-flag.note`; 409 `FLAG_CLOSED` once closed), close as Dismissed or Actioned (If-Match). Review list,
  search (comment, provider or customer name, booking number), detail with moderation history, hide / show a review
  and hide / show a provider reply. All need `fraud.manage` or `reviews.moderate`; every change is audited and in
  `AdminAccessSweepTests`.
- A flag never changes an account, never tells anyone and never affects ranking (FR-TRS-004). Account actions stay on
  the §7 endpoints.
- Automatic rules (run every 15 minutes by a background worker, switched off with the booking timers):
  many-cancellations — a customer who cancelled 3 bookings in 7 days, or a provider (or its team) that cancelled 3 in
  30 days (Medium); cash-mismatch — 2 cash mismatches on a provider's jobs in 30 days (High); otp-failures — 10 wrong
  sign-in codes for one account in 24 hours (Low). One open rule flag per kind and subject; after it is closed only
  later events count. The limits are constants until the settings page (step 10.5). Rule flags are written to the
  audit log with actor System.
- Migration 024 (`Database/Scripts/024_ReviewHideReasons.sql`, applied to dev): 6 `review-hide` reasons. Hiding a
  review or reply needs one of them (422 otherwise); showing again needs only text. The reason is stored on the row
  and on the audit entry (`AuditTrail.Add` now takes an optional reason code).
- Review text is never changed. Hiding or showing a review recalculates the provider's rating from visible reviews
  (existing `ReviewService.RecalculateRatingAsync`) and returns it. Reviews have no row-version column (their table
  only lets the hidden columns change), so their ETag is made from the hidden state of the review and its reply; the
  change itself is a conditional update, so two staff can't both hide the same review.

## D-119 — Settings, areas, reason lists, dashboard, reports and product events (step 10.5 done)
Date: 2026-12-24. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- **Settings with history (§14).** 32 whole-number settings in 6 groups (booking, quotes, sign-in, staff,
  providers, trust), each with a server-set range. Values live in `ops.SystemSettings` (temporal, so every past value
  is kept); with no row the configured value is used. The existing option classes stay: a saved value overrides the
  matching property, so every place that already read an option now reads the current setting without other changes.
  Values are kept in memory for one minute and refreshed at once after a save on the same server. A change applies to
  new items only (bookings, quotes and codes copy the value they used). If the database can't be read, the last
  known (or configured) values are used.
- Two constants became settings in a new `RuleOptions`: `completion.followup-hours` (48, before manual completion and
  the follow-up case — closes that part of KI-047) and the fraud rule limits and windows (closes that part of KI-049).
  Validators that copied a setting once at start-up now read it each time (quote line limit).
- Shown read-only: review, dispute, chat and no-show windows (fixed in the code for now), payout weekday, support
  hours, retention (OD-09), SMS gateway (OD-15), online payment provider (OD-03b).
- **Areas (FR-GEO-003, FR-TRS-007).** List districts → municipalities → wards with covering providers and open
  bookings; disable / enable wards or a whole municipality with a reason (audited). New addresses, searches and
  bookings in a disabled ward were already refused; existing bookings carry on and their customers get an in-app
  notice.
- **Reason lists (D-029, KI-016).** Admins can add reasons (English and Nepali labels both required), relabel,
  reorder and retire them. A code never changes. This gives the way to fill the missing Nepali labels and empty lists.
- **Dashboard (§4, FR-ADM-001).** Needs-action cards with count, oldest age and the list filter they link to; a card
  is left out when the caller can't open its list. KPIs for a range (default last 30 days): new users, completed
  bookings, GMV, cancellations by party, active bookings; active bookings by status. Uses the existing
  `dashboard.view` permission (already seeded), so no migration.
- **Reports (§13, FR-ADM-008).** Seven reports, JSON or CSV, ranges up to 366 Nepal days, filters for category,
  ward, municipality and provider type. Totals only — no phones, addresses or per-person lists. A CSV export is
  audited as `report.export`.
- **Product events (FR-ADM-013).** Recorded by the server, never by a third-party tracker: `search` (first page only),
  `provider-viewed`, `booking-started` (price preview), `booking-submitted` and `quote-request-submitted`. They hold
  ids and counts only. Logged-out visitors are linked only by the app's optional `X-Anonymous-Id`; staff are not
  counted. A failed event save is logged and never breaks the request. `quote-request-started` is not recorded (the
  app has no step the server sees before sending) — KI-050.
- Tests: `AdminOperationsTests` (5); 5 new actions in `AdminAccessSweepTests`.

## D-120 — Admin website: shell, sign-in and the first screens (step 10.6 done)
Date: 2026-12-24. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- **Separate site `Frontend/admin`** (port 5174, the staff CORS origin from D-115) with the same tools as the
  customer site (D-067: React 19, Vite, TypeScript, react-router, TanStack Query, Vitest, oxlint) and no new ones.
  English only (D-026), so no translation library. Same colours (D-077) with a deep navy sidebar (`#141A2E`) and a
  marigold marker on the open entry.
- **Sign-in (A-05):** email + password, then the code sent to the staff member's phone (`app: AdminWeb`); lockout
  minutes from `Retry-After`; "Forgot your password?" says an administrator resets it (no self-service reset in the
  design). `/password/:token` sets a password from the emailed link and never signs in. Signed-out visitors go to
  sign-in and come back to the address they asked for (same-site paths only).
- **Dev cookie split:** browsers share cookies between localhost ports, so the dev server renames the refresh cookie
  (`rt` ↔ `rt_admin`) between the browser and the API. Signing in to the admin site no longer signs a tester out of
  the customer site. Production serves the admin site on its own host, where this is not needed.
- **Shell:** sidebar entries each name their permission and only those the person holds are shown; a screen opened by
  address without permission shows "You don't have access to this" without calling the API. "/" opens the dashboard
  for `dashboard.view`, otherwise the first screen allowed; a support agent (screens come in 10.7) gets a friendly
  "Nothing to show here yet". Screens load on first use with a thin progress bar (owner's loading request).
- **Sensitive-action dialog:** every state change goes through one dialog: consequence, reason list (where the screen
  has one) + text 10–1000, the notice "This action is logged with your name, the time and your IP address.", one
  `Idempotency-Key` per opening (renewed only after a refusal), `If-Match` with the record's ETag, and on 409 / 412
  "This record changed since you opened it" with Reload. KYC reasons use the fixed AD-03 pickers (the server keeps
  the code as free text).
- **Screens:** dashboard (AD-01: range buttons, needs-action cards — only "Pending verification" links for now —
  KPIs, active bookings by status); verification queue (AD-02: type tabs, status / date / re-review / ID-changed
  filters in the address, name / phone search sent in a POST body only) and decision (AD-03: details, documents in an
  in-page viewer with a 5-minute logged link, services, review checks, history, decisions driven by the server's
  `allowedActions`; approval disabled under 18 or with missing documents); categories (AD-04: add / edit, reorder +
  Save order with the list ETag, activate only with a Nepali name); services (AD-05: list by category, reorder, add /
  edit with booking mode and price basis rules); pricing (AD-06: price ranges with "Check impact" listing the
  affected providers before saving, fees, commission with history; first commission sent with `If-None-Match: *`).
- Tests: 24 screen tests (sign-in, shell and permissions, dashboard, KYC queue / decision with headers and conflict,
  catalog, pricing / commission). Checked in the browser against the real API with a local dev admin.
- Gaps carried: KI-051.

## D-121 — Admin website: people, bookings, cases and trust (step 10.7 done)
Date: 2026-12-24. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- **Screens** (all on `Frontend/admin`, loaded on first use, each behind its permission in the sidebar and route):
  users list and detail (AD-07: role tabs, account / verification / joined / flagged filters, provider links, cases,
  flags, restriction history; show full phone number, restrict, suspend, reactivate, add fraud flag); providers and
  companies list and detail (AD-07: owner, company details, team, services, badges, money figures, payout account;
  suspend / reactivate provider); bookings list and detail (AD-08: status tabs, type / payment / provider type /
  dates / open case / unpaid fee filters, timeline, quotes, payments, cancellation; admin cancel, manual complete
  against a completion follow-up case); case queue and detail (AD-09…AD-11: tabs, late-or-at-risk filter, bulk
  assign, conversation with internal notes, booking evidence, logged booking chat, request information, start
  review, reject, close, assign, resolve); fraud flags list and detail (AD-12: close as actioned or dismissed,
  notes); reviews (AD-18: hide / show a review or the provider's reply, moderation history); support agent "My
  cases" and case page (SP-01, SP-02: limited booking view, note, ask for information, recommend an outcome,
  escalate). Dashboard cards now open the case, booking and flag lists with the card's filter.
- **Resolve only after "Check the effect":** the resolve dialog offers only the outcomes the server allows for the
  booking's money state (no money outcome when nothing was paid or is due; no-action alone; at most one money
  outcome; who is at fault for money outcomes; rework note and date), starts from the latest agent recommendation,
  and its "Resolve case" button stays off until the server's preview of the same choice has been shown.
- **Words checked against the server:** dialogs only promise what the server does (for example asking for
  information counts as the first reply and does not pause the timer; nobody is told when a review is hidden or a
  case is assigned; manual complete does not close the follow-up case).
- **Server additions for the screens** (small, no database change):
  - `GET /api/v1/staff/reason-lists/{listCode}` (new policy `AnyStaff`: any active admin or support agent) gives
    a dialog its active reasons; the existing `/admin/reason-codes` needs `settings.manage`, which most staff don't
    have. Unknown list → 422. The KYC decision page now uses the `kyc-decision` list too (its fixed picker had codes
    that were not on the server's list).
  - `GET /api/v1/admin/cases/agents` (`cases.assign`) lists active staff who hold `cases.assigned` with their open
    case counts, for the assign dialog.
  - Booking photos, work evidence, chat photos and case evidence files: staff with `disputes.view` may open them
    (before, only the uploader could), and each such view by someone other than the uploader is written to the audit
    log (`file.view-link`). Other staff and other users still get 404.
- Tests: 39 admin screen tests (15 new); new server tests for the reason lists, agent picker and evidence access.
  Checked in the browser against the real API (session 84).
- Gaps carried: KI-052 (and KI-051 updated).

## D-122 — Admin website: money, reports and settings (step 10.8 done)
Date: 2026-12-24. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- **Screens** (all on `Frontend/admin`, loaded on first use, each behind its permission in the sidebar and route;
  new sidebar groups "Money" and "Admin"):
  - Payments (`/money/payments`, `payments.view`): payments list with status / method / purpose filters and search;
    payment page with amounts, messages from the payment company, refunds and the read-only ledger; reconciliation
    tab (open differences, "Compare a day", resolve as checked / accept a cash amount / correct with a reversal entry,
    `payments.reconcile`); refunds tab (waiting refunds first) and refund page with approve or try again (online),
    record manual refund (cash) and decline (`refunds.approve`).
  - Payouts (`/money/payouts`, `payments.view`): weekly runs (prepare a draft for an ended Friday–Thursday week,
    approve confirming the total, record each transfer or mark it failed, close the run; changes need
    `payouts.manage`); provider balances with holds and each provider's statement; cash commission owed and payments
    received (record a payment); payout account review, accept or reject (`payouts.manage` only).
  - Reports (`/reports`, `reports.view`): the seven server reports with date range, category, district →
    municipality and provider type filters, totals and rows with readable column names, CSV download.
  - Audit log (`/audit`, `audit.view`): last 7 days by default (at most 92), action suggestions, target, actor, text
    and IP search (text and IP go in a POST body, never the address), entry details with before / after values.
  - Settings (`/settings`, `settings.manage`): system settings per group with range checks, old → new list and who
    changed each last; areas (district → municipality → ward with providers and open bookings, switch on / off);
    reason lists (add, edit, switch off; codes never change).
  - Staff (`/staff`, `staff.manage`): list, add (a set-up link is emailed), change name, phone and permissions,
    deactivate, reactivate, send a new password link. A support agent always gets exactly the three support
    permissions; nobody can change their own account here.
- Dashboard payment and payout cards now open the reconciliation tab and provider balances.
- **Report category filter takes the category's public id** (a contract change to D-119, which took the internal
  number that no endpoint gives out). `GET /api/v1/admin/reports/{name}?categoryId=<guid>`; an unknown id → 422
  (`categoryId: NOT_FOUND`). Server test added.
- The bookings list now passes on the ward / municipality filter the "switch off area" result links to.
- **Words checked against the server**: dialogs only promise what the server does (for example accepting a payout
  account releases held lines of draft runs only; a new password link signs the person out and forces a new password;
  customers with bookings in a switched-off area are told their booking continues).
- Tests: 52 admin screen tests (13 new). Checked in the browser against the real API (session 85).
- Gaps carried: KI-053.

## D-123 — Phase 10 exit check passed; cancel a draft payout run; restriction notice on the phones (step 10.9)
Date: 2026-12-24. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- **Exit criteria and evidence** (D-114 step 10.9):
  - Sensitive actions refused without permission and audited: the existing sweep `AdminAccessSweepTests` finds every
    `admin/` and `support/` endpoint, checks each needs its own `Staff:` permission (403 for a staff member holding
    every other permission) and that every changing action writes its audit action. The new cancel endpoint is in it.
  - Support sees only what it may: `AdminCaseTests` (an agent gets 404 for a case not assigned to them; the booking
    view has no phone, address or documents).
  - One dispute traced end to end: new test `A_dispute_is_traced_from_problem_report_to_a_paid_out_week_with_balanced_books`
    (problem report → case → the money held → resolved with a refund the provider is at fault for → refund processed →
    hold lifted, Rs. 180 waiting to be recovered → the next payout pays 540 − 180 = 360 → transfer and close → nothing
    owed, every journal balanced).
  - Dashboard and reports equal the records: new test `Dashboard_and_report_totals_equal_the_lists_and_the_ledger`
    (every card and count equals the list it opens; reports equal the dashboard for the same days; commission equals
    the ledger's commission account).
  - Admin website in a real browser: new Playwright checks `Frontend/admin/e2e` (`npm run e2e`; staff sign-in from
    `WM_ADMIN_EMAIL` / `WM_ADMIN_PASSWORD`, never in Git): 25 screens and the first record of each list at desktop
    (1440×900) and tablet (820×1180) size with no failed load, console error or sideways scrolling; loading, error with
    Retry, offline and no-access states; one KYC approval (a new applicant made through the API), one dispute
    resolution (a cash job reported at hand-in) and one restriction with its audit row (then lifted).
  - Phones: the restriction notice A-06 and case status checked on the Android emulator (Maestro
    `maestro/account-status.yaml`).
- **Two gaps found by the checks, fixed**:
  - The dashboard's "payouts due" card opened the full provider balances list. The balances list now takes
    `?payable=true` (only providers the next payout would pay) and the screen has that filter.
  - `GET /auth/me` always answered `restriction: null` (a Phase 5 placeholder), so no restriction reason could show.
    It now gives `{ reason, since, endsAt }` while an account is restricted or suspended. The reason is the reason
    list's label in the person's language — the admin's written note stays internal (FR-TRS-002).
- **Restriction notice in the phone apps** (A-06 was on the website only): a banner on the home screen of both apps
  while restricted, opening the A-06 screen (reason, what they can still do, support hours, go to bookings / jobs,
  log out). A suspended or closed account opens on that screen instead of home.
- **Cancel a draft payout run (KI-053)**: `POST /api/v1/admin/payouts/runs/{runId}/cancel` (`payouts.manage`,
  If-Match, idempotency key, reason required). Only a draft can be cancelled; its lines are removed (a draft has no
  ledger entries yet), the run stays as "Cancelled" with an audit row `payout-run.cancel` (lines and total before),
  and the week can be prepared again — the one-run-per-week index now skips cancelled runs (migration
  `PayoutRunCancel`, script `025_PayoutRunCancel.sql`). An approved run still can't be cancelled; its lines are marked
  failed one by one. The run page has "Cancel run".
- **Other open admin gaps decided**:
  - Support agents keep seeing only the list of booking photos and case evidence, not the files (KI-052): a file can
    show a home or a document, and the agent works through messages; an admin opens files. Revisit after the pilot
    if agents need it.
  - Photos on the admin booking page, category icons / service images upload, the service card preview and the
    refund recovery list stay open (KI-051…KI-053, low); none blocks the pilot.
  - The old admin shell test now uses a real permission name.
- Phase 10 is DONE. iPhone checks still wait for the owner's Apple account (KI-034); real eSewa / Khalti for OD-03b.

## D-124 — Phase 11 step plan: QA, security and pilot launch
Date: 2026-12-24. Status: ACCEPTED (approved on the owner's behalf, D-068). Work starts on the owner's "start".

**Starting point (checked 2026-12-24).** Every module of the plan is built and checked (Phases 0–10). There is no
CI yet (NFR-MNT-001 asks for a build on every push; GitHub Actions is the agreed tool, PROJECT_CONTEXT). Tests run by
hand on this PC: 498 server tests (442 of them need a real database), web, admin and app tests, Playwright and
Maestro. Not done anywhere: a security review, a load test, a backup and restore drill, monitoring and incident
steps, a production setup. Waiting on the owner: hosting and domain (OD-01, new OD-19), SMS gateway (OD-15), email
for staff links (KI-046), file storage and virus scanner (KI-012), map tiles (KI-036), payment company (OD-03b),
retention periods (OD-09), legal texts and review (KI-013, KI-038, NFR-LEG-001), wards and catalog content (KI-009,
KI-011).

**Rules kept:** no new technologies — checks use what the project already has (.NET, xUnit, Node, Playwright,
Maestro, sqlcmd, GitHub Actions); nothing real (money, SMS, email) is switched on without the owner; secrets never in
Git (CI uses only throwaway test passwords made inside the run); a finding is only "fixed" with a test or a check
that shows it.

**Steps.**
- **11.1 CI on every push.** GitHub Actions: build the server and run every test against a fresh SQL Server
  (container) built from `Database/Scripts` 001→latest plus the development sample data, so the scripts are checked
  too; type checks, code checks, unit tests and builds for the customer website, the admin website and the phone
  app. Runs on pushes to `develop` / `main` and on pull requests.
- **11.2 Missing tests.** Two accepts at the very same moment and other races (assign, payout approve, refund
  approve) — KI-023, NFR-REL-002; an object-level sweep for customer, provider and company endpoints (another
  person's booking, quote, file, case or chat → refused) — NFR-SEC-003; an idempotency sweep over booking and payment
  actions — NFR-REL-001.
- **11.3 Security review** (OWASP Top 10, NFR-SEC-001…008): known-vulnerable packages (server and all three apps, also
  in CI); a secret scan of the whole Git history; security headers (HSTS, content security policy, frame and type
  rules) and cookie flags; CORS; logs never hold codes, tokens or document contents (a test); file uploads (real type,
  size); rate limits on sign-in, codes, search and booking; raw SQL and SSRF review. Findings ranked in
  `06_Testing/SECURITY_REVIEW.md`; every critical / high one fixed.
- **11.4 Performance at pilot load** (NFR-PERF-001/002): a Node load script (about 200 people at once: search,
  booking reads, booking requests) measuring 95th-percentile times; fix slow queries; the customer website's first
  screen timed in Playwright with a slow-phone network.
- **11.5 Backup, restore, monitoring and incidents** (NFR-REL-003, NFR-OBS-001): daily backup scripts; a restore drill
  into a throwaway database with checks (tables, row counts, ledger balanced, migration history) and the time it took
  (RTO ≤ 8 h, RPO ≤ 24 h); health and log checks; incident steps (database restore, SMS or payment company down,
  suspected data leak) in `07_Deployment`.
- **11.6 Production setup.** Production settings (development-only parts off: fake SMS, sample data, test payment
  company, dev files), release builds of the server, websites and Android apps (signing key never in Git), and a
  deployment guide. The real server, domain and outside services wait for the owner (OD-19 hosting is new).
- **11.7 Pilot readiness.** Retention periods (OD-09) as settings with a cleanup job once the owner decides them;
  the legal texts slot in (KI-013); wards and catalog content loaded (KI-009, KI-011); a pilot checklist for the
  owner (staff accounts, support hours OD-16, the pilot metrics report already built, feedback through support
  cases).
- **11.8 Limited pilot** (owner): a small group of providers and customers; weekly look at the pilot report and
  cases; fixes.
- **11.9 Exit check:** no open critical / high security issue · restore shown · bookings and payments reconcile ·
  support and disputes working.

Steps 11.1–11.5 need nothing from the owner. 11.6 and 11.7 can be prepared but finish only with the owner's
choices; 11.8 is the owner's.

## D-125 — How races, access to others' records and repeated requests are tested (step 11.2)
Date: 2026-12-24. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision:
- **Race tests** (`Races/RaceTests.cs`, KI-023 closed): the test server can now run in "committed" mode — every
  request on its own connection, changes kept — so requests truly run at the same moment and the database's own locks
  and unique rules are what is tested. They run only against a THROWAWAY database named in `WM_RACE_DB` (built from
  the scripts; never the development database, because rows are left behind). CI builds one. Five tests: five accepts
  of one request; five customers asking one worker for the same time; one booking request sent five times with one
  key; a payment confirmed by the customer and the payment company's callbacks together; a refund approved three times
  together. Rule for each: no server error, and the result is as if they came one after another.
- **Access sweep** (`Api/OwnerAccessSweepTests.cs`, NFR-SEC-003): every customer, provider and company endpoint with a
  record id, called by another customer and another worker on a customer's real records (booking, address, case,
  request for quotes, quote, payment, photo, chat message, notification, session). Reads must answer 403 / 404;
  changes must be refused (400 / 403 / 404 / 412 / 422 / 428) and the records unchanged. Public ids (catalog,
  profiles, slots, payment pages, links by token, reason lists) are skipped; records the sweep doesn't build
  (company members and invitations, applications, payouts, reviews, inspection offers, days off) get an unknown id and
  must still be refused. A new endpoint with an unknown id fails the sweep until it is listed.
- **Repeat-safety sweep** (`Api/RepeatSafetySweepTests.cs`, NFR-REL-001): every POST needs an Idempotency-Key unless
  it is listed with its reason — searches and previews, sign-in steps, chat messages (their own message id), payment
  company callbacks (their transaction id), "mark as read", the development payment page.
- Nothing needed fixing: all three found no gap. PUT and DELETE rely on If-Match versions rather than keys (unchanged).

## D-126 — Security review results and what keeps them checked (step 11.3)
Date: 2026-12-24. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision (full list: `Documentation/06_Testing/SECURITY_REVIEW.md`):
- **Packages.** Microsoft packages move from 9.0.15 to 9.0.23 (SignalR fix, CVE-2026-70159), and
  `Microsoft.Bcl.Cryptography` is pinned to 10.0.16 (CVE-2026-128145, pulled in by the SQL Server driver). Central
  "transitive pinning" is turned on, so a version listed in `Directory.Packages.props` also wins when another
  package pulls it in. That is how future security fixes for pulled-in packages are made. The server must run on
  ASP.NET Core runtime 9.0.21 or newer.
- **Real caller address behind a proxy.** The API reads `X-Forwarded-For` / `-Proto`, but only from proxies named in
  `Network:KnownProxies` / `Network:KnownNetworks`, so per-address limits and audit rows see the real caller. With
  nothing configured, the headers are ignored (as before).
- **CSV export.** Cells starting with a tab or carriage return are also treated as possible formulas
  (`Operations/CsvCell.cs`).
- **Accepted:** the phone app's `css-select` / `domutils` high advisories (via `react-native-svg`; the app never parses
  outside SVG or CSS). Moderate advisories in test and build tools are not blocked.
- **CI** now fails on any vulnerable .NET package, and on any high or critical npm advisory in shipped packages that
  is not accepted by name in `.github/scripts/npm-audit.mjs` calls (KI-055).
- The websites' content security policy is set by their web server at hosting (step 12; header text in
  ENVIRONMENT_SETUP).

## D-127 — What "pilot load" means, and the speed fixes it needed (step 11.4)
Date: 2026-12-24. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision (results: `Documentation/06_Testing/PERFORMANCE_REPORT.md`):
- **Pilot load** for NFR-PERF-001 is 200 signed-in customers using the app at once, each pausing 5–15 s between
  visits (about 60 requests a second). The test data is heavier than one pilot ward: 303 workers offering every
  service in every ward, and 5,000+ open bookings. A stress run with 1–4 s pauses (about 190 a second) is kept as
  the headroom check. It is reported but is not the pass rule.
- **Load test** `Tools/load-test/run.mjs` (plain Node, no packages) against a throwaway database. The dev-only command
  `seed-dev-data --load-workers N` adds the extra workers. **Website check** `npm run perf` (Playwright, the built
  site, Lighthouse's 4G and 4× slower processor).
- **Fixes:**
  - Fixed status lists are written into the SQL (`EF.Constant`) in search, free times and booking / job lists. As
    a parameter, SQL Server unpacked the list again for every row.
  - New index `IX_Bookings_SlotStart` (migration 026).
  - Calendars are grouped once per request.
  - Search and free times may reuse who offers a service in a ward, with hours and days off, for 30 s
    (`Discovery:BrowseCacheSeconds`). Bookings are always fresh, and booking, accepting and quoting never reuse.
    A worker who goes off duty or is suspended can still show in search for up to 30 s, but cannot be booked.
- Tests run with the reuse off (each test rolls back), except `BrowseReuseTests`, which turns it on.

## D-128 — Backups, restore drill, health checks and incident steps (step 11.5)
Date: 2026-12-24. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision (how-to: `Documentation/07_Deployment/OPERATIONS.md`):
- **Backup:** one full SQL Server backup a night with checksums, read back at once (`RESTORE VERIFYONLY`), plus an
  archive of the uploaded files folder, copied to a second place and kept 14 days
  (`Database/Operations/backup-database.sh`). This meets RPO ≤ 24 h. No log backups for the pilot: the database stays
  in the simple recovery model; point-in-time restore is left for after the pilot.
- **Restore drill:** `Database/Operations/restore-drill.sh` restores into a throwaway `<name>_RestoreDrill` database
  only (it refuses other names and existing databases), runs DBCC CHECKDB, checks tables, migration history, ledger
  balance and row counts (and, with a source database, the same tables and migrations), times it against RTO 8 h and
  removes it. Before the pilot and then monthly. A real restore uses the same script with `KEEP_DRILL_DB=1` and a rename.
- **CI** backs up its race-test database and runs the drill on every push, so the scripts keep working.
- **Monitoring:** `Tools/operations/check-health.sh` every 5 minutes: `/health/live` and `/health/ready`, the API's
  JSON log files (any Fatal, or more than 20 errors a day, is a problem) and the newest backup's age (26 h). On the
  server the API also writes daily JSON log files (Serilog file sink, settings only). How the alarm reaches a person
  (scheduler e-mail or an outside uptime service) is chosen with the hosting in 11.6. Business figures: the admin
  dashboard and the `pilot-metrics` report, no new tool.
- **Incident steps** for database restore, SMS company down, payment company down and suspected data leak, with a
  general order (record, contain, fix, check, tell, report within 2 days).
- No new technology: bash, sqlcmd and the Serilog file sink that was already part of the server.

## D-129 — Production settings, release builds and the deployment guide (step 11.6)
Date: 2026-12-24. Status: ACCEPTED (approved on the owner's behalf, D-068).

Decision (how-to: `Documentation/07_Deployment/DEPLOYMENT_GUIDE.md`):
- **Start-up check outside Development** (`API/Foundation/ProductionSettingsCheck.cs`). The server refuses to start
  on unsafe settings and lists them:
  - development stand-ins (`DevFile` SMS / e-mail, `DevSignature` scanner);
  - no database;
  - an http or localhost admin-site, invitation or payment-return address, or an `exp+` development-app link;
  - the same key used for two jobs.

  Parts not set up yet (SMS, e-mail, payment company, scanner, files folder, allowed hosts, proxy, file logging) are
  logged as warnings on every start, and the server runs. The development-only parts were already off outside
  Development (fake SMS / e-mail, test payment company, sample data, Swagger, development CORS).
- `appsettings.Production.json` (no secrets): daily JSON log files, and the customer app's link as a payment return
  address. `appsettings.Development.json` is left out of the release package. Secrets only in the server's
  environment or secret store.
- **Android release signing** by an Expo config plugin (`Frontend/mobile/plugins/with-release-signing.js`), because the
  android folder is regenerated:
  - it signs with an upload key named by `WM_UPLOAD_*` environment values, with the key file kept outside Git
    (`*.jks` / `*.keystore` ignored);
  - a release build without the key fails instead of using the debug key;
  - `WM_RELEASE=1` refuses non-https or local addresses and needs `WM_VERSION_CODE`;
  - Play App Signing is recommended.

  `eas.json` has production profiles for both apps, for when the owner's Expo account exists. iPhone builds need EAS
  (D-086).
- **Websites** stay plain static builds that call `/api` on their own address. The web server forwards `/api` and
  `/hubs` to the API, falls back to `index.html`, and sends the cache and security headers (CSP from D-126, plus the
  map tile host).
- **One API copy** for the pilot (in-memory booking limit and live updates). The API's SQL login reads and writes data
  only; schema scripts run with an admin account.
- Hosting, domain and outside services stay with the owner (OD-19 and the rest). The guide names requirements, not
  products.

## D-130 — Pilot readiness: legal texts, area import, data keeping and the pilot checklist (step 11.7)
Date: 2026-12-25. Status: ACCEPTED (approved on the owner's behalf, D-068). Everything that needs the owner's content
or decision is prepared so it can be dropped in without code changes; nothing is invented on the owner's behalf.

Decision (owner's list: `Documentation/07_Deployment/PILOT_CHECKLIST.md`):
- **Legal texts (KI-013).** The owner's texts are plain text files shipped with the server in `API/Legal`, named
  `{document}-{version}.{language}.md` (`terms`, `privacy`, `provider-agreement`; `en` needed, `ne` optional). New
  anonymous endpoint `GET /api/v1/legal/{document}` returns the text of the version people accept (the existing
  `Terms:*Version` settings), so the text shown is always the text accepted; `text` is null until the file exists.
  The website help pages show it (simple headings, lists and paragraphs; never HTML); the phone apps open those pages,
  as they already did for the provider agreement. A missing English text is a start-up warning outside Development.
  Old version files stay as the record of what people accepted.
- **Wards (KI-009).** New command `import-areas --file <csv> [--check]` (any environment): one line per municipality
  (province, district, municipality with English and Nepali names, type, ward count). It adds what is missing and
  corrects names, never removes, moves or switches off anything; new wards start switched off and admins switch the
  pilot wards on (existing Areas page). Running it twice changes nothing. Ids are this app's own and never change.
  `Database/SeedData/areas-kathmandu-valley-DRAFT.csv` (21 municipalities, 247 wards) is a **draft from general
  knowledge, not the official list**: the owner checks it before it is loaded on the real server.
- **Catalog (KI-011).** No code: the admin website already enters categories, services, prices and commission. The
  checklist lists exactly what the owner must supply.
- **Data keeping (OD-09, NFR-PRV-002, KI-012).** A job every 6 hours (first run 10 minutes after start-up), with four
  new admin settings in a "retention" group (days; 0 = keep):
  - uploads never attached, or replaced since (old profile photos): **2 days** (housekeeping, on from the start;
    photos named only in a re-review round's saved changes count as attached);
  - saved answers to repeated requests: **7 days** after expiry (a technical cache, so its rows are deleted);
  - documents of rejected applications: **0 = kept** until the owner decides OD-09;
  - booking, work and chat photos after the booking ended, never while a case about it is open: **0 = kept** until
    OD-09.

  Removing a file deletes its bytes from storage (`IFileStorage.DeleteAsync`, new) and sets `DeletedAt`; the row stays
  (D-048 unchanged, records still point to it). The idempotency rows are the one hard delete, because they are not
  business records. Chat text, case evidence, payments and the audit log are not touched; limits on them need a new
  decision.
- **Pilot checklist** for the owner: decisions, content, server set-up order, go / no-go, staff accounts, support hours
  (D-023), feedback through "Contact support" cases, the weekly look at the `pilot-metrics` report and queues, and the
  data-keeping table.
- No new technology. Step 11.7 is prepared; it is finished on the real server when the owner's texts, verified ward
  list and catalog are loaded (checklist §3).

## D-131 — Sign-in codes and booking messages on WhatsApp (owner's request)
2026-12-26 | ACCEPTED (owner asked for it; details decided by Claude as D-068). Changes D-101 (critical SMS) and the SMS
part of FR-NOT-002; OD-15 (SMS company) is no longer needed to sign in.

- **Codes.** All one-time sign-in codes (customers, providers, staff) go by WhatsApp, not SMS. `Otp:Channel` can be set back to
  `Sms`. No automatic fall-back from one to the other. Arrival and completion codes stay in the app.
- **Booking messages.** Three events: made (`booking.requested`), accepted, and work finished (`booking.work-submitted`: the
  moment the worker presses it, not the customer's later confirmation). Each goes to the customer, the provider side and
  every active staff member with the Admin role. The person who did it is told too, unlike in-app notifications.
- **How.** Meta's WhatsApp Cloud API directly, no reseller and no new library. Meta allows business-started messages only from
  approved templates: 9 texts plus Meta's own code template, created by the new `whatsapp create-templates` command.
  English only, because Nepali is not on Meta's language list.
- **Queue.** A new outbox channel `WhatsApp` (migration 027), one row per person, holding ids only. Same retries as SMS; a number
  that can never receive it (131026, 131030) is given up at once. What WhatsApp tells is not repeated by SMS.
- **Privacy.** Booking number, service, first names, time. Never addresses, phone numbers, prices or codes.
- **Development.** Messages are written to the same `dev-sms.txt`, marked [WhatsApp].
- Company invitations: the SMS link is sent only when there is an SMS company; the invitation always shows in the app.

## D-132 — A free trial server, "HostedTest"
2026-12-26 | ACCEPTED (owner asked for free test hosting; details decided by Claude as D-068). Not the real hosting (OD-19 stays open).

- **Where.** MonsterASP.NET free plan (the .NET version and SQL Server we use, no card) for server, database and customer website; Netlify free
  plan for the admin website. The admin site needs its own address, because both sites use the same sign-in cookie name.
- **`ASPNETCORE_ENVIRONMENT=HostedTest`**: as strict as production, except that the test payment company, the simple file scanner and
  `seed-dev-data` work. Sample data there has **no people**: the sample phone numbers may belong to strangers.
- **The server can serve the customer website** from `wwwroot` when the package has one. Production keeps separate sites.
- `Tools/test-hosting/build-packages.sh` makes both upload folders. Guide: `07_Deployment/TEST_HOSTING.md`.

## D-133 — Trial server: everything on one free site
2026-12-26 | ACCEPTED (owner asked for hosting and download links; details decided by Claude as D-068). Changes the hosting part of D-132.

- The admin website is served from `/admin` on the same free site, not on Netlify: one account less, and Netlify's pages did not confirm
  that sign-in cookies pass its forwarding. Both sites then share the cookie `rt`, so testers use the admin portal in a private window.
  **Trial server only**: production keeps separate addresses.
- The Android apps are downloaded from `/apps.html`: signed with a test-only key kept in `~/KaamKaaj-keys`, for 64-bit phones (arm64).
- `setup-server.sh` (run by the owner) fills the database, writes the settings into the uploaded `web.config` and makes one zip.

## D-134 — Trial server: one fixed sign-in code, 123456
2026-12-26 | ACCEPTED (owner asked for the fixed code and the private file). Changes D-131 and D-132 for the trial server only.

- Meta refused the sign-in code text for the unverified test account (KI-060), so WhatsApp can't carry codes there yet.
- `HostedTest` uses `Otp:TestCode` = 123456 for every phone and for staff (after their password), and writes messages to
  `private/sign-in-codes.txt`, outside the public folder. Hourly limits there are higher, so testers are not stopped.
- **Accepted risk:** anyone who knows the address can sign in as any customer or worker. Test data only.
- **Any other server refuses to start** with `Otp:TestCode` or the message file switched on. Development may use them.
- Booking messages still go by WhatsApp. Real use needs the verified business and Meta's code text, or an SMS company.

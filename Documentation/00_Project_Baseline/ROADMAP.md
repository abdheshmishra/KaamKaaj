# ROADMAP — Worker Marketplace

Last updated: 2026-12-13

Checkbox `[~]` = drafted, not yet approved.

Status labels: `NOT STARTED` · `IN PROGRESS` · `BLOCKED` · `IN REVIEW` · `DONE` · `DEFERRED`.
A phase is DONE only when **every** exit criterion is demonstrated with evidence.

> Numbering note: the baseline PDF uses three numbering schemes (roadmap Phases 0–11, prompt
> Phases 0–14, milestones M00–M12). This file uses the **roadmap Phases 0–11** as canonical, with the
> matching milestone and PDF prompt listed per phase. See DECISIONS D-005.

## Summary

| Phase | Name | Milestone(s) | PDF prompt | Status |
|---|---|---|---|---|
| 0 | Project control and setup | M00 | Phase 0 | DONE |
| 1 | Requirements and UX design (SRS, journeys, screens, ERD, API contracts) | M01, M02, M03 | Phases 1–4 | DONE |
| 2 | Backend foundation and identity | M04 | Phase 5 | DONE |
| 3 | Catalog, worker and company onboarding | M05 | Phase 6 | DONE |
| 4 | Booking and quotation engine | M06 | Phase 7 | DONE |
| 5 | Customer web application | M07 | Phase 8 | DONE |
| 6 | Worker web and company portal | M07 | Phase 9 | DONE |
| 7 | Mobile applications | M08 | Phase 10 | DONE (Android; iPhone waits for accounts, KI-034) |
| 8 | Real-time, maps and notifications | M09 | Phase 11 | DONE |
| 9 | Payments, ledger and reconciliation | M10 | Phase 12 | DONE (test payment company; real eSewa / Khalti waits for OD-03b) |
| 10 | Admin, trust and support | M11 | Phase 13 | DONE |
| 11 | QA, security and pilot launch | M12 | Phase 14 | IN PROGRESS |

---

## Phase 0 — Project control and setup  (0.5–1 week) — DONE (2026-11-30)
Goal: repository, documentation, coding standards, environments and task tracking.

Work items
- [x] Create folder structure (Backend, Frontend, Database, Documentation/00–08).
- [x] Create PROJECT_CONTEXT, ROADMAP, PROGRESS_LOG, DECISIONS, KNOWN_ISSUES, SESSION_HANDOVER,
      API_CONTRACT, DATABASE_SCHEMA.
- [x] Temporary internal name `WorkerMarketplace`; public brand undecided.
- [x] Inventory installed tools (see `Documentation/07_Deployment/ENVIRONMENT_SETUP.md`).
- [x] .NET SDK: use installed 9.0.101, pinned by `global.json` (D-031). SQL Server: `WorkerMarketplace_Dev` on 192.168.9.85 (D-030; KI-006 open).
- [x] Git repo initialised, `.gitignore`, `.editorconfig`, `.gitattributes`.
- [x] Initial commit on `main` (da68665), then `develop` branch created.

Exit criteria
- [x] Repository has a documented clean initial state (no code yet; README explains layout).
- [x] Project control documents exist **and are committed** (da68665).
- [x] Environment versions and setup instructions are recorded.

## Phase 1 — Requirements and UX design  (1–2 weeks + design time) — DONE (2026-12-01, D-038)
Goal: SRS, personas, journeys, wireframes, design system, MVP scope; then ERD and API contracts.

Work items
- [x] SRS with requirement IDs, role/permission matrix, user stories, acceptance criteria (`01_Requirements/SRS.md`) — v1.3 APPROVED (D-027, D-029, D-034, D-035, D-036). OD-01, 03b, 04b, 06b, 09, 15 tracked for later phases.
- [x] Customer, worker, company, admin and support journeys (`03_UX_Design/USER_JOURNEYS.md`).
- [x] Screen inventory v0.2 (88 screens) + screen specifications v0.2 for all 88 (`/SCREEN_SPECS_CUSTOMER.md`, `/SCREEN_SPECS_PROVIDER_COMPANY.md`, `/SCREEN_SPECS_ADMIN_SUPPORT.md`) — APPROVED (D-038). Visual design of 13 key screens (`/03_UX_Design//visual_design/`) — APPROVED (D-038).
- [x] Design system v0.2 (`03_UX_Design/DESIGN_SYSTEM.md`): tokens, components, statuses, patterns, reason lists, localisation, accessibility — APPROVED (D-038).
- [x] Review fixed-price and quotation flows with sample scenarios (SRS §6.4; flow gaps resolved in D-029 / SRS §15).
- [x] Freeze MVP scope and record deferred features (D-027; SRS §12).
- [x] M02: ERD and detailed schema — APPROVED (D-034), now v1.1 (D-035): `04_Database/DATABASE_SCHEMA.md` + `SCHEMA_TABLES.md`, 77 tables, 7 ERD diagrams.
- [x] M03: API contracts — APPROVED v1.0 (D-037): `05_API/API_CONTRACT.md` (rules) + 3 detail files (274 endpoints, 20 SignalR events); all questions answered (D-035, D-036); every screen endpoint covered.

Exit criteria
- [x] SRS reviewed and versioned (v1.3).
- [x] Every MVP journey has screens and acceptance criteria (88 screen specs, approved D-038).
- [x] Booking, quote, payment and dispute rules approved (D-010…D-029; sub-items OD-04b, OD-06b tracked).
- [x] MVP scope frozen; changes go through DECISIONS.md.

## Phase 2 — Backend foundation and identity  (2–3 weeks) — DONE (2026-12-01, exit check D-044)
- [x] API, Application, Core, Infrastructure, Tests projects (`Backend/WorkerMarketplace.sln`, D-039).
- [x] SQL Server + EF Core migrations — 2 migrations applied to `WorkerMarketplace_Dev` (D-040, D-042): 16 identity + location tables + audit log,
      checks, append-only triggers, temporal wards, roles/permissions seed. Other modules' tables arrive with their phases.
      Location rows (provinces → wards) wait for a verified official list.
- [x] Users, roles, OTP provider abstraction, login, refresh-token rotation — DONE for phone sign-in (D-041): send-otp,
      verify-otp (creates customer), refresh with rotation + reuse detection, logout, `GET /auth/me`. Staff sign-in DONE
      (D-042): email + password + phone code, lockout, set-up/reset links, first-admin setup command, audit log.
      Active-role switching and session list/revoke DONE (D-043).
- [x] Policy-based authorization and account status checks (D-043): Customer, Provider, ProviderApplicant, ProviderWorker,
      CompanyAdmin, CompanyMember, Staff:<permission>, Support; Suspended/Restricted rules; sign-in required by default.
- [x] Structured logging, global exception handling, health checks, API versioning, Swagger (D-039).
- [x] Unit/integration test foundation (xUnit, in-memory API tests, model tests, optional real-database tests via `WM_TEST_DB`); reference roles and permissions seeded (D-040).

Exit criteria (checked 2026-12-01, evidence in PROGRESS_LOG session 15)
- [x] Migrations apply to a clean database — both the reviewed scripts (run twice, no change) and `dotnet ef database update`, on a throwaway database since deleted.
- [x] Auth tests pass — 122 of 122 against that fresh database.
- [x] Cross-role access rejected — AccessRulesTests (customer vs provider/staff, revoked roles/permissions, suspended/restricted).
- [x] No secrets committed (full history scan: 0 hits); logs don't expose codes, tokens or passwords (tested). No documents are stored yet.

## Phase 3 — Catalog, worker and company onboarding  (2–3 weeks) — DONE (2026-12-02, D-054; started 2026-12-01)
Steps (D-045, D-047): 3.1 catalog and pricing → 3.2 files and secure uploads → 3.3a provider sign-up (applicant side) →
3.3b admin review queue and approval → 3.4 provider settings after approval (needs ward list KI-009) → 3.5 companies →
3.6 search + exit check.

- [x] Categories, services, configurable pricing models (step 3.1, D-045): catalog tables (migration 003), public catalog
      (categories, services, detail, search), admin editing with activation rules, price ranges/fees, commission history.
- [~] Worker profile, skills, rates, availability, service areas — sign-up steps DONE (3.3a, D-047): personal details, ID documents,
      services + experience + evidence, rates within range, service areas, weekly hours, submit. Editing after approval
      DONE (3.4, D-050): profile with "why not bookable" reasons, services, rates, areas, weekly hours (own or company),
      days off, duty status. Public provider preview moves to 3.6 (with search).
- [x] Company profile, documents, members, role-scoped access — company sign-up steps (3.3a); company details editing,
      team list, invitations by SMS link or in-app banner, joining with an ID check, removing members, and company
      isolation (3.5, D-052). Booking-related parts (who can take a job, members with jobs) come with Phase 4.
- [x] Secure document upload + admin review workflow — uploads (3.2, D-046) and the verification queue, decisions, approval
      effects, skill/identity/business labels and real provider access checks (3.3b, D-049).
- [x] Worker search filters and verification labels — provider search (only providers who can really do the job at the
      chosen time), filters, recommended order with a top-5 place for new providers, bookable times, public profile,
      a provider's free times, the provider's own preview, area picker (3.6, D-053).

Exit: admin edits catalog without code changes · unapproved providers can't accept bookings · company isolation · search returns only eligible providers.

Exit criteria (checked 2026-12-01 on the dev database, evidence in PROGRESS_LOG session 24)
- [x] Admin edits catalog without code changes — CatalogTests (21 tests: categories, services, price ranges, commission,
      activation rules, history and audit).
- [x] Unapproved providers can't accept bookings — provider-only pages refuse them (`PROVIDER_NOT_APPROVED`, AccessRulesTests,
      ProviderSettingsTests) and search never lists them (ProviderSearchTests). Booking acceptance itself is Phase 4.
- [x] Company isolation — CompanyTests (another company's member or invitation → 404 and an audit entry; members and
      customers can't use company admin pages).
- [x] Search returns only eligible providers — ProviderSearchTests (off duty, day off, outside hours, other ward,
      restricted or suspended, ID change pending, rate out of range, unapproved, company without a free checked member).
- [x] All 262 tests pass against the dev database; no pending model changes; no secrets in Git history (0 hits).
- [x] Migrations apply to a clean database — 2026-12-02 on a throwaway database (owner approved): scripts 001–010
      run twice with no change, and `dotnet ef database update` on an empty one, both matching dev exactly; all 262
      tests pass on it; database deleted afterwards (PROGRESS_LOG session 25).

## Phase 4 — Booking and quotation engine  (2–4 weeks) — DONE (2026-12-15, D-066; started 2026-12-07, step plan D-055)
- [x] Step 4.1 Customer account and booking groundwork — finishing a new account (name + terms → Active),
      profile, saved addresses, reason lists (migration 011, D-056).
- [x] Step 4.2 Fixed-price bookings — price preview, request, accept / decline, answer timer, lists and detail for
      customer, provider and company, status history (migration 012, D-057).
- [x] Step 4.5a Asking for quotes — job requests, invitations, quotes with lines and versions, inspection offers,
      choosing one (booking request), reopening, request expiry (migration 015, D-061).
- [x] Step 4.5b Prices on a booking — after-inspection, on-site and extra-work quotes; approve / reject / withdraw
      (D-060); new-price timer; extra-work flags (migration 016, D-062).
- [x] Step 4.3 Assignment and conflict prevention — assign / reassign, double-booking guards, unassigned-at-start
      timer, member job views, booked times out of search (migration 013, D-058).
- [x] Step 4.4 Doing the job — start travel, arrival code, start work, work photos, completion code or in-app
      confirmation, customer code display / renewal (migration 014, D-059).
- [x] Step 4.6a Cancellation — cancel preview with fee and reasons, cancel for customer and provider, slot freed
      (D-063).
- [x] Step 4.6b Problem reports into `Disputed` — report-problem, dispute case with description and photos,
      payout hold flag (migration 017, D-064).
- [x] Phase 4 exit check (fresh database from scripts 001–017 and EF, all tests) — 2026-12-15.

Exit: all allowed/forbidden transitions tested · concurrent accept can't double-assign · price changes need approval · completion needs customer confirmation.

Exit criteria (checked 2026-12-15 on a throwaway local database, evidence in PROGRESS_LOG session 34)
- [x] Allowed and forbidden transitions tested — every Phase 4 row of the SRS state machine (6.3) has a test, and so
      do the forbidden examples: provider can't complete (BookingWorkTests), no skipped steps
      (`Steps_cant_be_skipped…`), no changes after completion and no cancelling handed-in work
      (`Handed_in_work_cant_be_cancelled…`, new), no cancelling once work starts (BookingCancellationTests). The
      `Disputed` → resolved and `Refunded` rows belong to the admin and payments phases.
- [x] Concurrent accept can't double-assign — every accept locks the provider's calendar inside a transaction; a
      second accept is refused (`Accepting_shows_both_sides…`); the database refuses a second job for the same worker
      or member at the same start time (`The_database_refuses_a_second_job…`, `A_member_cant_be_given_two_jobs…`,
      `A_company_with_one_free_member…`). Not tested: two accepts sent at the very same moment (KI-023).
- [x] Price changes need approval — sent prices can't change (database trigger, QuoteRequestTests); inspection,
      on-site and extra-work prices wait for the customer (BookingQuoteTests); a changed price is refused
      (`A_request_is_refused_when_the_price_changed…`).
- [x] Completion needs customer confirmation — only the customer's completion code or in-app confirmation completes a
      job (BookingWorkTests); a reported problem stops completion (BookingProblemTests).
- [x] Migrations apply to a clean database — scripts 001–017 run twice and `dotnet ef database update`, same objects
      as dev; 339/339 tests on it; database deleted afterwards.

## Phase 5 — Customer web  (2–3 weeks) — DONE (2026-12-17, exit check D-075)
Status: DONE (started 2026-12-15).
Step plan: D-067 (accepted, D-068) — 5.1 foundation · 5.2 sign-in and account · 5.3 finding a
service · 5.4 fixed-price booking · 5.5 quotes · 5.6 reviews · 5.7 complaints · 5.8 exit check.
- [x] 5.1 Foundation (2026-12-15): web app, layout, English/Nepali, API client with silent sign-in refresh, generated
  API types, tests, `seed-dev-data` sample data. Evidence: PROGRESS_LOG session 35.
- [x] 5.2 Sign-in and account (2026-12-15): A-01…A-04, A-06, C-01, C-11, C-12, C-28 + signed-in devices. Evidence:
  PROGRESS_LOG session 36.
- [x] 5.3 Finding a service (2026-12-15): C-02, C-03, C-04, C-06, C-07 and the place-and-time part of C-05 (D-069).
  Evidence: PROGRESS_LOG session 37.
- [x] 5.4 Fixed-price booking (2026-12-15): C-05 problem and photos, C-08, C-25, C-15, C-22, C-18 and a short
  report-a-problem page (D-070). Evidence: PROGRESS_LOG session 38.
- [x] 5.5 Quotes (2026-12-16): Get quotes, C-09, C-10, My quote requests, C-16, C-17 (D-071). Evidence: PROGRESS_LOG
  session 39.
- [x] 5.6 Reviews (2026-12-16): backend (migration 018, 4 endpoints) and web C-21, C-30, reviews on C-07 (D-072).
  Evidence: PROGRESS_LOG session 40.
- [x] 5.7 Complaints (2026-12-16): backend (5 case endpoints, no migration) and web C-23, C-24 (D-073).
  Evidence: PROGRESS_LOG session 41.
- [x] 5.8 Exit check (2026-12-17): Playwright end-to-end booking, 21 screens at 3 sizes, loading / error / offline
  / empty states, permission checks; sign-in renewal grace period (D-074). Evidence: PROGRESS_LOG session 42.

Phase scope (from the baseline):
- [x] Registration/login, profile/addresses. - [x] Home, discovery, worker search.
- [x] Worker profile, prices, verification labels. - [x] Fixed-price + quotation request flows.
- [x] Booking timeline, history (notifications and chat entry moved to Phase 8, D-067). - [x] Reviews and complaints.
- [x] Exit: end-to-end booking (Playwright) · phone / tablet / desktop · API refuses what it must · loading / empty /
      error / offline states — 2026-12-17, D-075.

Exit: end-to-end test booking on web · responsive mobile/desktop · backend enforces permissions · loading/empty/error/offline states.

## Phase 6 — Worker web and company portal  (2–3 weeks) — DONE
Status: DONE 2026-12-21 (started 2026-12-17; exit D-085). Step plan: D-076. Look: D-077.
- [x] 6.1 Provider mode foundation: role switch, provider layout and menu, home with duty, job lists (D-078).
- [x] 6.2 Becoming a provider (P-01…P-09, CO-01, CO-02) — 2026-12-17, D-079.
- [x] 6.3 Settings: profile, services, rates, areas, hours, days off — 2026-12-17, D-080.
- [x] 6.4 Inbox and answers (P-10…P-12) — 2026-12-20, D-081. - [x] 6.5 Doing the job (P-13…P-15, P-20) — 2026-12-20, D-082.
- [x] 6.6 Company portal (CO-03…CO-06, P-22, P-23) — 2026-12-20, D-083.
- [x] 6.7 Reviews received (P-19, P-24) — 2026-12-21, D-084. - [x] 6.8 Exit check — 2026-12-21, D-085.

Original checklist:
- [ ] Worker onboarding + document status. - [ ] Company admin/member management.
- [ ] Availability, service area, rates. - [ ] Booking inbox, accept/reject, quotation creation.
- [ ] Job status, evidence upload, earnings.

Exit: worker completes test job request→submission · company boundaries tested · worker can't change approved pricing or bypass status rules.
- [x] Exit met — 2026-12-21, D-085 (Playwright: worker and customer in two browsers, boundaries, price and step rules, 21 provider screens × 3 sizes and all states).

## Phase 7 — Mobile applications  (3–5 weeks) — DONE for Android
Status: DONE for Android 2026-12-22 (exit check D-094; started 2026-12-21, step plan D-086). iPhone build and a real push message wait for the owner's Apple, Expo and Firebase accounts (KI-034).
- [x] 7.1 Foundation, sign-in, secure storage (2026-12-21). - [x] 7.2 Customer finding and booking (2026-12-21). - [x] 7.3 Customer bookings and after (2026-12-22).
- [x] 7.4 Provider jobs (and company) (2026-12-22). - [x] 7.5 Becoming a provider, settings (2026-12-22). - [x] 7.6 Push and deep links (2026-12-22; real push to a phone waits for the owner's Expo and Firebase accounts, KI-034).
- [x] 7.7 Device checks (2026-12-22; Android emulator with Maestro, D-093; iOS cloud build waits for the owner's Apple account, KI-034). - [x] 7.8 Exit check (2026-12-22, D-094: met for Android; iPhone and real push wait for the owner).

Original checklist:
- [x] Expo Router + shared tokens/components. - [x] Auth + secure token storage.
- [x] Customer discovery/booking/history. - [x] Worker onboarding, inbox, job updates.
- [x] Push registration and deep links (a real message waits for the owner's accounts). - [x] Permissions, camera/photo, lifecycle (location consent: no location use yet).

Exit: Android+iOS builds complete core flows · push works in test envs · tokens in secure storage · permissions requested only when needed.
- [x] Exit met for Android — 2026-12-22, D-094 (standalone build on the emulator; tokens encrypted; no permission asked at start). - [ ] iOS build and a real push message (owner's Apple, Expo, Firebase accounts; KI-034).

## Phase 8 — Real-time, maps and notifications  (1–3 weeks) — DONE
Status: DONE 2026-12-23 (exit check D-103; started 2026-12-23). Step plan: D-095. Live worker location is not in MVP (D-020); "location sharing" here = the optional address pin.
- [x] 8.1 Notification engine (2026-12-23, D-096). - [x] 8.2 Live updates (hub) (2026-12-23, D-097). - [x] 8.3 Website (2026-12-23, D-098). - [x] 8.4 Apps (2026-12-23, D-099).
- [x] 8.5 Chat (2026-12-23, D-100). - [x] 8.6 Critical SMS (2026-12-23, D-101). - [x] 8.7 Map pin (2026-12-23, D-102). - [x] 8.8 Exit check (2026-12-23, D-103).

Original checklist:
- [x] Authenticated SignalR + group authorization (D-097). - [x] Transactional outbox + retrying delivery (D-096).
- [ ] Push + SMS provider. - [ ] Maps/geocoding (pin only, D-095), service-area search (done in Phase 3, D-053). - [ ] Booking-scoped location sharing, chat protections.

Exit: authorized real-time events · offline users see durable notifications · retries without duplicate actions · location scoped/consented/time-limited.
- [x] Exit met — 2026-12-23, D-103 (two browsers live + chat + stranger refused; offline sign-in finds notifications; failed push retried once; pin asked on tap, refusal respected, shown to workers only in the contact window). Real push and SMS gateway wait for the owner's accounts (KI-034, OD-15).

## Phase 9 — Payments, ledger and reconciliation  (2–4 weeks) — DONE (except 9.9)
Status: DONE 2026-12-23 (D-113), except step 9.9, which waits for the owner's eSewa / Khalti account (OD-03b). Started 2026-12-23. Step plan: D-104. Online payments use a test gateway until the owner chooses eSewa or Khalti (OD-03b); real money waits for the legal review (KI-038).
- [x] 9.1 Money tables and ledger (D-105). - [x] 9.2 What is owed, and cash (D-106). - [x] 9.3 Online payment flow (D-107). - [x] 9.4 Provider and company money (D-108).
- [x] 9.5 Refunds and mismatches (admin API) (D-109). - [x] 9.6 Weekly payouts (D-110). - [x] 9.7 Reconciliation (D-111). - [x] 9.8 Website and apps (D-112). - [ ] 9.9 Real payment company — DEFERRED until the owner has eSewa / Khalti API keys (OD-03b, D-113). - [x] 9.10 Exit check (D-113).

Original checklist:
- [ ] Payment/ledger/commission/refund/payout rules. - [ ] Cash collection + customer confirmation.
- [ ] Merchant onboarding + sandbox. - [ ] Server-side verification, authenticated webhooks.
- [ ] Idempotency, reconciliation, refunds, audit reports.

Exit: duplicate callbacks don't duplicate ledger · success based on provider verification · cash/online reconcile · legal review before any fund-holding.
- [x] Exit met with the test payment company — 2026-12-23, D-113 (repeats write once; paid only after the check; a full week with cash, online, a refund, reconciliation and a payout run balances; Playwright and Maestro pay / cash / earnings). Still open for the owner: real eSewa / Khalti (OD-03b, step 9.9) and the legal review before any real money (KI-038).

## Phase 10 — Admin, trust and support  (2–3 weeks) — DONE
Status: DONE (2026-12-23 → 2026-12-24; step plan D-114, exit D-123). Admin website: new app `Frontend/admin`.
- [x] 10.1 Staff, permissions and audit (D-115). - [x] 10.2 Users, providers and bookings (D-116). - [x] 10.3 Cases, disputes and support (D-117).
- [x] 10.4 Trust and safety (D-118). - [x] 10.5 Settings, dashboard and reports (D-119). - [x] 10.6 Admin website: shell and first screens (D-120).
- [x] 10.7 Admin website: people, bookings, cases and trust (D-121). - [x] 10.8 Admin website: money, reports and settings (D-122). - [x] 10.9 Exit check (D-123).

Original checklist:
- [x] Admin dashboard, role-scoped admin. - [x] KYC queue with reasons.
- [x] Complaints, evidence, disputes, refunds. - [x] Fraud flags, rate limits, restrictions, audit search.
- [x] Operational and financial reports.

Exit: sensitive actions protected + audited · support sees only authorized data · disputes/adjustments traceable · dashboard reconciles.
- [x] Exit met — 2026-12-24, D-123 (permission and audit sweep over every admin action; agent limited to assigned cases and fields; one dispute traced from problem report to a paid-out week with balanced books; every dashboard card and report total equals its list or the ledger; 58 Playwright checks on the admin site at desktop and tablet size incl. KYC approval, dispute resolution and restriction with audit row; restriction notice and case status on the Android emulator). iPhone still waits for KI-034.

## Phase 11 — QA, security and pilot launch  (3–4 weeks) — IN PROGRESS
Status: IN PROGRESS (started 2026-12-24; step plan D-124).
- [x] 11.1 CI on every push (D-124; 2026-12-24). - [x] 11.2 Missing tests (D-125). - [x] 11.3 Security review (D-126). - [x] 11.4 Performance at pilot load (D-127).
- [x] 11.5 Backup, restore, monitoring and incidents (D-128). - [x] 11.6 Production setup (D-129). - [x] 11.7 Pilot readiness, prepared (D-130); loading the owner's texts, wards and catalog waits for them (KI-059).
- [x] Owner's request (2026-12-26): WhatsApp codes and booking messages (D-131), free trial server prepared (D-132). Waits for the owner's Meta, MonsterASP and Netlify accounts (KI-060).
- [ ] 11.8 Limited pilot (owner). - [ ] 11.9 Exit check.

Original checklist:
- [ ] Unit, integration, E2E, device tests. - [ ] Security review. - [ ] Backup/restore, monitoring, incidents.
- [ ] Privacy, terms, refund policy, provider agreements (legal review). - [ ] Limited pilot. - [ ] Feedback + metrics.

Exit: no open critical/high security issues · restore demonstrated · bookings/payments reconcile · support & disputes operational.

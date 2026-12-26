# SESSION_HANDOVER — Worker Marketplace

Paste/attach this (plus the baseline PDF) at the start of a new conversation.

Last updated: 2026-12-26 (Phase 10 DONE; Phase 11 IN PROGRESS: steps 11.1–11.7 done or prepared. Owner's request done: WhatsApp sign-in codes and booking messages (D-131), package and guide for a free trial server (D-132). Next: the owner's Meta / MonsterASP accounts (KI-060), then the first real WhatsApp test and upload; 11.8 pilot after that; step 9.9 still deferred (OD-03b))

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
- Phase 2 — Backend foundation and identity: **DONE** (2026-12-01, exit check passed — D-044).
  - Step 1 DONE: `Backend/WorkerMarketplace.sln` (Core, Application, Infrastructure, API, Tests) with error handling,
    logging, correlation IDs, health checks, Swagger, `/api/v1` versioning (D-039). Build clean, 35 tests pass,
    `/health/ready` Healthy against the dev database. How to run: `07_Deployment/ENVIRONMENT_SETUP.md`.
  - Step 2 DONE: first migration applied to `WorkerMarketplace_Dev` — 12 identity + 4 location tables, checks,
    append-only triggers, temporal wards, 6 roles + 25 permissions (D-040, `Database/Scripts/001_…sql`).
    43 tests pass (+2 real-database tests when `WM_TEST_DB` is set).
  - Step 3 DONE: phone sign-in — send-otp, verify-otp, refresh, logout, `/auth/me` (D-041). 89 tests pass with
    `WM_TEST_DB` (20 end-to-end sign-in tests on SQL Server, rolled back). Dev codes go to `%TEMP%\WorkerMarketplace\dev-sms.txt`.
  - Step 4 DONE: staff sign-in (email + password + phone code), lockout, password links, audit log table (migration 002),
    `create-first-admin` command (D-042). 110 tests pass with `WM_TEST_DB`. Real first admin not created yet (owner's details needed).
  - Step 5 DONE: access policies, Suspended/Restricted checks, role switching, session list/revoke (D-043). 122 tests pass.
  - Exit check DONE: fresh throwaway database built from zero two ways, 122/122 tests, then deleted; no secrets in Git history.
- Phase 3 — Catalog, worker and company onboarding: **DONE** 2026-12-02 (D-054; step plan D-045).
  - Step 3.1 DONE: catalog and pricing (migration 003, public catalog + admin catalog/pricing/commission). 133 tests pass.
    The 6 categories are inactive with English names only; real catalog content is needed from the owner (KI-011).
  - Step 3.2 DONE: uploads, signed file links, metadata removal, scanning stand-in, idempotency store (migration 004,
    D-046). 147 tests pass. New user-secret `Files:LinkSigningKey` (set on this PC). Storage/scanner choice open (KI-012).
  - Step 3.3a DONE: provider sign-up, applicant side (migration 005, 12 endpoints, D-047). 156 tests pass.
    Real sign-ups need the ward list (KI-009) and legal texts (KI-013).
  - D-048 (owner): database stores Nepal time (columns without `Utc`; code/API stay UTC); nothing is hard-deleted —
    hidden with per-table flags. Migration 006 applied to dev; 161 tests pass.
  - Step 3.3b DONE: verification queue, decisions, approval effects, labels, real provider access checks (D-049). 171 tests pass.
  - Step 3.4 DONE: provider settings after approval — profile, services, rates, areas, hours, days off, duty status;
    real affected-provider counts for admin price changes (migrations 007–008, D-050). 180 tests pass.
  - Code tidy (owner rule D-051): code follows `02_Architecture/CODING_GUIDE.md`; code names equal column names;
    5 columns renamed (migration 009). No behaviour change. 231 tests pass.
  - Step 3.5 DONE: companies — details editing, team list, invitations (SMS link or in-app), joining with an ID
    check, removing members, company isolation (migration 010, D-052). 245 tests pass. Booking parts wait for Phase 4 (KI-014).
  - Step 3.6 DONE: provider search, bookable times, public profile, free times, own preview, area picker (D-053).
    262 tests pass.
  - Exit check DONE: fresh throwaway database built from zero two ways (scripts 001–010 twice, and EF), same
    counts as dev, 262/262 tests, then deleted.
- Phase 4 — Booking and quotation engine: **DONE** 2026-12-15 (D-066; started 2026-12-07, step plan D-055).
- Phase 5 — Customer web: **DONE** 2026-12-17 (exit check D-075; plan D-067, accepted D-068; details D-069…D-073; sign-in renewal grace period D-074).
  Steps 5.1 foundation, 5.2 sign-in and account, 5.3 finding a service, 5.4 fixed-price booking, 5.5 quotes, 5.6 reviews and 5.7
  complaints DONE: `Frontend/web`, 96 web tests; backend `seed-dev-data` (sample workers now have the worker role),
  reviews (migration 018 applied to dev), cases; 355 backend tests.
  - Step 5.8 exit check DONE: Playwright (`npm run e2e`, 12 browser tests against the real API: full booking from
    search to review, 21 screens at phone / tablet / desktop, loading / error / offline / empty states, permissions),
    passed twice in a row. Found and fixed a sign-in bug: reloading mid-renewal could sign a customer out (D-074).
  Customers can book a provider with a description and photos, follow the booking (codes, history), cancel, confirm
  the work and report a problem — checked in the browser against the real API (PROGRESS_LOG session 38).
  Customers can also ask several providers for quotes, compare them, choose a quote or an inspection, and approve or
  turn down prices on a booking — checked the same way (PROGRESS_LOG session 39). They can review a completed job
  within 14 days, see their reviews, and everyone sees a provider's reviews (PROGRESS_LOG session 40). They can make
  a complaint, report a no-show, contact support, follow their cases and reply (PROGRESS_LOG session 41).
- Phase 6 — Worker web and company portal: **DONE** 2026-12-21 (exit check D-085; plan D-076, look D-077).
  - New look DONE: indigo + marigold brand colours, gradient home band, coloured tiles (D-077; DESIGN_SYSTEM §2.1).
  - Step 6.1 DONE (D-078): provider mode in the same web app — A-04 role switch, `/work` home with on/off duty and
    counts, `/work/jobs` (New · Today · Upcoming · Past), `/work/account`; 107 web tests (PROGRESS_LOG session 43).
  - Step 6.2 DONE (D-079): becoming a provider — `/work-with-us` start (individual or company), steps under
    `/work/apply/<step>` (personal, ID documents, services, rates, areas, hours; company details and business
    documents for companies), review and send with the provider agreement version from the API, status page,
    provider home and Jobs show the application until approval; 124 web tests (PROGRESS_LOG session 44).
  - Step 6.3 DONE (D-080): "Profile" tab — `/work/profile` with Edit (bookable or not and how to fix, photo,
    about text, labels) and Public view; services and rates, areas, hours and days off pages under
    `/work/profile/...`; 136 web tests (PROGRESS_LOG session 45).
  - Step 6.4 DONE (D-081): job and quote-request pages under `/work/jobs/{id}` and `/work/requests/{id}` — accept /
    turn down, quote / offer inspection / not interested, quote form with versions, prices on a booking; 145 web
    tests (PROGRESS_LOG session 46).
  - Step 6.5 DONE (D-082): "Next step" card on the job page — start travel, arrival code, start inspection / work,
    hand in (`/work/jobs/{id}/submit`, photos and notes), completion code; history; cancel (`…/cancel`), report a
    problem after completion (`…/report`), contact support; member "extra work needed" (`…/flag`); 153 web tests
    (PROGRESS_LOG session 47).
  - Step 6.6 DONE (D-083): company portal — team `/work/team` and invite `/work/team/invite`, invitation link
    `/invite/{token}` (works signed out), company inbox (New · Needs action · Active · Past), assign / reassign
    `/work/jobs/{id}/assign`, the admin reads a member's extra-work note and prices it. Backend additions: team job
    counts, MEMBER_HAS_JOBS, `GET /company/jobs/{id}`, `openExtraWorkFlags`, sample company in the dev seed. A server
    error during sign-in renewal no longer signs the person out. 164 web tests; 355/356 backend (KI-031)
    (PROGRESS_LOG session 48).
  - Step 6.7 DONE (D-084): reviews received `/work/reviews` (from Profile) — summary with star bars, every review,
    "Done by {member}" for company admins, hidden reviews and replies marked, one public reply with a confirm step;
    members see only their own jobs' reviews, read-only. Backend: `GET /provider/reviews` (new `ProviderReviews`
    access rule), `POST /provider/reviews/{id}/reply`. Fixed on the way: completed company jobs now name the member
    who did them; opening the website while the API restarts no longer hangs on "Loading…". 172 web tests; 359/359
    backend (PROGRESS_LOG session 49).
  - Step 6.8 exit check DONE (D-085): Playwright now has 28 tests (`npm run e2e`) — a worker job in the browser
    with the customer in a second browser, company boundaries, rates outside the range and job steps out of order
    refused, 21 provider screens at 3 sizes with loading / empty / error / offline states — passed twice in a row.
    Fixed on the way: "Check the work" shows the provider's notes and hand-in time; "Switch to provider mode" stays on
    the page; the dev-data test picks a free hour (PROGRESS_LOG session 50).
- Phase 7 — Mobile applications: **DONE for Android** 2026-12-22 (exit check D-094; step plan D-086). iPhone build and a
  real push message wait for the owner's Apple, Expo and Firebase accounts (KI-034).
  - Step 7.1 DONE: `Frontend/mobile` — one Expo SDK 58 / Expo Router code base, two apps (`APP_VARIANT=customer|provider`),
    same look as the website (theme test against `tokens.css`), English / Nepali, sign-in with the refresh token in
    secure storage, customer tabs (Home with categories, Bookings, Account) and provider tabs (Home, Jobs, Profile,
    Account) — most tabs are placeholders until 7.2–7.5. API allows the app's browser view in Development (CORS).
    41 app tests; checked in the browser view against the real API (PROGRESS_LOG session 51). No emulator yet (KI-034).
  - Step 7.2 DONE (D-087): customer finding and booking in the app — home search and categories, category, service,
    where and when (saved address or area for visitors, Bikram Sambat days, time grid, problem, photos), providers,
    provider profile, review and send with price preview and confirm, "request sent"; saved addresses, edit profile.
    Visitors sign in when choosing a provider and return to review. Photos via expo-image-picker (camera asked only
    when chosen). 49 app tests; a real booking made in the browser view (WM-12177, then cancelled) (PROGRESS_LOG
    session 52).
  - Step 7.3 DONE (D-088): customer bookings and after in the app — Bookings tab, booking detail (codes, next step,
    history, refresh every 20 s while active), cancel, check and confirm, report a problem, reviews (write, mine, on
    the provider profile), quotes (ask, my requests, detail, compare and choose, prices on a booking), cases (mine,
    detail with messages, new). Tab labels now follow a language switch; cancel wording fixed for "on the way but no
    visit fee" (website too). 58 app tests; full run in the browser view: WM-12178 confirmed and reviewed, WM-12179
    from a quote with extra work approved and a complaint (CS-1161), WM-12180 cancelled (PROGRESS_LOG session 53).
  - Step 7.4 DONE (D-089): provider jobs and company in the provider app — Home with duty and count tiles, Jobs per
    role, job screen (accept / turn down, next step with arrival and completion codes, money, prices on the booking,
    history, cancel, report), hand in with photos and notes, price form, quote request answers, company assign and
    team list, reviews received with reply, "Continue as …" for other provider roles. Fixed a Home re-load loop.
    68 app tests; browser view: WM-12179 completed by Hari, WM-12181 accepted → in progress, WM-12182 accepted by
    Ramesh and given to Bikash (PROGRESS_LOG session 54).
  - Step 7.5 DONE (D-090): becoming a provider and settings in the provider app — "Work with us", the application steps
    (photo slots with camera / gallery), review and send, status; Home and Profile show the application until
    approved; Profile tab (bookable reasons with "Fix this", photo and about, Edit / Public view, services and rates,
    areas, hours, days off, reviews). Fixed: calls during the sign-in restore now wait for the token; no empty text
    outside text boxes. 82 app tests; browser view: applicant +9779800000173 sent an application, Hari's settings
    saved (PROGRESS_LOG session 55).
  - Step 7.6 DONE (D-091), except a message to a real phone: `PUT /me/device-tokens`, `POST /me/device-tokens/disable`,
    Expo push sender, `send-test-push` dev command; apps explain before asking (customer after a booking request,
    provider on Home), Account → Notifications, register after sign-in, open the screen from a tapped notification.
    Real push waits for the owner's Expo account and Firebase project (KI-034). 368 backend tests, 88 app tests
    (PROGRESS_LOG session 56).
  - Loading in the apps (D-092, owner's request): long lists load the next 20 by themselves near the end ("Loading
    more…"), a "Please wait" dialog blocks the screen during important actions that take over 350 ms, every photo
    upload shows a filling bar. 92 app tests (PROGRESS_LOG session 57).
  - Step 7.7 DONE (D-093), except iPhone (owner's Apple account): Java 17, Android SDK, emulator `wm_pixel`
    (Android 16) and Maestro 2.14 installed under `C:\Users\ACER\tools`; both apps built (from the short folder
    `C:\wm` because of the Windows path limit) and run on the emulator; `Frontend/mobile/maestro/run.sh` passes
    end to end (9 flows, 120 steps: sign-in, booking WM-12332 by the customer, Sita's job from link to hand-in, camera
    refused / allowed, gallery upload, links, background / closed / reopened, offline). Found and fixed: an unknown
    link showed Expo Router's developer page — now "We couldn't find this" + "Go to home". 93 app tests
    (PROGRESS_LOG session 57).
  - Step 7.8 exit check DONE for Android (D-094): a standalone customer build (no code server) installed fresh asks
    nothing at start and passed sign-in, booking WM-12333, camera / gallery, link, background / reopen, offline; refresh
    token stored only encrypted, left out of backups; unused microphone, fingerprint and overlay permissions removed;
    iPhone permission texts added (PROGRESS_LOG session 58).
- Phase 8 — Real-time, maps and notifications: **DONE** 2026-12-23 (exit check D-103; step plan D-095, steps 8.1–8.8:
  notification engine, live-update hub, website, apps, chat, critical SMS, map pin, exit check). Live worker location
  is not in MVP (D-020).
  - Step 8.1 DONE (D-096): migration 019 `com.Notifications`; outbox worker writes each event's notifications once
    (English / Nepali, lock-screen safe, never to the person who did it) and pushes them to that side's app, retrying
    with growing waits (Dead after 8); `GET /notifications`, read, read-all. Fixed a crash on a second job move.
    385 backend tests (PROGRESS_LOG session 60).
  - Step 8.2 DONE (D-097): hub `/hubs/realtime` (token in the `access_token` query), `JoinBooking` / `LeaveBooking`
    for booking parties only (others `NOT_FOUND`); the outbox worker sends the §13.2 events (ids and status only) and
    `OtpIssued` (customer only). One API server for now (KI-035). 390 backend tests (session 61).
  - Step 8.3 DONE (D-098): the website keeps a live connection while signed in (pages refresh by themselves), header
    bell with unread count, notification list (C-27) and settings (C-13, language saved on the profile; no "offers"
    switch yet). 182 web tests (session 62).
  - Step 8.4 DONE (D-099): both apps keep a live connection while signed in and on screen (closed in the background,
    reconnect + reload when back); booking / job screens follow their booking; bell on both home screens, notification
    list (`/notifications`, opens the right screen), link in Account; the language switch saves the profile language.
    113 app tests (session 63).
  - Step 8.5 DONE (D-100): booking chat — migration 020 (`com.Conversations`, `com.ConversationMembers`,
    `com.Messages`, append-only), 6 endpoints (threads, messages, send with `clientMessageId`, mark read, report,
    report reasons), open from acceptance, read-only after cancellation / 7 days after completion, text ≤ 2000 or one
    photo, 60 a minute, one grouped "new messages" notification, live `MessageCreated` / `MessagesRead` /
    `ChatStateChanged`; website chat + Messages list; apps chat screens + Messages tab. 396 backend, 190 web, 121 app
    tests; checked against the real API in the browser and on the emulator (session 64).
  - Step 8.6 DONE (D-101): critical SMS — booking accepted, cancelled (other side only), worker on the way, problem
    reported also go by SMS (the notification text after "Worker Marketplace: "), each as its own outbox row
    (`Channel = Sms`) sent in the same worker round and retried on its own; nothing queued without a gateway
    (all environments but Development, OD-15). No database change. 401 backend tests; checked against the real API
    with the dev SMS file (session 65).
  - Step 8.7 DONE (D-102): optional map pin — website address form with a Leaflet map (tap / drag / current
    location), apps "Use my current location" (`expo-location`, asked on tap only); the provider side sees the pin
    (small map + "Open in maps") only inside the contact window; pins outside Nepal refused. 402 backend, 193 web,
    126 app tests; checked in the browser and on the emulator (session 66). Production map tiles: KI-036.
  - Exit check DONE (D-103): 403 backend tests (new: offline person signs in later and finds the notifications;
    failed push retried once without a second notification or booking); Playwright with two browsers (`e2e/live.spec.ts`:
    live accept / travel, chat both ways with "Seen", stranger refused); Maestro on the emulator (chat both ways,
    notification list, pin refused then allowed). Fixed: the keyboard covered the bottom of app screens (`Screen`
    now uses `KeyboardAvoidingView`). Small leftovers: KI-037 (session 67).
- Phase 9 — Payments, ledger and reconciliation: **DONE** 2026-12-23 except step 9.9 (exit check D-113; step plan D-104, steps 9.1–9.10:
  money tables and ledger, what is owed and cash, online flow with a test gateway, provider money, refunds and
  mismatches, weekly payouts, reconciliation, website and apps, real eSewa / Khalti once chosen (OD-03b), exit check).
  No real money before the legal review (KI-038).
  - Step 9.1 DONE (D-105): migration 021 (`pay.*` + `prv.PayoutAccounts`), `Ledger` (balanced journals,
    reversals), daily `LedgerCheck`; 411 server tests pass (session 68).
  - Step 9.2 DONE (D-106): amounts owed made by the server on completion / fee-paying cancellation (commission,
    L-1 / L-1v), cash record + confirm → Paid (receipt `RC-…`, L-3) or CashMismatch; payment summary, cash/online
    switch, receipts; `payment.*` notifications; 418 server tests pass (session 69).
  - Step 9.3 DONE (D-107): online paying with the Development-only test gateway (fake checkout page, signed
    callbacks); Paid only after the company's check (L-2), repeats write nothing; 425 server tests pass (session 70).
  - Step 9.4 DONE (D-108): provider / company earnings, summary, payouts, payout account (AES-GCM, key in
    user-secrets `Payments:AccountKey`, set on this PC), company reports; 430 server tests pass (session 71).
  - Step 9.5 DONE (D-109): staff refunds (fault split, online through the gateway with retry, manual transfers,
    declines), payment list / search / detail, cash mismatch accepted at an agreed amount; 434 tests (session 72).
  - Step 9.6 DONE (D-110): weekly payout runs (prepare a Friday–Thursday Draft, approve, record transfers with L-8 +
    L-9 per booking, failures reversed and carried over, close), holds (dispute, account review, no account), provider
    balances and statements, cash commission settlements (L-10), payout-account accept / reject; 437 tests (session 73).
  - Step 9.7 DONE (D-111): daily comparison with the payment company's report (job every 6 hours, last 7 days),
    reconciliation list and "run now", If-Match on resolving, correction by reversal; 439 tests (session 74).
  - Step 9.8 DONE (D-112): payment screens on the website and both apps (pay, receipt, cash confirmation, record
    cash, earnings, payouts, payout account); server time-zone fix for Nepal-day edges; 441 / 208 / 139 tests
    (session 75).
  - Step 9.9 DEFERRED (D-113): real eSewa / Khalti adapter waits for the owner's merchant / sandbox account and API
    keys (OD-03b, KI-045). It plugs in behind the existing gateway interface; nothing else changes.
  - Step 9.10 DONE (D-113): exit check — repeats write once, paid only after the check, a full week (cash, online,
    refund, reconciliation, payout run) balances; Playwright `e2e/payments.spec.ts`; Maestro `maestro/payments.sh`.
    Fixed: app "back" after cash steps, map zoom error, provider header on 360 px phones, quote form loading. 442 / 208
    / 140 tests, Playwright 31 (session 76).
- Phase 10 — Admin, trust and support: **DONE** (2026-12-24, plan D-114, exit check D-123).
- Phase 11 — QA, security and pilot launch: **IN PROGRESS** (plan D-124). Steps 11.1 (CI on every push), 11.2 (race tests, access and repeat sweeps, D-125) 11.3 (security review, D-126: `06_Testing/SECURITY_REVIEW.md`) 11.4 (performance, D-127: `06_Testing/PERFORMANCE_REPORT.md`) 11.5 (backup, restore drill, health checks, incident steps, D-128: `07_Deployment/OPERATIONS.md`) and 11.6 (production setup, D-129: `07_Deployment/DEPLOYMENT_GUIDE.md`) DONE. Step 11.7 (pilot readiness, D-130: `07_Deployment/PILOT_CHECKLIST.md`) prepared; the owner's legal texts, verified wards and catalog finish it (KI-059).
  - Step 10.1 DONE (D-115): staff management, permission catalogue, audit log search, `AdminAccessSweepTests`;
    456 server tests (session 78).
  - Step 10.2 DONE (D-116): migration 022 (trust and settings tables, restriction and admin-cancel reasons); admin
    users / providers / companies (search, detail, show phone once, restrict, suspend with safety cancel, reactivate,
    provider suspend / reactivate) and bookings (list, search, detail, cancel, manual completion). Suspended providers
    can finish existing jobs. 471 server tests (session 79).
  - Step 10.3 DONE (D-117): migration 023 (support escalation reasons); admin case queue, search, detail, evidence,
    chat, notes, request information, start review, reject, close, assign (one or bulk), resolution preview and
    resolve (refund, price reduction, rework, back to Completed, payout holds released); support agent cases
    (own cases, limited view, notes, request information, recommend, escalate); the 48-hour completion follow-up case
    and case notifications. 482 server tests (session 80).
  - Step 10.4 DONE (D-118): migration 024 (review-hide reasons); fraud flags (list, detail with evidence, manual
    flags, notes, close) and automatic rules every 15 minutes (many cancellations, cash mismatches, wrong sign-in
    codes — flags only); review moderation (list, search, detail, hide / show reviews and replies, rating
    recalculated). 487 server tests (session 81).
  - Step 10.5 DONE (D-119): settings with history (32 settings in 6 groups, saved values override the option
    classes, the 48-hour follow-up and fraud limits are now settings); areas on / off; reason lists (add, relabel in
    English and Nepali, retire); dashboard (needs-action cards, KPIs, active by status); 7 reports with CSV export
    (audited); first-party product events. 492 server tests (session 82).
  - Step 10.6 DONE (D-120): admin website `Frontend/admin` (port 5174) — staff sign-in and set-password link,
    sidebar by permission, no-access page, sensitive-action dialog, data tables; dashboard, verification queue and
    decision, categories, services, pricing and commission. 24 screen tests; checked in the browser against the real
    API (session 83). Gaps: KI-051.
  - Step 10.7 DONE (D-121): admin screens for users, providers and companies, bookings, cases (queue, detail,
    resolve with a required effect check, bulk assign), fraud flags, reviews, and the support agent's "My cases";
    dashboard cards link to the lists. Server: staff reason lists, case agent picker, dispute staff may open job
    evidence (logged). 39 screen tests, 495 server tests; checked in the browser against the real API (session 84). Gaps: KI-052.
  - Step 10.8 DONE (D-122): admin screens for payments, reconciliation and refunds; payout runs, provider balances
    and statements, cash commission, payout account review; reports with CSV; audit log; system settings, areas and
    reason lists; staff and permissions. Dashboard money cards link to them. Report category filter now takes the
    public category id. 52 screen tests, 495 server tests; checked in the browser against the real API (session 85).
    Gaps: KI-053.
  - Step 10.9 exit check DONE (D-123): server tests trace one dispute from the problem report to a paid-out week with
    balanced books and show every dashboard card and report total equals its list or the ledger; the permission and
    audit sweep and the agent limits were already covered. 58 Playwright checks on the admin site
    (`Frontend/admin/e2e`, `npm run e2e`). Found and fixed: "payouts due" card list, restriction reason on
    `/auth/me`, restriction notice A-06 in both phone apps (checked on the emulator with
    `maestro/account-status.yaml`). Added "Cancel run" for a draft payout run (migration `PayoutRunCancel`, script
    025). 498 server tests, 54 admin screen tests, 143 app tests. Left over: KI-054.
  (The Phase 4 step notes below are kept for reference.)
  - Step 4.1 DONE: finishing a new account (name + terms → Active), profile, saved addresses, reason lists
    (migration 011, D-056). 277 tests pass.
  - Step 4.2 DONE: fixed-price bookings — price preview, request, accept / decline, answer timer (background job),
    lists and detail for customer, provider and company, status history (migration 012, D-057). 296 tests pass.
  - Step 4.3 DONE: assignment and clashes — assign / reassign, double-booking guards in the database, booked times out
    of search, "assign by" reminder and unassigned-at-start timer, member job views (migration 013, D-058).
    303 tests pass.
  - Step 4.4 DONE: doing the job — start travel, arrival code, start work, work photos and notes, completion code or
    in-app confirmation, customer code display / renewal (migration 014, D-059). 309 tests pass.
  - Step 4.5 split in two (D-061). Step 4.5a DONE: asking for quotes — requests to up to 5 providers, quotes with
    lines and versions (sent prices can't change, database trigger), inspection offers, choosing one makes a booking
    request, reopening when it falls through, request expiry (migration 015). 317 tests pass.
  - Step 4.5b DONE: prices on a booking — inspection step, after-inspection / on-site / extra-work prices, approve,
    turn down (end or ask for a new price), withdraw, 24-hour new-price timer, extra-work flags (migration 016,
    D-062). 324 tests pass.
  - Step 4.6 split in two (D-063). Step 4.6a DONE: cancellation — preview with fee and reasons, customer and provider
    cancel, visit / inspection fee after travel, slot freed. No database change. 330 tests pass.
  - Step 4.6b DONE: problem reports — `report-problem` puts the booking in `Disputed` and opens a dispute case with
    the description and photos (`trs.Cases`, `trs.CaseMessages`, migration 017, D-064). 338 tests pass.
  - Exit check DONE: throwaway local database built from zero two ways (scripts 001–017 twice, and EF), same objects
    as dev, 339/339 tests, then deleted. New test for changes after completion and cancelling handed-in work.

## Done (with evidence)
- GitHub (private): https://github.com/abdheshmishra/KaamKaaj — `main` = Phase 0, `develop` = all Phase 1 work, pushed.
- Checks: every inventory screen has one spec with all 11 template fields; all 231 screen endpoints are covered by the
  API files; every table the API uses exists in the schema; all 7 database diagrams render.
- New PC (2026-12-13, D-065): repo at `C:\KaamKaaj`; database `WorkerMarketplace_Dev` restored into local
  `localhost\SQLEXPRESS` (SQL Server 2022 Express, Windows sign-in), migrations 001–017 applied. Connection string and
  keys are in `dotnet user-secrets` on this PC. The old UAT server 192.168.9.85 is not used from here.

## Not done / not verified
- Fixed-price bookings work end to end (request → accept → assign → travel → arrival code → work → completion).
  Quoted, inspection and "starting from" jobs work from request to completion, including extra work. Cancellation
  works (fees recorded, not collected). Problem reports open dispute cases, which admins and support agents now handle and resolve (D-117; gaps KI-048). Payments (cash and online) work end to end with the test payment company only (real eSewa / Khalti waits for OD-03b). Location rows are empty (KI-009).
- Sign-in gaps waiting for other modules: KI-010. Booking pieces waiting: KI-017, KI-018, KI-019, KI-020, KI-022, KI-023, KI-047, KI-048, KI-049, KI-050, KI-051, KI-052, KI-053, KI-054; web: KI-024, KI-025, KI-026, KI-027, KI-028, KI-029, KI-030, KI-031, KI-032, KI-033; mobile: KI-034.
- Open decisions for later phases: OD-01, OD-03b, OD-04b, OD-09, OD-15 (OD-06b answered — D-060); follow-ups
  F-01…F-11 (`UX_OPEN_ISSUES.md`), G-01…G-11 (`API_OPEN_QUESTIONS.md` Part 3).
- Risks: KI-001 (.NET 9 support window). This PC builds with SDK 9.0.124 (KI-021 resolved). Production must run ASP.NET Core runtime 9.0.21 or newer
  (D-126). KI-055: two accepted phone-app package advisories; the websites' security headers are set at hosting.

## Next 3 actions (in order)
1. Phase 11 — QA, security and pilot launch (plan D-124). Step 11.1 DONE: GitHub Actions CI (`.github/workflows/ci.yml`)
   builds everything and runs every test on each push (see ENVIRONMENT_SETUP "CI"); check the Actions tab after a
   push (the owner's Chrome is signed in to GitHub — use Claude in Chrome; the built-in browser pane is not). Step 11.2
   DONE (D-125): race tests need `WM_RACE_DB` = a throwaway database built with `build-database.sh` (locally
   `WorkerMarketplace_Race`, never the dev database); new admin / customer endpoints with ids must be added to
   `OwnerAccessSweepTests`, new POSTs need `[RequireIdempotencyKey]` or a reason in `RepeatSafetySweepTests`.
   Step 11.3 DONE (D-126): findings in `06_Testing/SECURITY_REVIEW.md`. CI now fails on vulnerable .NET packages and
   on unaccepted high / critical npm advisories (`.github/scripts/npm-audit.mjs`). A security fix for a package that
   another one pulls in: add a `PackageVersion` line in `Directory.Packages.props` (transitive pinning is on).
   Behind a reverse proxy set `Network:KnownProxies` (ENVIRONMENT_SETUP "Hosting notes").
   Step 11.4 DONE (D-127): load test `Tools/load-test/run.mjs` (README there; throwaway database
   `WorkerMarketplace_Load` exists locally with 303 workers and 200 customers; `api-load` preview entry in
   `.claude/launch.json` runs the Release build on :5090 against it); website check `npm run perf` in Frontend/web.
   Search and free times reuse the worker list for 30 s (`Discovery:BrowseCacheSeconds`; tests set 0); never use
   `FindForBrowsingAsync` for booking, accepting or quoting. Fixed status lists in hot queries: `EF.Constant(...)`.
   Step 11.5 DONE (D-128): `Database/Operations/backup-database.sh` and `restore-drill.sh` (drill names must end in
   `_RestoreDrill`; sqlcmd cuts nvarchar(max) values at 256 characters, so cast long text to a sized nvarchar),
   `Tools/operations/check-health.sh`; CI runs a backup and drill of its race database. `api-logfile` preview entry
   (gitignored) runs the Release API on :5091 with daily JSON log files in the scratchpad (Serilog file path must be
   a `C:/…` path, not `/c/…`). Scheduling them on the real server waits for hosting (KI-057).
   Step 11.6 DONE (D-129): outside Development the API refuses unsafe settings at start-up
   (`Foundation/ProductionSettingsCheck.cs`; add a rule there when a new setting holds an address or a stand-in);
   `appsettings.Production.json`; Android release signing plugin `Frontend/mobile/plugins/with-release-signing.js`
   (`WM_UPLOAD_*`, `WM_RELEASE=1`, `WM_VERSION_CODE`), `eas.json`. `C:\wm\android` is currently prepared for a
   release build: run `expo prebuild --clean` again (maestro README) before the emulator development builds.
   Step 11.7 DONE as far as possible (D-130): legal texts are files in `API/Legal` (`{document}-{version}.{language}.md`,
   version = the `Terms` setting) served by `GET /api/v1/legal/{document}` to the website help pages (the apps open
   them); `import-areas --file <csv> [--check]` loads wards (switched off; never removes); the draft
   `Database/SeedData/areas-kathmandu-valley-DRAFT.csv` is unverified — never load it into the dev database; data-keeping
   job `DataRetention` every 6 h with settings group "retention" (legal-choice periods 0 = keep until OD-09). When a new
   table points at `fil.Files`, add it to `DataRetention.RemoveUnattachedUploadsAsync` or its files will be removed.
   Next: 11.8 limited pilot is the owner's (needs KI-058: real server, SMS adapter); then 11.9 exit check.
   Admin site pattern: each screen in `src/app/navigation.ts` (with its permission), `src/app/pages.tsx` (lazy) and
   `src/app/routes.tsx` (guarded); every state change through `SensitiveDialog` with the record ETag; lists with
   `DataTable` + `Pager` (non-personal filters in the address, free-text search in a POST body); dialog reasons from
   `useReasons(listCode)`. Backend tests use last week for payout runs in the same database: avoid preparing a local
   run for the last ended week (if you do, cancel it: "Cancel run", D-123). Run: `admin` preview server (in
   `.claude/launch.json`, gitignored) with the `api` one; local staff account: `create-first-admin` with test details,
   then `/password/<token>` on 5174 (the backend tests can deactivate staff, so make a new one after `dotnet test` if
   sign-in fails). Admin checks: `cd Frontend/admin`, Node 22 on PATH, `npx tsc -b`, `npx oxlint`, `npm test`,
   `npm run build`; browser checks `npm run e2e` with `WM_ADMIN_EMAIL` / `WM_ADMIN_PASSWORD` set in the shell (never
   in a file in Git; the saved sign-in in `e2e/.auth` is reused). After changing the API, `npm run api-types` with
   the API running.
   Settings: add a new one to `Operations/Settings/SettingsCatalog.cs` (options class + property + range); code reads
   it through `IOptions<T>.Value` at the moment it needs it (never copy it in a constructor). New admin endpoints
   still go into `AdminAccessSweepTests.AuditedActions`; response type names must not repeat existing ones (Swagger test). Staff
   emails (links) land in `%TEMP%\WorkerMarketplace\dev-email.txt` in Development. Step 9.9 is done later, when the owner has eSewa / Khalti sandbox keys (OD-03b): add the
   adapter, repeat `e2e/payments.spec.ts` and `maestro/payments.sh` against the sandbox. Payment checks: `bash
   maestro/payments.sh` (emulator, both code servers, API running) and `npx playwright test e2e/payments.spec.ts`.
   The server allows 10 booking requests per person per hour (kept in memory): restart the `api` preview between full
   Playwright runs. Dev sign-in codes are limited per number, IP and device per hour; for a long local check start the
   API with `Otp__MaxPerPhonePerHour` raised in `.claude/launch.json` (local only, never committed, remove after).
   Python is not installed here. Both emulator builds now include `expo-location`; `bash maestro/run.sh`
   runs all app flows (7.7 + 8.8, about 25 minutes, run it alone). SMS alerts (8.6) land in `%TEMP%\WorkerMarketplace\dev-sms.txt` next to the codes. Live layers: when adding
   a hub event, add it to `eventNames` in `src/realtime/hub.ts` (web and mobile) as well as `events.ts` — the fake
   hub in tests does not check this list. The emulator has both development builds (`C:\wm`); they
   use the code server ports 8082 (customer) and 8083 (provider); `run.sh` sets up the port forwarding. To run the emulator checks: start the API (`api` preview server), the emulator
   (`~/tools/android-sdk/emulator/emulator.exe -avd wm_pixel -no-snapshot-save -no-boot-anim -memory 4096 -cores 4 -gpu host`),
   and each app's code server from `C:\wm` (`APP_VARIANT=customer npx expo start --port 8082`, provider on 8083;
   copy changed files from the repo with robocopy first, see the README). Set `JAVA_HOME` to
   `~/tools/jdk-17.0.21.1+2` and `ANDROID_HOME` to `~/tools/android-sdk` (Windows paths via `cygpath -w`). Stop
   Gradle with `./gradlew.bat --stop` after building (it holds a lot of memory). App: `cd Frontend/mobile`, Node 22
   on PATH (`export PATH="/c/Users/ACER/tools/node22:$PATH"`), `npx jest`, `npx tsc --noEmit`, `npx oxlint src`,
   `npx expo-doctor`. Backend tests: stop the `api` preview server, `export
   WM_TEST_DB='Server=localhost\SQLEXPRESS;Database=WorkerMarketplace_Dev;Trusted_Connection=True;TrustServerCertificate=True'`
   (each test rolls back), `dotnet test`. Screen tests: RNTL 14's `render` / `fireEvent` are async (always
   `await`); fake the API by replacing `globalThis.fetch`; `queryClient.clear()` after each test; variables in
   `jest.mock` factories start with `mock`; never `{text && …}` where text can be ''; don't mix plain `render` and
   `renderRouter` in one test file (the later screens stay empty); `act(…)` around a plain call broke later tests too. Dev accounts: customer
   +9779800000151; workers Sita +9779800000101, Hari +9779800000102, Maya +9779800000103; company "Sample Cleaners
   (sample)": admin Ramesh +9779800000111, members Bikash …112, Sunita …113, Gita …114; applicants …171, …172, …173.
   Dev SMS codes in `%TEMP%\WorkerMarketplace\dev-sms.txt` (at most 5 per number per hour).
2. Owner: look over D-067…D-104 (approved on your behalf); for Phase 9: choose eSewa or Khalti and open a merchant / sandbox account (OD-03b), fee amounts (OD-04b), and arrange the legal review before real money (KI-038); optionally turn on Windows long paths (admin: `LongPathsEnabled` = 1) so the apps can be built straight from the repo; for Phase 7/8 now: the SMS gateway (OD-15), a free Expo account (send the project id) and a free Firebase project for Android push, and an Apple Developer account for iPhone (D-086, D-091); whether providers need a no-show report (KI-030); quote reject reasons and Nepali reason labels (KI-016); fee amounts (OD-04b).
3. Owner: the WhatsApp token is saved and 9 booking texts wait for Meta's approval (`whatsapp.sh status`). The trial server is online (http)
   at kaamkaaj-test.runasp.net (D-133). Next: when the host has turned https on, `setup-server.sh admin`, then `TEST_HOSTING.md` 6. Sign-in code there: 123456 (D-134).
   The Android apps for that address are in `out/apps` (not in Git).
   Local leftover: database `WorkerMarketplace_HostedTest` on this PC (throwaway).
4. Owner: work through `07_Deployment/PILOT_CHECKLIST.md` — legal texts, check the draft ward list, catalog content, OD-09 periods, staff and pilot group (KI-059); before launch KI-012, KI-014, KI-058.

## Suggested first message for the next session
"Continue the Worker Marketplace project in C:\KaamKaaj (branch develop). Read
Documentation/00_Project_Baseline/SESSION_HANDOVER.md and the other control files, summarise current state,
then: help with the first real WhatsApp test and the trial server (WHATSAPP_SETUP.md, TEST_HOSTING.md, KI-060); step 9.9 if the owner now has eSewa or Khalti sandbox keys (OD-03b); load the owner's pilot content if supplied (PILOT_CHECKLIST, KI-059); otherwise ask the owner which of KI-058 / KI-059 to take next (step 11.8 needs a real server and SMS company)."

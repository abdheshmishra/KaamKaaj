# PROGRESS_LOG — Worker Marketplace

Newest session first. Use the template at the bottom.

---

## Session 2026-12-26 (94)
Phase / milestone: Phase 11 — owner's request: WhatsApp codes and booking messages, free trial server
Status: code DONE (D-131, D-132); the real WhatsApp send and the upload wait for the owner's accounts. New KI-060, KI-061.

### Completed
- Sign-in codes go by WhatsApp (`IWhatsAppSender`, `Infrastructure/WhatsApp`, `Otp:Channel`); website and app texts say so.
- WhatsApp messages to customer, provider side and admins when a booking is made, accepted and finished
  (`WhatsAppTemplates`, `WhatsAppUpdates`, outbox channel `WhatsApp`, migration 027 applied to dev).
- Command `whatsapp texts | create-templates | status | test-code | test-message`.
- Trial server: `HostedTest` environment, customer website served by the API (`BundledWebsite`), sample catalog without people,
  `Tools/test-hosting/build-packages.sh`. Guides `WHATSAPP_SETUP.md`, `TEST_HOSTING.md`.

### Evidence
- `dotnet test` (WM_TEST_DB): 576 passed, 5 race tests skipped; those 5 passed separately with WM_RACE_DB.
- Website: 211 passed, tsc and oxlint clean. Admin: 54 passed. Mobile: jest 148 passed, tsc and oxlint clean.
- The finished package, run on this PC as `HostedTest` on a new database (scripts 001–027) with a stand-in for Meta:
  health 200, `/` and page addresses 200, unknown API addresses 404, `/swagger` 404, customer sign-in with the WhatsApp code,
  first admin → password → staff sign-in code to the right number, 0 errors in the log. This run found that `/` was 404; fixed
  and covered by `BundledWebsiteTests`.

### Added later the same day
- `Tools/whatsapp/whatsapp.sh` (save, send-texts, status, test, off, on) and exact click steps in `WHATSAPP_SETUP.md`. Every command was run
  against a stand-in for Meta; the fake values were removed afterwards. CI run 14 passed.
- Seen in the owner's Meta account: the app exists and has WhatsApp; it waits at the page where the owner accepts Meta's terms.

- Commands `whatsapp number` and `whatsapp register` for the owner's own number (Meta's website can't register it): unit test plus a run
  against a stand-in. Meta's own sample message arrived on the owner's phone.

- Trial server on one free site (D-133): admin portal under `/admin`, download page `/apps.html`, `setup-server.sh`, `build-apps.sh`.
  Checked on this PC with the finished package and a throwaway database: website, `/admin`, `/admin/`, a password link and
  `/apps.html` open in a browser; first admin made with the script. Found and fixed: `/admin` without a last slash was an empty page.

- Both Android test apps built for https://kaamkaaj-test.runasp.net (42 MB each, arm64, own test key; signature and built-in address
  checked, not yet installed on a phone). In the owner's account at the free host: website and database created, still empty.

- The owner's token works at Meta: 9 booking texts sent for approval, the sign-in code text refused twice (KI-060). Because of that, on the
  owner's request (D-134): fixed sign-in code 123456 and a private message file, trial server only.
  `dotnet test`: 584 passed, 5 race tests skipped; those 5 passed separately with WM_RACE_DB. Finished package on this PC as `HostedTest`:
  123456 signs in, 654321 is refused (422), the message is in `private/sign-in-codes.txt`, that file, `web.config` and the settings file
  answer 404 to visitors, health Healthy. The same package as `Production` with these settings refuses to start.
- The trial server is online: package uploaded and unpacked on kaamkaaj-test.runasp.net. From outside: `/health/ready` Healthy with the database,
  `/`, `/admin`, `/apps.html` answer, one Android app downloaded in full (42,437,305 bytes); `web.config`, the settings file, the code file and the
  zip answer 404. Only http so far: asked the host for https in the ticket after the upload.
- 27 Dec 2026: the host turned https on. From outside with `curl`: valid certificate, `/health/ready` 200 Healthy with the database, `/`, `/admin`,
  `/apps.html` 200, http answers 307 to https, both Android apps offered (42 MB each); `web.config`, the settings file, the code file and the zip
  404. The website with its sample services opens in a browser over https.
- 27 Dec 2026: the owner made the first admin with `setup-server.sh admin`, set the password and reports signing in to the online admin portal.

### Not done
- No message of ours delivered through the real Meta service yet; customer and worker sign-in and a whole booking on the real host.

---

## Session 2026-12-25 (93)
Phase / milestone: Phase 11 — step 11.7 pilot readiness
Status: DONE as far as it can go without the owner (D-130). New KI-059 (Medium); KI-009, KI-011, KI-012, KI-013 updated.

### Completed
- Legal texts: `GET /api/v1/legal/{document}` (`API/Identity/LegalTexts.cs`, `LegalController.cs`) serving
  `Legal/{document}-{version}.{language}.md` for the version people accept; start-up warning when a text is missing;
  website help pages show the text (`HelpPage`, `LegalTextView`), the provider agreement got its own page; the apps'
  sign-in, Account and application review open those pages (`lib/help.ts`).
- Wards: `import-areas` command (`Application/Geography/AreaImport.cs`, `API/Discovery/AreaImportCommand.cs`) and the
  unverified draft `Database/SeedData/areas-kathmandu-valley-DRAFT.csv`.
- Data keeping: `DataRetention` + `DataRetentionWorker` (every 6 h), `RetentionOptions`, 4 settings in a new
  "retention" group (admin labels "Data keeping"), `IFileStorage.DeleteAsync`.
- `07_Deployment/PILOT_CHECKLIST.md`; DEPLOYMENT_GUIDE (areas, legal and retention settings), OPERATIONS (job logs),
  API detail file (`GET /legal/{document}`).

### Evidence
- `dotnet test` (WM_TEST_DB + WM_RACE_DB): **558 passed** (21 new: 4 data keeping, 3 legal texts, 11 area file,
  3 area import).
- `import-areas --file Database/SeedData/areas-kathmandu-valley-DRAFT.csv` against `WorkerMarketplace_Race`:
  `--check` → "Checked (nothing saved) … 1 provinces, 3 districts, 21 municipalities, 247 wards"; first load → the same,
  saved; second load → all 0. sqlcmd: 247 wards, 0 switched on; Nepali name stored (first character U+0915).
- Release package (`dotnet publish -c Release`) contains `Legal/README.md`; started with
  `ASPNETCORE_ENVIRONMENT=Production` and safe settings: `GET /api/v1/legal/terms` →
  `{"document":"terms","version":"draft-1","language":"en","text":null}`, `/api/v1/legal/cookies` → 404,
  `/health/ready` 200, warning "Legal texts: no English text for the current version of terms, privacy,
  provider-agreement…" with the 6 others.
- Frontend/web: `npm test` 211 passed (3 new), `npx tsc -b`, `npx oxlint`, `npm run build` clean.
  Frontend/admin: 54 passed, tsc, oxlint, build clean. Frontend/mobile: `npx jest` 148 passed (1 new), `npx tsc
  --noEmit`, `npx oxlint src` clean.

### Not done / next
- KI-059: the owner's legal texts, verified ward list, catalog, OD-09 periods, staff and pilot group.
- Next: step 11.8 limited pilot (owner) once a real server and SMS company exist (KI-058), then 11.9 exit check.

---

## Session 2026-12-24 (92)
Phase / milestone: Phase 11 — step 11.6 production setup
Status: DONE (D-129). New KI-058 (Medium).

### Completed
- `ProductionSettingsCheck` (start-up check outside Development) + 14 tests; `appsettings.Production.json`;
  development settings left out of the release package.
- Android release signing plugin, `WM_RELEASE` / `WM_VERSION_CODE` checks in `app.config.ts`, `eas.json` profiles,
  key files ignored by Git, 4 plugin tests.
- `07_Deployment/DEPLOYMENT_GUIDE.md`: pieces, owner checklist, release builds, database and its login, server
  settings, web server rules, go-live checks, updates and roll-back.

### Evidence
- `dotnet publish src/WorkerMarketplace.API -c Release -o <scratchpad>/publish`: 29 MB, 15 s; contains
  `appsettings.json` and `appsettings.Production.json` only.
- Started with `ASPNETCORE_ENVIRONMENT=Production` and nothing set: refused, listing 3 problems (no database,
  http://localhost admin address, no invitation address) after 7 warnings.
- Started with a database, three generated keys and https addresses (against `WorkerMarketplace_Load`):
  - `/health/ready` 200 with the security headers; `/swagger/index.html` 404; test payment page 404;
  - 6 "Not ready" warnings, no errors;
  - log file `logs/api-20261224.json` written.
- `npm run build` in Frontend/web (204 files, 3.8 MB) and Frontend/admin (137 files, 2.6 MB): no source maps; the
  only "localhost" is the router library's placeholder.
- Mobile:
  - `WM_RELEASE=1 EXPO_PUBLIC_API_URL=http://10.0.2.2:5080 npx expo config` → refused; without
    `WM_VERSION_CODE` → refused; with https addresses and code 7 → `versionCode: 7`.
  - In `C:\wm` after `expo prebuild`: `gradlew app:assembleRelease` without the key → "Release build needs the upload
    key", BUILD FAILED.
  - With a throwaway key: BUILD SUCCESSFUL in 14 m 22 s, 43 MB APK. `apksigner verify --print-certs`: verifies,
    signer "CN=Throwaway test key", not debuggable, `https://api.example.org` built in. The key was deleted afterwards.
- Tests:
  - `dotnet test` (WM_TEST_DB + WM_RACE_DB): **537 passed**. The first run had SQL sign-in timeouts while the Gradle
    build process held memory; after `gradlew --stop` all passed.
  - `npx jest` in Frontend/mobile: 147 passed (21 suites). `npx tsc --noEmit`, `npx oxlint src plugins`: clean.

### Not done / next
- KI-058 (real host, SMS adapter, store accounts). Next: step 11.7 pilot readiness.

---

## Session 2026-12-24 (91)
Phase / milestone: Phase 11 — step 11.5 backup, restore, monitoring and incidents
Status: DONE (D-128). New KI-057 (Medium).

### Completed
- `Database/Operations/backup-database.sh`: full backup with checksums, read back, files archive, second copy, 14-day clean-up.
- `Database/Operations/restore-drill.sh`: restore into `<name>_RestoreDrill` only, DBCC CHECKDB, tables, migrations,
  ledger balance, row counts, comparison with the source, RTO / RPO, then removed.
- `Tools/operations/check-health.sh`: health endpoints, Fatal / error counts in the JSON log files, backup age.
- CI step "Back up a database and restore it in a drill" (race-test database).
- `07_Deployment/OPERATIONS.md`: schedules, log file settings, business figures, incident steps (database restore,
  SMS down, payment company down, data leak), contacts to fill in.

### Evidence
- `SQLCMD="sqlcmd -S localhost\\SQLEXPRESS -E" BACKUP_DIR='C:\Users\Public\WMBackupTest' FILES_ROOT=<test folder>
  COPY_DIR=/c/Users/Public/WMBackupCopy bash Database/Operations/backup-database.sh WorkerMarketplace_Dev`:
  32.9 MB written and checked in 0–1 s, files archived, copied, 1 backup older than 14 days removed (a test file
  dated 20 days back). Exit 0. Without BACKUP_DIR (server default folder): backup fine, clean-up warning only.
- `restore-drill.sh <Dev backup> WorkerMarketplace_Dev`: all 10 checks ok (CHECKDB clean, 83 tables, 26 migrations,
  48 journals 0 unbalanced, same tables / migrations as the source), **5 s**, drill database removed. Exit 0.
- Same for `WorkerMarketplace_Load` (64.1 MB, 5,553 bookings): all ok, **7 s**. Exit 0.
- Failing cases: a cut-off backup file → "the restore itself did not work", exit 1; `DRILL_DB=WorkerMarketplace_Dev`
  → refused, exit 2; no database left behind in either case.
- `check-health.sh` against the Release API with file logging on (`api-logfile` preview, :5091): live 9 ms, ready
  26 ms, log 0 errors 0 fatal, backup 0 h old, exit 0. With a wrong address, 3 test Fatal lines, 25 test errors and
  a 3-day-old backup: 5 problems, exit 1 (a Fatal line from 23 days ago ignored). Empty folders: 2 problems, exit 1.
- The "sign everyone out" SQL in OPERATIONS.md 4.4 ran on `WorkerMarketplace_Load` inside a transaction: 1,017
  sessions and 1,017 refresh tokens, rolled back (1,017 still open afterwards).

### Not done / next
- Scheduling on the real server, alarm route, contacts (KI-057). Next: step 11.6 production setup.

---

## Session 2026-12-24 (90)
Phase / milestone: Phase 11 — step 11.4 performance at pilot load
Status: DONE (D-127). New KI-056 (Low).

### Completed
- Load test `Tools/load-test/run.mjs` (plain Node) with README. Dev-only `seed-dev-data --load-workers N`. Throwaway
  database `WorkerMarketplace_Load`: 303 workers, 200 customers, 5,553 open bookings by the end.
- Website first-screen check `npm run perf` (`playwright.perf.config.ts`, `e2e/first-screen.perf.ts`).
- Speed fixes:
  - Fixed status lists written into the SQL (`EF.Constant`) in search, free times and booking / job lists.
  - Index `IX_Bookings_SlotStart` (migration 026, applied to the Dev, Race and Load databases, twice each).
  - Calendars grouped once per request.
  - 30-second reuse of who offers a service in a ward, for search and free times only (`BrowseRosterCache`,
    `Discovery:BrowseCacheSeconds`).
- Report `06_Testing/PERFORMANCE_REPORT.md`.

### Evidence
- **Pilot pace** (200 customers, 5–15 s pauses, 300 s; `LOAD_THINK_MIN_MS=5000 LOAD_THINK_MAX_MS=15000 node
  Tools/load-test/run.mjs`): 18,789 requests, 62.6 a second, 0 server errors. 95%: **reads 84 ms, writes 58 ms**,
  search 108, free times 91. Exit 0 (passed).
- **Stress pace** (1–4 s pauses), four rounds, each 0 server errors:
  - Round 1: 185 a second, search 95% 823 ms, reads 625.
  - Round 4 (after the fixes): 193 a second, search 95% 929 ms (50%: 573 → 212), reads 594, writes 910.
  - Single search on a quiet machine: 102 → 29 ms.
- Query evidence (`SET STATISTICS`):
  - Booked-times reads: 4,964 → 10 pages with the new index.
  - The parameter status list ran 3,622 times per query (plan); processor time 62 → ~0 ms with fixed values.
- `npm run perf`: usable 2,914 / 1,819 / 1,914 ms (limit 3,000; the first visit right after the API started),
  213–295 KB. 1 passed.
- `dotnet build -v q` and `-c Release`: 0 warnings, 0 errors. `npm run lint` and `tsc -p tsconfig.e2e.json`
  clean in Frontend/web.
- Full server suite (WM_TEST_DB + WM_RACE_DB): `dotnet test --no-build` → **523 passed**, 0 failed, 0 skipped
  (517 + 4 `BrowseRosterCacheTests` + 1 `BrowseReuseTests` + 1 load-worker seeding test).

### Not done / next
- Step 11.5 backup, restore drill, monitoring and incidents. KI-056 speed notes for the real server.

---

## Session 2026-12-24 (89)
Phase / milestone: Phase 11 — step 11.3 security review
Status: DONE (D-126). New KI-055 (Low).

### Completed
- Security review against OWASP Top 10 and NFR-SEC-001…008; findings ranked in `06_Testing/SECURITY_REVIEW.md`.
  No critical findings. Two high findings (vulnerable packages) fixed, two medium ones fixed with tests, one medium
  accepted.
- Packages: Microsoft 9.0.15 → 9.0.23 (SignalR CVE-2026-70159) and the `dotnet-ef` tool; `Microsoft.Bcl.Cryptography`
  pinned to 10.0.16 (CVE-2026-128145) with central transitive pinning turned on.
- Real caller address behind a reverse proxy, trusted only from named proxies (`Foundation/ProxyHeaders.cs`; test
  `Api/ProxyHeaderTests`).
- CSV export: tab and carriage return guarded as formula starts (`Operations/CsvCell.cs`; test `Unit/CsvCellTests`).
- CI: the server job fails on any vulnerable .NET package; the websites and phone app jobs fail on unaccepted high /
  critical advisories in shipped npm packages (`.github/scripts/npm-audit.mjs`).
- Hosting notes (runtime ≥ 9.0.21, `Network:KnownProxies`, website headers) in ENVIRONMENT_SETUP.

### Evidence
- `dotnet list WorkerMarketplace.sln package --vulnerable --include-transitive`: before, Tests had SignalR.Common
  9.0.15 (High); after the bump, API and Tests had Bcl.Cryptography 10.0.2 (High); after the pin, **all 5 projects
  "no vulnerable packages"**. `dotnet build -v q` → 0 warnings, 0 errors.
- `npm audit` (shipped and full): web 0, admin 0. Mobile shipped: 2 high (css-select, domutils) + 23 moderate.
  `node ../../.github/scripts/npm-audit.mjs`: web / admin exit 0; mobile with the two accepted exit 0, without them
  exit 1.
- Secret scan, `git log --all -p` over 189 commits (file names + content patterns): only test fixtures, a deliberate
  fake in a test, and `<secret>` placeholders; the dev admin sign-in never appears.
- `dotnet test --filter ProxyHeader|ApiFoundation|RepeatSafety` → 18 passed; `--filter CsvCell` → 9 passed.
- Full server suite (WM_TEST_DB + WM_RACE_DB): `dotnet test --no-build` → **517 passed**, 0 failed, 0 skipped (5 m 3 s; 506 before + 2 proxy + 9 CSV).

### Not done / next
- Step 11.4 performance at pilot load. Websites' security headers at hosting (KI-055).

---

## Session 2026-12-24 (88)
Phase / milestone: Phase 11 — step 11.2 missing tests
Status: DONE (D-125). KI-023 resolved.

### Completed
- Race tests (`Races/RaceTests.cs`) with a "committed" test-server mode against a throwaway database (`WM_RACE_DB`):
  five accepts of one request; five customers asking one worker for the same time; one booking request sent five
  times with one key; a payment confirmed by the customer and the payment company's callbacks together; a refund
  approved three times together. CI builds a second throwaway database for them.
- Access sweep (`Api/OwnerAccessSweepTests.cs`): every customer / provider / company endpoint with a record id,
  tried by another customer and another worker on a customer's real records; reads refused, changes refused, records
  unchanged; new endpoints with unknown ids fail it.
- Repeat-safety sweep (`Api/RepeatSafetySweepTests.cs`): every POST needs an Idempotency-Key or is listed with the
  reason.
- No server change was needed: none of the three found a gap. Two first-run failures were mistakes in the new tests
  (a second request for a taken time is already refused when it is made; an online refund writes two journals by
  design).

### Evidence
- Race tests: `WM_RACE_DB=…WorkerMarketplace_Race… dotnet test --no-build --filter Races` → **5 passed**, four runs
  in a row (10–11 s each). The race database was built with `build-database.sh WorkerMarketplace_Race` (25 scripts
  twice).
- Access sweep: **passed**; as a check it was run once with the owner added as an "outsider" and then failed, listing
  the owner's own reads (case, job request, payment …) — so it really calls the endpoints with real ids. Reverted.
- Repeat sweep: **2 passed** (first run listed 25 POSTs without a key; each is listed with its reason).
- Full server suite with `WM_TEST_DB` (dev) and `WM_RACE_DB`: **506 passed**, 0 failed, 0 skipped (3 m 47 s).
- CI run #4 (commit "Check nobody can reach another person's records or repeat an action"): all 4 jobs succeeded
  in 5 m 27 s; server job "Passed! - Failed: 0, Passed: 506, Skipped: 0, Total: 506" (race tests ran on Linux too).

---

## Session 2026-12-24 (87)
Phase / milestone: Phase 11 — plan (D-124) and step 11.1 CI on every push
Status: Plan written; 11.1 DONE.

### Completed
- D-124: Phase 11 step plan (11.1 CI … 11.9 exit check); ROADMAP Phase 11 IN PROGRESS with its steps.
- `.github/workflows/ci.yml`: on every push to develop / main and on pull requests — server (throwaway SQL Server
  2022 container built from `Database/Scripts` twice, Release build, sample data, every server test), customer and
  admin websites (code checks, screen tests, build), phone app (route types, type check, code checks, screen tests).
  Keys and the database password are made up inside each run; nothing stored in GitHub.
- `Database/Scripts/build-database.sh`: builds a database from zero with every script and repeats them; used by CI
  and on this PC. ENVIRONMENT_SETUP has a CI section.
- Actions moved to v5 after the first run warned about Node 20.

### Evidence
- On this PC: `build-database.sh WorkerMarketplace_CiCheck` → 25 scripts twice, no error, "25 migrations
  recorded" (25 s); `seed-dev-data` → sample data added; `dotnet test --no-build` with `WM_TEST_DB` on that new
  database → **498 passed**, 0 failed, 0 skipped (4 m 24 s); check database dropped afterwards.
  `dotnet build -c Release` → 0 warnings, 0 errors. Customer website: lint clean, **208 passed**, built; admin:
  lint clean, **54 passed**, built; phone app: tsc clean, lint clean, **143 passed**.
- GitHub Actions run #1 (commit "Run builds and all tests on GitHub for every push (CI)"): all 4 jobs succeeded in
  4 m 16 s; the server job log shows "Passed! - Failed: 0, Passed: 498, Skipped: 0, Total: 498"; the database
  password shows as *** in the log. One warning (actions on Node 20) → fixed in the next commit; run #2 (commit
  "Move CI to the current GitHub action versions"): all 4 jobs succeeded in 5 m 44 s with no warnings (websites 208
  and 54 tests passed in the job summaries).

---

## Session 2026-12-24 (86)
Phase / milestone: Phase 10 — step 10.9 exit check
Status: DONE (D-123). Phase 10 DONE.

### Completed
- Exit criteria checked one by one (D-114): permission and audit sweep (existing, now also covers the new cancel
  endpoint); support agent limited to assigned cases and fields (existing test); new server test tracing one dispute
  from the problem report to a paid-out week with balanced books; new server test showing every dashboard card and
  count equals the list it opens and the reports equal the dashboard and the ledger.
- Playwright for the admin website (`Frontend/admin/e2e`, `npm run e2e`): every screen and the first record of each
  list at desktop and tablet size; loading, error with Retry, offline and no-access states; KYC approval of a new
  applicant made through the API; dispute resolution of a cash job reported at hand-in; restriction with its audit row,
  then lifted. The newest sign-in cookie is kept between tests (the server rotates it), and a working saved sign-in is
  reused.
- Found and fixed: the "payouts due" dashboard card opened the full balances list (balances now take `payable=true`,
  with a filter on the screen); `/auth/me` never gave the restriction reason (now the reason list label in the
  person's language, since, ends); the phone apps had no restriction notice (A-06 banner on both homes and the A-06
  screen; suspended or closed accounts open on it).
- Decided the open admin gaps: "Cancel run" for a draft payout run on the server and the run page (frees the week;
  migration `PayoutRunCancel`, script 025 applied to dev twice); agents keep seeing file lists only; the rest stays
  low (KI-051…KI-053). Old admin shell test uses a real permission now.
- Docs: D-123, KI-054, KI-051…KI-053 updated, ROADMAP 10.9 and Phase 10 ticked.

### Evidence
- Backend: `dotnet build -v q` → 0 errors. With `WM_TEST_DB` set, `dotnet test --no-build` → **497 passed, 1 failed**
  (7 m 54 s). The failure was `DevSampleDataTests` after an earlier version of the KYC browser check had renamed the
  sample worker Hari through an ID change; the check was changed to a new applicant, Hari's name put back, and
  `dotnet test --no-build --filter DevSampleDataTests` → **6 passed**. The new and changed tests passed on their own
  runs: payouts + sweep + schema → **11 passed** (incl. the dispute trace and the cancel-run test); dashboard / report
  totals → passed; people + access rules → **28 passed** (incl. the restriction reason on `/auth/me`).
- Database: `sqlcmd -E -I -b -i Database/Scripts/025_PayoutRunCancel.sql` run twice → no error;
  `UX_PayoutRuns_Period` now has the filter `([Status]<>'Cancelled')`.
- Admin site (Node 22): `npx tsc -b` → no errors; `npx oxlint` → nothing reported; `npx vitest run` → **54 passed**
  (13 files); `npm run build` → built; `npm run e2e` → **58 passed** (2.4 min; setup, 25 screens + support screen
  at desktop and tablet, 4 states, 3 flows).
- Phone app: `npx tsc --noEmit` → no errors; `npx oxlint src` → nothing reported; `npx jest` → **143 passed** (20
  suites, 3 new). On the Android emulator (`wm_pixel`, customer development build, code server 8082): restricted the
  sample customer through the admin API, `maestro test -e APP_ID=np.workermarketplace.customer
  maestro/account-status.yaml` → every step passed: home banner, A-06 screen with "Repeated cash mismatches", go to
  bookings, My cases → Closed → the disputes resolved by the admin checks show "Resolved". Restriction lifted after.

---

## Session 2026-12-24 (85)
Phase / milestone: Phase 10 — step 10.8 admin website: money, reports and settings
Status: DONE (D-122)

### Completed
- Admin screens: payments with reconciliation and refunds tabs, payment page with ledger, refund page with approve /
  try again / record manual refund / decline (AD-17, AD-11); payout runs (prepare, approve with the total, record
  transfer, mark failed, close), provider balances and statement, cash commission with record payment, payout
  account review (AD-19); reports with filters and CSV (AD-13); audit log with entry details (AD-14); settings:
  system settings per group, areas drill-down with switch on / off, reason lists (AD-15); staff list, add, edit,
  deactivate / reactivate, new password link (AD-16). New sidebar groups "Money" and "Admin"; dashboard payment
  and payout cards link to their screens; bookings list takes the area filter.
- Server: report `categoryId` is now the category's public id (unknown → 422); test added.
- Docs: D-122, KI-053, KI-051 / KI-052 updated, ROADMAP 10.8 ticked, admin README screen list.

### Evidence
- In `Frontend/admin` with Node 22: `npx tsc -b` → no errors; `npx oxlint` → exit 0, nothing reported;
  `npx vitest run` → **52 passed** (13 files); `npm run build` → built, each screen in its own file.
- Backend: `dotnet build -v q` → 0 errors; with `WM_TEST_DB` set, `dotnet test --no-build` → **495 passed**, 0 failed
  (the reports test now also checks the category filter and an unknown category).
- Browser check against the real API (dev admin, narrow window): payments list (24) → online payment page with its
  ledger → reconciliation "Compare a day" for 23 Dec (test company: no report) → prepared a payout run for 4–10 Dec
  (no lines; last week left alone for the backend tests) → approved → closed (Paid) → provider balances with holds
  → accepted Sita's sample payout account (held amount shown) → reports: bookings totals and rows, district →
  municipality and category filters sent to the server, CSV downloaded → settings: saved a provider setting 24 → 25
  and back to 24 (old → new shown, "changed by" hint) → areas drill-down to wards → reason lists → staff list, own
  account read-only, add form permission groups → audit log listed every action above with reasons; entry details
  showed before / after.
  Fixed on the way: districts need a province first (the list now asks per province), "Missing" payout account
  status shown as words, two report notes the server doesn't state removed, wards show On / Off, disabled text
  fields now look disabled, missing audit actions `payout-account.accept` / `reject`, readable target types.

---

## Session 2026-12-24 (84)
Phase / milestone: Phase 10 — step 10.7 admin website: people, bookings, cases and trust
Status: DONE (D-121)

### Completed
- Admin screens: users and user page (AD-07), providers and companies with provider page (AD-07), bookings and
  booking page (AD-08), case queue and case page with resolve / reject / close / request information / assign and
  bulk assign (AD-09…AD-11), fraud flags and flag page (AD-12), reviews with hide / show (AD-18), support agent
  "My cases" and case page with recommend and escalate (SP-01, SP-02). Dashboard cards link to the case, booking
  and flag lists.
- Shared pieces: list address helper, search box (search text never in the address), status chips, server reason
  lists hook, screen styles; grid columns now shrink on phones (the case and KYC pages were wider than the screen).
- Server: staff reason lists endpoint (`AnyStaff` policy), case agent picker, dispute staff may open job evidence
  files (logged). The KYC page now uses the server's `kyc-decision` reasons.
- Docs: D-121, KI-052, KI-051 updated, ROADMAP 10.7 ticked.

### Evidence
- In `Frontend/admin` with Node 22: `npx tsc -b` → no errors; `npx oxlint` → exit 0, nothing reported;
  `npx vitest run` → **39 passed** (11 files); `npm run build` → built, each screen in its own file (vendor
  110 kB gzip, case page 15.8 kB).
- Backend: `dotnet build -v q` → 0 errors; with `WM_TEST_DB` set, `dotnet test` → **495 passed**, 0 failed (492 before + 3 new). The first run had 1 failure in
  `DevSampleDataTests`: the local dev admin had been made with sample worker Sita's phone number, so the sample
  seeder counted it too; the dev admin now uses an unused test number (local data only, no code change), rerun clean.
- Browser check against the real API (dev admin): dashboard card → case queue (7 open, timing chips) → dispute
  CS-1019 → booking evidence photo opened in the viewer (new file rule) → booking chat opened with the logged notice
  → resolve dialog offered only non-money outcomes (nothing paid) → "Check the effect" showed "Booking ends as
  Completed · no money changes · paused payouts released" → resolved (case Resolved, booking Completed) → users →
  user page → restrict dialog listed the server's 7 restriction reasons (cancelled) → bookings → booking "On the way"
  → cancel dialog asked whether the customer caused it and kept the button off until answered (cancelled) → fraud
  flags (2 open) → reviews → hid a provider's reply and showed it again (history recorded) → company provider page
  → My cases (empty state). Phone width: case, user, provider, booking, flag and KYC pages fit the screen.
  Fixed on the way: restriction block names didn't match the server's, "photo photo" label, "Staff accounts are
  under Staff" pointed to a missing screen, an individual worker's booking showed "Team member —", action names with
  dots in the history, money line said "Rs. 0 due" when nothing applies, the page overflow on phones.

---

## Session 2026-12-24 (83)
Phase / milestone: Phase 10 — step 10.6 admin website: shell and first screens
Status: DONE (D-120)

### Completed
- New site `Frontend/admin` (port 5174), same stack and look as `Frontend/web`, no new tools: API client with
  `If-Match` / `Idempotency-Key`, types from the running API, dev cookie rename `rt` ↔ `rt_admin` so the admin
  and customer sign-ins don't clash on localhost.
- Staff sign-in (A-05, two steps) and set-password page from the emailed link.
- Shell: sidebar by permission, "You don't have access to this", support-agent placeholder, 404, offline banner,
  toasts, top progress bar, screens loaded on first use.
- Shared pieces: sensitive-action dialog (reason list + text, logged notice, one key per opening, Reload on 409 /
  412), data table (sticky header, sort, paging 20 / 50), fields with linked hints, chips, page cards.
- Screens: dashboard (AD-01), verification queue and decision with document viewer (AD-02, AD-03), categories
  (AD-04), services list and form (AD-05), price ranges with impact check, fees and commission with history (AD-06).
- Docs: D-120, KI-051, README for `Frontend/admin`, ENVIRONMENT_SETUP "Admin website".

### Evidence
- In `Frontend/admin` with Node 22: `npx tsc -b` → no errors; `npx oxlint` → exit 0, nothing reported;
  `npm test` → **24 passed** (6 files); `npm run build` → built, each screen in its own file (vendor 110 kB gzip).
- Test run found a real problem: field hints were inside the label, so "New password" was read as "New password At
  least 12 characters" — fields now link hints and errors as descriptions (also in the dialog).
- Browser check against the real API (local dev admin made with `create-first-admin`, test details): set password
  from the link → sign-in with the dev SMS code → dashboard with live figures → queue → application → document
  viewer (5-minute link) → start review → check recorded → empty request-changes refused → request changes sent
  (status, history and toast updated) → categories (activation blocked without a Nepali name) → services → service
  form → pricing impact check (4 affected providers listed, cancelled) → first commission 10% saved → 404 page; full
  reload kept the session; phone width menu works. Fixed on the way: stray scrollbar by the tabs, fields not aligned
  when one has a hint, quotation-only services showed "— (allowed — – —)", two fields both labelled "Reason".
- No backend code changed (backend suite last run in session 82: 492 passed).

---

## Session 2026-12-24 (82)
Phase / milestone: Phase 10 — step 10.5 settings, dashboard and reports (server)
Status: DONE (D-119)

### Completed
- Settings with history: `Operations/Settings` (SettingsCatalog — 32 settings in 6 groups, SettingsCache,
  SettingsBackedOptions, SettingsService); `GET/PUT /admin/settings` with group ETag and `settings.change` audit.
  The 48-hour follow-up and the fraud rule limits moved from constants to the new `RuleOptions`; quote validators
  read the line limit each time.
- Areas: `GET /admin/areas`, `POST /admin/areas/disable|enable` (customers with active bookings notified).
- Reason lists: `GET/POST /admin/reason-codes`, `PUT /admin/reason-codes/{listCode}/{code}`.
- `GET /admin/dashboard` (DashboardService) and `GET /admin/reports/{report}` with `format=csv` (ReportService, 7
  reports, `report.export` audit).
- Product events recorded by the server (ProductEventRecorder): search, provider-viewed, booking-started,
  booking-submitted, quote-request-submitted; optional `X-Anonymous-Id` for logged-out visitors.
- No migration needed (`dashboard.view` and `ops.SystemSettings` / `ops.ProductEvents` already existed).
- Tests: `AdminOperationsTests` (5); 5 new actions in `AdminAccessSweepTests`. Docs: D-119, KI-050, KI-016 / 017 /
  047 / 049 updated, API "As built" notes in §4, §13 and §14.

### Evidence
- `dotnet build -v q` → 0 errors.
- With `WM_TEST_DB`: `AdminOperationsTests|AdminAccessSweepTests|Swagger` → first run 8/9: a reason-code edit with
  an old ETag was accepted, because the ETag came only from the change time, which two quick edits can share — real
  bug, fixed (ETag now hashes the reason's fields too); then `AdminOperationsTests` **5 passed**; full
  `dotnet test --no-build` → **492 passed** (3 m 28 s).

---

## Session 2026-12-24 (81)
Phase / milestone: Phase 10 — step 10.4 trust and safety (server)
Status: DONE (D-118)

### Completed
- Migration 024 `ReviewHideReasons` (6 reasons), script `Database/Scripts/024_ReviewHideReasons.sql`, applied to
  `WorkerMarketplace_Dev` with `sqlcmd -I`.
- `/admin/fraud-flags`: list, detail, create, notes, close (FraudFlagService, AdminFraudFlagsController).
- Automatic rules (FraudRules) run every 15 minutes by FraudRuleWorker: many cancellations, cash mismatches, wrong
  sign-in codes — flags only.
- `/admin/reviews`: list, search, detail, hide, unhide, reply hide, reply unhide (ReviewModerationService,
  AdminReviewsController); rating recalculated on hide / show.
- Tests: `TrustSafetyTests` (5); 7 new actions added to `AdminAccessSweepTests`.

### Evidence
- `dotnet build -v q` → 0 warnings, 0 errors.
- `sqlcmd -S localhost\SQLEXPRESS -E -d WorkerMarketplace_Dev -I -b -i Database/Scripts/024_ReviewHideReasons.sql`
  → exit 0; 6 `review-hide` reasons.
- With `WM_TEST_DB`: `TrustSafetyTests|AdminAccessSweepTests` → first run 6/8 (two test mistakes: a cancelled
  booking needs a reason code; a response body read twice), then one real bug — after a rule flag was closed, events
  at the very moment of closing were counted again — fixed in FraudRules; then **8 passed**; full
  `dotnet test --no-build` → **487 passed**.

---

## Session 2026-12-24 (80)
Phase / milestone: Phase 10 — step 10.3 cases, disputes and support (server)
Status: DONE (D-117)

### Completed
- Migration 023 `SupportEscalationReasons` (5 reasons), script `Database/Scripts/023_SupportEscalationReasons.sql`,
  applied to `WorkerMarketplace_Dev` with `sqlcmd -I`.
- `/admin/cases`: list, search, detail, evidence, chat, notes, request-info, start-review, reject, close, assign,
  bulk assign, resolve/preview, resolve (AdminCaseService, DisputeResolutionService, AdminCasesController).
- `/support/cases`: my cases, limited detail, chat, notes, request-info, recommend, escalate (SupportCaseService,
  SupportCasesController). Shared rules in CaseCore.
- Money: refunds from resolve go through RefundService (new AddRequestAsync); price reduction in BookingCharges
  (L-11 then L-1p / L-1q); rework creates a free follow-up booking request.
- Completion follow-up case opened by the booking timer 48 h after hand-in (CaseFollowUps); `case.updated`
  notifications and live event; a party's reply to "awaiting information" puts the case back under review.
- Tests: `AdminCaseTests` (11); 12 new actions added to `AdminAccessSweepTests`.

### Evidence
- `dotnet build -v q` → 0 warnings, 0 errors.
- `sqlcmd -S localhost\SQLEXPRESS -E -d WorkerMarketplace_Dev -I -b -i Database/Scripts/023_SupportEscalationReasons.sql`
  → exit 0; 5 `support-escalation` reasons.
- With `WM_TEST_DB`: `AdminCaseTests|AdminAccessSweepTests` → first run 11/14 (resolve with a price reduction read
  the completion journal before it was saved; a refund on a completed booking wrote two outbox rows with the same key
  — both fixed in the code), then **14 passed**; full `dotnet test --no-build` → **482 passed** (3 m 8 s).

---

## Session 2026-12-23 (79)
Phase / milestone: Phase 10 — step 10.2 users, providers and bookings (server)
Status: DONE (D-116)

### Completed
- Migration 022 `TrustAndSettings` (7 tables, 15 reasons), script `Database/Scripts/022_TrustAndSettings.sql`,
  applied to `WorkerMarketplace_Dev` with `sqlcmd -I`.
- `POST /admin/users/search`, `GET /admin/users/{id}`, `POST …/reveal-phone`, `…/restrict`, `…/suspend`,
  `…/reactivate`; `POST /admin/providers/search`, `GET /admin/providers/{id}`, `…/suspend`, `…/reactivate`
  (AdminUserQueries, AdminProviderQueries, AccountRestrictionService, AdminPeopleController).
- `GET /admin/bookings`, `POST /admin/bookings/search`, `GET /admin/bookings/{id}`, `…/cancel`, `…/complete-manual`
  (AdminBookingService, AdminBookingsController); staff cancel and staff completion reuse the existing cancellation and
  completion steps.
- Suspended providers can finish existing jobs (ProviderAccess).
- Tests: `AdminPeopleTests` (8), `AdminBookingTests` (7); 8 new actions added to `AdminAccessSweepTests`.

### Evidence
- `dotnet build -v q` → 0 warnings, 0 errors.
- `sqlcmd -S localhost\SQLEXPRESS -E -d WorkerMarketplace_Dev -I -b -i Database/Scripts/022_TrustAndSettings.sql` → exit 0;
  15 new reasons, both append-only triggers, `SystemSettings` is `SYSTEM_VERSIONED_TEMPORAL_TABLE`.
- With `WM_TEST_DB`: `AdminPeopleTests|AdminBookingTests` → 15 passed (first run: 2 test mistakes — a suspended
  person gets 403 `ACCOUNT_SUSPENDED`, not 401; a phone with a leading 0 is not a valid format — fixed in the tests);
  `AdminAccessSweepTests` → 3 passed; full `dotnet test --no-build` → first run 470/471 (Swagger: two response types
  had the same name as existing ones — renamed), then **471 passed** (2 m).
- Website and apps not changed in this step.

### Not done / notes
- KI-047 (unpaid fee does not block new bookings yet; customers not told about a non-safety provider suspension;
  follow-up case comes in 10.3). Next: step 10.3 (cases, disputes and support).

## Session 2026-12-23 (78)
Phase / milestone: Phase 10 — step 10.1 staff, permissions and audit (server)
Status: DONE (D-115)

### Completed
- `GET /admin/permissions`, `GET/POST /admin/staff`, `GET/PUT /admin/staff/{id}`, `POST …/deactivate`,
  `…/reactivate`, `…/reset-password` (StaffAdminService, AdminStaffController).
- `GET /admin/audit-logs`, `POST /admin/audit-logs/search`, `GET /admin/audit-logs/{id}` (AuditLogQueries).
- Staff emails through the outbox (channel Email, wiped after sending); `IEmailSender` with a Development file sender.
- Tests: `StaffAdminTests` (8), `AuditLogTests` (3), `AdminAccessSweepTests` (3: every admin endpoint names a
  permission; 403 without it on all of them; every changing action has a known audit entry).

### Evidence
- `dotnet build -v q` → 0 warnings, 0 errors.
- With `WM_TEST_DB`: `dotnet test --no-build --filter StaffAdminTests` → 8 passed; `AuditLogTests` → 3 passed;
  `AdminAccessSweepTests` → 3 passed (first run listed 37 changing admin actions without an audit name; after adding
  them all pass); full `dotnet test --no-build` → **456 passed** (1 m 51 s).

### Not done / notes
- KI-046 (email service). Next: step 10.2 (users, providers and bookings).

Phase / milestone: Phase 10 — step plan
Status: PLAN WRITTEN (D-114); no code yet.

### Completed
- Checked what admin pieces exist (staff sign-in, audit table, KYC, catalog / pricing / commission, payments and
  payouts admin API, customer dispute cases) and what is missing (no admin website; users / bookings oversight, case
  handling, fraud flags, moderation, settings, dashboard, reports, audit search, staff management).
- D-114: nine steps — five server steps, three admin website steps (new app `Frontend/admin`, same tools), exit check.

### Evidence
- Document-only change; no build or test needed.

### Not done / notes
- Step 10.1 starts on the owner's go-ahead.

---

## Session 2026-12-23 (76)
Phase / milestone: Phase 9 — step 9.10 exit check
Status: DONE (D-113). Step 9.9 (real eSewa / Khalti) DEFERRED: the owner has no API keys yet (OD-03b).

### Completed
- Server: new test `A_full_week_of_cash_and_online_jobs_a_refund_reconciliation_and_a_payout_balances`.
- Website: `e2e/payments.spec.ts` (pay online → receipt; record cash → confirm amount → earnings / payout details);
  `bookWith` can book online jobs; worker screen sweep covers Earnings and Payout details.
- Apps: Maestro `payments-setup.mjs` (books one online and one cash job through the API and hands the work in),
  `provider-cash.yaml`, `customer-cash.yaml`, `provider-earnings.yaml`, `payments.sh` (runs all, then asks the
  server whether both are Paid); README section.
- Fixes: app "back" after confirming / recording cash (`dismissTo`, 2 new tests that fail on the old code); website map
  zoom error on leaving a page; provider header 26 px too wide on 360 px phones; quote form loads its two lists at once;
  screen sweep waits for the job list instead of a quiet network.

### Evidence
- Backend: `dotnet build -v q` → 0 warnings, 0 errors; with `WM_TEST_DB`: `dotnet test --no-build` → **442 passed**
  (1 m 55 s). Duplicate / verification rules: `Paid_only_after_the_gateways_own_check_and_written_to_the_books_once`,
  `Signed_callbacks_mark_it_paid_once_however_often_they_arrive`,
  `A_success_word_from_the_browser_means_nothing_when_the_gateway_says_it_failed`,
  `Cash_steps_are_refused_at_the_wrong_time_twice_or_by_the_wrong_person` (all in the 442).
- Website: `npx tsc -b` clean, `npx tsc --noEmit -p tsconfig.e2e.json` clean, `npx oxlint src e2e` exit 0,
  `npx vitest run` → **208 passed**, `npm run build` OK.
- Playwright: first full `npx playwright test` → 23 passed, 8 failed (2 × 429 booking limit from earlier runs that day;
  5 × worker screen sweep timing out on "network quiet"; company header 26 px too wide on phones; 1 loading check).
  After the fixes: `provider-screens` worker → 8 passed; full `npx playwright test` → **30 passed, 1 failed**
  (quote form loading check: 16 s of chained slowed calls on a busy PC); after that fix `auth.setup + states.spec` →
  **8 passed**. Payment tests in the full run: "pays online and gets a receipt" ok (8.9 s), "records cash … earnings"
  ok (10.6 s).
- Apps: `npx tsc --noEmit` clean, `npx oxlint src` exit 0, `npx jest` → **140 passed** (19 suites).
- Emulator: `bash maestro/payments.sh` → exit 0: online WM-15146 paid in the test gateway with a receipt, cash WM-15147
  recorded Rs. 800 and confirmed (cash 800 / 800), earnings show both, payout details show cash commission owed; the
  server reports "Online Paid" and "Cash Paid".

### Not done / notes
- Step 9.9 waits for the owner's eSewa / Khalti account (KI-045, OD-03b). Legal review before real money (KI-038).
- The temporary higher sign-in-code limits used for the long local run were removed from `.claude/launch.json`.

Phase / milestone: Phase 9 — step 9.8 payment screens (website and both apps)
Status: DONE (D-112)

### Completed
- Website: pay page, receipt (print / PDF), cash amount on the check-work page, payment card on the booking page,
  record cash, earnings, payout details and payout account, job page payments; Earnings tab (wide screens).
- Apps: the same screens (pay in the phone's browser and back by app link, receipt shared as text), provider earnings
  and payouts, links on the account screen.
- Server: provider job detail `payments`; time-zone bug fixed in earnings / payout cutoff / reconciliation.
- Tests: website `payments.test.tsx` (8) and `money.test.tsx` (7); app `payments.test.tsx` (10) and
  `checkout.test.ts` (3); server `The_job_page_shows_what_is_owed_and_whether_cash_can_be_recorded` and
  `A_job_finished_late_in_the_evening_counts_for_that_day` (fails on the old code: expected 1, actual 0).

### Evidence
- Backend: `dotnet build -v q` → 0 warnings, 0 errors; with `WM_TEST_DB`: `dotnet test` → **441 passed** (1 m 50 s).
- Website: `npx tsc -b` clean, `npx oxlint src` clean, `npx vitest run` → **208 passed** (25 files), `npm run build` OK.
- Apps: `npx tsc --noEmit` clean, `npx oxlint src` clean, `npx jest` → **139 passed** (19 suites).
- Browser, real API: WM-14846 online — fails once ("try again"), then paid → receipt RC-10185; WM-14847 cash —
  worker recorded Rs. 500, customer confirmed, both amounts 500 in the database; earnings list both jobs (after the
  time-zone fix; before it the page said "no earnings" with Rs. 500 on hold); payout account saved (being checked);
  Nepali and phone width checked; header fits at 1024 px.
- Emulator: `maestro test customer-pay.yaml` on WM-14990 → test payment page in Chrome, back in the app, receipt
  RC-10216 (first run found the bug that the app could not open the server's relative payment page address — fixed);
  provider app earnings screen shows WM-14989.

### Not done / notes
- KI-044.

---

## Session 2026-12-23 (74)
Phase / milestone: Phase 9 — step 9.7 reconciliation (server)
Status: DONE (D-111)

### Completed
- `IPaymentGateway.ReportAsync`; the test company gives a daily report (with test switches).
- `ReconciliationService` (compare a day, to-do days, list) and `ReconciliationWorker` (every 6 hours, last 7 days).
- `GET /admin/payments/reconciliation`, `POST /admin/payments/reconciliation/run`; resolving needs If-Match and
  supports `CorrectWithReversal` (L-11 + the journal posted again at the correct amount).
- `Payments/ReconciliationTests` (2): matching / missing / amount-changed payments give exactly two exceptions, plus
  MissingOnPlatform and StatusMismatch, report not ready, future day 422, viewer 403, second run adds nothing, the job
  still lists the day whose report was missing; correction by reversal (428 without If-Match, other payment's
  journal 422, same amount 422, done → clearing 550 and 50 still owed, original entries unchanged, twice 409, no
  correction without a payment, MatchedNoChange). `RefundTests` updated for If-Match.

### Evidence
- `dotnet build -v q` (Backend) → 0 warnings, 0 errors.
- With `WM_TEST_DB` set: `dotnet test --filter "FullyQualifiedName~ReconciliationTests|FullyQualifiedName~RefundTests"`
  → 6 passed; `dotnet test` → **439 passed** (1 m 46 s).
- API started (`api` preview): the worker logged 2026-12-16 … 12-22 "report received False, 0 exceptions" (the test
  company did not exist then), so a restart creates no false exceptions. Server stopped.

### Not done / notes
- KI-043.

---

## Session 2026-12-23 (73)
Phase / milestone: Phase 9 — step 9.6 weekly payouts and settlements (admin API)
Status: DONE (D-110)

### Completed
- `PayoutMath` (what each provider is owed per booking, cash commission owed, refund recovery, which account to pay).
- `PayoutService`: prepare a week's run, approve, record a transfer (L-8 + L-9 per booking), mark a line failed
  (reversed and carried over), close the run.
- `PayoutReviewService`: provider balances, cash commission settlements (L-10), payout-account review (accept /
  reject with reason shown to the provider). `AdminPayoutsController`, `AdminPayoutAccountsController`.
- Provider earnings ignore reversed payouts; staff can see a provider's statement.
- `Payments/PayoutTests` (3): a week with an online job (540 owed) and a cash job (60 commission owed) → line
  540 − 60 = 480, wrong period 422, viewer 403, second run 409, wrong total 409, paid once (second time 409), provider
  sees Paid / IncludedInPayout / Settled, books balance, then failed → reversed, owed again, run PartlyFailed; holds
  for dispute / account review / no account, release on accept, re-checks at transfer time; settlement 70 when 60 owed
  → 422, 60 → owed 0, account rejected with reason shown to the provider, balances and statement.

### Evidence
- `dotnet build -v q` (Backend) → 0 warnings, 0 errors.
- With `WM_TEST_DB` set: `dotnet test --filter "FullyQualifiedName~PayoutTests"` → 3 passed;
  `dotnet test` → **437 passed** (1 m 44 s).

### Not done / notes
- KI-042. Swagger failed once on a duplicate type name (`ProviderRef`); renamed to `PayoutProvider`.

---

## Session 2026-12-23 (72)
Phase / milestone: Phase 9 — step 9.5 refunds and mismatches (admin API)
Status: DONE (D-109)

### Completed
- `IPaymentGateway.RefundAsync` (test gateway: one refund per key, can refuse, can be down).
- `RefundService`: request (for Phase 10), list, detail, approve (online, L-6a / L-6c then L-6b; failure → L-11,
  retry with the same key), decline, record manual transfer (L-6a / L-6c then L-7); notification `refund.processed`.
- `AdminPaymentService`: payment list / search / detail; resolving exceptions (MatchedNoChange, AcceptCashAmount with
  L-11 + L-1 + L-3 re-basing). `AdminRefundsController`, `AdminPaymentsController`.
- `Payments/RefundTests` (4): provider-fault online refund 200 on 600 at 10 % → provider 180, commission 20,
  shown as a −180 deduction in earnings, 403 / 428 / 409 rules; refused then unreachable then retried → refunded
  once, platform bears 540, provider unchanged; cash refund recorded manually (wrong method, future date, wrong
  amount, open dispute refused) and a decline that posts nothing; cash mismatch accepted at 500 → commission 50,
  three journals, receipt, second resolve 409, payment list / search / detail and permissions.

### Evidence
- `dotnet build -v q` (Backend) → 0 warnings, 0 errors.
- With `WM_TEST_DB` set: `dotnet test --filter "FullyQualifiedName~RefundTests"` → 4 passed;
  `dotnet test` → **434 passed** (1 m 43 s).

### Not done / notes
- KI-041. Every journal of each tested booking was checked to balance.

---

## Session 2026-12-23 (71)
Phase / milestone: Phase 9 — step 9.4 provider and company money
Status: DONE (D-108)

### Completed
- `ProviderMoneyService` + `ProviderMoneyController` / `CompanyMoneyController`: earnings per booking, summary
  (cash commission owed from the ledger, next Friday payout, held amounts), payouts and payout detail, company
  earnings with member filter and summary, company reports.
- `PayoutAccountService`: encrypted (AES-GCM, `IAccountNumberProtector`), masked, PendingReview on every save,
  If-None-Match / If-Match, name-mismatch warning, audit. A local development key was set in user-secrets.
- `Payments/ProviderMoneyTests` (5): online + cash rows with gross − commission = net, summary equals the rows and
  the ledger, held until the account is accepted then estimate 480; payout listed with its booking, others get 404;
  bad ranges 422, members and workers refused 403; account encrypted, masked, never in response / audit / logs,
  412 / 428 rules, accepted account stays while a change waits; company rows with the member and a report.

### Evidence
- `dotnet build -v q` (Backend) → 0 warnings, 0 errors.
- With `WM_TEST_DB` set: `dotnet test --filter "FullyQualifiedName~ProviderMoneyTests"` → 5 passed;
  `dotnet test` → **430 passed** (1 m 36 s).

### Not done / notes
- KI-040: per-bank number lengths, wallets, the account-changed notice. Payout runs themselves are step 9.6; tests
  write a payout row and its L-9 line by hand.

---

## Session 2026-12-23 (70)
Phase / milestone: Phase 9 — step 9.3 online payment flow
Status: DONE (D-107)

### Completed
- `IPaymentGateway` and `TestPaymentGateway` (Development only, in-memory, signed callbacks, fake checkout page).
- `OnlinePaymentService` + `OnlinePaymentsController`: initiate, verify, webhook; Paid only after the company's
  check (L-2, receipt); repeats write nothing; Failed / cancelled / different-amount handling; reconciliation notes.
- Payment screen shows a cancelled (Failed) item with "try again" / "pay in cash"; switching makes a new item.
- `Payments/OnlinePaymentTests` (7): paid only after the check, once in the books (verify twice + callback);
  browser "success" ignored when the company says failed, then a second try; cancelled checkout → Failed → cash or a
  new online item; different amount noted once; signed callbacks ten times → one callback row and one journal, bad or
  missing signature 401, unknown checkout noted once, disabled provider 404; refusals (before completion, cash item,
  stranger, bad return address, no fee due, company down → 503 with nothing recorded).

### Evidence
- `dotnet build -v q` (Backend) → 0 warnings, 0 errors.
- With `WM_TEST_DB` set: `dotnet test --filter "FullyQualifiedName~OnlinePaymentTests"` → 7 passed;
  `dotnet test` → **425 passed** (1 m 33 s).

### Not done / notes
- Concurrent duplicate callbacks are covered by the provider lock and the unique index; the tests send the repeats one
  after another (the test database shares one connection).
- The real eSewa / Khalti adapter is step 9.9 (OD-03b). Screens for paying come in step 9.8.

---

## Session 2026-12-23 (69)
Phase / milestone: Phase 9 — step 9.2 what is owed, and cash
Status: DONE (D-106)

### Completed
- `BookingCharges`: items, commission row and L-1 on completion (job price + inspection fee); cancellation fee and
  L-1v on a fee-paying cancellation. Hooked into completion (code and app), customer cancel and turning down a price.
- `CashPayments`: record (worker) / confirm (customer) → Paid with `RC-` receipt number and L-3, or CashMismatch with a
  reconciliation exception and no ledger. `confirm-completion` now takes `cashAmountConfirmed` once cash is recorded.
- `BookingPaymentService` + `BookingPaymentsController`: payment summary with allowed actions, cash/online switch,
  cash confirm, receipt. Four `payment.*` notifications (English and Nepali).
- `Payments/PaymentFlowTests` (7): cash paid with receipt, books and notifications; mismatch; online owed then switched
  to cash; visit fee without commission; free cancel owes nothing; refusals (too early, twice, wrong person, 0 /
  fractions / unknown purpose, open dispute); receipt numbers increase.

### Evidence
- `dotnet build -v q` (Backend) → 0 warnings, 0 errors.
- With `WM_TEST_DB` set: `dotnet test --filter "FullyQualifiedName~PaymentFlowTests"` → 7 passed;
  `dotnet test` → **418 passed** (1 m 30 s).

### Not done / notes
- No database change in this step (tables from 9.1). Online paying is step 9.3. KI-039 lists two small leftovers.

---

## Session 2026-12-23 (68)
Phase / milestone: Phase 9 — step 9.1 money tables and ledger
Status: DONE (D-105)

### Completed
- Phase 9 step plan written (D-104, committed in session 67's push).
- Migration 021: `pay` schema — Payments, PaymentTransactions (append-only), LedgerAccounts (6 platform accounts
  seeded), LedgerEntries (append-only), Commissions, Refunds, PayoutRuns, Payouts, CashCommissionSettlements,
  ReconciliationExceptions, sequence `pay.ReceiptNumberSeq` — and `prv.PayoutAccounts`. Entities in
  `Core/Payments` and `Core/Providers/PayoutAccount.cs`; set-up in `Configurations/Payments`.
- `Ledger` (balanced journals only, reversals), `ILedgerAccounts` (provider accounts on first use),
  `LedgerCheck` + `LedgerCheckWorker` (daily check, critical log per unbalanced journal).
- `Payments/LedgerTests` (8): every posting L-1…L-10 of API_PAYMENTS_ADMIN_SUPPORT §2 balances and leaves the
  expected balances; the worked example (refund 800 → 720 + 80; reduction 800 → 1700 / 720 / 2250 / 170); bad journals
  refused; reversal then correct posting, second reversal refused; lines can't be changed or deleted; the check finds
  a journal written around the service; provider accounts made once and kept apart.

### Evidence
- `dotnet build -v q` (Backend) → 0 warnings, 0 errors.
- With `WM_TEST_DB` set: `dotnet test --filter "FullyQualifiedName~LedgerTests"` → 8 passed;
  `dotnet test` → **411 passed** (2 m 4 s), including `DatabaseModelTests` (triggers, checks, schemas).
- `sqlcmd -S localhost\SQLEXPRESS -E -d WorkerMarketplace_Dev -C -b -I -i Database/Scripts/021_Payments.sql` → exit 0;
  10 tables in `pay`, 6 platform accounts, latest migration `20261223090453_Payments`.

### Not done / notes
- Nothing takes money yet: what is owed and cash come in 9.2, the online flow in 9.3.
- Python is not installed on this PC, so `Database/Tools/add_append_only_triggers.py` was not used (see D-105).

---

## Session 2026-12-23 (67)
Phase / milestone: Phase 8 — step 8.8 exit check
Status: DONE (Phase 8 DONE — D-103)

### Completed
- Backend test: an offline person (no push device, no screen open) signs in later on a new phone and finds the
  booking's notifications (`NotificationTests.Someone_offline_finds_the_notifications_when_they_sign_in_later`).
  The failed-delivery check is the existing `A_failed_push_is_tried_again_later_without_a_second_notification`.
  `SmsAlertTests` now count only the test's own people (an unsent dev-database row had made 3 fail).
- Website: `e2e/live.spec.ts` — customer and worker in two browsers: accept and start travel show up live (no
  reload), bell count changes, chat both ways with "Seen", another company's admin refused (page and API).
- Apps: `Screen` keeps the content above the keyboard (`KeyboardAvoidingView`) — found on the emulator: the chat
  box and Send were behind the keyboard. Maestro: `chat-customer`, `chat-provider`, `notifications-chat-reply`,
  `location-pin`, `dismiss-dev-warning`; `run.sh` runs them and checks both messages and the pin on the server;
  `photo-permissions` fixed for the longer booking form; README updated.

### Evidence
- `dotnet build -v q` → 0 warnings, 0 errors. With `WM_TEST_DB` set: `dotnet test` → **403 passed**.
- `Frontend/web`: `npx playwright test e2e/auth.setup.ts e2e/live.spec.ts` → 4 passed (38 s);
  `npx tsc --noEmit -p tsconfig.e2e.json` clean; `npx tsc -b` clean; `npx vitest run` → **193 passed**.
- `Frontend/mobile`: `npx tsc --noEmit` clean, `npm run lint` clean, `npx jest` → **126 passed** (17 suites).
- Emulator (provider build rebuilt with `expo-location`, customer build from session 66, code servers 8082/8083,
  API on 5080): `bash maestro/run.sh` — booking WM-13481 (to Maya) from sign-in through hand-in passed; it then
  stopped in `photo-permissions` (choices below the screen edge), and after that fix the rest of `run.sh` was run
  on the same booking: photos, lifecycle, chat both ways, notification list, location refused then allowed → "All
  flows passed", "Pin saved from the phone: 27.7008,85.318798", both messages read back from
  `/bookings/{id}/messages`. (Earlier partial runs on WM-13480 found the keyboard bug and the flow issues.)
- Keyboard fix checked by hand: chat with the keyboard open → message box at y 1042–1189, Send above the keyboard
  (before: box at y 1925–2072, behind the keyboard).

### Test data left
- WM-13480 (Hari) and WM-13481 (Maya): handed in, waiting for the customer; Maestro chat messages on both.
  Playwright booking with Sita: cancelled. Customer's "Home" pin: 27.7008, 85.318798.

### Next
- Phase 9 (payments, ledger and reconciliation): write the step plan first (D-104).

---

## Session 2026-12-23 (66)
Phase / milestone: Phase 8 — step 8.7 map pin
Status: DONE (step 8.7 — D-102)

### Completed
- Backend: the job view shows the pin only inside the contact window (`ProviderJobQueries`, same statuses as
  phones); address pin must be in Nepal (`PIN_OUTSIDE_NEPAL`). Tests: pin saved and returned, abroad refused
  (`AddressTests`); pin shown to the worker after acceptance, gone after cancellation, street kept, customer still sees
  theirs (`BookingResponseTests`).
- Website: `src/maps/` — `PinMap` (Leaflet, lazy), `PinPicker` (address form), `JobPin` (job page: small map +
  "Open in maps"), `mapsLink`; Leaflet kept out of the shared library file (`vite.config.ts`); texts (en/ne); 3 new
  tests and 2 changed.
- Apps: `expo-location` (foreground only, iPhone text in `app.config.ts`); `components/LocationPin` (address
  screen), `lib/maps` (Nepal box, rounding, phone's maps app); "Open in maps" on the job screen; texts;
  `src/test/locationPin.test.tsx` (5 tests) and the job test.

### Evidence
- `dotnet build -v q` → 0 warnings, 0 errors. With `WM_TEST_DB` set: `dotnet test --filter
  "AddressTests|BookingResponseTests"` → 18 passed; full `dotnet test` → **402 passed**.
- `Frontend/web`: `npx tsc -b` clean, `npx oxlint src` clean, `npx vitest run` → **193 passed** (23 files),
  `npm run build` → built; Leaflet only in the lazy `PinMap` file (150 kB), not in `vendor`.
- `Frontend/mobile`: `npx tsc --noEmit` clean, `npm run lint` clean, `npx jest` → **126 passed** (17 suites).
- Real API + website (browser pane): customer +9779800000151 edited "Home" → "Map pin (optional) · No pin yet";
  "Add a pin on the map" opened the Kathmandu map (OpenStreetMap tiles), a tap placed the pin ("Pin added"), dragged
  it, saved → database `cus.Addresses` 27.713413, 85.326305. Script `live87.mjs`: booked **WM-13302** from that address
  → Sita's job view before accepting: no street, no pin; after accepting: street and pin. Signed in as Sita: job page
  shows the small map with the pin and "Open in maps" (Google Maps link with only the two numbers). Customer
  cancelled → Sita's job view: street kept, pin gone (page reloaded: no map, no link); the customer still sees it.
- Emulator (customer development build rebuilt with `expo-location`; location permission reset first): the address
  screen showed the website's pin ("Pin added"); no location request until "Use my current location" was tapped;
  Android's prompt offered only "While using the app / Only this time / Don't allow". Don't allow → "Location was not
  allowed…", pin kept. Allowed → **found and fixed:** Android then showed Google's extra "Location Accuracy" prompt,
  and declining it made the app say it couldn't find the location although GPS worked; the app now asks for the
  position without that prompt (`mayShowUserSettingsDialog: false`). After the fix: emulator GPS 27.7008, 85.3188 →
  saved → database 27.700800, 85.318798.

### Not done / follow-ups
- Production map tiles (KI-036). The emulator check covered the customer app; the provider app's "Open in maps" is
  covered by its screen test (same code path as the website check).

---

## Session 2026-12-23 (65)
Phase / milestone: Phase 8 — step 8.6 critical SMS
Status: DONE (step 8.6 — D-101)

### Completed
- Backend: `NotificationCatalog.SmsTypes` (booking accepted, cancelled, worker on the way, problem reported);
  `OutboxProcessor` queues one `Channel = Sms` outbox row per critical notification in the same save (key
  `sms:<notificationId>`), handles events first and SMS rows second in each round, sends "Worker Marketplace: <body>"
  through `ISmsSender`, retries SMS rows on their own, closes rows with nobody to send to; `ISmsSender.IsConfigured`
  (false for the no-gateway sender → nothing queued); setting `Notifications:CriticalSms`. Test fake `CapturingSms`
  can now fail on purpose and list all messages. `tests/Notifications/SmsAlertTests.cs` (5 tests).
- Website and apps: the notification settings / notification screen name the four SMS updates (English and Nepali).

### Evidence
- `dotnet build -v q` → 0 warnings, 0 errors. With `WM_TEST_DB` set: `dotnet test --filter SmsAlert` → 5 passed
  (accept and start-travel text the customer once each in one round, a request texts nobody, the worker is never
  texted about their own accept, payload has no phone number; a customer's cancellation texts only the worker, in
  Nepali; gateway down → event, push and list still done, SMS row Failed with 1 try, not resent before its wait, sent
  after 31 s; a reported problem texts the provider; no phone number → closed without sending; no gateway → no SMS
  rows and the notification still made). Full `dotnet test` → **401 passed**.
- `Frontend/web`: `npx tsc -b` clean, `npx oxlint src` clean, `npx vitest run` → **190 passed**.
  `Frontend/mobile`: `npx tsc --noEmit` clean, `npm run lint` clean, `npx jest` → **121 passed**.
- Real API (`api` preview server, Development, script `live86.mjs`): booked **WM-12971**, then **WM-13191** after a
  fix. Request → no SMS; Sita accepted → `dev-sms.txt` "to +9779800000151: Worker Marketplace: Sita accepted your Tap
  repair (sample) booking."; start travel → "…Sita is on the way for your Tap repair (sample) booking."; customer
  cancelled → "to +9779800000101: Worker Marketplace: The Tap repair (sample) job for Test was cancelled." (none to the
  customer). **Found and fixed:** on the first run the cancellation text came one worker round late (~5 s) because
  SMS rows queued in a round waited for the next one; now each round sends them straight after the events — on the
  second run every SMS row was processed in the same second as its event. Server log: no message text, no errors.

### Not done / follow-ups
- Real SMS gateway: owner's decision (OD-15); until then no SMS is queued outside Development (KI-035).

---

## Session 2026-12-23 (64)
Phase / milestone: Phase 8 — step 8.5 booking chat
Status: DONE (step 8.5 — D-100)

### Completed
- Backend: `Core/Communication` (Conversation, ConversationMember, ChatMessage, ChatMemberRole); EF configuration;
  migration **020** `Chat` with the append-only trigger (report columns may change) and 5 `message-report` reasons;
  `Database/Scripts/020_Chat.sql` applied to dev. `Application/Chat`: ChatRules (open / not open / read-only),
  ChatService (threads, messages, send, mark read, report, reasons), ChatNotifications (one grouped "new messages"
  entry), validators. `API/Chat/ChatController` (6 endpoints) behind the new `Marketplace` access rule. Outbox:
  `message.created` → `message.new` push and list entry (English / Nepali; links to the chat on each side);
  `ChatStateChanged` with accepted / cancelled / completed. `tests/Chat/ChatTests.cs` (6 tests).
- Website: `src/api/chat.ts`; `src/chat/ChatPage.tsx` (C-26 / P-13: bubbles, day labels, "Seen", older messages,
  send with retry, one photo, report form, closed / not-open notices, marks read) and `MessagesPage.tsx` (C-29 list,
  unread counts); routes, "Messages" menu item in both modes, "Message" button on booking and job pages; chat events
  in `realtime/hub.ts` + `events.ts`; texts; `src/chat/chat.test.tsx` (8 tests).
- Apps: `src/api/chat.ts`, `src/chat/ChatView.tsx` and `MessagesList.tsx`; screens `booking/[id]/chat`,
  `work/job/[id]/chat`, Messages tab in both apps; "Message" button on booking / job screens; chat links in
  `lib/links.ts`; chat events; `Screen` can start at the bottom (`stickToBottom`), `TextField` has a compact box;
  texts; `src/test/chat.test.tsx` (8 tests).
- Photo picker says "One photo, up to 8 MB…" when only one is allowed (website and apps).

### Evidence
- `dotnet build -v q` → 0 warnings, 0 errors. With `WM_TEST_DB` set: `dotnet test --filter Chat` → 6 passed (send /
  retry / threads / read pointer; outsider 404, staff 403, `CHAT_NOT_OPEN`; read-only after cancel and on day 8 after
  completion but not day 6; empty / 2001 characters / wrong upload / same photo twice refused, photo with signed link,
  61st message in a minute → 429, fine again after 61 s; report rules and the database refusing an edit; 3 messages →
  3 pushes and one "3 new messages" entry, read → cleared). Full `dotnet test` → **396 passed**.
- `Frontend/web`: `npx tsc -b` clean, `npx oxlint src` clean, `npx vitest run` → **190 passed** (23 files),
  `npm run build` → built.
- `Frontend/mobile`: `npx tsc --noEmit` clean, `npm run lint` clean, `npx jest` → **121 passed** (16 suites).
- Real API, website (browser pane, signed in as customer +9779800000151; Sita driven by script `live85.mjs`):
  booked **WM-12768** → chat page said "You can chat once Sita S. (sample) accepts the booking."; Sita accepted → the
  message box appeared by itself. Customer sent a message; Sita read it and replied twice. **Found and fixed:** the
  replies and "Seen" did not arrive live — both live layers only listen to a fixed list of event names, and the chat
  events were missing (the tests use a fake hub, so they didn't see it); added them, plus a test that the list has
  them. After the fix a new message from Sita appeared without reload; "Seen" shown; bell went from 2 to 1 when the
  chat was read; on the Messages list a new message showed "1 unread message" live. Reported "You can pay me cash
  directly…" as "Asks to pay outside the app" → "Reported" shown; database: `ReportedAt` set, reason
  `off-platform-payment`, message unchanged; customer's list entry "2 new messages … read".
- Emulator (`wm_pixel`, customer development build, code server from `C:\wm` on 8082 with `adb reverse tcp:8081
  tcp:8082`): link `workermarketplace://booking/<id>/chat` opened the chat at the newest message; Sita's next message
  appeared after 3 s with no touch; typed and sent a message on the phone → saved (database). Made the message box
  compact after the first look (it took over a third of the screen) and kept the newest message in view when the
  keyboard closes; Messages tab lists the chat.

### Not done / notes
- Not tried by hand: the provider-side chat screens (website and app; same code as the customer side, covered by
  tests and by the server tests) and sending a photo on the phone (photo picker unchanged; server test covers chat
  photos).
- Limits in KI-035 (no live event when the 7 days after completion end; retention OD-09; reports wait for Phase 10).
- Test data left: WM-12768 (Sita, accepted) with 7 chat messages, one reported.
- Next: step 8.6, critical SMS.

---

## Session 2026-12-23 (63)
Phase / milestone: Phase 8 — step 8.4 apps: live updates and notifications
Status: DONE (step 8.4 — D-099)

### Completed
- `Frontend/mobile/src/realtime`: SignalR wrapper (`hub.ts`, WebSockets, library loaded after sign-in), connection
  logic (`live.ts`: connected only while signed in and on screen, closed in the background, reconnects and reloads
  when back), the website's event → data map (`events.ts`), `useWatchBooking` on the customer booking and provider
  job screens; started from the app root (`_layout.tsx`).
- `src/notifications/Bell.tsx` on both home screens; `app/notifications.tsx` (list, mark read, mark all, open the
  screen); `hrefFromWebPath` in `lib/links.ts` (website paths → app screens); "Notifications" link in Account;
  `src/api/notifications.ts`; English and Nepali texts.
- `LanguageSwitch` saves the language on the profile when signed in (notifications use it).
- `@microsoft/signalr` 9.0.19 added to the app. Tests: `src/test/fakeHub.ts` replaces the hub in every test;
  `notifications.test.tsx` (links, live connection, bell, language) and `notificationsList.test.tsx`.

### Evidence
- In `Frontend/mobile`: `npx tsc --noEmit` → no errors (after the Expo code server rebuilt the typed route list
  for the new `/notifications` screen); `npm run lint` (oxlint) → no warnings.
- `npx jest src/test/notifications.test.tsx src/realtime` first: 4 of 19 failed, all test mistakes (queries need
  `networkMode: 'always'` in tests; `act(…)` around plain calls and a mix of plain `render` and `renderRouter` in
  one file left later screens empty; two sample rows with the same time) → list test moved to its own file, every
  `fireEvent` awaited → 17 passed. Full `npm test` → **113 passed** (15 files).
- Emulator (`wm_pixel`, customer development build from `C:\wm`, real API on 5080; script
  `e2e84.sh` in the scratchpad): signed in as +9779800000151 with the dev code → home bell "Notifications" (none
  unread). Script booked **WM-12666** with Sita; opened it on the phone by app link → "Waiting for provider" after
  8 s (first load). Sita accepted by script, nobody touching the phone → the screen showed "Confirmed" after 9 s.
  Back on home: bell "Notifications, 1 unread" with badge 1. Tapped the bell → list with "Booking accepted … Just
  now" (unread dot) and the two older ones read. Tapped the unread one → WM-12666 opened in 1 s; back in the list
  nothing is unread.

### Not done / notes
- Real phone pushes still wait for the owner's Expo / Firebase accounts (KI-034); the tap → screen path is the one
  from step 7.6, covered by `push.test.tsx`.
- `npm audit`: 36 findings (22 moderate, 14 high), all in Expo's build tools and Jest (development only); none in
  `@microsoft/signalr`. Not changed (`npm audit fix --force` would make breaking changes to Expo).
- Not checked on the emulator: the provider app (same code, covered by tests) and the background → front reconnect
  (covered by `notifications.test.tsx`). Test data left: WM-12666 (Sita, accepted). The emulator now has the
  customer development build.
- Next: step 8.5, chat.

---

## Session 2026-12-23 (62)
Phase / milestone: Phase 8 — step 8.3 website: live updates and notifications
Status: DONE (step 8.3 — D-098)

### Completed
- `src/realtime`: SignalR wrapper (`hub.ts`, library loaded after sign-in), connection logic (`live.ts`: token
  refreshed first, reconnects, reload after a break, follows open bookings), event → data map (`events.ts`),
  `useLiveUpdates` in the page shell and `useWatchBooking` on the customer booking and provider job pages.
- `src/notifications`: header bell with unread count, `NotificationsPage` (C-27, both modes), `NotificationSettingsPage`
  (C-13, both modes; language saved on the profile; booking updates always on). Menu links in both account pages.
- `src/api/notifications.ts`; English and Nepali texts; Vite forwards `/hubs` (WebSockets); `@microsoft/signalr` 9.0.19.
- Tests: `src/test/fakeHub.ts` replaces the hub in every test.

### Evidence
- `npx tsc -b` → no errors; `npx oxlint` → no warnings.
- `npx vitest run src/notifications src/realtime`: first 4 of 10 failed, all test mistakes (no "Sign in" link on the
  signed-out home page, two sample rows with the same text, the radio is clicked through its label, the status label is
  "Confirmed") → 10 passed. Full `npx vitest run` → **182 passed** (22 files).
- `npm run build` → built. The shared library file went from 412.13 kB to 467.01 kB with SignalR in it → SignalR now
  loads after sign-in: vendor 412.13 kB again, SignalR its own 54.61 kB file. Tests and lint rerun → 182 passed.
- Browser (api + web preview servers): signed out → no bell. Script booked WM-12665 for customer +9779800000151 with
  Sita; signed in as that customer in the browser (dev code) → `/hubs/realtime/negotiate` 200 through Vite, booking page
  "Waiting for provider", bell 1. Sita accepted by script → within 8 s, no reload: page "Confirmed" with the call link,
  bell 2. List: two "Booking accepted" rows ("Just now", "22 min ago", unread dots); opening the older one → WM-12664
  page, bell 1; "Mark all as read" → no count. Settings at 1280 px: chose नेपाली → page in Nepali, "language saved",
  database `PreferredLanguage` = `ne`; switched back to English. Console: only 502s from before the API had started.

### Not done / notes
- Provider mode was checked by tests, not in the browser this time.
- Test data left: WM-12665 (Sita, accepted); the customer's notifications are read; language back to English.
- Next: step 8.4, the apps (live updates, notification list and badge, push taps opening the right screen).

---

## Session 2026-12-23 (61)
Phase / milestone: Phase 8 — step 8.2 live updates
Status: DONE (step 8.2 — D-097)

### Completed
- `API/Realtime`: hub `/hubs/realtime` (signed in; token in the query on the hub path only), `JoinBooking` /
  `LeaveBooking` with the booking-party check, connection list (each screen gets an event once; moved-away members
  taken off at once), publisher.
- `Application/Realtime`: booking parties (`BookingParties`), the event mapping (`LiveEvents`) called by the outbox
  worker after notifications — status, assignment, inbox, request, quote, offer, extra work, review, case,
  `NotificationCreated`, `OtpIssued`.
- Codes: issuing an arrival / completion code saves `booking.code-issued` (no code inside). Booking events carry
  `previousStatus`.
- Tests use Microsoft's SignalR client (test project only).
- Docs: API §13 (sign-in, errors, delivery), D-097, KI-035 (limits of 8.1–8.2).

### Evidence
- `dotnet build` → 0 warnings, 0 errors.
- Hub tests: first run 2 of 4 timed out — the class used async clean-up, which xunit here never calls, so the first
  test's transaction stayed open (seen as a blocking session in `sys.dm_exec_requests`); fixed with `Dispose`. Then a
  real problem: after the customer cancelled, the member who had the job got no update (the cancel ends the
  assignment, and people are worked out at sending time) → the member of an ended booking still counts, a moved-away
  member doesn't. Added the `OtpIssued` test, which first failed only on the status word (`WorkerEnRoute`).
- `dotnet test --filter "Realtime|Notification|BookingWork"` → 29 passed; full `dotnet test` → **390 passed, 0 failed**
  (5 new: both sides see an accept live with ids and status only; a stranger and a made-up booking get the same
  `NOT_FOUND` and nothing arrives; signed out or a bad token → 401; a moved-away member stops getting updates and
  can't rejoin; only the customer gets `OtpIssued`, without the code, and each screen gets a change once).
- Real API (`api` preview server), Node's own WebSocket with SignalR's JSON protocol (`live82.mjs` in the
  scratchpad): negotiate without sign-in → 401. Customer +9779800000151 booked Sita (+9779800000101), WM-12664 →
  within 8 s Sita got `BookingStatusChanged` (Requested), `InboxItemAdded`, `NotificationCreated` (booking.requested);
  the customer's other screen got `BookingStatusChanged`. Customer `JoinBooking` → ok; Hari (+9779800000102)
  `JoinBooking` on it and on a made-up id → both `HubException: NOT_FOUND`. Sita accepted → Sita: status Accepted and
  `InboxItemRemoved` (Taken); customer: status Accepted (once) and `NotificationCreated` (booking.accepted); Hari: 0
  events. No personal fields in any payload.

### Not done / notes
- Test data left: WM-12664 (Sita, accepted).
- Not in this step: see KI-035. Next: step 8.3, the website (live updates, bell and notification list).

---

## Session 2026-12-23 (60)
Phase / milestone: Phase 8 — step 8.1 notification engine
Status: DONE (step 8.1 — D-096)

### Completed
- Migration 019 `com.Notifications` (`Database/Scripts/019_Notifications.sql`, applied to dev; old events closed).
- `Application/Notifications`: catalogue (32 saved event kinds → audience, English / Nepali texts, screen), planner
  (recipients, language, lock-screen safe texts, never the person who did it), outbox processor (claim, write once,
  push once per entry, retries with growing waits, Dead after 8), notification list service; `API/Notifications`:
  `OutboxWorker` (every 5 s) and `NotificationsController` (`GET /notifications`, `…/{id}/read`, `…/read-all`).
- Push goes only to the phones of the side's app (`DeviceTokenService.SendToUserAsync` takes the app).
- Booking event names: assign / reassign → `booking.member-assigned`, inspection → `booking.inspecting`, system
  cancellations → `booking.cancelled`.
- Bug fixed: a second "move this job to another member" on the same booking crashed (same event key twice).
- Docs: SCHEMA_TABLES (`Side`, `OutboxMessageId`, `DeliveredAt`), API §10 (`side`), scripts README.

### Evidence
- `dotnet build` → 0 warnings, 0 errors.
- `sqlcmd -I -i 019_Notifications.sql` → "(311 rows affected)"; run again → nothing changed (idempotent); tables in
  `com`: Notifications, OutboxMessages; outbox → Sent 311; last migration `20261223013835_Notifications`. (First try
  without `-I`: "CREATE INDEX failed because … QUOTED_IDENTIFIER" — the script rolled back; README now says `-I`.)
- Backend tests (API stopped, `WM_TEST_DB` = dev database, each test rolled back): new tests first → 16 passed,
  1 failed twice, both real problems: two job moves in the same instant got the same key (500) → each assignment now
  has a unique key; a member who got a job later also got its old "new request" → requests and expiries go to the
  worker or admins only. Then `dotnet test --filter Notification` → **17 passed**; full `dotnet test` → **385 passed,
  0 failed** (17 new: customer told in the customer app only, worker who accepted not told, push link and no personal
  data; Nepali text kept after a language change, no surname / phone / street; failed push retried after 30 s with
  one entry and one push; given up after 8 tries and logged; assign + two moves tell the customer and both members;
  read keeps the first time, someone else's → 404, read-all up to an entry, paging; customer / provider side; texts in
  both languages with only safe placeholders; website paths → app links).
- Real API (`api` preview server, worker on): the customer (+9779800000151) cancelled WM-12333 → within 8 s the event
  was `Sent` and Maya (+9779800000103) had "Job cancelled — The Tap repair (sample) job for Test was cancelled."
  (Provider side, link `/work/jobs/…`, delivered); the customer got nothing. As Maya on the provider app: `GET
  /notifications` → that entry, `createdAtUtc` 01:51:40Z (07:36 Nepal time), unread 1; read → 204; the customer
  marking it → 404; unread → 0.

### Not done / notes
- No live updates yet (8.2), no notification screens yet (8.3 website, 8.4 apps), no chat or SMS notifications yet.
- Test data left: WM-12333 now cancelled by the customer; Maya has one read notification.
- Next: step 8.2 live updates (SignalR hub).

---

## Session 2026-12-23 (59)
Phase / milestone: Phase 8 — start: step plan
Status: DONE (plan D-095); step 8.1 next

### Completed
- Phase 8 started. Read the Phase 8 roadmap, SRS (FR-NOT-001…006, FR-COMM-001…004, FR-TRS-005, D-020), API design
  (`API_BOOKINGS_COMMUNICATION.md` §9 chat, §10 notifications, §13 SignalR) and schema (§8 `com`), and checked the code
  and dev database.
- Step plan D-095: 8.1 notification engine, 8.2 live-update hub, 8.3 website, 8.4 apps, 8.5 chat, 8.6 critical SMS,
  8.7 map pin, 8.8 exit check. Live worker location is left out (D-020, "No live location in MVP"); location in this
  phase is the optional address pin. New tools named: SignalR (server, part of ASP.NET Core), `@microsoft/signalr`,
  Leaflet with OpenStreetMap tiles (website pin), `expo-location`.

### Evidence
- Dev database: `SELECT COUNT(*), COUNT(DISTINCT MessageType) FROM com.OutboxMessages` → 311 rows, 32 kinds, all
  `Pending`; tables in schema `com` → only `OutboxMessages` (notifications and chat tables not created yet).
- Code: `OutboxWriter` writes rows ("Nothing sends them yet"); no SignalR in the backend, website or apps; `ISmsSender`
  exists (development file sender); `idn.Users.PreferredLanguage` exists for notification language.

### Not done / notes
- Some event names in the outbox don't match the API list (e.g. `booking.assign`, `booking.approve-quote`); 8.1
  renames them.
- Owner: SMS gateway (OD-15), Expo / Firebase for real push (KI-034), a production map tile provider before launch.
- Next: step 8.1 notification engine.

---

## Session 2026-12-22 (58)
Phase / milestone: Phase 7 — step 7.8 exit check
Status: DONE for Android (D-094); iPhone build and a real push message wait for the owner's accounts (KI-034)

### Completed
- Exit check against the four parts of the Phase 7 exit (ROADMAP), on the emulator `wm_pixel` (Android 16).
- Found and fixed: the apps asked Android for the microphone, fingerprint and "draw over other apps", which they never
  use (added by libraries). `app.config.ts`: image picker with `microphonePermission: false` and iPhone texts for
  camera and photos; `android.blockedPermissions` for the other three.
- `maestro/run.sh` waits 65 s between the API's sign-in code and the app's (the server sends one code a minute per
  number; the standalone app reaches sign-in in seconds and got "Too many requests. Try again in 0:16."). README: how
  to make the standalone build.

### Evidence
- `npx tsc --noEmit` → exit 0; `npx oxlint app.config.ts src` → exit 0; `npx expo-doctor` → "20/20 checks passed";
  `npx expo config --type introspect` → RECORD_AUDIO, USE_BIOMETRIC, USE_FINGERPRINT, SYSTEM_ALERT_WINDOW all
  `tools:node: remove`; NSCameraUsageDescription / NSPhotoLibraryUsageDescription set.
- Tokens (development builds, both apps signed in): `run-as … cat shared_prefs/SecureStore.xml` → `key_v1-wm.refreshToken`
  holds only `{"ct":…,"iv":…}` (encrypted); a search of each app's files for a token (`eyJ…`) found none (the only
  hit for the word "refreshToken" is the app's own code bundle); expo-secure-store's backup rules exclude
  `SecureStore` from cloud backup and device transfer.
- Standalone customer build in `C:\wm` (`./gradlew.bat app:assembleRelease -PreactNativeArchitectures=x86_64`): first
  try "BUILD FAILED in 16m 36s" (`ninja: error: mkdir(…rngesturehandler_codegen…)`, the path limit again with the
  longer "RelWithDebInfo" folder); with the C++ build folder at `C:\x` → "BUILD SUCCESSFUL in 9m 38s", APK 42,750,172
  bytes, `adb install` → Success.
- Fresh start of the standalone app (no code server, adb reverse removed): welcome screen ("Sign in", "Browse
  services"), no permission dialog; `dumpsys package` → only CAMERA and POST_NOTIFICATIONS, both `granted=false`.
- On the standalone app: `bash maestro/run.sh customer` → "Customer part passed." (34 steps; booking **WM-12333**
  Requested); `photo-permissions.yaml` → 31 steps, 0 failed; `lifecycle.yaml` with WM-12333 → 19 steps, 0 failed.
- Provider app: whole job flow passed in session 57 the same day (development build).

### Not done / notes
- iPhone build (owner's Apple account) and a real push message (owner's Expo account and Firebase project): KI-034.
- Test data left: WM-12333 (Requested, Tap repair, will expire by its answer timer).
- The emulator now has the standalone customer app installed; reinstall the development build for code changes
  (README).
- Next: Phase 8 — real-time, maps and notifications (needs a step plan first).

---

## Session 2026-12-22 (57)
Phase / milestone: Phase 7 — loading improvements (owner's request) and step 7.7 device checks
Status: DONE (D-092; step 7.7 — D-093), except the iPhone cloud build (waits for the owner's Apple account)

### Completed
- Loading in the apps (D-092): long lists load the next 20 by themselves near the end with "Loading more…" (customer
  bookings, reviews, choose a provider, cases, quote requests; provider jobs and reviews); a "Please wait" dialog for
  important actions that take over 350 ms; a filling bar on every photo upload (upload progress through the phone's
  request object). Texts in English and Nepali.
- Device tools (D-093), portable under `C:\Users\ACER\tools`: Microsoft OpenJDK 17.0.21.1; Android SDK (platform-tools
  37.0.3, emulator 37.3.10, platform android-37.0, build-tools 37.0.0, NDK 27.1.12297006, system image Android 16
  Google APIs x86_64) after the owner accepted Google's licence in chat; Maestro 2.14.0. Usage data off for both.
  Emulator `wm_pixel` (Pixel 7). Windows Hypervisor Platform was already usable (`emulator -accel-check` →
  "WHPX(10.0.26300) is installed and usable").
- Both apps built for the emulator and installed side by side. The first build from the repo failed: "Filename longer
  than 260 characters" (a gesture-library C++ file; Windows long paths are off and need an administrator). Building
  through a W: drive letter and a folder link didn't help; building from a copy at `C:\wm` works.
- Maestro flows in `Frontend/mobile/maestro/` and `run.sh` to run them all (README with the set-up).
- Found and fixed: a link to a screen the app doesn't have showed Expo Router's developer page ("Unmatched Route" with
  a site map). New `src/app/+not-found.tsx`: "We couldn't find this" and "Go to home" (existing texts, both languages).

### Evidence
- Loading work: `npx tsc --noEmit` → exit 0; `npx oxlint src` → exit 0; `npx jest` → **11 suites, 92 passed** (4 new in
  `loading.test.tsx`: the "Please wait" dialog; the next page loading near the end of a list; upload progress with the
  sign-in header; the photo slot's bar). Committed as "Apps load long lists by themselves, show "Please wait" and
  upload bars".
- Builds (`C:\wm\android`, `./gradlew.bat app:installDebug -PreactNativeDevServerPort=8082|8083
  -PreactNativeArchitectures=x86_64`): customer "BUILD SUCCESSFUL in 12m 48s", provider "BUILD SUCCESSFUL in 16m 18s",
  both "Installing APK 'app-debug.apk' on 'wm_pixel(AVD) - 16'".
- `bash maestro/run.sh` (API in Development, both code servers) → "All flows passed", exit 0: **9 flows, 120 steps
  completed, 0 failed**. The customer signed in with the code from the dev SMS file and booked Tap repair (sample) for
  tomorrow → **WM-12332** went to Sita; Sita signed in on the provider app, opened the job from
  `workermarketplace-provider://work/job/<id>`, accepted, set off, typed the arrival code, started work and handed in
  (database: WM-12332 `WorkSubmitted`); camera refused in Android's dialog → "Camera access is off for this app…" and
  "Open settings"; camera allowed → the phone's camera opened; a gallery photo → "Uploaded"; booking link opened
  "Booking WM-12332"; Home key and back → same screen; app closed and opened → still signed in; airplane mode → "You're
  offline…" banner, then gone when back online; unknown link → "We couldn't find this".
- Earlier single runs: WM-12331 (same flows), then confirmed by the customer in the app → "Thank you. The booking is
  completed.", and reviewed → "Thanks for your review." (database: WM-12331 `Completed`). Links with `adb shell am
  start -W -a android.intent.action.VIEW -d …` with each app closed first opened the job (provider) and "Booking
  WM-12331" (customer).
- After the fixes: `npx tsc --noEmit` → exit 0; `npx oxlint src` → exit 0; `npx jest` → **12 suites, 93 passed** (new
  `notFound.test.tsx`: unknown address → "We couldn't find this", no "Unmatched Route", "Go to home" → home).

### Not done / notes
- iPhone: a cloud build (EAS) needs the owner's Apple Developer account; real push needs the owner's Expo account and
  Firebase project (KI-034). Recorded, not skipped.
- The "Please wait" dialog never appeared on the emulator: the API answers in under 350 ms and `adb emu network delay
  3000` (also with Wi-Fi off) did not slow the app's requests. Covered by `loading.test.tsx`.
- Emulator quirks met and handled in `run.sh`: UTC clock (set to Asia/Kathmandu), a stylus tutorial over the keyboard
  (turned off), Android 16 remembering one "Don't allow" (permission reset with `pm clear-permission-flags`), adb
  dropping the emulator under load (restarted with 4 cores and 4 GB, Gradle stopped after builds).
- Test data left: WM-12331 completed and reviewed (5 stars, "Quick and tidy (Maestro check)."); WM-12332 handed in,
  waiting for the customer's check.
- Next: step 7.8, the Phase 7 exit check.

---

## Session 2026-12-22 (56)
Phase / milestone: Phase 7 — step 7.6 push notifications and links into the apps
Status: DONE (step 7.6 — D-091), except a message to a real phone (waits for the owner's Expo / Firebase accounts)

### Completed
- Server: `PUT /me/device-tokens` (register this phone; the app is taken from the session), `POST
  /me/device-tokens/disable` (404 for someone else's or an unknown address); one push sender for Expo's push service
  (batches of 100; "DeviceNotRegistered" turns the address off); `send-test-push <phone> [link]` development command.
- Apps: expo-notifications (D-086); explanation card before the phone's question (customer: after a booking request is
  sent; provider: worker's Home) with "Turn on notifications" / "Not now"; Account → Notifications (on / turn on /
  open phone settings); the address is registered after sign-in and app start, and turned off on the server if the
  phone permission was taken away; tapping a notification opens the screen in its link (only booking, quote, case,
  job, provider quote request, "Work with us", team).
- Small fix on the way: the "request sent" screen drew an empty text when the booking number was missing (same
  crash-risk pattern as session 55).

### Evidence
- Backend (`dotnet build` → 0 warnings, 0 errors), API stopped, `WM_TEST_DB` = the dev database (each test rolls
  back): `dotnet test` → **368 total, 367 passed, 1 failed** on the first run (my new sign-out test: moving the test
  clock forward made the new access token look issued in the future; the test now starts the clock two minutes back),
  then after the fix `dotnet test` → **368 passed, 0 failed** (9 new: 7 API tests: register and
  register again keeps one row; app taken from the session; a phone that changes hands moves to the new person (the
  old one gets 404 when turning it off); 513-character address / unknown platform → 422, signed out → 401; turning
  off twice → 204 and nothing is sent; sign-out turns off that phone only; a message carries its link and a gone
  address is turned off. 2 new unit tests of the Expo sender against a fake Expo: message shape, access token,
  DeviceNotRegistered; a refused request is reported, not thrown).
- App (`Frontend/mobile`, Node 22): `npx tsc --noEmit` → exit 0; `npx oxlint` → exit 0; `npx jest` → **10 suites, 88
  passed** (6 new in `push.test.tsx`: explanation first, then the phone's question, then `PUT /me/device-tokens` with
  `{token, platform, app: 'CustomerApp'}` and the bearer token; "Not now" never asks and stays hidden; Account shows
  "turned off in your phone's settings" with Open phone settings, then "on"; after sign-in it registers, and when the
  permission is gone it sends `POST /me/device-tokens/disable` once; a tapped notification opens
  `/work/job/…` and an unknown link is ignored; link rules); `npx expo-doctor` → **20/20 checks passed**.
- Real API (`api` preview server) as Maya (+9779800000103, ProviderApp): register → `{"registered":true,…}`, row
  ProviderApp / android / on; 513 characters → 422 `MAX_LENGTH`; `dotnet run --no-build --project
  src/WorkerMarketplace.API -- send-test-push +9779800000103 "workermarketplace-provider://work/job/test"` → "Accepted
  by Expo: 0; phones no longer registered (turned off): 1; errors: none." (Expo's real service answered the made-up
  address; the row was turned off); register again → turn off → 204; unknown address → 404; register again → sign
  out → 204 and the row is off.
- Browser view (provider app): loads to the welcome screen with no new console errors after adding the library; the
  browser view never offers notifications (phones only).

### Not done / notes
- No message has reached a real phone: needs the owner's Expo account (`EAS_PROJECT_ID`), Firebase project and a
  development build (KI-034). The rest of 7.6 is done and tested.
- Test data left: Maya has one made-up push address, turned off.
- Next: step 7.7 device checks (Android emulator — JDK 17, Android SDK, emulator, Maestro).

---

## Session 2026-12-22 (55)
Phase / milestone: Phase 7 — step 7.5 becoming a provider and provider settings in the provider app
Status: DONE (step 7.5 — D-090)

### Completed
- "Work with us" in the provider app: what you need, individual worker or company, start (switches to the new role
  and opens step 1), continue an application, join a company that invited you, "Continue as …" other provider roles.
- The application steps for individuals, companies and team members (personal details, ID photos and selfie, services,
  rates, areas, hours, company details, company documents): "Step n of N" with a progress bar, Save and continue /
  Save draft (sent with the version read, If-Match), the reviewer's reason, read-only while being checked; review and
  send with the confirmation; status. Each photo is a slot: camera (front camera for selfie and profile photo) or
  gallery, uploaded straight away.
- Home and the Profile tab show the application until it is approved.
- Profile tab after approval: can customers book you, with "Fix this" for each reason; photo and about text (English,
  Nepali); labels; Edit / Public view (the customer view, now one shared piece with the customer app); services and
  rates (add, remove, range check); service areas; working hours (team members can follow the company's); days off (a
  first day and how many days; company admins: closed days); reviews received. Team members: hours, days off, reviews.
- Fixed while testing: (1) account calls made while the app is still restoring the saved sign-in (a screen opened
  straight from a link) went out without the token — they now wait for it; (2) the days-off screen drew an empty text
  outside a text box ("Unexpected text node", a crash risk on phones) — optional texts now use safe conditions.

### Evidence
- `Frontend/mobile`, Node 22: `npx tsc --noEmit` → exit 0; `npx oxlint` → exit 0; `npx jest` → **9 suites, 82
  passed** (14 new: `providerApply.test.tsx` 11 — start as individual sends `{type: 'Individual'}` then switches to
  `IndividualWorker` and opens "Step 1 of 6"; personal details sends nothing while fields are missing and a filled step
  saves with `If-Match: "1"` and moves to the ID step; ID step needs both sides, selfie, number, district, consent;
  rates outside the range refused, quote-only services need none; hours need one working time and send the week as set;
  sending needs every step and the confirmation, sends `{providerAgreementVersion, confirmInformationTrue: true}`, then
  shows "We're checking"; Home and Profile show the application before approval (no duty call); profile reasons with
  three "Fix this" and the about text saved with `If-Match: "p1"`; services range check and remove; team member follows
  company hours (`{weekly: null, followCompanyHours: true}`); days off sends first day and first + 2 and shows the
  "2 bookings" warning. `client.test.ts` +1: a call made during the sign-in restore waits and carries the new token.
  `photos.test.tsx` +2: a photo slot uploads as `KycDocument`; the selfie opens the front camera after asking);
  `npx expo-doctor` → **20/20 checks passed**. Website unchanged.
- In the browser view (provider app, `mobile-web-provider`) against the real API:
  - New person +9779800000173: sign-in, finish profile → "Work with us" → Start → role switched, "Step 1 of 6". The
    gallery picker in the browser view can't be driven by the checking tool, so the profile, ID and selfie photos
    were uploaded through the API (`POST /uploads`, purposes ProfilePhoto / KycDocument → 4 upload ids) and the
    personal and ID steps saved through the API (200, 200). Then in the app: Home "2 of 6 steps done"; personal
    details showed the saved photo, name, date of birth, gender, ward → Save and continue (saved); ID step: "Please
    agree…" without the tick, then saved; services (Tap repair, Bathroom refit, 5 years); rates: Rs 1,200 → "Must be
    between Rs. 400 and Rs. 900.", Rs 650 → saved; areas: Sample Metro, all 5 wards; hours (starting week) → review:
    all six Done, Send off until ticked → sent → "We're checking your application", status Sent.
  - Hari (+9779800000102): Profile "Customers can book you.", labels, menu; Public view; days off: 11 Jan + 2 days with
    a note → "Days off added.", both listed, then both removed; working hours (his 08:00–18:00) saved → "Saved.";
    services saved → "Saved.".
  - Console: only old 401 / 429 from sign-outs, the dev-only "POP_TO_TOP" warning after sign-in, and two "Unexpected
    text node" from before the fix (re-opening days off after the fix added none).

### Not done / notes
- Company documents: photos in the app, PDFs only on the website (D-090). Inviting / removing team members: website.
- Test data left: applicant +9779800000173 with application Submitted (Individual, Tap repair Rs 650, Sample Metro
  wards 1–5). Hari's settings unchanged (days off added and removed).
- Next: step 7.6 push and deep links (needs the owner's Expo account and Firebase project for real push).

---

## Session 2026-12-22 (54)
Phase / milestone: Phase 7 — step 7.4 provider jobs and company in the provider app
Status: DONE (step 7.4 — D-089)

### Completed
- Provider Home: greeting, on / off duty switch, count tiles (worker: New · Today · Upcoming; company admin: New ·
  Needs action · Today) that open the matching Jobs tab, today's jobs; company admins get "Your team".
- Jobs tab: tabs per role (worker, team member, company admin), quote requests and booking requests, load more,
  re-loads when opened again.
- Job screen: accept (asks first) / turn down (reason, "Other" needs a note); the "Next step" card — start travel,
  arrival code, start inspection / work, hand in, completion code (English or Nepali digits; wrong code says how many
  tries are left); money with platform fee and "you get about"; prices on the booking (send, change, take back);
  history from the provider's side; cancel, report a problem, contact support; refreshes every 20 seconds while active.
- Hand in work (up to 10 photos by camera or gallery, notes), cancel, report a problem, "extra work needed" for team
  members, the price form (lines as cards, discount, time, valid-until day, terms, live total), quote request screen
  (quote, inspection offer with a visit time, not interested, take back an offer).
- Company admin: choose / change the team member (members who can't take jobs greyed out with the reason), team list
  (inviting and removing stay on the website). Reviews received with one public reply. Account: reviews received,
  team, cases, and "Continue as …" for other provider roles (also on the "not a provider" screen).
- Fixed while testing: Home re-loaded its lists in a loop (its refresh function was new on every render) — now
  stable; checked in the browser that the request count stays flat.

### Evidence
- `Frontend/mobile`, Node 22: `npx tsc --noEmit` → exit 0; `npx oxlint` → exit 0; `npx jest` → **8 suites, 68
  passed** (new `providerJobs.test.tsx`, 10 tests with the real screens and a fake API: duty switch sends
  `{isOnDuty: false}` with `If-Match: "v7"`; counts include quote requests; worker and member tabs; accept asks first
  then shows address and phone; turn down needs a reason and a note for "Other"; arrival code — short code refused,
  wrong code "4 tries left", Nepali digits sent as `735839`; hand in needs evidence then sends the notes; company
  admin can't pick a member who isn't ready and sends `{memberUserId}`; quote form checks lines and shows the total;
  decline sends `{reasonCode: null, note: null}`); `npx expo-doctor` → **20/20 checks passed**. Website unchanged.
- In the browser view (provider app, `mobile-web-provider`) against the real API:
  - Hari (+9779800000102): duty off and on; WM-12179 — sent an extra-work price (Rs. 600), took it back, handed in
    the work with notes, wrong completion code ("4 tries left"), then the customer's code typed in Nepali digits →
    Completed. New booking **WM-12181** (made as the customer through the API): turn-down panel, accept → address and
    phone shown, start travel, arrival code, start work → In progress. Quote request screen; reviews received — replied
    to the WM-12178 review.
  - Ramesh (company admin, +9779800000111): new company booking **WM-12182** → accepted → chose Bikash (Sunita, Gita
    and Ramesh greyed out with reasons) → "Team member chosen"; team list.
  - Bikash (member, +9779800000112): Jobs shows Today · Upcoming · Past and WM-12182.
  - Console: only the expected 422 from the wrong code and old 401 / 429 from earlier loads.

### Not done / notes
- Profile tab and becoming a provider: step 7.5. Inviting / removing team members: website only (D-089).
- `GET /company/members` has no `isMe`, so no "You" on the admin's own row (website too) — KI-034.
- Test data left: WM-12181 (Hari, in progress), WM-12182 (Sample Cleaners, Bikash assigned), WM-12179 now completed.

---

## Session 2026-12-22 (53)
Phase / milestone: Phase 7 — step 7.3 customer bookings and after in the app
Status: DONE (step 7.3 — D-088)

### Completed
- Bookings tab (C-25): Upcoming · Past · Cancelled, 20 at a time, "Action needed" on bookings waiting for the
  customer, a link to quote requests; it re-loads when the tab is opened again.
- Booking detail (C-15): status, next step (arrival code while the worker is on the way, "Check and confirm",
  "Review the price", "Write a review", "Book again"), call buttons while active, job, photos, price, history; it
  refreshes every 20 seconds while the booking is active. One-time messages after each step ("Booking cancelled.",
  "Thank you. The booking is completed.", "Price approved: Rs. 800.", "Thanks for your review.").
- Cancel (fee shown first, reason required, the fee shown is sent), check the work and confirm (or read the completion
  code), report a problem, write a review (stars required), prices and approvals (approve / turn down; turning down
  the main price asks what happens next).
- Quotes: "Get quotes" on a quote service (visitors sign in first), the request form (C-09), my requests, request
  detail (C-10), compare and choose (C-16 — one card per quote on a phone, payment method required).
- Reviews on the provider profile; My reviews (waiting and written); My cases, case detail with messages and photos,
  new case (complaint about a booking or contact support).
- Fixes found while checking: the bottom tab labels stayed in the old language after switching (now each label reads
  the language itself — customer and provider tabs); the cancel screen said "hasn't started travelling" when the
  provider was on the way but the service has no visit fee — new text, fixed on the website too.

### Evidence
- `Frontend/mobile`, Node 22: `npx tsc --noEmit` → exit 0; `npx oxlint src` → exit 0; `npx jest` →
  **7 suites, 58 passed** (new `afterBooking.test.tsx`, 9 tests with the real screens and a fake API: list with
  "Action needed"; cancel needs a reason, asks first, sends `{reasonCode, expectedFee: 200}` with a request key and
  shows "Booking cancelled."; free-after-travel text; check and confirm; review needs stars then sends
  `{rating: 4, comment}` once; choose a quote needs a payment method then sends `{versionNo: 2, paymentMethod:
  "Cash"}`; approve extra work; turning down the main price needs a next step; complaint sends the right case);
  `npx expo-doctor` → **20/20 checks passed**.
- `Frontend/web`: `npx tsc -b --noEmit` → exit 0; `npx oxlint` → exit 0; `npx vitest run` → **20 files, 172
  passed** (cancel text change only).
- In the browser view at phone size (375×812) against the real API, signed in as +9779800000151: Bookings tab →
  **WM-12178** (Hari, on the way) showed the arrival code; Hari (API) entered that code, started and handed in the
  work; the app switched to "Check and confirm" by itself → notes and total shown → confirmed → "Completed" → review 4
  stars → it shows on Hari's profile and in My reviews. Bathroom refit → Get quotes → request sent (3 invited) → Hari
  quoted Rs. 13,000 (API) → it appeared without reloading → compare → chosen → **WM-12179**; Hari started, sent extra
  work Rs. 800 → "Review the price" → approved → total Rs. 13,800. Complaint on WM-12179 → case **CS-1161**. New
  booking **WM-12180** with Hari on the way → cancel (reason required) → Cancelled. Nepali: lists, cases and tabs in
  Devanagari.
- Database (sqlcmd): WM-12178 `Completed`, review 4 with the comment; WM-12179 `InProgress`, request `Booked`,
  quotes Initial v1 + ExtraWork v1, estimated total 13,800; WM-12180 `Cancelled`; CS-1161 `Complaint` `Open` on
  WM-12179. WM-12179 was saved with payment `Online` although Cash was meant — most likely a mis-tap while the page
  moved; the new test proves the screen sends the method chosen.
- Backend unchanged in this step.

### Not done / next
- Test data left on purpose: WM-12179 in progress and case CS-1161 open (marked as tests).
- Next: step 7.4 provider jobs (and company) in the app.

---

## Session 2026-12-21 (52)
Phase / milestone: Phase 7 — step 7.2 customer finding and booking in the app
Status: DONE (step 7.2 — D-087)

### Completed
- Customer app screens: Home (search box and tappable category tiles), category, service (price, cancellation,
  "Book now"), where and when (saved address or area picker, quantity when needed, 14 days with Bikram Sambat dates,
  time grid, problem, photos), providers (sort, filters, more on scroll), provider profile (badges, rating, services,
  areas, next free times), review and send (address, job, price preview, cancellation terms, payment, photos, confirm
  step) and "request sent".
- Account: edit profile, saved addresses (add, edit, delete with a confirm step; adding from a booking starts with the
  booking's ward and comes back with the new address chosen), language.
- Visitors browse and choose before signing in; choosing a provider asks for sign-in and returns to "Review and send".
- Photos with expo-image-picker (camera asked only when chosen; settings link if refused), uploaded straight away.
- Shared parts: back link and fixed bottom bar on screens, choice lists, chips, select sheet, area picker, confirm box,
  photo picker, provider avatar / badges / rating.

### Evidence
- `Frontend/mobile`, Node 22: `npx tsc --noEmit` → exit 0; `npx oxlint src` → exit 0; `npx jest` →
  **6 suites, 49 passed** (new: 4 booking-flow screen tests with a fake API — service to "request sent" sending the
  price seen and a request key, time and problem required, visitor sign-in returns to review, price changed then sent
  again with a new key; 3 photo tests — upload and "wait for uploads", over 8 MB refused, camera asked only when
  chosen; both languages have the same texts); `npx expo-doctor` → **20/20 checks passed**.
- In the browser view at phone size (375×812) against the real API and dev data: signed out, Plumbing → Tap repair
  (sample) → Book now → area filled to Sample Metro, Ward 1 chosen → Tue 22 Dec 10:00 → providers (Hari T. Rs. 650,
  free at that time) → profile → Select → sign-in as +9779800000151 → back on "Review and send" → added a Ward 1
  address there → price preview Rs. 650 → Cash → confirm → "Request sent", booking **WM-12177**; the database shows it
  `Requested`, `Cash`, with the description typed. It was then cancelled through the API (fee 0) and the test
  address deleted in the app (Nepali, with the confirm step). Nepali: Devanagari digits in wards and times, Bikram
  Sambat day chips. The page is never wider than the phone (scrollWidth 375).
- Backend unchanged in this step.

### Not done / next
- Photo upload is covered by tests only (the browser view would need a desktop file picker); real check on Android in 7.7.
- Next: step 7.3 customer bookings and after (Bookings tab, detail, codes, cancel, confirm, reviews, quotes, cases).

---

## Session 2026-12-21 (51)
Phase / milestone: Phase 7 — plan and step 7.1 foundation and sign-in
Status: DONE (step 7.1 — D-086)

### Completed
- Phase 7 step plan written as D-086 (steps 7.1–7.8) and added to the ROADMAP.
- `Frontend/mobile`: one Expo (SDK 58, Expo Router) code base that builds the customer app and the provider app
  (`APP_VARIANT=customer|provider`: own name, store id and link scheme).
  - Same look as the website: `src/theme.ts` mirrors `tokens.css` (a test compares colours, tints, spacing and
    corners), Noto Sans and Noto Sans Devanagari fonts, gradient brand band, bottom tabs.
  - English and Nepali (texts copied from the website, plus a small `mobile` group); the choice is kept on the phone.
  - Sign-in: welcome → phone number → code (sends itself on the 6th digit) → finish profile or home. The refresh
    token is kept in the phone's secure storage (Keychain / Keystore), the access token only in memory; the app
    renews it on a 401 and when it comes back to the front; at start it retries 1–2–4–8 s if the API can't be
    reached and keeps the token. Log out ends the session on the server.
  - Shared parts: text, buttons, fields, cards, banners, loading / error (with trace id) / empty / offline states.
  - Customer app: Home ("Namaste, {name}" and the categories), Bookings and Account tabs. Provider app: Home, Jobs,
    Profile, Account; people without a provider role get a page pointing to the website. Most tabs say
    "comes in a later update" until steps 7.2–7.5.
- Backend: in Development only, the API lets the app's browser view (http://localhost:8081) call it (CORS).
- Notes: `Frontend/mobile/README.md`; ENVIRONMENT_SETUP "Mobile apps"; preview servers `mobile-web` and
  `mobile-web-provider` in `.claude/launch.json` (local only).

### Evidence
- `Frontend/mobile`, Node 22: `npx tsc --noEmit` → exit 0; `npx oxlint src` → exit 0; `npx jest` →
  **3 suites, 41 passed** (theme matches the website, 9 session / token tests, 3 sign-in screen tests);
  `npx expo-doctor` → **20/20 checks passed**.
- In the browser view at phone size against the real API and dev data: customer +9779800000151 signed in with the
  dev code and saw "Namaste, Test" and 3 sample categories; the database recorded the session as `CustomerApp`
  / `web`; Nepali switch shows Devanagari everywhere (tab labels fixed to the Nepali font on the way); Log out went
  back to Welcome and the session shows `RevokedReason = Logout`. Provider app: Sita S. (sample) signed in straight
  into provider mode with the four tabs, then logged out.
- Backend, API stopped, `WM_TEST_DB` set: `dotnet test` → **359 passed, 0 failed** (with the Development-only CORS change).

### Not done / next
- Android emulator and Maestro not installed yet — moved to step 7.7 (KI-034). No check on a real phone yet.
- Next: step 7.2 customer finding and booking in the app.

---

## Session 2026-12-21 (50)
Phase / milestone: Phase 6 — step 6.8 exit check
Status: DONE (Phase 6 complete — D-085)

### Completed
- Phase 6 exit check (D-085), in the browser against the real API and dev data:
  - A worker job in two browsers: Sita S. (sample) accepts, travels, enters the arrival code (a wrong one first),
    starts work and hands in with notes; the customer follows each step in a second browser and confirms.
  - Company boundaries, rates outside the approved range, and job steps out of order are all refused.
  - 11 worker and 10 company admin screens at phone / tablet / desktop with loading, error, offline and empty states.
  - Size and state checks shared between customer and provider tests (`e2e/screen-checks.ts`); saved sign-ins for
    the worker and the company admin as for the customer.
- Found by the tests and fixed: "Check the work" now shows the provider's notes and when the work was handed in
  (C-18 asked for them; backend adds `workNotes` and `workSubmittedAtUtc` to the customer booking).
- KI-031 items: "Switch to provider mode" stays on the same page; the dev-data test finds a free hour by itself.

### Evidence
- Backend, API stopped, `WM_TEST_DB` set: `dotnet test` → **359 passed, 0 failed**, run twice (the second time
  with the new check that the customer booking carries the hand-in notes; `BookingWorkTests` 7/7).
- Web (`Frontend/web`, Node 22): `npx tsc -b` → clean; `npx tsc -p tsconfig.e2e.json --noEmit` → clean;
  `npx oxlint .` → exit 0; `npx vitest run` → **20 files, 172 passed**; `npm run build` → built.
- `npx playwright test` (API running): **28 passed (14.0 m)**, then again **28 passed (12.8 m)**.
  New since 6.7 (12 tests): provider-job 1, provider-rules 3, provider-screens 10, 2 sign-in setups. While writing the tests:
  a provider's cancel must not send `expectedFee` (422, by design) — fixed in the test and its leftover booking
  cancelled; the code limit ("Too many requests") once — waited a minute.

### Not done / next
- Phase 7 (mobile apps): write its step plan first (new D-NNN), as D-076 did for Phase 6.
- Small things logged: KI-033 (assign page wording on finished jobs; E2E bookings left in dev data).

---

## Session 2026-12-21 (49)
Phase / milestone: Phase 6 — step 6.7 reviews received
Status: IN PROGRESS (Phase 6; steps 6.1–6.7 DONE)

### Completed
- Step 6.7 (D-084): providers see and answer their reviews on the website.
  - `/work/reviews` from Profile: summary card (average or "New", count, a bar per star), every review newest first
    with the customer's first name, service and a link to the job; company admins see "Done by {member}".
  - One public reply per review: box with counter and "public, can't be changed" note, then a confirm step.
  - Hidden reviews (no comment, not counted) and hidden replies (with the reason) are marked.
  - Members get "Reviews of my jobs": own jobs only, read-only, "These reviews count for {company}".
- Backend: `GET /provider/reviews` (new `ProviderReviews` access rule) and `POST /provider/reviews/{id}/reply`
  (`REPLY_EXISTS`, `REPLY_NOT_ALLOWED` for hidden reviews).
- Fixed after the browser check: a completed company job now names the member who did it (it said "Not assigned yet,
  choose by …"); opening the website while the API restarts now tries the sign-in renewal again instead of showing
  "Loading…" for good.

### Evidence
- Backend, API stopped, `WM_TEST_DB` set: `dotnet test` → **359 passed, 0 failed** (3 new tests in
  `ProviderReviewTests`: worker list + reply once + length rules + other worker 404 + customer 403 + reply public;
  company admin with member names, member sees own visible reviews only and gets 403 on reply, other company 404,
  hidden review refused and not counted, hidden reply marked for the admin and left out for the member and public,
  completed job still names the member; customers and signed-out people refused). The dev-data test from KI-031
  passes again.
- Web (`Frontend/web`, Node 22): `npx tsc -b` → clean; `npx oxlint src` → exit 0; `npx vitest run` → **20 files,
  172 passed** (6 new in `reviews/received.test.tsx`, 2 new in `api/client.test.ts`); `npm run build` → built.
- `npx playwright test` (API running): first run 11 passed, 1 failed — "every screen shows a loading state" timed out
  on the customer quote form (still loading after 10 s with every call slowed by 1.5 s); that test alone then
  passed, and a second full run gave **12 passed (5.4 m)**. Treated as a one-off slowdown; watch it in 6.8.
- Browser check against the real API (dev data): finished WM-11590 (customer approved the Rs. 420 extra work, Bikash
  handed in, completion code) and the customer gave 5 stars. As admin Ramesh: Reviews showed "New", 1 review, the
  5-star bar full, "Done by Bikash"; posted a reply through the confirm step; the Reply button went; the reply shows
  on the public company page; the job link opens the job, which now names Bikash. API: Bikash's list has only that
  review with no reply action, and his reply is refused (403). As Bikash at 360 px in Nepali: "मेरा कामका
  समीक्षाहरू" with the company's reply and no Reply button; the job link opens his completed job. Stopped the API,
  reloaded, started it again: the page came back by itself after 3 failed renewals (network log).

### Not done / next
- 6.8 exit check. Gaps logged: KI-032 (no new-review notice until Phase 8, hiding reviews needs the admin tools, member
  rating on the team list still empty).

---

## Session 2026-12-20 (48)
Phase / milestone: Phase 6 — step 6.6 company portal
Status: IN PROGRESS (Phase 6; steps 6.1–6.6 DONE)

### Completed
- Step 6.6 (D-083): company admins run their team and jobs on the website.
  - Team page `/work/team` (members, ID check, can-take-jobs reason, job counts, remove with reason; invitations,
    cancel, send again) and invite page `/work/team/invite`.
  - Invitation link page `/invite/{token}` (works signed out; sign in and come back; join → member mode → ID check);
    in-app joining from "Work with us".
  - Company inbox: New · Needs action · Active · Past with what each job needs; home tiles and "Your team" link.
  - Assign / reassign page: members who can't take the job are shown but can't be picked, with the reason.
  - The admin reads a member's "extra work needed" note on the job page and sends a price that answers it.
- Backend: team job counts filled; members holding jobs can't be removed (MEMBER_HAS_JOBS); `GET /company/jobs/{id}`
  for admins who don't do jobs; open extra-work notes in the job detail; a sample company in the dev seed.
- Website: a server error while renewing the sign-in no longer signs the person out.

### Evidence
- Backend, API stopped, `WM_TEST_DB` set: `dotnet build` → succeeded; `dotnet test` → **355 passed, 1 failed** of
  356. The failure is `DevSampleDataTests.Sample_workers_can_be_found…`: an old in-progress test booking (WM-11505)
  holds the time it searches, so it finds 2 sample workers, not 3 (dev data, KI-031). New or extended tests: team
  counts + MEMBER_HAS_JOBS + admin job detail (another company gets "not found"); the admin sees the open note and it
  clears once priced.
- `dotnet run --project src/WorkerMarketplace.API -- seed-dev-data` → "Added the sample company: admin
  +9779800000111, members +9779800000112 and +9779800000113 (ID not checked yet)."
- Website (`Frontend/web`, Node 22): `npx tsc -b` → no errors; `npx oxlint src` → exit 0; `npx vitest run` →
  19 files, **164 passed** (10 new in `src/work/company/company.test.tsx`, 1 new in `src/api/client.test.ts`);
  `npm run build` → built.
- API running: `npx playwright test` → **12 passed** (6.7 m), no failures.
- Browser pane against the real API:
  - Admin Ramesh (+…111): home tiles and "Your team"; the inbox New tab showed WM-11590 (cleaning booked by the
    sample customer); accepted it; "Choose team member" → Bikash (Ramesh and Sunita shown but not pickable: ID not
    approved) → confirm → "Team member chosen". Team page: removing Bikash refused with "still has jobs: WM-11590"
    (a link). Invited 9800000114 → "Invitation sent by SMS"; the dev SMS log held the `/invite/…` link.
  - Invitee (+…114, new number), 360 px, Nepali: link page while signed out → sign in → profile → back on the link
    page → Join → member mode with the ID check application open. The admin's team list then showed "Gita Test".
  - Member Bikash (+…112): sees only WM-11590 (Upcoming); job moved to "in progress" by script; the "More work
    needed?" page sent a note. Admin: Needs action showed it as extra work asked for; the job page showed the note;
    sent a Rs. 420 extra-work price → note gone, Needs action empty.
  - Company Profile → Public view (P-23) shows the company as customers see it.

### Found and fixed
- Admin-only accounts couldn't open any job page (403) → `GET /company/jobs/{id}`.
- The admin had no way to read the member's extra-work note → `openExtraWorkFlags`; the price now answers it.
- Admin home "Today" was refused and the intro said "come here soon" → company list, new words.
- Team rows: side column floated mid-row; tab labels wrapped on phones; chips misplaced on phones → fixed.
- Sample member Bikash showed "ID check not started" → the seed adds his approved member check.
- Restarting the API signed the browser out (the renewal got a proxy 5xx) → now stays signed in.

### Next
- Step 6.7: reviews received (P-19, P-24) — backend + web.

---

## Session 2026-12-20 (47)
Phase / milestone: Phase 6 — step 6.5 doing the job
Status: IN PROGRESS (Phase 6; steps 6.1–6.5 DONE)

### Completed
- Step 6.5 (D-082): providers do the job on the website.
  - Job page "Next step" card: Start travel (confirm; visit-fee warning) → arrival code → Start inspection / Start
    work → Hand in work → completion code; waiting steps say who the job waits on. Booking history in the provider's
    words. Links: Cancel job, Report a problem (after completion), Contact support.
  - Code entry takes English or Nepali digits; wrong code shows tries left; expired / locked codes say to ask for a
    new one.
  - "Starting from" services: Start work is hidden until the on-site price is approved; "Send on-site price" shows.
  - Hand in page: up to 10 work photos and notes; needs a photo or 10 characters of notes; confirm step; held while
    an extra work price waits.
  - Cancel page with the server's provider reasons (note when needed, no fee sent); report page with provider
    problem types and photos; company member "extra work needed" page.
  - Support pages (new case, my cases, case) now open in provider mode too.

### Evidence
- `cd Frontend/web`, Node 22 on PATH:
  - `npx tsc -b` → no errors; `npx oxlint src` → no findings (exit 0).
  - `npx vitest run` → 18 files, **153 passed** (8 new in `src/work/jobs/jobSteps.test.tsx`: travel confirm then
    arrival code with Nepali digits, wrong code tries left, "starting from" needs the on-site price, hand in rules and
    confirm then completion code box, hand in held by a waiting extra price, cancel reason / note rules with no fee
    sent, report with case number, step page for a job that moved on).
  - `npx vite build` → built (index 62.79 kB; new pages in their own 8.34 kB file).
  - `npx playwright test` → 11 passed, 1 failed (10.0 m, API running): the screen-size test ran out of its
    4-minute limit while on the customer quote form (the machine was slow; that run took 10 m against 7.6 m before).
    Re-run alone: `npx playwright test e2e/responsive.spec.ts` → **passed** (1.6 m). No customer screen changed in 6.5.
- No backend change; backend suite unchanged since session 44 (355 passed).
- Browser pane against the real API as sample worker Sita (customer +9779800000151 gave the codes):
  - WM-11504 tap repair: Start travel (confirm) → wrong code "4 tries left" → right code typed in Nepali digits →
    Start work → hand in with a photo and notes (confirm) → completion code → Completed; history lists every step.
    Then Report a problem → case CS-1091, job shows "Problem reported" with a "My support cases" link; My cases opens
    in provider mode and lists CS-1091.
  - WM-11505 bathroom refit (moved to "in progress" by script): extra work price Rs. 1,200 sent from the job page,
    hand in held while it waited; after the customer approved it the total showed Rs. 16,700 and hand in returned.
  - WM-11509 (new tap booking, accepted by script): cancel page lists the server's 5 provider reasons; cancelled with
    "Transport problem"; job shows "Cancelled … Transport problem."
  - Job page at 360 px in Nepali: no sideways scroll.

### Found
- The hand-in line showed "{{name}}" instead of the customer's name: fixed.
- After a problem report three messages said the same thing: now one, inside the next-step card.
- Moving straight from one job to another kept the first job's message: each job now opens fresh.
- "Add extra work price" showed while one was already waiting: now hidden until the customer answers.

### Next
- Step 6.6: company portal (CO-03 members, CO-04 invite, P-22 accept invitation, CO-05 company inbox, CO-06 assign).

---

## Session 2026-12-20 (46)
Phase / milestone: Phase 6 — step 6.4 job inbox and answers
Status: IN PROGRESS (Phase 6; steps 6.1–6.4 DONE)

### Completed
- Step 6.4 (D-081): providers answer requests and send prices on the website.
  - Job cards in "My jobs" open the job. Booking request page: area only until accepted, customer first name, money
    (price, visit fee, platform fee, what the provider keeps), Accept (confirm step) or Turn down (reason; "Other"
    needs a note). A chosen quote shows "Confirm time" and becomes the approved price.
  - Quote request page: the request (area, customer's dates, budget, words, photos) and one answer — Create quote,
    Offer inspection (terms and a visit time inside the customer's dates) or Not interested; afterwards the
    provider's own quote or offer (offer can be taken back).
  - Quote form: lines, discount, time needed, valid until (7 days by default, 30 at most), terms, visit time;
    live preview total kept above the phone menu; confirm "v{n} for about Rs. …"; "Change price" sends a new version.
  - Prices on a booking with all versions; a waiting price can be changed or taken back.
  - English and Nepali texts; providers see their own words for request status ("Open", "Closed — customer chose
    a provider").

### Evidence
- `cd Frontend/web`, Node 22 on PATH:
  - `npx tsc -b` → no errors; `npx oxlint src` → no findings (exit 0).
  - `npx vitest run` → 17 files, **145 passed**, twice in a row (9 new in `src/work/jobs/jobs.test.tsx`: accept with
    confirm and address shown after, turn down reason rules, conflict message and reload, change or take back a
    price, inbox opens a request, quote checked / confirmed / sent with lines and visit time, visit day outside the
    customer's dates refused, inspection offer, not interested).
  - `npm run build` → built (index 60.90 kB).
  - `npx playwright test` → **12 passed** (7.6 m) with the API running. A first run, with Playwright starting the API
    itself, failed the slowed loading test on the customer quote form (KI-029); it passed on re-run with the API up.
- No backend change; backend suite unchanged since session 44 (355 passed).
- Browser pane against the real API as sample worker Sita (test data made as customer +9779800000151):
  - Booking WM-11504 (tap repair): area only, then accepted → street and phone shown.
  - Bathroom refit quote request: quote v1 Rs. 16,500 (2 lines), changed to v2 Rs. 15,500; customer chose it
    (booking WM-11505); "Confirm time" → Quote approved, prices list shows v2 approved with the changed line marked.
  - Booking WM-11506: turn down refused without a reason and with "Other" and no note; sent with "Not available".
  - Quote form at 360 px in Nepali: no sideways scroll; total box sits above the bottom menu.

### Found
- The live total box hid under the phone's bottom menu: it now sits above it.
- Changing a quote started with an empty visit day: it now starts from the version being changed.

### Next
- Step 6.5: doing the job (P-13…P-15, P-20: provider cancel, report a problem, contact support).

---

## Session 2026-12-17 (45)
Phase / milestone: Phase 6 — step 6.3 provider settings
Status: IN PROGRESS (Phase 6; steps 6.1–6.3 DONE)

### Completed
- Step 6.3 (D-080): approved providers manage their profile and settings on the website.
  - New "Profile" tab in the provider menu. `/work/profile` (P-18) with Edit and Public view:
    - Edit: "Customers can book you" or the list of reasons they can't, each with a "Fix this" link; photo, rating,
      jobs and member since; labels; links to the settings pages; photo and "about you" (English and Nepali).
    - Public view: exactly what customers see (the customer profile page and this view now share one component).
  - Services and rates (`/work/profile/services`): rates checked against the allowed range, a warning on rates the
    admin's new range left outside, add services from the open catalog, remove services, platform fee per category,
    experience years; closed services are dropped on save.
  - Service areas, working hours (company hours for company admins; team members may follow the company's hours)
    and days off (company closed days for admins; up to 30 days; warns how many bookings fall on those days).
  - Every save sends the version it read; when another device saved first the page says so and loads the latest.
  - The ward picker and weekly hours editor are now shared by sign-up and settings.
  - English and Nepali texts.

### Evidence
- `cd Frontend/web`, Node 22 on PATH:
  - `npx tsc -b` → no errors; `npx oxlint src` → no findings.
  - `npx vitest run` → 16 files, **136 passed**, twice in a row (12 new in `src/work/profile/settings.test.tsx`:
    reasons and fix links, about text saved with If-Match and "Saved." kept after reload, 412 conflict, public view,
    team member view, out-of-range and new-service rates, closed service dropped, areas, member follows company
    hours, individual hours, days off add / 30-day limit / bookings warning / remove, company closed days).
  - `npm run build` → built (index 58.43 kB).
  - `npx playwright test` → **12 passed** (5.0 m): the customer side still works.
- No backend change; backend suite unchanged since session 44 (355 passed).
- Browser pane against the real API as sample worker Sita: profile shows "Customers can book you"; photo and English
  and Nepali "about" text saved and shown in Public view; Tap repair rate 950 refused, 550 saved, then put back to
  500; areas (5 wards) and hours (every day 08:00–18:00) saved unchanged; days off 1–2 June 2027 added with a note
  and removed; 360 px in Nepali fits with no sideways scroll.

### Found
- A saved form reloads with the new version, which also cleared its "Saved." message; the save now lives above the
  form so the message stays.

### Next
- Step 6.4: job inbox and answers (P-10…P-12).

---

## Session 2026-12-17 (44)
Phase / milestone: Phase 6 — step 6.2 becoming a provider
Status: IN PROGRESS (Phase 6; steps 6.1 and 6.2 DONE)

### Completed
- Step 6.2 (D-079): people can apply to become a provider on the website.
  - "Work with us" `/work-with-us` (P-01): what you need, choose "I work on my own" or "I represent a registered
    company", Start. The role is granted, the site switches to provider mode and opens the first step. Someone with
    an application already sees "Continue application" / "See status". Linked from the customer Account page, the
    role screen and the "not a provider yet" card.
  - Steps at `/work/apply/<step>`, each with "Step n of 6", progress bar, "Save and continue" and "Save draft":
    personal details with profile photo (P-02), ID documents with front, back, selfie and consent (P-03), services
    and years of experience (P-04), rates with the allowed range checked before saving (P-05), service areas with
    "All wards here" (P-06), weekly hours with a Sunday–Friday 09:00–17:00 start, several times a day, copy to all
    days and overlap checks (P-07). Companies: company details (CO-01) and business documents, photo or PDF (CO-02).
  - Review and status `/work/apply` (P-08, P-09): every step with Done / Not filled in / Needs a change, the reason
    when the team asked for changes, confirm and send (accepts the agreement version the API gives), then "We're
    checking your application", approval or "not approved" with the date to apply again, and earlier rounds.
  - Provider home before approval shows the application and "n of 6 steps done"; Jobs says jobs come after approval.
  - Backend: the application answer now includes `providerAgreementVersion` (one small addition, D-079).
  - English and Nepali texts for all of it.
- Fixed along the way: the PAN field cut "609 876 543" to "6098765" (it now allows spaces and keeps digits); a step
  opened mid-page after "Save and continue" (now starts at the top); "Allowed Rs. Rs. 400" doubled currency text.
- Tests tidied: provider-home tests now say the provider is approved; a booking test waited too little for the
  sign-in page; the sample-data test now counts only the three sample workers (dev sign-ups offer sample services
  too); web tests may take up to 15 s each when the whole suite runs beside the dev servers.

### Evidence
- `cd Frontend/web`, Node 22 on PATH:
  - `npx tsc -b` → no errors; `npx oxlint src` → no findings.
  - `npx vitest run` → 15 files, **124 passed**, three runs in a row (17 new in `src/apply/apply.test.tsx`: start
    as individual and as company, continue a draft, account link, each step's save body and If-Match, field errors
    from the server, read-only while checked, company details and PDF documents, send with the agreement version,
    incomplete list, changes asked for, home and jobs before approval).
  - `npm run build` → built (index 56.67 kB).
  - `npx playwright test` → **12 passed** (4.9 m): the customer side still works.
- `cd Backend`, `WM_TEST_DB` set: `dotnet test` → **355 passed** (ApplicationFlowTests checks the new
  `providerAgreementVersion`).
- Browser pane against the real API with a new number (+9779800000171): signed up as a customer → Work with us →
  Start → provider mode, step 1 → photo, name, birth date, ward, emergency contact saved → front, back, selfie
  uploaded and saved → Tap repair + Bathroom refit, 8 years → rate 950 refused ("Must be between Rs. 400 and
  Rs. 900"), 650 saved → 5 wards → hours → all 6 steps Done → documents step saved again without new files (stored
  files resent, accepted) → sent; status "We're checking your application"; provider home and Jobs show the
  not-approved state. Company path through the API with the same request bodies the pages send (+9779800000172):
  start Company → company details saved (200) → three PDF documents uploaded and saved (200).

### Next
- Step 6.3: provider settings — profile, services (with experience evidence, KI-027), rates, areas, hours, days off.

---

## Session 2026-12-17 (43)
Phase / milestone: Phase 6 — plan, new look, step 6.1 provider mode foundation
Status: IN PROGRESS (Phase 6; step 6.1 DONE)

### Completed
- Phase 6 step plan written and accepted on the owner's behalf (D-076, as D-068): provider pages under `/work` in
  the same web app; steps 6.1 foundation · 6.2 becoming a provider · 6.3 settings · 6.4 inbox and answers · 6.5
  doing the job · 6.6 company portal · 6.7 reviews received · 6.8 exit check.
- New brand colours and look (D-077): indigo #3448C5 with a marigold #F59E0B accent, indigo-to-violet gradient band
  on the home page, coloured service tiles, softer shadows, rounder cards, pill menu highlight. Every text colour pair
  checked for WCAG AA by a script. DESIGN_SYSTEM §2.1 updated.
- Step 6.1 (D-078): provider mode on the website.
  - A-04 "Continue as" lets people with a provider role switch (`PUT /auth/me/active-role`); it shows only roles
    the person holds, each with a short line on what it is for. After sign-in, someone with a provider role is sent
    there to choose (unless they were on their way to a page).
  - Provider layout: same header with a marigold "Provider" badge; menu Home · Jobs · Account.
  - Provider home `/work`: greeting, on/off duty (`GET/PUT /provider/duty-status` with If-Match), counts of new
    requests, today and upcoming, and today's jobs. Company admins see a short note instead of the duty switch.
  - Jobs `/work/jobs`: tabs New (individual workers: booking requests and quote requests) · Today · Upcoming · Past,
    with provider wording for statuses, "Answer by" times and "off duty" explanation on an empty inbox.
  - Provider account `/work/account`: back to customer mode, help, sign out.
  - Customer pages in provider mode (and provider pages in customer mode) show a "switch mode" card instead of
    failing; people with no provider role are told provider mode isn't for them yet.
  - English and Nepali texts. On phones the word "Language" next to the picker is hidden (still read out) so the
    header fits at 360 px.

### Evidence
- `cd Frontend/web`, Node 22 on PATH:
  - `npx tsc -b` → no errors; `npx oxlint src` → no findings.
  - `npx vitest run` → 14 files, **107 passed** (11 new in `src/work/work.test.tsx`: home, duty save with If-Match,
    jobs tabs, off-duty empty inbox, team member has no New tab, switching both ways, no-provider notice, signed-out
    redirect, accounts without the Customer role).
  - `npm run build` → built (index 55.37 kB).
  - `npx playwright test` → **12 passed** (5.6 m): the customer side still works with the mode checks in place.
- Browser pane against the real API as sample worker Sita: signed in on the web → "Continue as" → provider mode →
  home shows "Namaste, Sita", on duty, 1 new; Go off duty / Go on duty saved (left on duty); Jobs shows the real
  quote request and booking request; no sideways scroll at 360 px; desktop 1366 checked.

### Found
- Sample workers (seed data) don't hold the Customer role, yet a website sign-in starts them in customer mode, and
  switching back to Customer is then refused (403). Real sign-ups always get Customer. The web now only offers roles
  a person holds; the backend gap is KI-026.

### Next
- Step 6.2: becoming a provider (P-01…P-09, CO-01, CO-02).

---

## Session 2026-12-17 (42)
Phase / milestone: Phase 5 — step 5.8 exit check
Status: DONE (step 5.8; Phase 5 DONE)

### Completed
- Playwright (`@playwright/test` 1.66, Apache-2.0, development only, Chromium) added to `Frontend/web` as named in
  D-067. `npm run e2e`; tests in `Frontend/web/e2e`; how to run: web README and ENVIRONMENT_SETUP step 6.
- End-to-end checks in a real browser against the real API and the dev database (12 tests + sign-in setup):
  - Full fixed-price booking: home → Plumbing → Tap repair → Book now → saved address, first free time tomorrow or
    later, problem text → provider → cash → send; the sample worker accepts, sets off, types the arrival code read
    from the customer's page, starts and hands in the work (through the API — the provider web is Phase 6); the
    customer checks and confirms, the history shows all 7 steps, writes a 5-star review, and finds the booking under
    Past.
  - 21 customer screens at phone (360), tablet (768) and desktop (1366) width: heading shown, nothing wider than the
    screen, main menu at the bottom on phone and tablet and at the top on desktop; full-page pictures of each.
  - Every screen that loads data: loading skeleton while the server is slow; "Something went wrong" with the
    reference and "Try again" (which recovers) when the server fails; offline notice on every screen; "See
    available providers" and "Send code" switched off offline and back on after; empty-list messages for bookings
    (3 tabs), quote requests, cases (2 tabs), reviews, addresses and the booking form without an address.
  - Permissions: signed-out API calls → 401 (public catalog 200); customer → provider actions 403; another sample
    worker → the job 404 and the customer's support contact 404 (read and reply); a worker raising a case 403;
    unknown ids 404; signed-out visitors sent to sign-in from 5 private pages; welcome and sign-in at 3 sizes.
- Bug found and fixed: a customer could be signed out by accident. If the page reloaded or closed while the app was
  renewing the sign-in, the new token never reached the browser and the next visit looked like a stolen token, so
  the session ended (seen in the dev database as `TokenReuse`). Now a token replaced less than 30 seconds ago can be
  swapped once more (`Auth:RefreshReuseGraceSeconds`, D-074); after that, reuse still ends the whole session.
- Backend tests: the role-switch test now checks the old token after the grace period; the "unanswered request"
  timer test no longer expects to be the only waiting request in the database (it broke after the browser checks
  left one waiting — same rule as D-072: tests look only at their own rows).

### Tests performed
- Backend: `dotnet test` with `WM_TEST_DB` → **355 passed**, 0 failed (1 new: a lost refresh reply can be repeated
  within the grace period, and reuse after it ends the session).
- Web: `npx tsc -b` clean (now also type-checks `e2e/`); `npm run lint` no findings; `npm test` → 13 files,
  **96 passed**.
- Browser: `npm run e2e` → 12 tests passed, twice in a row (5.6 and 5.3 minutes); after the D-074 fix the saved sign-ins were reused by every run (no new codes) and no session ended as `TokenReuse`.
- First browser runs found, besides the sign-in bug, only test mistakes (labels, a provider page that is customer
  only by design, two "Try again" buttons on the account page); no screen was missing a state.

### Decisions made
- D-074 grace period for sign-in renewal. D-075 Phase 5 done.

### Open issues / blockers
- KI-024 updated (end-to-end tests done; screens the browser checks don't reach yet).

### Next 3 actions
1. Phase 6 (provider web and company portal): plan the steps first and agree them.
2. Owner: look over D-067…D-075 when back.
3. Owner inputs still open: KI-013 legal texts, KI-016, OD-04b, KI-009, KI-011.

## Session 2026-12-16 (41)
Phase / milestone: Phase 5 — step 5.7 complaints
Status: DONE (step 5.7)

### Completed
- Backend (no database change; the case tables came with migration 017): `POST /cases` (Complaint on any booking
  of the customer; NoShow only while Accepted / QuotationApproved / WorkerEnRoute and from 30 minutes after the booked
  time, booking unchanged; Dispute does the same as reporting a problem; ContactSupport without a booking, open to
  suspended accounts — other types answer ACCOUNT_SUSPENDED), `GET /cases` (open/closed, raised/about-me, newest
  first, last update from messages), `GET /cases/{id}` (messages both sides may read, with short-lived photo links;
  author shown as You / OtherParty / SupportTeam; internal notes never included), `POST /cases/{id}/messages` (text
  and/or up to 5 photos, 20 per case, CASE_CLOSED once settled), `GET /cases/categories` (problem and support
  topics from the seeded lists). Outbox messages `case.created` and `case.message`.
- Web: C-23 "Make a complaint" from the booking (handed-in or recently completed work goes to the problem report,
  which pauses payment; "Provider did not come" only when allowed), "Contact support" (from Help, or "Something
  else"), booking picker; C-24 My cases (Open / Closed tabs, status in plain words, "About you"), case page
  (messages with You / The provider / Support team, photos, reply with photos, "This case is closed.", steps and
  reply targets). Links from the booking, the account menu and Help. English and Nepali.
- The logout web test checked the welcome page a moment too early and failed when all tests ran together; it now
  waits for it.

### Tests performed
- Backend: `dotnet build` 0 warnings, 0 errors; full suite `dotnet test` with `WM_TEST_DB` → **354 passed**, 0
  failed (4 new case tests: complaint seen by both sides, replies, internal note hidden, stranger 404, photo and empty
  message limits, closed case 409; no-show too early at +0 and +20 min, allowed at +31 min with the booking unchanged,
  refused once cancelled; support contact without booking, wrong topic list, short text, system-only type, provider
  refused, suspended customer can contact support but not complain; dispute through /cases disputes handed-in work).
- Web: `npx tsc -b` clean; lint exit 0, no findings; `npm test` → 13 files, **96 passed** (7 new), twice in a row;
  `npm run build` → no size warning (app 52.4 kB; case pages load on demand, 2.5–5.3 kB).
- Browser against the real API (customer +9779800000151): My cases lists dispute CS-1019 (WM-10882) → case page
  shows the first report; reply "It still drips today…" appears at once. Sita (provider, API) sees CS-1019 as
  "AboutMe" and replies → customer sees "The provider · …". New case → About a booking → picking WM-10941
  (completed, inside 7 days) opens the problem report; WM-10882 (disputed) → "Make a complaint" → Rude or unsafe
  behaviour → CS-1049 "Report sent". Help → Contact support → Account or sign-in → CS-1050, "No booking".
  Nepali: मेरा केसहरू with all three cases, सहयोग सम्पर्क / उजुरी / विवाद, खुला.

### Decisions made
- D-073 step 5.7 details.

### Open issues / blockers
- KI-024: 5.7 leftovers listed. KI-025: problem categories now have an endpoint; the 5.4 problem report still uses
  its own copy.

### Next 3 actions
1. Step 5.8: exit check (Playwright end-to-end booking, phone / tablet / desktop, loading / empty / error / offline).
2. Then Phase 6 (provider web).
3. Owner inputs still open: KI-013 legal texts, KI-016, OD-04b, KI-009, KI-011.

---

## Session 2026-12-16 (40)
Phase / milestone: Phase 5 — step 5.6 reviews
Status: DONE (step 5.6)

### Completed
- Backend: `trs.Reviews` and `trs.ReviewReplies` (migration 018, applied to dev). Reviews and replies can never be
  changed — only hidden — enforced by database triggers; one review per booking and customer (unique index);
  stars 1–5 (check).
- `POST /bookings/{id}/review`: only the booking's customer, only a Completed job, up to 14 days after completion,
  once (DUPLICATE_REVIEW, REVIEW_WINDOW_CLOSED, REVIEW_NOT_ALLOWED while disputed or not completed). Company jobs
  keep the member who did the job (not shown publicly). The provider's average and count are worked out again from
  the visible reviews; a `review.received` message goes to the outbox.
- `GET /me/reviews`, `GET /me/reviews/pending`, `GET /providers/{id}/reviews` (anonymous, approved providers,
  newest first, reviewer first name only, hidden reviews and replies left out).
- Customer booking detail now has `reviewDueAtUtc`, `reviewed` and the `review` action; the bookings list marks a
  job that can be reviewed with `actionNeeded: review-available`.
- Web: C-21 Write a review (star picker with meaning, optional comment with counter, company note, last day, "can't
  change it" note; already reviewed → the review as written with any reply; too late / not completed → why), C-30 My
  reviews (waiting list with "Review by", reviews written with reply and "Not shown publicly"), reviews on C-07
  (newest 5, "See all reviews"), "Write a review" / "Your review" on the booking, "My reviews" in the account menu.
  English and Nepali.
- Tests made safe for a used dev database: 3 quote-request tests counted every row in the database and failed once
  the 5.5 browser check had added real requests; they now look only at their own rows (D-072).

### Tests performed
- Backend: `dotnet build` 0 warnings, 0 errors; full suite `dotnet test` with `WM_TEST_DB` → **350 passed**, 0 failed
  (5 new review tests: review once and rating 4.67 from 4/5/5 with "new" until 3 reviews; refusals before completion,
  after 14 days, while disputed, for others, by the worker, bad stars/comment; company review keeps the member and a
  hidden review leaves the profile; a review can't be changed (trigger); unknown provider → 404).
- Database: `018_Reviews.sql` applied to `WorkerMarketplace_Dev` with sqlcmd (exit 0); both triggers present.
- Web: `npx tsc -b` clean; lint exit 0, no findings; `npm test` → 12 files, **89 passed** (9 new); `npm run build` → no
  size warning (app 51.2 kB; review pages load on demand, 2–3.5 kB each).
- Browser against the real API (customer +9779800000151): My reviews first empty — WM-10882 has a reported problem,
  so it can't be reviewed (correct). Hari T. finished WM-10941 through the API (start work, submit, completion code) →
  My reviews "Waiting for your review · Review by Wed 30 Dec"; booking shows "Write a review" and the last day →
  5 stars ("Excellent") + comment → "Thanks for your review."; booking shows "Your review"; My reviews lists it;
  Hari's profile shows it under Reviews by first name, rating still "New" (1 review). Database: Hari 5.00 from 1
  review, no member. A second review through the API → 409 DUPLICATE_REVIEW. Nepali: "Hari T. (sample) को समीक्षा",
  बुधबार १ पौष (16 Dec). Fixed during the check: two links on the booking card ran together on one line.

### Decisions made
- D-072 step 5.6 details.

### Open issues / blockers
- KI-024: 5.6 leftovers listed. KI-025: `actionNeeded` now says "review-available"; other values still not worked out.

### Next 3 actions
1. Step 5.7: complaints (raise a complaint, my cases, case messages).
2. Step 5.8: exit check.
3. Owner inputs still open: KI-013 legal texts, KI-016, OD-04b, KI-009, KI-011.

---

## Session 2026-12-16 (39)
Phase / milestone: Phase 5 — step 5.5 quotes
Status: DONE (step 5.5)

### Completed
- "Get quotes" on services priced by quote (and as a second button on "both" services); visitors are asked to sign in.
- C-09 Ask for quotes: what is needed (10–2000 characters), up to 5 photos, address in a served area (the only one is
  chosen by itself, link to add one), preferred days (from today, up to 60 days, BS date shown), time of day, optional
  budget, confirm box, then the request. What was typed is kept in the browser tab while adding an address.
- C-10 Quote request: status, "Open until … · n days left", providers invited and answers so far, the request summary,
  quotes and inspection offers as they arrive (refreshes every 30 s), booked / expired / cancelled messages, cancel
  with a confirm box. New "My quote requests" list, linked from My bookings.
- C-16 Compare: one column per quote (provider labels, rating, jobs done, total, labour / materials / travel / other,
  discount, time, proposed time, valid until, version and "changed from"), sort by total or rating, the full quote
  with its earlier versions, inspection offers, cash or online, confirm box → booking. A quote that changed or ran
  out meanwhile shows a message and the fresh list.
- C-17 Prices on a booking: "Review the price" on the booking when a price waits; approve, or turn down with a note.
  Turning down the main price asks what should happen next (ask for a new price or end the job); extra work shows
  the new total first. Version history; message on the booking afterwards.
- English and Nepali text for all of it.

### Tests performed
- Web: `npx tsc -b` clean; `npm run lint` exit 0, no findings; `npm test` → 11 files, **80 passed** (10 new: sign-in
  first, form checks and exact request body, request page and cancel, choose a quote, quote changed meanwhile, choose
  an inspection, approve after inspection, turn down needs a "what next" choice, extra work, my requests);
  `npm run build` → no size warning (app 50.5 kB, libraries 412 kB).
- Browser against the real API (customer +9779800000151; Sita S. and Hari T. acting through the API):
  - Request 1 sent from the web form (Bathroom refit, Morning, budget 20000) → "Waiting for quotes", 3 invited. Sita's
    quote (Rs. 20,800 − 800 = Rs. 20,000, 3 lines) and Hari's inspection offer (Rs. 500) show on the request and
    compare pages; full quote lines and totals match. Hari's inspection chosen with cash → WM-10940. Hari did not
    answer before the response time ran out overnight; his late accept was refused (RESPONSE_WINDOW_EXPIRED) — correct.
  - Request 2 → Hari's inspection chosen on the compare page → WM-10941; Hari accepts, travels, uses the arrival code
    from the web page, starts the inspection and sends Rs. 7,500 → booking shows "Review the price". Turn down without
    a choice → "Choose what should happen next."; with "Ask for a new price" → "Price turned down. The provider has
    24 hours to send a new price." Hari sends v2 Rs. 7,000 → page shows v2 with "Changed" on the labour line and the
    history → Approve → "Price approved: Rs. 7,000.", status "Quote approved", estimated total Rs. 7,000.
  - The request then shows "Provider chosen", Sita's quote "Not chosen", Hari's offer "Chosen"; the compare page has
    no choose buttons. Nepali mode: रु. ८,५००, मंगलबार ७ पौष (22 Dec), Nepali status labels.
  - Fixed during the check: the turn-down confirm line said "ask for a new one" before anything was chosen; it now
    says "Turn down this price?" until a choice is made.
- Dev database only: "Bathroom refit (sample)" had no inspection fee, so inspection offers were refused
  (NO_INSPECTION_FEE). Set to Rs. 500 by hand: `UPDATE cat.Services SET InspectionFee = 500 WHERE NameEn =
  N'Bathroom refit (sample)' AND InspectionFee IS NULL` (1 row). Not in `seed-dev-data` yet (KI-024).

### Decisions made
- D-071 step 5.5 scope details.

### Open issues / blockers
- KI-024: 5.5 leftovers listed.

### Next 3 actions
1. Step 5.6: reviews.
2. Step 5.7: complaints.
3. Owner inputs still open: KI-013 legal texts, KI-016, OD-04b, KI-009, KI-011.

---

## Session 2026-12-15 (38)
Phase / milestone: Phase 5 — step 5.4 fixed-price booking
Status: DONE (step 5.4)

### Completed
- C-05 rest: problem description (required, up to 2000 characters) and up to 5 photos, made smaller in the browser
  and uploaded at once with Retry / Remove; visitors are asked to sign in for photos. The only address in a served
  area is now chosen by itself.
- "Select" on provider cards and the provider profile takes the customer to C-08 Review and send: address (same
  area only), job, photos, price preview with lines, cancellation and response time, cash or online, a confirm box,
  then the request. Price changed → new price shown; slot taken / provider busy → links to choose again.
- C-25 My bookings: Upcoming / Past / Cancelled tabs, status chips, "Action needed", Load more.
- C-15 Booking detail: status, the one next step, arrival / completion code with countdown and "Get a new code",
  call link only while the job is under way, photos, price, payment method, history; refreshes every 20 s.
  "Request sent" style messages show once (not again after a reload).
- C-22 Cancel: fee or free, reasons, note, confirm box. C-18 Check the work: provider's photos, total, confirm box,
  completion code, Report a problem. Report a problem: category, what happened (10+ characters), photos → case number.
- Build: libraries go into their own file the browser can keep between releases; the Nepali date converter still
  loads only with the booking pages (D-070). Tests wait up to 3 s for pages that load on demand.
- Dev sample data: sample workers now get the individual-worker role, and `seed-dev-data` gives it back to sample
  data made before this fix (D-070).

### Tests performed
- Web: `npx tsc -b` clean; `npm run lint` exit 0, no findings; `npm test` → 10 files, **70 passed** (11 new: confirm and
  send, price changed then slot taken, no draft, sign-in first, photo upload, bookings tabs, arrival code and phone,
  cancel, confirm completion, report problem, only address chosen by itself); `npm run build` → no size warning
  (app 48.6 kB, libraries 412 kB / 129 kB compressed, date converter 18.5 kB on demand).
- Backend: new test `Sample_workers_have_the_worker_role_and_a_later_run_gives_back_a_missing_one`; DevSampleData
  tests 6/6 pass with `WM_TEST_DB`; `dotnet build` 0 warnings, 0 errors; full suite `dotnet test` → **345 passed**, 0 failed.
- `dotnet run --project src/WorkerMarketplace.API -- seed-dev-data` on the dev database → "Sample data is already there;
  gave 3 sample workers their worker role."
- Browser against the real API, as customer +9779800000151, with Sita S. acting through the API as the provider:
  Tap repair, Wed 16 Dec 9:00 AM, description + a test photo (upload 201) → Sita S. → review shows Rs. 500, cash →
  sent → WM-10882 "Waiting for provider". Sita accepts and starts travel → page shows "On the way", arrival code
  901092 with countdown, call link. Sita uses that code (200), starts and submits work → list shows "Action needed",
  check page shows completion code → Confirm → "Completed", 7 history lines, call link gone. Report a problem
  "Poor quality" → case CS-1019, status "Problem reported". Second booking WM-10883 (Hari T., Thu 17 Dec 10:00 AM,
  Rs. 650) → Cancel, "Free cancellation", "Wrong time/date" → "Cancelled by You", in the Cancelled tab.
  Nepali mode: बुधबार १ पौष (16 Dec), ९:०० AM, रु. ५००, Nepali status and history labels.

### Decisions made
- D-070 build file split, short report-a-problem page in 5.4, sample-worker role fix.

### Open issues / blockers
- KI-024: 5.4 leftovers listed. New KI-025: booking API gaps found by the web app.

### Next 3 actions
1. Step 5.5: quotes.
2. Step 5.6: reviews.
3. Owner inputs still open: KI-013 legal texts, KI-016, OD-04b, KI-009, KI-011.

---

## Session 2026-12-15 (37)
Phase / milestone: Phase 5 — step 5.3 finding a service
Status: DONE (step 5.3)

### Completed
- C-02 home: categories, search (300 ms pause, 2+ letters, Nepali text works), greeting by first name.
- C-03 services in a category: price line by basis (fixed, per unit, per hour with minimum, starting-from, by quote)
  and Fixed price / Get quotes tags. C-04 service detail: how the price works, what's included, visit fee with the
  admin's own wording, cancellation and pay-after-work notes, Book now; withdrawn service message.
- C-05 first part (D-069): saved address or area picker, 14 day chips, slots in Nepal time marked "No one free",
  hours or units with limits, response-time note; kept in the browser tab only.
- C-06 provider results: sort, filters (type, minimum rating, verification), count, Load more, empty states;
  card with labels, "New" under 3 reviews, rate and estimated total, free time.
- C-07 provider profile: labels that explain what was checked, member since, jobs, services and rates, areas,
  next 5 free times, back to results. No phone, full name or address.
- Money in Nepali grouping (Rs. 1,50,000 / रु.), BS dates first in Nepali mode (`nepali-date-converter`, D-069).
- Area picker moved to its own file; after "Add a new address" from booking, the customer comes back to booking
  with the new address chosen. Booking and provider pages load on demand.

### Tests performed
- `npx tsc -b` clean; `npm run lint` no findings; `npm test` → 9 files, **59 passed** (17 new: money and Nepal
  dates incl. the BS day, home search, category price lines, service page, quote-only and withdrawn services,
  visitor place-and-time to results, per-hour limits, saved address, filters, empty results, provider profile);
  `npm run build` → built, no size warning (main 492 kB / 152 kB compressed).
- Browser against the real API and sample data: search "tap" → Tap repair from Rs. 400; Plumbing and Cleaning
  lists; Home cleaning page (Rs. 300 – Rs. 600 per hour, min 2 h); as a visitor Sample Metro ward 3, 3 hours →
  today's free times 10:30 AM–3:00 PM, the same as the API answered for 3 hours; Wed 16 Dec 9:00 AM →
  3 providers (Rs. 360 / 450 / 540 per hour, about Rs. 1,080 / 1,350 / 1,620); Company filter → "No providers match
  your filters."; Maya G. profile with 5 services, wards 1–5, next free times; Nepali mode shows
  "बुधबार ०१ पौष (16 Dec), ८:०० AM" (leading zero then removed and covered by a test), रु. ५४०, मंसिर २०८३ देखि सदस्य.
- Signed-in booking with a saved address was checked by the automated test only, not in the browser.

### Decisions made
- D-069 Nepali date library chosen; step 5.3 includes the place-and-time part of C-05; booking pages load on demand.

### Open issues / blockers
- KI-024: date converter closed; 5.3 leftovers listed. Owner inputs unchanged.

### Next 3 actions
1. Step 5.4: fixed-price booking (needs photo upload).
2. Step 5.5: quotes.
3. Owner inputs still open: KI-013 legal texts, KI-016, OD-04b, KI-009, KI-011.

---

## Session 2026-12-15 (36)
Phase / milestone: Phase 5 — step 5.2 sign-in and account
Status: DONE (step 5.2)

### Completed
- Screens: A-01 phone (Devanagari digits, +977, 429 wait time), A-02 code (auto-submit, expiry and resend timers,
  attempts left), A-03 finish profile (name, language, 18+, terms; then the remembered page or "Add your first
  address"), A-04 role list, A-06 restricted banner and suspended/closed notice, C-01 welcome, C-11 addresses (area
  picker that fills single-choice levels, add, edit with If-Match, delete after confirmation), C-12 profile (name, email,
  language, saved with the ETag), C-28 account hub with signed-in devices and sign-out of other devices; Help page.
- Sign-in gate: Bookings and personal account pages send signed-out visitors to A-01 and back afterwards; new accounts
  must finish the profile; suspended or closed accounts see only the notice.
- API client now sends `Accept-Language`, `If-Match`, and reads `Retry-After` and extra error details.

### Tests performed
- `npm test` → 7 files, **42 passed** (new: sign-in flow end to end with a fake API, invalid number, attempts left,
  rate-limit wait, return to the page after sign-in, sign-in gate, suspended notice, restricted banner, add/edit/delete
  address, profile save with ETag and language, devices, log out; phone helpers).
- `npm run lint` → no findings; `npm run build` → built.
- `dotnet test` on `WorkerMarketplace_Dev` → 344 passed.
- Browser against the real API (Vite + API): new test number +9779800000151 → code from the dev SMS file → "Tell us
  about you" → profile and terms saved → back on My bookings; after a full reload the session came back from the
  cookie; address added in Sample Metro ward 3 and edited; profile email saved (PUT 200 with ETag); devices list; log
  out → welcome page, and Account then shows the signed-out card. That test customer stays in the dev database.

### Decisions made
- None new (D-067 scope; leftovers recorded in KI-024).

### Open issues / blockers
- KI-024 extended (photo, map pin, support links, C-13, provider roles). Unchanged otherwise.

### Next 3 actions
1. Step 5.3: finding a service (C-02 home, C-03, C-04, C-06, C-07).
2. Step 5.4: fixed-price booking (needs photo upload and the Nepali date converter).
3. Owner inputs still open: KI-013 legal texts, KI-016, OD-04b, KI-009, KI-011.

---

## Session 2026-12-15 (35)
Phase / milestone: Phase 5 — step 5.1 foundation
Status: DONE (step 5.1)

### Completed
- Owner (at the office) asked Claude to review the Phase 5 plan itself and go ahead: D-067 accepted, D-068 records how.
- Node 22.24.0 LTS: official portable zip, SHA-256 matched the nodejs.org list, unpacked in
  `C:\Users\ACER\tools\node22` (no admin prompt needed).
- `Frontend/web`: React 19 + Vite 8 + TypeScript app. Design tokens; Noto Sans + Noto Sans Devanagari (OFL);
  layout with bottom navigation on phones and tablets, top navigation from 1024 px; English/Nepali switch (saved,
  sets the page language, Devanagari digit helpers); loading / empty / error / offline components; API client
  (access token in memory, one shared silent refresh on 401, Problem Details into `ApiError`, Idempotency-Key);
  API types generated from Swagger (120 paths). Libraries as approved: React Router, TanStack Query,
  React Hook Form, i18next, Vitest, Testing Library (all MIT). `npm audit` → 0 vulnerabilities.
- Backend: `seed-dev-data` command (`DevSampleData`): 5 wards in "Sample Metro" (area ids 801/8001/80001), 3 sample
  categories, 5 sample services, 3 approved sample workers; refuses outside Development; a second run changes nothing.
  Run once on `WorkerMarketplace_Dev`.

### Tests performed
- `npm test` → 4 files, **17 passed** (client: token, refresh and retry, refused refresh signs out, one shared
  refresh, error parsing, network error; translations have the same keys, switching language, digits; layout and
  navigation, Nepali switch, unknown page, offline banner; error state hides details on 403).
- `npm run lint` → no findings. `npm run build` → built (JS 405 kB, 128 kB gzipped).
- `dotnet build` → 0 warnings, 0 errors. `dotnet test` on `WorkerMarketplace_Dev` (sample data present) →
  **344 passed** (339 + 5 new `DevSampleDataTests`).
- `seed-dev-data` with the launch profile off and `ASPNETCORE_ENVIRONMENT=Staging` → "Not run", exit 1. In
  Development: first run added the data, the next two said "already there".
- Browser (built-in pane, API on 5080 + Vite on 5173): pages render; catalog through the proxy lists the 3 sample
  categories; dev sign-in with a test number (+9779800000150, a customer account now in the dev database):
  verify-otp 200 with no refresh token in the body and no cookie readable by JavaScript; page reload → the app's
  refresh 200; logout 204, then refresh 401. Screenshots at 375 px (bottom navigation) and 1280 px (top navigation,
  Nepali).

### Decisions made
- D-067 accepted; D-068 owner handed the approval to Claude; Node portable copy.

### Open issues / blockers
- New KI-024 (API type generator needs TypeScript 5 via npx; BS date converter not chosen yet; Node not on PATH;
  no Playwright yet). Unchanged: KI-009, KI-011…KI-020, KI-022, KI-023.

### Next 3 actions
1. Owner: look over D-067/D-068 when back.
2. Step 5.2: sign-in and account screens (A-01…A-04, A-06, C-01, C-11, C-12, C-28).
3. Owner inputs still open: KI-016 reason labels, OD-04b fees, KI-009 ward list, KI-011 catalog.

---

## Session 2026-12-15 (34)
Phase / milestone: Phase 4 — exit check on a clean database
Status: DONE (Phase 4)

### Completed
- Installed .NET SDK 9.0.124 (owner approved the install and the Windows admin prompt); KI-021 resolved.
- Phase 4 exit check on a throwaway local database `WorkerMarketplace_ExitCheck`; Phase 4 marked DONE (D-066).
- New test `Handed_in_work_cant_be_cancelled_and_a_completed_job_cant_be_changed` for two forbidden moves from the
  SRS that had no direct test.

### Tests performed
- `dotnet --version` in the repo → 9.0.124. `dotnet build --no-incremental` (all code-style checks on, `global.json`
  unchanged) → 0 warnings, 0 errors.
- Path A — created the database (SQL_Latin1_General_CP1_CI_AS, SIMPLE recovery, level 130); scripts `001`–`017`
  with `sqlcmd -E -C -b -I`, run twice → all OK both times; counts identical to `WorkerMarketplace_Dev`: 57 tables,
  91 checks, 117 foreign keys, 169 IX/UX indexes, 12 triggers, 2 sequences, 6 roles, 25 permissions, 40 reasons,
  6 categories, 17 migrations. Column and check definitions identical (checksums); the 221 user indexes identical
  (name, unique, filter).
- Path B — database dropped and recreated empty, `dotnet dotnet-ef database update --connection …` → Done; same
  counts, identical indexes, columns and checks. Trigger texts differ only in indentation (the idempotent scripts
  indent each statement by 4 spaces); the logic is the same.
- `dotnet test` with `WM_TEST_DB` = the fresh database → **339 passed, 0 failed, 0 skipped**; afterwards 0 users,
  0 providers, 0 bookings, 0 requests, 0 cases, 0 audit rows, 0 outbox rows.
- Same 339 tests on `WorkerMarketplace_Dev` → 339 passed; afterwards 1 user, 0 bookings, 0 cases.
- Secrets: `git log -p --all` scan → only the tests' placeholder keys and a fake "do-not-leak" test value; no
  `.env`, secrets or key files tracked.
- Temporary database dropped; only `WorkerMarketplace_Dev` remains among WorkerMarketplace databases.

### Decisions made
- D-066 Phase 4 complete.

### Open issues / blockers
- New KI-023 (no test sends two accepts at the very same moment; planned for Phase 11). KI-021 resolved.
- Unchanged: KI-009, KI-011…KI-020, KI-022.

### Next 3 actions
1. Owner reviews the Phase 4 result.
2. Phase 5: customer web application (on the owner's go-ahead).
3. Owner: reason labels (KI-016), fee amounts (OD-04b), ward list (KI-009), catalog content (KI-011).

---

## Session 2026-12-13 (33)
Phase / milestone: Phase 4 — new PC set-up, step 4.6b problem reports
Status: Phase 4 IN PROGRESS; step 4.6b DONE, Phase 4 exit check next

### Completed
- New PC: the owner restored `WorkerMarketplace_Dev` into the local SQL Server 2022 Express (`localhost\SQLEXPRESS`).
  Checked it matches: 56 tables, 16 migrations, 1 user. Connection string (Windows sign-in) and three new random
  keys stored with `dotnet user-secrets` (D-065). `dotnet tool restore` needed the tool list re-saved first (Windows
  had marked it as downloaded from another computer).
- Step 4.6b (D-064): `POST /bookings/{id}/report-problem` — booking → `Disputed`, dispute case with description and
  photos, payout hold flag, completion code ended, history and outbox rows; `report-problem` in `allowedActions`.
- Migration 017 `SupportCases` + reviewed script `017_SupportCases.sql` (`trs.Cases`, `trs.CaseMessages` with
  append-only trigger, sequence `trs.CaseNumberSeq`).

### Tests performed
- Before any change, on the restored database: `dotnet test` with `WM_TEST_DB` → 330 passed, 0 failed, 0 skipped;
  API `GET /health/ready` → `{"status":"Healthy","checks":{"database":"Healthy"}}`.
- Script 017 applied to `WorkerMarketplace_Dev` twice (`sqlcmd -E -C -b -I`) → both OK; afterwards 58 tables,
  17 migrations, trigger `TR_CaseMessages_AppendOnly`, sequence `CaseNumberSeq` from 1001.
  `migrations has-pending-model-changes` → no changes.
- `dotnet test` with `WM_TEST_DB` → **338 passed, 0 failed, 0 skipped** (8 new: customer report at hand-in with
  photo, case row, messages, due dates, code stops working, phones hidden; provider only after completion and
  within 7 days; refusals and bad input; evidence cannot be changed; 4 due-date cases). 1 existing test updated
  (a completed job now offers `report-problem`).
- Dev database clean after tests: 0 bookings, 0 cases, 0 case messages, 1 user.
- Build: this PC has only .NET SDK 9.0.100, whose code-style checker wrongly reports hundreds of errors in code that
  built clean on 9.0.101 (KI-021). Builds and tests above ran with `-p:EnforceCodeStyleInBuild=false` and a
  temporary `global.json` pin of 9.0.100 (not committed). Compiler and quality rules still ran: 0 warnings, 0 errors.

### Decisions made
- D-064 problem reports and dispute cases. D-065 local development database on this PC.

### Open issues / blockers
- KI-021: install a newer .NET 9 SDK (9.0.1xx band, 9.0.101 or later) on this PC.
- KI-022: dispute pieces waiting for later modules.

### Next 3 actions
1. Install a newer .NET 9 SDK, then confirm a clean `dotnet build` with code-style checks on.
2. Phase 4 exit check (fresh throwaway database from scripts 001–017 and EF, all tests, then delete).
3. Owner: reason labels (KI-016), fee amounts (OD-04b), ward list (KI-009), catalog content (KI-011).

---

## Session 2026-12-11 (32)
Phase / milestone: Phase 4 — step 4.6a cancellation
Status: Phase 4 IN PROGRESS; step 4.6a DONE, step 4.6b next

### Completed
- Step 4.6 split in two (D-063). Part 1 built: cancel preview (fee, reasons, why a fee applies) and cancel for the
  customer and the provider side; free until the worker sets off, then visit fee (inspection fee for inspection
  visits); fee-changed check; slot freed, codes ended, waiting prices withdrawn, request reopened for a quote booking
  still waiting for the provider; `cancel` added to `allowedActions`.
- No database change in this step.

### Tests performed
- `dotnet build` → 0 warnings, 0 errors.
- `dotnet test` with `WM_TEST_DB` → **330 passed, 0 failed, 0 skipped** (6 new: free cancel frees the slot, visit fee
  after travel with the fee-changed check and "other" needing a note, provider cancel with its own reasons and no fee,
  no cancel once work starts / stranger 404 / company member 403 / admin can, quote booking cancel reopens the
  request, inspection fee rule). 7 existing tests updated to expect the new `cancel` button.
- Dev database clean after tests: 0 bookings, 0 requests, 1 user.

### Decisions made
- D-063 step 4.6 split and the cancellation rules.

### Next
- Step 4.6b: problem reports into `Disputed` (support case tables), then the Phase 4 exit check.

---

## Session 2026-12-10 (31)
Phase / milestone: Phase 4 — step 4.5b prices on a booking
Status: Phase 4 IN PROGRESS; step 4.5b DONE

### Completed
- Step 4.5b (D-062): inspection visit step, prices after an inspection, on-site prices for "starting from" services,
  extra-work prices, new versions on a booking, customer approve / turn down (end the job or ask for a new price,
  3rd turned-down price ends it), provider taking a price back, the 24-hour new-price timer, the list of prices on a
  booking, extra-work flags from company members (shown in the company's "needs action" list), hand-in blocked while
  extra work waits.
- Migration 016 `BookingQuotes` + reviewed script `016_BookingQuotes.sql` (`bkg.ExtraWorkFlags`,
  `bkg.Bookings.NewPriceDueAt`, 3 system cancel reasons).
- Fixed: cancelling a job after acceptance now frees the worker's time slot; repeated quote actions on one booking
  no longer clash on their message key.

### Tests performed
- `dotnet build` → 0 warnings, 0 errors. `has-pending-model-changes` → no changes.
- Script 016 applied to `WorkerMarketplace_Dev` twice → both OK (`sqlcmd -I`); afterwards 56 tables, 16 migrations,
  5 system cancel reasons.
- `dotnet test` with `WM_TEST_DB` → **324 passed, 0 failed, 0 skipped** (7 new: inspection price changed and
  approved then work starts, extra work blocks hand-in until decided, turning down ends / asks again / 3rd ends,
  24-hour new-price timer, on-site price below starting price refused and withdraw cancels, withdrawing the
  inspection price, company member flag answered by the admin).
- Dev database clean after tests: 0 bookings, 0 flags, 0 quote versions, 1 user.

### Decisions made
- D-062 prices on a booking.

### Next
- Step 4.6: cancellation, status history, dispute entry points.

---

## Session 2026-12-09 (30)
Phase / milestone: Phase 4 — step 4.5a asking for quotes
Status: Phase 4 IN PROGRESS; step 4.5a DONE, step 4.5b next

### Completed
- Step 4.5 split in two (D-061). Part 1 built: customers ask for prices (up to 5 providers invited), providers
  answer once with a price, an inspection offer or a decline, prices change only by new versions, customers compare
  and choose one (booking request at the proposed time), accept / decline / timeout work for these bookings, the
  request reopens if the booking falls through, requests expire after 7 days.
- Migration 015 `QuoteRequests` + reviewed script `015_QuoteRequests.sql` (6 tables, 2 protection triggers).
- Company quoted / inspection jobs: accepted without a member, admin assigns later, reminders and the
  cancel-at-start timer cover them.
- Open requests now show in the provider inbox and the company "new" list.

### Tests performed
- `dotnet build` → 0 warnings, 0 errors. `has-pending-model-changes` → no changes.
- Script 015 applied to `WorkerMarketplace_Dev` twice → both OK (`sqlcmd -I`); afterwards 55 tables, 15 migrations,
  11 triggers.
- `dotnet test` with `WM_TEST_DB` → **317 passed, 0 failed, 0 skipped** (8 new: at most 5 eligible providers invited,
  server totals and unchangeable versions (incl. the trigger refusing a SQL change), choosing a quote, reopening after
  a decline, inspection offers, provider privacy and one answer, cancel and expiry, company quote with later
  assignment). The trigger-list test now skips database-computed columns.
- Dev database clean after tests: 0 bookings, 0 requests, 0 quote versions, 1 user.

### Decisions made
- D-061 step 4.5 split and the part 1 rules.

### Next
- Step 4.5b: prices on a booking with approve / reject / withdraw (D-060).

---

## Session 2026-12-09 (29)
Phase / milestone: Phase 4 — step 4.4 doing the job
Status: Phase 4 IN PROGRESS; step 4.4 DONE

### Completed
- Step 4.4 (D-059): start travel, the arrival code, start work, hand in work (photos and/or notes), finish with the
  completion code or the customer's in-app confirmation; the customer can see and renew codes.
- Migration 014 `BookingCodes` + reviewed script `014_BookingCodes.sql`.
- Company jobs: only the member (or admin) on the current assignment can do the work steps.
- Code checks have their own rate limit (30 per hour per user).

### Tests performed
- `dotnet build` → 0 warnings, 0 errors. `has-pending-model-changes` → no changes.
- Script 014 applied to `WorkerMarketplace_Dev` twice → both OK (`sqlcmd -I`); afterwards 49 tables, 14 migrations,
  the live-code filtered unique index present.
- `dotnet test` with `WM_TEST_DB` → **309 passed, 0 failed, 0 skipped** (6 new: whole job with both codes, 5 wrong
  codes lock + renew, expired code and wrong-purpose code, in-app confirmation, no skipped steps / wrong side,
  company assigned-member rules).
- Dev database clean after tests: 0 bookings, 0 codes, 1 user.

### Decisions made
- D-059 doing the job and booking codes.
- D-060 (owner, OD-06b): a rejected price → the customer chooses to end the job (fee due) or ask for a new
  price (24 h, at most 3 prices); provider cancellation penalties only by admin review, none automatic in the pilot.

### Open issues / blockers
- New KI-019 (payments, follow-up case, notifications, files list, inspection/quote jobs). KI-018 unchanged.
- OD-06b answered (D-060); Nepali reason labels still needed (KI-016).

---

## Session 2026-12-09 (28)
Phase / milestone: Phase 4 — step 4.3 assignment and clashes
Status: Phase 4 IN PROGRESS; step 4.3 DONE

### Completed
- Step 4.3 (D-058): `bkg.BookingAssignments`; company admins assign and reassign members; individual accepts record
  an assignment; booked times now count in search, bookable times and free times; the "assign by" reminder and the
  unassigned-at-start cancellation timer; members see their own jobs, job detail and timeline; the member's name
  (and phone, while the job is under way) shows to the customer and company.
- Migration 013 `BookingAssignments` + reviewed script `013_BookingAssignments.sql`.
- Availability code now lives in one place (`ProviderCalendar`); the old `BookingClashes` class is gone.

### Tests performed
- `dotnet build` → 0 warnings, 0 errors. `has-pending-model-changes` → no changes.
- Script 013 applied to `WorkerMarketplace_Dev` twice → both OK (`sqlcmd -I`); afterwards 48 tables, 13 migrations,
  the 3 filtered unique indexes present.
- `dotnet test` with `WM_TEST_DB` → **303 passed, 0 failed, 0 skipped** (7 new: assign + member views, refusal
  reasons, member clash, reassign, reminder + start-time cancel, search hides booked time, database double-booking
  guard).
- Dev database clean after tests: 0 bookings, 0 assignments, 0 outbox rows, 1 user.

### Decisions made
- D-058 assignments and double-booking guards.

### Open issues / blockers
- KI-015 and KI-017 updated (step 4.3 parts done). New KI-018 (company admin without own worker ID can't open job
  detail).
- OD-06b is needed before step 4.5; Nepali reason labels (KI-016).

---

## Session 2026-12-09 (27)
Phase / milestone: Phase 4 — step 4.2 fixed-price bookings
Status: Phase 4 IN PROGRESS; step 4.2 DONE

### Completed
- Step 4.2 (D-057): price preview, sending a booking request, accept / decline, the answer timer (background job),
  the customer's list / detail / timeline, the provider's job list and detail, the company job inbox.
- Migration 012 `BookingsAndOutbox` + reviewed script `012_BookingsAndOutbox.sql`.

### Tests performed
- `dotnet build` → 0 warnings, 0 errors. `has-pending-model-changes` → no changes.
- Script 012 applied to `WorkerMarketplace_Dev` twice → both OK (`sqlcmd -I`); afterwards 47 tables, 37 reasons,
  12 migrations, 9 triggers, 1 sequence. (A first version of 012 was applied, then rolled back with
  `dotnet ef database update CustomersAndReasonLists` and rebuilt because slot times must be `datetime2(3)` like every
  other time column; the rollback left 43 tables / 35 reasons, then the final script was applied twice.)
- `dotnet test` with `WM_TEST_DB` → **296 passed, 0 failed, 0 skipped** (19 new: 10 request/preview/list,
  9 accept/decline/timer/company/privacy).

### Decisions made
- D-057 fixed-price bookings, including the new `system-cancel` reason list.

### Open issues / blockers
- New KI-017 (booking pieces for step 4.3, payments, chat, notifications, events, list filters).
- OD-06b is needed before step 4.5; Nepali reason labels (KI-016).

---

## Session 2026-12-07 (26)
Phase / milestone: Phase 4 — step plan + step 4.1 customer account and booking groundwork
Status: Phase 4 IN PROGRESS; step 4.1 DONE

### Completed
- Phase 4 step plan (D-055).
- Step 4.1 (D-056): finishing a new account (`PUT /me/profile` + `POST /me/terms-acceptances` → Active), profile with
  photo, saved addresses (`/me/addresses`), reason lists; `GET /auth/me` shows the required terms versions.
- Migration 011 `CustomersAndReasonLists` + reviewed script `011_CustomersAndReasonLists.sql`.

### Tests performed
- `dotnet build` → 0 warnings, 0 errors. `has-pending-model-changes` → no changes.
- Script 011 applied to `WorkerMarketplace_Dev` twice → both OK; afterwards 43 tables, 35 reasons, 1 customer profile
  (the manual test user, filled by the migration).
- `dotnet test` with `WM_TEST_DB` → **277 passed, 0 failed, 0 skipped** (15 new: 7 account/profile/reasons,
  8 addresses). Dev database afterwards: 1 user, 0 addresses, 0 terms rows.

### Decisions made
- D-055 Phase 4 step plan; D-056 customer account, addresses and reason lists.

### Open issues / blockers
- New KI-016 (reason lists English only; 8 lists still empty). KI-010 item 2 done.
- OD-06b (quote rejected after an inspection; provider cancellation penalties) is needed before step 4.5.

### Next 3 actions
1. Step 4.2: fixed-price bookings — price preview, request, accept/reject, response timer, lists and detail.
2. Owner: answer OD-06b before step 4.5; Nepali reason labels (KI-016).
3. Owner: ward list (KI-009), catalog content (KI-011), legal texts (KI-013).

### Git state
- Branch: develop · pushed to origin after this session's commit

---

## Session 2026-12-02 (25)
Phase / milestone: Phase 3 — exit check on a clean database
Status: DONE (Phase 3)

### Completed
- Phase 3 exit check on a temporary database (owner approved creating and deleting it); Phase 3 marked DONE (D-054).

### Tests performed
- Created `WorkerMarketplace_ExitCheck` (collation SQL_Latin1_General_CP1_CI_AS, SIMPLE recovery, same as Dev).
- Path A — reviewed scripts `001`–`010` with `sqlcmd -b`, run twice: both runs OK and identical: 40 tables,
  42 checks, 57 foreign keys, 89 IX/UX indexes, 8 triggers, 6 roles, 25 permissions, 10 migrations — exactly the
  same counts as `WorkerMarketplace_Dev`.
- Path B — database dropped and recreated empty, then `dotnet dotnet-ef database update` → Done; same counts.
- `dotnet build` → 0 errors. `dotnet test` with `WM_TEST_DB` = the fresh database → **262 passed, 0 failed,
  0 skipped**; afterwards 0 users, 0 providers, 0 audit rows, 0 invitations.
- Temporary database dropped; only `WorkerMarketplace_Dev` remains among WorkerMarketplace databases.

### Decisions made
- D-054 Phase 3 complete.

### Open issues / blockers
- Unchanged: KI-009, KI-011, KI-012, KI-013, KI-014, KI-015.

### Next 3 actions
1. Owner reviews the Phase 3 result.
2. Phase 4: booking and quotation engine (on the owner's go-ahead).
3. Owner: ward list (KI-009), catalog content (KI-011), legal texts (KI-013).

### Git state
- Branch: develop · pushed to origin after this session's commit

---

## Session 2026-12-01 (24)
Phase / milestone: Phase 3 — step 3.6 provider search + Phase 3 exit check
Status: ALL PHASE 3 STEPS DONE; exit check passed on the dev database; clean-database rebuild waiting for approval

### Completed
- Provider search with filters and ordering, bookable times for a service, public provider profile, a provider's free
  times, the provider's own public preview, and the area picker (D-053). New code in `Application/Discovery`,
  `Application/Geography`, `API/Discovery`. No database change.
- "Can customers book this provider now" moved into `ProviderBookability` (shared); companies show
  `NoAssignableMembers`. One shared `LocalText.Pick` for English/Nepali text.

### Tests performed
- `dotnet build` → 0 warnings, 0 errors. `has-pending-model-changes` → no changes. `dotnet test` with `WM_TEST_DB` →
  **262 passed, 0 failed, 0 skipped** (17 new: 10 search, 7 public pages).
- Phase 3 exit criteria mapped to tests (ROADMAP): catalog editing (CatalogTests), unapproved providers refused
  (AccessRulesTests, ProviderSettingsTests, ProviderSearchTests), company isolation (CompanyTests), search lists only
  eligible providers (ProviderSearchTests). Dev database has migrations 001–010; afterwards 1 manual test user, 0
  providers, 0 invitations, 0 audit rows, 0 files, 0 wards. Git history scan for the database password: 0 hits.
- Not done: rebuilding a throwaway database from zero with scripts 001–010 (as in the Phase 2 exit check) — needs the
  owner's approval for the shared server.

### Decisions made
- D-053 provider search and public pages.

### Open issues / blockers
- New KI-015 (search pieces waiting for bookings, reviews, events). Unchanged: KI-009, KI-011, KI-012, KI-013, KI-014.

### Next 3 actions
1. With the owner's approval: rebuild a throwaway database from zero, run all tests on it, delete it; then sign off
   Phase 3.
2. Phase 4: booking and quotation engine (after sign-off).
3. Owner: ward list (KI-009), catalog content (KI-011), legal texts (KI-013).

---

## Session 2026-12-01 (23)
Phase / milestone: Phase 3 — step 3.5 companies
Status: IN PROGRESS (Phase 3)

### Completed
- Migration 010 `CompanyInvitations` applied to dev (`Database/Scripts/010_CompanyInvitations.sql`).
- Company details view and editing, team list with filters, invitations (invite, resend, cancel, link preview, accept by
  link or in-app banner), removing members, company isolation with audit of cross-company attempts (D-052).
- New code in `Application/Companies` (`CompanyProfileService`, `CompanyTeamService`, `CompanyInvitationService`,
  `InvitationAcceptanceService`) and `API/Companies` (3 controllers); per-IP limit on the public link preview.
- Removed duplicate helpers left by the earlier parallel tidy.

### Tests performed
- `dotnet build` → 0 warnings. `has-pending-model-changes` → no changes. `dotnet test` with `WM_TEST_DB` → **245 passed,
  0 failed, 0 skipped** (14 new company tests on SQL Server): details and audited edit, legal change → REVIEW_REQUIRED
  and nothing saved, stale ETag 412; members/customers 403; invite (201, 7-day expiry, token only in the SMS, listed
  with masked phone); same number → 409, resend cancels the old link; own number 422, individual worker → generic 409;
  link preview (company only while pending, other signed-in number 403 without company name, unknown 404, token not in
  logs); cancel once then 409, expired shown as Expired; accept (membership, role, draft ID check, second accept 409,
  listed as waiting for ID check); other number 403, individual worker 409, expired 409; in-app banner and accept,
  other person 404; removing a member (refresh 401, access refused, audit note, twice 409); self/owner 422, empty reason
  422; company B gets 404 for company A's member and invitation, both attempts audited.
- Dev database afterwards: 1 manual test user, 0 providers, 0 invitations, 0 members, 0 audit rows.

### Decisions made
- D-052 companies.

### Open issues / blockers
- New KI-014 (invitation link address, notifications, booking checks). Unchanged: KI-009, KI-011, KI-012, KI-013.

### Next 3 actions
1. Step 3.6: provider search, public provider preview, Phase 3 exit check.
2. Owner: ward list (KI-009) and catalog content (KI-011).
3. Owner: legal texts (KI-013).

---

## Session 2026-12-01 (22)
Phase / milestone: Phase 3 — code tidy before step 3.5 (owner request)
Status: IN PROGRESS (Phase 3)

### Completed
- Owner rule recorded (D-051): code, column names and structure must read like ordinary hand-written work.
- New `Documentation/02_Architecture/CODING_GUIDE.md` (layout, names, comments, tests).
- Code property names now equal the database column names (`JoinedAt`, not `JoinedAtUtc`); API names unchanged.
- Migration 009 `ClearerColumnNames` applied to dev: `StartTime`/`EndTime`, `OffDate`, `ConfirmedOver18`,
  `IdChangePendingReview`; terms append-only trigger rebuilt.
- Core and Infrastructure: one entity / enum / table setup per file, in feature folders.
- Providers: the split `partial` classes replaced by single-purpose services (`ProviderApplicationService`,
  `ApplicationStepsService`, `ApplicationSubmissionService`, `KycReviewQueueService`, `KycDetailService`,
  `KycDecisionService`, `ProviderBadgeService`, `ProviderProfileService`, `ProviderOfferingsService`,
  `ProviderScheduleService`) plus small helpers.
- Sign-in, catalog, files: clearer class names (`SessionService`, `StaffSignInService`, `FirstAdminSetup`,
  `CategoryAdminService`, `ServiceAdminService`, `PricingAdminService`, `CommissionAdminService`,
  `PublicCatalogService`, `FileLinkSigner`), one controller per file, namespaces follow folders.
- Document codes removed from code comments; long lines broken up; tests rewritten as clear steps (180 → 231 tests,
  754 → 772 checks; long tests split, no check removed).

### Tests performed
- `dotnet build` → 0 warnings, 0 errors. `has-pending-model-changes` → no changes. `dotnet test` with `WM_TEST_DB` →
  **231 passed, 0 failed, 0 skipped**. Dev database afterwards: 1 manual test user, 0 providers, 0 days off, 0 audit rows,
  0 files.

### Decisions made
- D-051 hand-written style; columns renamed (migration 009).

### Open issues / blockers
- Unchanged: KI-009 ward list, KI-011 catalog content, KI-012 storage/scanner, KI-013 legal texts.

### Next 3 actions
1. Step 3.5: companies — members, invitations, company isolation.
2. Step 3.6: provider search, public provider preview, Phase 3 exit check.
3. Owner: ward list (KI-009) and catalog content (KI-011).

---

## Session 2026-12-01 (21)
Phase / milestone: Phase 3 — step 3.4 provider settings after approval
Status: IN PROGRESS (Phase 3)

### Completed
- Migrations 007 `DaysOff` and 008 `DaysOffUniqueForAll` applied to dev (`Database/Scripts/007_…`, `008_…`).
- `GET/PUT /provider/profile`, `GET/PUT /provider/services`, `PUT /provider/rates`, `GET/PUT /provider/areas`,
  `GET/PUT /provider/availability`, `GET/POST /provider/days-off`, `DELETE /provider/days-off/{id}`,
  `GET/PUT /provider/duty-status` (D-050). Weekly-hours checks shared with sign-up (`WeeklyHours`).
- Admin price-range preview and change now count and mark real provider rates.
- Fixed during testing: the days-off unique index was created with an automatic filter that let individuals add the
  same date twice (migration 008).

### Tests performed
- `dotnet build` → 0 warnings. `has-pending-model-changes` → no changes. `dotnet test` with `WM_TEST_DB` → **180 passed,
  0 failed** (9 new settings tests on SQL Server): profile reasons and duty (stale ETag 412); applicants get
  PROVIDER_NOT_APPROVED, customers 403; bio too long 422, unknown field 400, photo removal; services need rates inside the
  range, removed service kept hidden; admin narrowing a range (PREVIEW_OUTDATED, rate OutOfRange, worker fixes it);
  areas (disabled ward refused, held ward kept, empty list 422); weekly hours (overlap refused, empty week allowed, 412 on
  stale edit, NoHours reason); days off (30-day limit, past date, company scope 403 for individuals, remove/hide, re-add
  re-uses the row); company member own hours/days off/duty, company closed days for the admin only.
- Dev database afterwards: 0 providers, 0 provider services, 0 days off; 1 manual test user.

### Decisions made
- D-050 provider settings.

### Open issues / blockers
- Unchanged: KI-009 ward list (real use of areas), KI-011 catalog content, KI-012 storage/scanner, KI-013 legal texts.

### Next 3 actions
1. Step 3.5: companies — members, invitations, company isolation.
2. Step 3.6: provider search, public provider preview, Phase 3 exit check.
3. Owner: ward list (KI-009) and catalog content (KI-011).

---

## Session 2026-12-01 (20)
Phase / milestone: Phase 3 — step 3.3b verification review
Status: IN PROGRESS (Phase 3)

### Completed
- `GET /admin/kyc-applications`, `POST …/search`, `GET …/{id}`, `POST …/{id}/start-review|checks|approve|reject|request-changes`,
  `POST /admin/providers/{id}/badges`, `POST /admin/providers/{id}/badges/{badgeId}/revoke` (D-049). No database change.
- Approval effects and real provider access checks (`ProviderAccess`).
- Fixed during testing: the queue query used a result shape the database layer couldn't filter on.

### Tests performed
- `dotnet build` → 0 warnings. `has-pending-model-changes` → no changes. `dotnet test` with `WM_TEST_DB` → **171 passed,
  0 failed** (10 new review tests on SQL Server): queue fields + masked phone + no DOB, search by phone last 4 and name,
  1-char search 422, unknown status 422, DATE_RANGE_INVALID, catalog staff 403; detail (applicant, documents, services,
  areas, allowed actions) audited, unknown 404; checks before review 409, one of two reviewers wins (409 with status),
  unknown check 422; approval (stale ETag 412, Approved + IdVerified, documents Accepted, provider-only rule now lets the
  worker in, second approve 409); missing selfie → KYC_DOCUMENTS_MISSING, under 18 → APPLICANT_UNDER_18; reject (short
  reason 422, 30-day wait, applicant sees the note, no reviewer named); request changes visible to the applicant;
  company approval → BusinessVerified, admin assignable only after own ID check (queue marks it); ID change pauses access
  until approved, then new name and "Hari M."; skill checks (not approved 409, only SkillChecked, NotPassed recorded,
  duplicate 409, check rows kept), revocation (reason, twice 409, other provider 404).
- Dev database afterwards: 0 providers, 0 applications, 0 badges, 0 audit rows, 0 files.

### Decisions made
- D-049 verification review.

### Open issues / blockers
- Unchanged: KI-009 ward list (step 3.4), KI-011 catalog content, KI-012 storage/scanner, KI-013 legal texts.

### Next 3 actions
1. Step 3.4: provider settings after approval (profile, services, rates, areas, hours, days off, duty status).
2. Step 3.5: companies — members, invitations, company isolation.
3. Step 3.6: provider search + Phase 3 exit check.

### Git state
- Branch: develop · pushed to origin after this session's commit

---

## Session 2026-12-01 (19)
Phase / milestone: Phase 3 — owner check before 3.3b: hide-instead-of-delete and Nepal time
Status: IN PROGRESS (Phase 3)

### Completed
- Owner question 1 (keep data, hide with a flag): confirmed the existing per-table flags; owner chose to keep them
  (no uniform DEL_FLG). Found and fixed 3 places that still deleted rows (provider service areas, weekly hours, replaced
  KYC document links) — now hidden with `IsActive = 0`.
- Owner question 2 (created/updated in Nepal time): owner chose to store Nepal time (D-048). All stored date-times are
  Nepal time, column names without `Utc`, Nepal-time defaults; code and API stay UTC (automatic conversion).
- Migration 006 + reviewed script `Database/Scripts/006_NepalTimeAndKeepHistory.sql`, applied to dev (one transaction).
- Database design documents updated to v1.2.

### Tests performed
- Before/after on dev: the existing user's created time 2026-12-01 04:44:20 (UTC) → 10:29:20 (Nepal); permission seed
  00:00 → 05:45; default is `dateadd(minute,(345),sysutcdatetime())`; 8 triggers; 6 migrations; only SQL Server's
  history-period columns still end in `Utc`; renames carried into history tables.
- `has-pending-model-changes` → no changes. `dotnet test` with `WM_TEST_DB` → **161 passed, 0 failed** (5 new: Nepal
  time stored 12:15 for 06:30 UTC and read back as UTC, queries compare correctly, no `Utc` column names, +5:45 across
  midnight/new year, removed areas / replaced hours / replaced documents kept hidden and re-shown when re-added).
- Dev database afterwards: 0 providers, 0 files, 6 categories, 1 user (earlier manual test customer).

### Decisions made
- D-048 Nepal time in the database; hide instead of delete everywhere.

### Open issues / blockers
- Unchanged: KI-009 ward list, KI-011 catalog content, KI-012 storage/scanner, KI-013 legal texts.

### Next 3 actions
1. Step 3.3b: admin review queue, decisions, approval effects, real provider access checks.
2. Step 3.4: provider settings after approval (needs ward list KI-009).
3. Owner: ward list, catalog content, legal texts.

### Git state
- Branch: develop · pushed to origin after this session's commit

---

## Session 2026-12-01 (18)
Phase / milestone: Phase 3 — step 3.3a provider sign-up (applicant side)
Status: IN PROGRESS (Phase 3)

### Completed
- Migration 005 `Providers` + reviewed script `Database/Scripts/005_Providers.sql`, applied to dev (12 `prv` tables incl. history).
- Endpoints (D-047): `POST /provider-applications`, `GET /provider-applications/me`, `GET /provider-applications/{id}`,
  `PUT …/personal|documents|services|rates|areas|availability|company|company-documents`, `POST …/submit`.
- Rules: one identity (individual vs company member), 30-day wait after rejection, 18+, emergency contact ≠ own phone,
  public name "First L.", own uploads only, active services only, rates inside the admin range, enabled wards only,
  30-minute hours without overlaps, unique company registration/PAN, ETags on every step, re-review drafts, resubmission
  rounds, provider agreement version recorded.
- Fixed during testing: the rates step showed "complete" before any service was chosen.

### Tests performed
- Script 005 applied with `sqlcmd -b`; 5 migrations, 8 triggers in dev.
- `dotnet build` → 0 warnings. `dotnet test` with `WM_TEST_DB` → **156 passed, 0 failed** (9 new sign-up tests on SQL Server):
  start + role + draft provider, already open; identity conflicts (company→individual, member/ID change without basis),
  missing type 422; reapply after rejection (too soon with date → later with previous round); same key → one application;
  full individual journey with every error case (incomplete submit, under 18, own phone, stale/missing ETag, wrong upload,
  unknown district, no consent, inactive service, out-of-range rate with allowed range, quotation-only rate, disabled ward,
  30-minute step, end before start, overlap, wrong agreement version, submit, locked afterwards, experience and agreement
  stored, document number never logged); other people's applications 404, staff 403; company details/documents with PAN
  format, duplicate PAN 409 without naming the other company, admin membership and role; ID change keeps the verified
  name until approval; changes requested → re-upload → new linked round with history.
- Dev database afterwards: 0 providers, 0 applications, 0 documents, 0 files, 0 wards; temporary test folders removed.

### Decisions made
- D-047 provider sign-up and the 3.3 split.

### Open issues / blockers
- KI-013 (new) legal texts/versions. KI-009 ward list (real sign-ups need it for areas). KI-011 catalog content. KI-012 storage/scanner.

### Next 3 actions
1. Step 3.3b: admin review queue (list, detail with document links, start review, checks, approve / reject / request
   changes), approval effects (provider Approved, badges, ID verified, re-review drafts applied), real `IProviderAccess`.
2. Step 3.4: provider settings after approval (services, rates, areas, hours, days off).
3. Owner: ward list (KI-009), catalog content (KI-011), legal texts (KI-013).

### Git state
- Branch: develop · pushed to origin after this session's commit

---

## Session 2026-12-01 (17)
Phase / milestone: Phase 3 — step 3.2 files and secure uploads
Status: IN PROGRESS (Phase 3)

### Completed
- `POST /api/v1/uploads`, `GET /files/{id}/view-link`, `GET /files/content/{token}` (D-046).
- Content-based type checks, size limits, EXIF/XMP/IPTC removal for JPEG/PNG/WebP, scanning (dev EICAR stand-in),
  private local storage, signed links (5 min / 24 h public), access rules, audited identity-document links.
- Idempotency store for all "Idempotency: required" endpoints (migration 004, script `004_IdempotencyRecords.sql`, applied).
- Category icons attach through uploads and appear in the public catalog.
- Fixed during testing: a retried upload was refused as "different request" (random multipart separator) — uploads now
  compare form fields and file contents.

### Tests performed
- Script 004 applied with `sqlcmd -b`; 4 migrations in dev.
- `dotnet build` → 0 warnings. `dotnet test` with `WM_TEST_DB` → **147 passed, 0 failed** (5 metadata/type unit tests +
  9 end-to-end file tests): stored and served without GPS data (also on disk), private no-store link ~5 min, link token
  not in logs; 9 MB → 413; PDF as photo → 415, PDF as identity document → 201; renamed program → 415; unknown purpose →
  422; PNG/WebP accepted; customer icon upload → 403, anonymous → 401; retried upload → same uploadId and one stored
  file, different body → IDEMPOTENCY_KEY_REUSED, other user same key OK; admin create retried → one category; EICAR →
  Rejected, not stored, attach → FILE_REJECTED, link → 404; identity document visible to owner and kyc.review only,
  both audited; forged and expired links → 404; category icon in public catalog with 24 h cacheable link.
- API started with the new `Files:LinkSigningKey` user-secret: `/health/ready` Healthy, public catalog `{"items":[]}`,
  upload without sign-in 401, no error lines in the log.
- Dev database afterwards: 0 files, 0 idempotency records, 6 categories, 0 audit rows; temporary test folders removed.

### Decisions made
- D-046 files and uploads.

### Open issues / blockers
- KI-012 (new) storage provider, real virus scanner, clean-up jobs. KI-011 catalog content. KI-009 ward list (step 3.4).

### Next 3 actions
1. Step 3.3: provider sign-up (KYC applications for individual workers and companies, documents) + admin review queue.
2. Step 3.4: provider services, rates, service areas, availability (needs ward list KI-009).
3. Owner: catalog content (KI-011), ward list (KI-009).

### Git state
- Branch: develop · pushed to origin after this session's commit

---

## Session 2026-12-01 (16)
Phase / milestone: Phase 3 — step 3.1 catalog and pricing
Status: IN PROGRESS (Phase 3)

### Completed
- Phase 3 step plan (D-045). Migration 003 `Catalog` + reviewed script `Database/Scripts/003_Catalog.sql`, applied to dev.
- Public endpoints: `GET /catalog/categories`, `GET /catalog/categories/{id}/services`, `GET /catalog/services/{id}`,
  `GET /catalog/search` (English/Nepali, active items only).
- Admin endpoints (`Staff:catalog.manage`): categories list/create/edit/reorder/activate/deactivate; services
  list/detail/create/edit/reorder/activate/deactivate. (`Staff:pricing.manage`): pricing rules list/preview/update;
  commission current/change/history. All with ETag/If-Match, Idempotency-Key, reason text and audit entries.

### Tests performed
- Script 003 applied with `sqlcmd -b`; 6 categories present, all inactive; migrations table shows 3.
- `dotnet build` → 0 warnings. `dotnet test` with `WM_TEST_DB` → **133 passed, 0 failed** (11 new catalog tests on SQL
  Server): created inactive + warning, duplicate 409, short name 422, missing key 428; permission checks (403/401);
  If-Match missing 428 / stale 412 / ok with new ETag, history row and audit entry; activation needs Nepali name
  (ACTIVATION_BLOCKED) and reason, ALREADY_IN_STATE, can't clear Nepali name while active; reorder validation and public
  order; service rules (PerHour needs hours, price fields refused on edit → 400, PRICE_RANGE_REQUIRED, CATEGORY_INACTIVE,
  Nepali public view); quotation service activates without range; pricing permission, min>max 422, PREVIEW_OUTDATED;
  commission first rule needs If-None-Match, new row + previous %, stale 412, non-overlapping history, hidden without
  pricing.manage; public catalog active-only, bookingMode filter, 404/422, inactive detail; search English + Devanagari.
- Dev database afterwards: 6 categories (inactive), 0 services, 0 commission rules, 0 audit rows.
- Note: inside one transaction SQL Server hides zero-length history periods from FOR SYSTEM_TIME queries; the test reads
  the history table directly.

### Decisions made
- D-045 Phase 3 plan and catalog build.

### Open issues / blockers
- KI-011 (new) catalog content from the owner; KI-009 ward list (needed for step 3.4); OD-04b fee amounts.

### Next 3 actions
1. Step 3.2: files and secure uploads (private storage, upload + view-link endpoints, type/size checks, EXIF removal).
2. Step 3.3: provider sign-up (KYC applications, documents) and the admin review queue.
3. Owner: catalog content (KI-011) and ward list (KI-009).

### Git state
- Branch: develop · pushed to origin after this session's commit

---

## Session 2026-12-01 (15)
Phase / milestone: Phase 2 — exit check
Status: DONE (Phase 2)

### Completed
- Phase 2 exit check on a temporary database (owner approved creating and deleting it); Phase 2 marked DONE (D-044).

### Tests performed
- `dotnet ef migrations has-pending-model-changes` → "No changes have been made to the model since the last migration."
- Created `WorkerMarketplace_ExitCheck` (same collation SQL_Latin1_General_CP1_CI_AS and SIMPLE recovery as Dev).
- Path A — reviewed scripts `001_IdentityAndLocations.sql` + `002_AuditLog.sql` with `sqlcmd -b`, run twice: both runs
  OK and identical: 19 tables, 14 checks, 20 foreign keys, 35 IX/UX indexes, 5 triggers, 6 roles, 25 permissions,
  2 migrations — exactly the same counts as `WorkerMarketplace_Dev`.
- Path B — database dropped and recreated empty, then `dotnet dotnet-ef database update` → Done; same counts.
- `dotnet test` with `WM_TEST_DB` = the fresh database → **122 passed, 0 failed**; afterwards 0 users, 0 codes, 0 audit rows.
- Temporary database dropped; only `WorkerMarketplace_Dev` remains among WorkerMarketplace databases.
- Secrets: all 15 commits scanned — DB password 0, GitHub password 0, signing key 0, OTP hash key 0; no secret-type files
  tracked; the committed connection string is empty.

### Decisions made
- D-044 Phase 2 complete.

### Open issues / blockers
- Carried forward: real first admin (KI-010 7), idempotency storage (KI-010 9), provider access facts (KI-010 8),
  SMS gateway OD-15, ward list KI-009, shared server KI-006, .NET 9 support window KI-001.

### Next 3 actions
1. Owner reviews the Phase 2 result; optionally creates the real first admin (`create-first-admin`).
2. Owner supplies or approves the official Kathmandu Valley ward list (KI-009) — needed early in Phase 3.
3. Phase 3: catalog and pricing, worker/company onboarding, KYC documents (on owner go-ahead).

### Git state
- Branch: develop · pushed to origin after this session's commit

---

## Session 2026-12-01 (14)
Phase / milestone: Phase 2 — access rules, role switching, sessions
Status: IN PROGRESS (Phase 2) — only the clean-database exit check remains

### Completed
- Access policies (D-043): Customer, Provider, ProviderApplicant, ProviderWorker, CompanyAdmin, CompanyMember,
  Staff:<permission>, Support; sign-in required by default for every controller action.
- Account status: Suspended blocked everywhere except `/auth/me` and logout; Restricted blocked on marked actions.
- Decisions use current roles/permissions/status (60-second cache with immediate "forget" on change).
- `PUT /auth/me/active-role`, `GET /auth/sessions`, `POST /auth/sessions/{id}/revoke` (Idempotency-Key required).
- Fixed during testing: the default sign-in rule also caught unknown addresses (gave 401 instead of 404); now applied
  only to our own actions.

### Tests performed
- `dotnet build` → 0 warnings. `dotnet test` with `WM_TEST_DB` → **122 passed, 0 failed** (12 new access tests on SQL
  Server): sign-in needed even without a named policy; customer vs provider/staff endpoints; unapproved worker →
  PROVIDER_NOT_APPROVED; member without membership refused; revoked role, new status and removed staff permission apply
  on the next request; suspended account only reaches `/auth/me` and logout; restricted account blocked from creating
  bookings; role switch on the website (new token, old refresh token rotated); switch refusals (customer app, role not
  held, no membership, staff role, missing role → 422); sessions list (own only, current marked), revoke another device
  (its refresh fails, mine works, again = harmless, stranger's → 404, missing key → 428).
- Dev database afterwards: only the earlier manual test customer (1 user, 2 sessions); 0 audit entries.

### Decisions made
- D-043 how access rules are built.

### Open issues / blockers
- KI-010 items 8–9 (provider checks deny until provider module; idempotency store later). Real first admin (KI-010 7).

### Next 3 actions
1. Clean-database test: create a throwaway database, apply all migrations from zero, run the database tests → Phase 2 exit.
2. Phase 2 exit review against ROADMAP criteria; owner sign-off.
3. Phase 3 (catalog, worker and company onboarding) — needs the verified ward list (KI-009).

### Git state
- Branch: develop · pushed to origin after this session's commit

---

## Session 2026-12-01 (13)
Phase / milestone: Phase 2 — staff sign-in
Status: IN PROGRESS (Phase 2)

### Completed
- Endpoints: `POST /auth/staff/login`, staff step 2 in `POST /auth/verify-otp` (`StaffLogin` + `AdminWeb`), staff
  resend in `POST /auth/send-otp`, `GET /auth/staff/password-links/{token}`, `POST /auth/staff/password` (D-042).
- Lockout (5 wrong → 15 min), one generic failure answer, 12-hour staff sessions, permissions in tokens and `/auth/me`.
- Audit log table `ops.AuditLogs` (migration 002, script `Database/Scripts/002_AuditLog.sql`, applied to dev).
- One-time `create-first-admin` command (System account signs the first grants).
- Fixed during testing: secret link tokens reached logs through ASP.NET's automatic request-path property (now hidden
  everywhere); session end time precision; database test classes blocking each other (now run one at a time).

### Tests performed
- Script 002 applied with `sqlcmd -b`; migrations table shows both migrations; changing an audit row and bad JSON are BLOCKED.
- `dotnet build` → 0 warnings. `dotnet test` with `WM_TEST_DB` → **110 passed, 0 failed** (11 new staff end-to-end
  tests + 12 new unit tests): password + code sign-in with permissions; identical answer for 5 kinds of failure and
  no SMS sent; lockout + Retry-After + unlock after 15 min; StaffLogin refused outside AdminWeb; wrong code counted and
  audited; resend with challenge, forged challenge 404; session ends at 12 h despite refresh; link sets password once,
  unlocks, ends sessions, old password fails; short password → PASSWORD_POLICY; replaced and expired links 404;
  first-admin setup works once with 25 permissions; password/token never in logs or audit.
- Dev database afterwards: 1 user (earlier manual test customer), 0 staff, 0 audit entries, 0 links.
- `create-first-admin` without details prints its usage and creates nothing.

### Decisions made
- D-042 how staff sign-in is built.

### Open issues / blockers
- KI-010 items 6–7: links can't be emailed yet; real first admin needs the owner's details.

### Next 3 actions
1. Active-role switching (`PUT /auth/me/active-role`), session list/revoke.
2. Policies (Customer, Provider, CompanyAdmin, CompanyMember, Staff:<permission>, Support) + account-status checks
   (Restricted/Suspended) on every request.
3. Clean-database test (throwaway DB, all migrations from zero) → Phase 2 exit check.

### Git state
- Branch: develop · pushed to origin after this session's commit

---

## Session 2026-12-01 (12)
Phase / milestone: Phase 2 — phone sign-in (OTP login)
Status: IN PROGRESS (Phase 2)

### Completed
- Endpoints (API_AUTH_CATALOG_PROVIDERS §1): `POST /api/v1/auth/send-otp`, `POST /auth/verify-otp`, `POST /auth/refresh`,
  `POST /auth/logout`, `GET /auth/me` (D-041).
- Codes: 6 digits, HMAC-hashed and bound to phone + purpose, 5-minute expiry, 5 attempts, single use, new code cancels
  the old one, limits per phone/IP/device with `Retry-After`.
- Sign-in creates new customers (PendingProfile, Customer role, marketing off), opens a session, issues a 15-minute
  access token and a rotating refresh token; reuse of an old refresh token ends the session; web apps get a secure cookie.
- Development SMS file sender; `Auth:SigningKey` and `Otp:HashKey` stored in this PC's user-secrets (not in Git).
- Fixed during testing: test helper cleanup; business errors were logged as crashes with stack traces.

### Tests performed
- `dotnet build` → 0 warnings. `dotnet test` without database → 67 passed, 22 skipped.
- With `WM_TEST_DB` (dev database) → **89 passed, 0 failed**: 20 end-to-end sign-in tests over HTTP on SQL Server 2016
  (identical answer for new/existing numbers, PHONE_INVALID, 60-second and hourly limits with Retry-After, old code stops
  working, new customer created, provider app starts in provider role, attempts countdown → locked, expiry, single use,
  other phone's code, AdminWeb refused, closed account refused, code never in responses/logs, web cookie flags,
  rotation + reuse ends session, expired/unknown tokens, logout one device only, `/auth/me` own data, TOKEN_EXPIRED).
  Afterwards: 0 users, 0 codes, 0 sessions, 0 tokens left (each test is one rolled-back transaction).
- Manual run on the real API + dev database: send-otp 202 → code in dev SMS file → verify 200 (new customer) →
  `/auth/me` 200 → refresh 200 → reuse 401 with "session ended" warning; code found 0 times in the API log.
  This left one test customer (+9779800000001) in the dev database.

### Decisions made
- D-041 how phone sign-in is built.

### Open issues / blockers
- KI-010 (new) sign-in pieces waiting for other modules. KI-009 ward list. KI-006 shared server.

### Next 3 actions
1. Staff sign-in (work email + password + OTP), staff password links.
2. Active-role switching, session list/revoke, policies (Customer, Provider, Staff:<permission>…) and account-status checks.
3. Clean-database test (drop/recreate a throwaway database, apply all migrations) → Phase 2 exit check.

### Git state
- Branch: develop · pushed to origin after this session's commit

---

## Session 2026-12-01 (11)
Phase / milestone: Phase 2 — first database tables (migration spike, DATABASE_SCHEMA §8 step 1)
Status: IN PROGRESS (Phase 2)

### Completed
- Entities and table mappings for schema `idn` (12 tables) and `geo` (4 tables + ward history), exactly per SCHEMA_TABLES §1–§2.
- Conventions in code: UTC `datetime2(3)` times, varchar status columns with CHECK lists, `UX_`/`IX_`/`CK_` names,
  no cascade deletes, standard Created*/Updated* columns filled automatically, rowversion on Users.
- Append-only triggers on StaffPermissions, OtpRequests, RefreshTokens, TermsAcceptances; Wards is a temporal table.
- Seeded 6 roles and 25 staff permissions. Location rows not seeded (needs a verified list — KI-009).
- Repo-local `dotnet-ef` 9.0.15; migration `IdentityAndLocations`; reviewed script `Database/Scripts/001_IdentityAndLocations.sql`
  applied to `WorkerMarketplace_Dev` (D-040).
- Fixed during review: one of the two phone-number unique indexes was missing; trigger SQL made valid inside the
  reviewed script; API tests could reach the real database through the stored secret — now they can't.

### Tests performed
- Script applied with `sqlcmd -b`: 17 tables (incl. history) + migrations table, 12 CHECKs, 20 FKs (0 cascading),
  6 roles, 25 permissions, migration row `20261201035120_IdentityAndLocations / 9.0.15`.
- 13 rule checks in rolled-back transactions on the dev server: allowed OTP attempt count ALLOWED; changing an OTP hash,
  deleting an OTP, changing/deleting a terms record, duplicate customer phone, staff without email, customer with
  password, unknown status, unknown language, deleting a user with records, self-granted permission — all BLOCKED;
  staff + customer sharing a phone ALLOWED. 0 rows left afterwards.
- `dotnet build` → 0 warnings. `dotnet test` → 43 passed, 2 skipped (no database). With `WM_TEST_DB` set to the dev
  database the 2 database tests also pass (EF save/update through triggers, UTC read-back); 0 rows left.

### Decisions made
- D-040 how database changes are made.

### Open issues / blockers
- KI-009 (new): verified ward list needed before the next phase. KI-008 handled. KI-006 still open.

### Next 3 actions
1. Identity: OTP sending abstraction (fake SMS in development), send/verify OTP endpoints, user creation.
2. Tokens: JWT access tokens + rotated refresh tokens with session families; active-role switching.
3. Policies + account-status checks; clean-database test (drop/recreate a throwaway DB, apply all migrations) for the Phase 2 exit.

### Git state
- Branch: develop · pushed to origin after this session's commit

---

## Session 2026-12-01 (10)
Phase / milestone: Phase 2 — backend foundation (M04), step 1
Status: IN PROGRESS (Phase 2)

### Completed
- Backend solution `Backend/WorkerMarketplace.sln` on .NET 9: Core, Application, Infrastructure, API + Tests (D-039).
- Shared API behaviour from API_CONTRACT §1/§4/§5: Problem Details errors with `code` + `traceId`, generic 500 with
  no internal details, empty 404/405 turned into Problem Details, unknown JSON fields rejected (400 BAD_REQUEST),
  enums as strings, `/api/v1` URL versioning, `X-Correlation-Id` on every response and log line, security headers,
  no `Server` header, HSTS + HTTPS redirect outside Development.
- Serilog request logging (method, path, status, time only — no query strings or bodies).
- Health checks: `/health/live`, `/health/ready` (database). Swagger UI in Development only.
- EF Core 9.0.15 `AppDbContext` with SQL Server compatibility level 130 and retry on transient errors (no tables yet).
- Dev connection string stored in `dotnet user-secrets` on this PC only (not in Git).

### Tests performed
- `dotnet build` (Backend/) → Build succeeded, 0 warnings, 0 errors (warnings are errors).
- `dotnet test` → Passed 35, Failed 0 (error mapping unit tests + 14 in-memory API tests: health, 404, 500 without
  leaks, business error codes, not-yours = 404, unknown/malformed JSON, version, correlation ID, security headers, Swagger).
- Ran the API against the real dev database: `GET /health/ready` → 200 `{"status":"Healthy","checks":{"database":"Healthy"}}`;
  `GET /api/v1/nothing` → 404 `application/problem+json` with `code` NOT_FOUND and `traceId`; `/swagger/v1/swagger.json` → 200.
- Secret scan before commit: no password text in the repository.

### Decisions made
- D-039 backend layout and libraries.

### Open issues / blockers
- KI-008 (new): global `dotnet-ef` is v10 → use a repo-local v9 tool. KI-002 resolved for development. KI-006 still open.

### Next 3 actions
1. Migration spike: repo-local `dotnet-ef` 9, first migration with the `idn` + `geo` tables, apply to `WorkerMarketplace_Dev`
   (export the SQL script to `Database/Scripts/` first).
2. Identity: users, roles, permissions seed, OTP provider abstraction, login, refresh-token rotation.
3. Policies + account-status checks; then the clean-database test for the Phase 2 exit.

### Git state
- Branch: develop · pushed to origin after this session's commit

---

## Session 2026-12-01 (9)
Phase / milestone: Phase 1 — M01 sign-off, M03 approval
Status: DONE (Phase 1)

### Completed
- API design approved as v1.0 (D-037); roadmap version numbers corrected (requirements v1.3, database v1.1, 77 tables).
- Owner signed off the 88 screen specs, design system and 13-screen visual design (D-038).
- Phase 1 marked DONE in ROADMAP: every work item and exit criterion ticked.

### Tests performed
- Phase 1 exit criteria checked one by one in ROADMAP: SRS v1.3 approved; 88 screen specs with acceptance criteria
  approved; booking/quote/payment/dispute rules approved; MVP scope frozen (D-027).
- Earlier checks still hold: all 231 screen endpoints covered by the API files; every API table exists in the schema.

### Decisions made
- D-037 API design approved; D-038 screens and design approved, Phase 1 complete.

### Open issues / blockers
- KI-006 shared UAT database server and login (ask the DBA for a project-only login before Phase 2 migrations).
- KI-001 .NET 9 support window. Follow-ups F-01…F-11, G-01…G-11, OD items are scheduled for later phases.

### Next 3 actions
1. Phase 2 (on owner go-ahead): create the .NET 9 solution (API, Application, Core, Infrastructure, Tests).
2. Small spike: EF Core 9 migration against SQL Server 2016 (`WorkerMarketplace_Dev`), then the first schema migrations.
3. Identity: users, roles, OTP login, refresh tokens, policies.

### Git state
- Branch: develop · pushed to origin after this session's commit

---

## Session 2026-11-30 (8)
Phase / milestone: Phase 1 — M02 approved; M03 API contracts
Status: IN REVIEW (M03)

### Completed
- Database design approved (D-034); company booking limit added as FR-COM-019 (SRS v1.2).
- API contracts: `05_API/API_CONTRACT.md` (rules for every endpoint) and three detail files —
  `API_AUTH_CATALOG_PROVIDERS.md` (72), `API_BOOKINGS_COMMUNICATION.md` (62 + 1 pointer, 20 SignalR events),
  `API_PAYMENTS_ADMIN_SUPPORT.md` (140) = 274 endpoints, each with request/response examples, errors and tests.
- 70 questions from the API work merged into `API_OPEN_QUESTIONS.md`: 19 technical fixes + 41 business answers
  (owner chose Q-07, Q-23/24, Q-25 explicitly and accepted the rest — D-035) + follow-ups G-01…G-13
  (G-12, G-13 confirmed — D-036).
- Applied: SRS v1.3 (§16, 43 new rules), database design v1.1 (77 tables; PublicIds on 16 tables; staff password
  links; new columns, statuses, settings, receipt numbers), API files v0.2.

### Tests performed
- Every endpoint is defined once (the payment-method entry in the bookings file is a deliberate pointer).
- All 231 endpoints referenced by the 88 screen specs are covered (same name or recorded rename): 0 unresolved.
- Every table referenced by the API files exists in the schema.
- Note: the work was interrupted once by a usage limit; the agents resumed and finished their files.

### Decisions made
- D-034 database approved; D-035 API answers; D-036 two money follow-ups.

### Open issues / blockers
- M03 owner approval. Follow-ups G-01…G-11 are scheduled to later phases. KI-006 database login, KI-001 .NET 9.

### Next 3 actions
1. Owner approves the API contracts → M03 DONE.
2. Phase 1 sign-off (screens/design review) → Phase 1 DONE.
3. Phase 2: backend foundation (solution, EF Core migrations on WorkerMarketplace_Dev, identity).

### Git state
- Branch: develop · pushed to origin after this session's commit

---

## Session 2026-11-30 (7)
Phase / milestone: Phase 1 — M02 Database ERD and detailed schema
Status: IN REVIEW

### Completed
- `04_Database/DATABASE_SCHEMA.md` v0.1: conventions, big-picture diagram, 6 ERD diagrams (Mermaid), how each key
  business rule is protected, volume assumptions, design choices DB-01…DB-10, risks DR-01…DR-08, EF Core 9
  migration plan for SQL Server 2016, approval checklist, baseline entity mapping.
- `04_Database/SCHEMA_TABLES.md` v0.1: 76 tables in 11 SQL schemas (idn, geo, cus, cat, prv, bkg, pay, com, trs,
  fil, ops) with columns, types, nullability, keys, CHECK/UNIQUE constraints, indexes and requirement references.

### Tests performed
- Script check: every FK target is a defined table (0 missing); 76 table headings = stated total.
- All 7 Mermaid diagrams parsed and rendered with Mermaid 10.9.1 in headless Edge: 7/7 OK.

### Decisions made
- None approved yet. Proposals DB-01…DB-10 and DR-01 (company capacity, KI-007) await the owner.

### Open issues / blockers
- KI-007 company capacity rule. KI-006 shared SQL Server / sysadmin login. KI-001 .NET 9 support.

### Next 3 actions
1. Owner reviews and approves the schema (DATABASE_SCHEMA §9).
2. M03: API contracts (`05_API/API_CONTRACT.md`) aligned with the approved schema, incl. F-11 naming pass.
3. Owner review of screens/design; then Phase 1 sign-off.

### Git state
- Branch: develop · see `git log -1` · pushed to origin

---

## Session 2026-11-30 (6)
Phase / milestone: Phase 1 — housekeeping (version control)
Status: IN PROGRESS

### Completed
- .NET 9 pinned via `global.json` (D-031); Phase 0 marked DONE.
- Offline design export: `03_UX_Design/visual_design/static/` (gallery, 13 pages, 13 PNGs) + `export_static.js`.
- Commit author set to `abdheshmishra` for this repo; earlier commits rewritten before first push (D-032).
- Pushed `main` and `develop` to https://github.com/abdheshmishra/KaamKaaj (private).

### Tests performed
- `git ls-remote origin` after push → `refs/heads/main` = da68665, `refs/heads/develop` = 7972c5a.
- History scanned for passwords before pushing: none found.

### Decisions made
- D-031 (.NET 9), D-032 (GitHub + author).

### Open issues / blockers
- KI-001 (.NET 9 support ending), KI-006 (shared UAT SQL Server).

### Next 3 actions
1. Owner reviews screens (canvas or `visual_design/static/index.html`) and specs.
2. M02: ERD + detailed schema for `WorkerMarketplace_Dev`.
3. M03: API contracts.

### Git state
- Branch: develop (tracks origin/develop) · Remote: https://github.com/abdheshmishra/KaamKaaj
- Latest commit: this session's docs commit (see `git log -1`) · Uncommitted changes: no

---

## Session 2026-11-30 (5)
Phase / milestone: Phase 1 — UI/UX design (visual) + environment
Status: IN PROGRESS

### Completed
- Created database `WorkerMarketplace_Dev` on 192.168.9.85 (empty, compat 130, SIMPLE recovery). No other server change.
- Visual design canvas with 13 key screens across Customer app, Provider app and Admin portal: https://claude.ai/artifact/85KLYoQ2UsyaUiyPg64gHk
  Backup of the source in `Documentation/03_UX_Design/visual_design/`.

### Tests performed
- `sqlcmd ... -d WorkerMarketplace_Dev -Q "SELECT name, compatibility_level, recovery_model_desc, state_desc ..."`
  → WorkerMarketplace_Dev | 130 | SIMPLE | ONLINE; 0 user tables.
- Design canvas: published (not visually verified by me; owner to review).

### Decisions made
- D-030 (dev database created; design canvas instead of Figma).

### Open issues / blockers
- KI-006 (shared UAT server, sysadmin login, SQL 2016). KI-001 (.NET 10).

### Next 3 actions
1. Owner reviews the design canvas and the screen specs; collect changes.
2. M02: ERD + detailed schema for `WorkerMarketplace_Dev` (no migrations until approved).
3. M03: API contracts (incl. F-11 naming pass).

### Git state
- Branch: develop · Latest commit: da68665 · Uncommitted changes: yes (all Phase 1 work)

---

## Session 2026-11-30 (4)
Phase / milestone: Phase 1 — Requirements and UX design (M01, UI/UX design)
Status: IN PROGRESS

### Completed
- SRS approved by owner as v1.0 (D-027), then v1.1 with UX gap amendments (SRS §15, D-029). §6.3 state machine
  corrected for quotation/inspection bookings (incl. missing QuotationApproved → Start travel row).
- SQL Server option checked (192.168.9.85 / CCOMS-UAT, SQL 2016 SP3, sysadmin login) — recorded in
  ENVIRONMENT_SETUP.md and KI-006; nothing created on the server; password not stored in the repo.
- `03_UX_Design/DESIGN_SYSTEM.md` v0.2: tokens, ~40 components, status labels (booking, KYC, payment, dispute,
  job request, quote version), patterns, reason lists, localisation, accessibility, spec template.
- Screen specifications v0.2 for all 88 screens: SCREEN_SPECS_CUSTOMER.md (36), SCREEN_SPECS_PROVIDER_COMPANY.md (31),
  SCREEN_SPECS_ADMIN_SUPPORT.md (21). Written by three parallel agents from one template, then updated for D-029.
- `03_UX_Design/UX_OPEN_ISSUES.md`: 63 reported gaps merged into UX-01…UX-42 (all accepted, D-029), Part 2 doc
  fixes applied, Part 3 small follow-ups F-01…F-11.
- SCREEN_INVENTORY v0.2: 88 screens (added C-28…C-30, P-21…P-24, AD-19).

### Tests performed
- Script check: inventory 88 IDs = spec headings 88, no duplicates, no missing; every spec has all 11 template
  fields; no stale inspection endpoints remain.

### Decisions made
- D-027 SRS v1.0 approved / scope frozen. D-028 next step UI/UX design. D-029 UX-01…UX-42 accepted.

### Open issues / blockers
- Owner review of design system + 88 screen specs pending. F-01…F-11 small follow-ups (UX_OPEN_ISSUES Part 3).
- KI-001 (.NET 10) and KI-006 (shared UAT SQL Server concerns) before Phase 2.

### Next 3 actions
1. Owner reviews DESIGN_SYSTEM.md and the three SCREEN_SPECS files (optionally: visual mockups of key screens).
2. M02: ERD and detailed SQL Server schema in `04_Database/DATABASE_SCHEMA.md` (no migrations until approved).
3. M03: API contracts in `05_API/API_CONTRACT.md`, including the F-11 endpoint naming pass.

### Git state
- Branch: develop
- Latest commit: da68665 Phase 0: project structure and control documents
- Uncommitted changes: yes (all Phase 1 work)

---

## Session 2026-11-30 (3)
Phase / milestone: Phase 1 — Requirements and UX design (M01)
Status: IN PROGRESS

### Completed
- Owner answered 15 of 18 open decisions plus all [PROPOSED] defaults; recorded as D-010...D-026 in DECISIONS.md.
- SRS bumped to v0.2: requirements rewritten to match decisions; FR-AUTH-011 (18+) added; Section 13 split into
  answered decisions and still-open items (OD-01, OD-03b, OD-04b, OD-06b, OD-09, OD-15).
- PROJECT_CONTEXT gained a "Key business decisions" summary. KNOWN_ISSUES: KI-004 updated, KI-005 added
  (provider coverage across the whole valley; off-platform deals from phone sharing). Review checklist ticked.

### Tests performed
- None (documentation only). Checked no [PROPOSED] markers remain in requirement rows and no requirement still
  points at an answered OD.

### Decisions made
- D-010...D-026 (see DECISIONS.md). D-018 (support reads chat only for assigned disputes) was applied as a default,
  not explicitly chosen.

### Open issues / blockers
- OD-06b must be answered before Phase 4; OD-03b and OD-04b before Phase 9; OD-15 before Phase 8; OD-09 before Phase 11.
- KI-001, KI-002 still block Phase 2.

### Next 3 actions
1. Owner content review of SRS v0.2 (checklist section C) then sign-off as v1.0.
2. Design system + per-screen specifications (03_UX_Design/SCREEN_SPECS_*.md).
3. ERD/detailed schema (M02), then API contracts (M03).

### Git state
- Branch: develop
- Latest commit: da68665 Phase 0: project structure and control documents
- Uncommitted changes: yes (Phase 1 drafts, decisions and doc updates)

---

## Session 2026-11-30 (2)
Phase / milestone: Phase 1 — Requirements and UX design (M01)
Status: IN PROGRESS

### Completed
- Phase 0 committed on `main` as `da68665`; `develop` branch created; working on `develop`.
- `Documentation/01_Requirements/SRS.md` v0.1 draft: goals, scope, 7 personas, role/permission matrix,
  139 functional requirements (FR-AUTH, CUS, CAT, GEO, WRK, COM, SRC, BKF, QUO, BKS, CAN, PAY, COMM, NOT,
  REV, DSP, TRS, ADM, LOC), 26 non-functional requirements, workflows, draft booking state machine,
  8 review scenarios, 10 core user stories with acceptance criteria, MVP vs later table, 18 open decisions.
- `Documentation/03_UX_Design/USER_JOURNEYS.md`: 22 journeys (customer, worker, company, admin, support).
- `Documentation/03_UX_Design/SCREEN_INVENTORY.md`: 80 MVP screens with IDs mapped to journeys and requirements.
- `Documentation/01_Requirements/PHASE1_REVIEW_CHECKLIST.md`.

### Tests performed
- None (documentation only). Cross-check: every screen ID used in USER_JOURNEYS exists in SCREEN_INVENTORY.

### Decisions made
- None approved. Suggestions are marked [PROPOSED] in the SRS and need approval.

### Open issues / blockers
- Phase 1 sign-off blocked on answers to OD-02…OD-18 (KI-004). KI-001, KI-002 still open (block Phase 2 only).

### Next 3 actions
1. Review SRS with PHASE1_REVIEW_CHECKLIST.md; answer open decisions; record them in DECISIONS.md.
2. Write design system + per-screen specifications (customer, provider, company, admin).
3. Detailed ERD/schema (M02), then API contracts (M03).

### Git state
- Branch: develop
- Latest commit: da68665 Phase 0: project structure and control documents
- Uncommitted changes: yes (Phase 1 drafts + doc updates)

---

## Session 2026-11-30
Phase / milestone: Phase 0 — Project control and setup (M00)
Status: IN REVIEW

### Completed
- Created repository folder structure in `D:\KaamKaaj`: `Backend/`, `Frontend/`, `Database/{Scripts,SeedData}/`,
  `Documentation/00_Project_Baseline` … `08_Progress`.
- Copied baseline PDF into `Documentation/00_Project_Baseline/`.
- Created living documents: PROJECT_CONTEXT, ROADMAP, PROGRESS_LOG, DECISIONS, KNOWN_ISSUES,
  SESSION_HANDOVER (00_Project_Baseline), DATABASE_SCHEMA (04_Database), API_CONTRACT (05_API).
- Created `README.md`, `CLAUDE.md`, `.gitignore`, `.gitattributes`, `.editorconfig`.
- Recorded environment inventory in `Documentation/07_Deployment/ENVIRONMENT_SETUP.md`.
- Initialised Git repository (branch `main`).

### Tests performed
- Command: `dotnet --list-sdks` → 5.0.408, 6.0.321, 9.0.101 (no .NET 10).
- Command: `node -v` / `npm -v` → v24.18.0 / 11.16.0.
- Command: `git --version` → 2.47.0.windows.1.
- Command: `sqllocaldb start MSSQLLocalDB` → FAIL ("SQL Server process failed to start").
- Command: `sqlcmd -S localhost -E` → FAIL (no instance).

### Decisions made
- D-004 repo at `D:\KaamKaaj`, internal name `WorkerMarketplace`.
- D-005 canonical phase numbering. D-006 control-file locations.

### Open issues / blockers
- KI-001 .NET 10 SDK missing. KI-002 no working SQL Server. (Both block Phase 2, not Phase 1.)

### Next 3 actions
1. Review Phase 0 files and make the initial commit; create `develop` branch.
2. Install .NET 10 SDK and SQL Server 2022 Developer + SSMS (can run in parallel with Phase 1).
3. Start Phase 1: SRS draft with requirement IDs and open-decision list.

### Git state
- Branch: main
- Latest commit: none yet
- Uncommitted changes: yes (all Phase 0 files)

---

## Template
```
## Session YYYY-MM-DD
Phase / milestone: [name]
Status: [IN PROGRESS / BLOCKED / IN REVIEW / DONE]

### Completed
- [specific file/module/feature and result]

### Tests performed
- Command: [exact command]
- Result: [pass/fail and relevant output]

### Decisions made
- [decision and reason, or None]

### Open issues / blockers
- [issue, impact, next action, or None]

### Next 3 actions
1. [action]
2. [action]
3. [action]

### Git state
- Branch: [branch]
- Latest commit: [hash/message]
- Uncommitted changes: [yes/no]
```

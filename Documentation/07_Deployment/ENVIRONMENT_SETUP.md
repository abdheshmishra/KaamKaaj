# ENVIRONMENT_SETUP — Worker Marketplace

Recorded: 2026-11-30 (Windows 11 Pro 10.0.22631). PowerShell is blocked by group policy on this machine;
use Git Bash or the VS Code terminal with bash.

## Installed (verified)
| Tool | Version | Command | Required for |
|---|---|---|---|
| Git | 2.47.0.windows.1 | `git --version` | All |
| Node.js | v24.18.0 | `node -v` | Web/mobile (Phase 5+) |
| npm | 11.16.0 | `npm -v` | Web/mobile |
| .NET SDK | 5.0.408, 6.0.321, 9.0.101 | `dotnet --list-sdks` | Backend — **.NET 10 missing (KI-001)** |
| sqlcmd | ODBC Driver 17 tools | `sqlcmd -?` | DB scripts |
| SQL LocalDB | 13.1 (SQL 2016) — **fails to start (KI-002)** | `sqllocaldb info` | DB |
| VS Code | installed | `code --version` | Editor |

## SQL Server option checked 2026-11-30 (owner-supplied)
| Item | Result |
|---|---|
| Server | `192.168.9.85` (server name `CCOMS-UAT`) — shared UAT server on the office network |
| Version | SQL Server 2016 SP3 Enterprise (13.0.6500.1) |
| Login | SQL login `sanima` — **sysadmin** (also dbcreator, db_owner) |
| Database in the string | `SwiftVerification` — an existing database with 8 tables. **Do not use it for this project.** |
| Connection test | `sqlcmd -S 192.168.9.85 -U sanima -d SwiftVerification -C` → OK (read-only queries only) |
| SSMS | Connect with Server `192.168.9.85`, SQL Server Authentication, login `sanima`, "Trust server certificate" ticked |

The password is **not** recorded here. It goes into `dotnet user-secrets` only (KI-006).
**Created 2026-11-30 at owner's request:** database `WorkerMarketplace_Dev` on `192.168.9.85` — empty, ONLINE,
compatibility level 130, collation `SQL_Latin1_General_CP1_CI_AS` (server default; all text columns will be
`nvarchar` so Nepali is stored correctly), recovery model set to SIMPLE (dev database, avoids unbounded log growth).
Files: `C:\Program Files\Microsoft SQL Server\MSSQL13.MSSQLSERVER\MSSQL\DATA\WorkerMarketplace_Dev.mdf` / `_log.ldf` on the server.
Development connection string (password via `dotnet user-secrets` only):
`Data Source=192.168.9.85;Initial Catalog=WorkerMarketplace_Dev;User Id=sanima;Password=<secret>;TrustServerCertificate=True;Encrypt=True`

### This PC (from 2026-12-13, D-065)
The project moved to a new PC. The database was restored from a backup into the local instance:

| Item | Result |
|---|---|
| Server | `localhost\SQLEXPRESS` — SQL Server 2022 Express (MSSQL16) |
| Sign-in | Windows (`Integrated Security=True`) — no password |
| Database | `WorkerMarketplace_Dev` (compatibility level 130, as restored) |
| SSMS | Server `localhost\SQLEXPRESS`, Windows Authentication, "Trust server certificate" ticked |
| .NET SDK | 9.0.124 (installed 2026-12-15 with `winget install --id Microsoft.DotNet.SDK.9 --version 9.0.124`); 9.0.100 is also present but has a broken style checker (KI-021) |
| Node.js | 22.24.0 LTS, portable zip in `C:\Users\ACER\tools\node22` (checked against the nodejs.org SHA-256 list, D-068). The `node` on PATH is still 18 — in Git Bash run `export PATH="/c/Users/ACER/tools/node22:$PATH"` first |

Connection string (in `dotnet user-secrets` and `WM_TEST_DB`):
`Data Source=localhost\SQLEXPRESS;Initial Catalog=WorkerMarketplace_Dev;Integrated Security=True;TrustServerCertificate=True;Encrypt=True`
Apply scripts with `sqlcmd -S "localhost\SQLEXPRESS" -E -C -d WorkerMarketplace_Dev -b -I -i Database/Scripts/NNN_<Name>.sql`.
No Python here: generate random keys with `openssl rand -base64 48` in Git Bash.
If `dotnet tool restore` says `.config/dotnet-tools.json` "came from another computer", save the file again (copy it
over itself) to clear the downloaded-file mark.

## Required before Phase 2
1. **.NET SDK 9.0.101** (already installed; pinned by `global.json`, D-031). Verify inside the repo: `dotnet --version` → `9.0.101`. Do not install .NET 10 on this PC (owner decision).
2. **SQL Server 2022 Developer Edition** (free) + **SSMS**. Verify:
   `sqlcmd -S localhost -E -Q "SELECT @@VERSION"`.
   Development connection string goes in `dotnet user-secrets`, never in `appsettings.json`.
3. EF Core CLI: a repo-local `dotnet-ef` 9 tool (added in the migration spike; the global one is v10 and needs .NET 10 — KI-008).

## Running the backend (Phase 2, 2026-12-01)
One-time on each PC — store the dev connection string outside Git (replace `<secret>`):
```
cd Backend/src/WorkerMarketplace.API
dotnet user-secrets set "ConnectionStrings:WorkerMarketplace" "Data Source=192.168.9.85;Initial Catalog=WorkerMarketplace_Dev;User Id=sanima;Password=<secret>;TrustServerCertificate=True;Encrypt=True"
dotnet user-secrets set "Auth:SigningKey" "<random, at least 32 characters>"
dotnet user-secrets set "Otp:HashKey" "<another random value, at least 32 characters>"
dotnet user-secrets set "Files:LinkSigningKey" "<a third random value, at least 32 characters>"
```
(Generate random values e.g. with `python -c "import secrets;print(secrets.token_urlsafe(48))"`. The API refuses to start without them.)

**Development SMS:** sign-in codes are written to `%TEMP%\WorkerMarketplace\dev-sms.txt` instead of being sent.
**Uploaded files (development):** stored privately in `%LOCALAPPDATA%\WorkerMarketplace\files` (change with `Files:LocalRoot`).
Then from `Backend/`:
- Build: `dotnet build` (warnings count as errors).
- Tests: `dotnet test` (no database needed).
- Run: `dotnet run --project src/WorkerMarketplace.API --launch-profile http` → http://localhost:5080
  - `GET /health/live` (process up), `GET /health/ready` (database reachable), Swagger UI at `/swagger` (Development only).
  - Every response carries `X-Correlation-Id`; errors show it as `traceId`.

## Database changes (D-040)
From the repo root, once per PC: `dotnet tool restore` (installs the local `dotnet-ef` 9).
From `Backend/` (build first, so EF uses the latest code):
1. `dotnet dotnet-ef migrations add <Name> --project src/WorkerMarketplace.Infrastructure --startup-project src/WorkerMarketplace.API --output-dir Persistence/Migrations`
2. If the migration adds append-only tables, run `python -I Database/Tools/add_append_only_triggers.py <schema.Table> ...` (from the
   repo root) to insert their trigger SQL (lists in `AppendOnlyTables.cs`; a test fails if a trigger is missing).
3. `dotnet dotnet-ef migrations script --idempotent --project src/WorkerMarketplace.Infrastructure --startup-project src/WorkerMarketplace.API -o ../Database/Scripts/NNN_<Name>.sql` → review the script.
4. Apply: `sqlcmd -S 192.168.9.85 -U sanima -d WorkerMarketplace_Dev -C -b -I -i Database/Scripts/NNN_<Name>.sql`
   (password via the `SQLCMDPASSWORD` environment variable; `-I` is required for filtered indexes).

## First admin (one time per database)
From `Backend/`: `dotnet run --project src/WorkerMarketplace.API -- create-first-admin --name "Full Name" --email "work@email" --phone "98XXXXXXXX"`.
It prints a set-up token once; the admin sets a password with `POST /api/v1/auth/staff/password`, then signs in with
`POST /api/v1/auth/staff/login` + the code sent to their phone. It refuses to run once an active admin can manage staff.

Real-database tests (optional): set `WM_TEST_DB` to the dev connection string, then `dotnet test`.
They run inside a transaction that is rolled back.

## Customer web app (Phase 5, from 2026-12-15)
Code in `Frontend/web` (see its README). Node 22 or later.
1. Start the API: `dotnet run --project Backend/src/WorkerMarketplace.API --launch-profile http` (port 5080).
2. Start the web app: `cd Frontend/web && npm install && npm run dev`, then open http://localhost:5173. Vite forwards
   `/api` to the API, so the sign-in cookie works with no CORS set-up.
3. Sample data to try things by hand (Development only, safe to run again):
   `dotnet run --project Backend/src/WorkerMarketplace.API -- seed-dev-data` — 5 wards in "Sample Metro", 5 sample
   services in 3 categories, 3 approved sample workers. Everything is named "(sample)".
4. Sign-in codes in development are written to `%TEMP%\WorkerMarketplace\dev-sms.txt` (no real SMS).
5. After changing the API, regenerate the web types with the API running: `npm run api-types`.
6. End-to-end checks in a real browser (step 5.8): once per PC `npx playwright install chromium`, then
   `npm run e2e` in `Frontend/web` (details in its README). The browser is kept in
   `%LOCALAPPDATA%\ms-playwright`, not in the project.

## Admin website (Phase 10, from 2026-12-24)
Code in `Frontend/admin` (see its README). Node 22 or later.
1. Start the API (port 5080) as for the customer web app.
2. `cd Frontend/admin && npm install && npm run dev`, then open http://localhost:5174.
3. A staff account for this database: run `create-first-admin` (above) with test details, open
   `http://localhost:5174/password/<set-up token>` to choose a password, then sign in; the phone code is in
   `%TEMP%\WorkerMarketplace\dev-sms.txt`. More staff are added by that admin (links go to
   `%TEMP%\WorkerMarketplace\dev-email.txt`).
4. The backend tests deactivate every staff member before their first-admin checks, so after `dotnet test` the
   local admin is inactive: run `create-first-admin` again with a new email and phone.

## Mobile apps (Phase 7, from 2026-12-21)
Code in `Frontend/mobile` (see its README). Expo SDK 58, Node 22.
1. Start the API (as above, port 5080). In Development the API also allows the app's browser view
   (http://localhost:8081) to call it (CORS, Development only).
2. `cd Frontend/mobile && npm install`, then `npm start` (customer app) or `npm run provider` (provider app).
   - Quick look in the browser: press `w`, or open http://localhost:8081. If the wrong app shows after switching,
     start again with `--clear` (the bundle is cached).
   - On a phone: install Expo Go, scan the QR code, and set `EXPO_PUBLIC_API_URL` in `.env.local` to the PC's
     network address (the phone cannot reach `localhost`). The Windows firewall must allow port 5080.
3. Sign-in codes come from the same dev SMS file as the website. Sample workers sign in to the provider app.
4. Still to install for step 7.7 (device checks): JDK 17, Android SDK command-line tools and an emulator image
   (or Android Studio), and Maestro. iOS builds go through EAS Build and need the owner's Apple Developer account.

## CI — checks on every push (Phase 11, from 2026-12-24, D-124)
GitHub Actions runs `.github/workflows/ci.yml` on every push to `develop` / `main`, on pull requests, and by hand
("Run workflow" on the Actions tab). Three jobs:
- **Server**: starts a throwaway SQL Server 2022 container, builds the database from zero with every script in
  `Database/Scripts` (twice, to show they are safe to repeat) using `Database/Scripts/build-database.sh`, builds the
  server in Release, loads the development sample data and runs every server test (database tests included).
- **Websites** (customer and admin): code checks, screen tests, type check and build.
- **Phone app**: makes the Expo Router route types, type check, code checks, screen tests.

No secrets are stored in GitHub for this: the database password and every key are made up inside the run. Browser
(Playwright) and emulator (Maestro) checks still run on this PC only. Results: the repository's Actions tab; a failed
server run keeps its test results for 7 days.

Race tests (D-125) need a second throwaway database in `WM_RACE_DB`; they are skipped without it. Locally:
`SQLCMD="sqlcmd -S localhost\\SQLEXPRESS -E" bash Database/Scripts/build-database.sh WorkerMarketplace_Race`, then set
`WM_RACE_DB` to it when running `dotnet test`. Never point it at the development database.

The same database build works locally (a database name that is not in use):
`SQLCMD="sqlcmd -S localhost\\SQLEXPRESS -E" bash Database/Scripts/build-database.sh WorkerMarketplace_CiCheck`.

Security checks in CI (D-126): the server job fails when `dotnet list package --vulnerable --include-transitive` lists
any package; the websites and phone app jobs run `.github/scripts/npm-audit.mjs`, which fails on a high or critical
advisory in shipped packages apart from the ones accepted by name in `Documentation/06_Testing/SECURITY_REVIEW.md`.

## Hosting notes from the security review (D-126)
- Run ASP.NET Core runtime **9.0.21 or newer** (SignalR fix, CVE-2026-70159).
- Behind a reverse proxy, name it so the API sees each caller's real address (rate limits and audit depend on it):
  `Network__KnownProxies__0=<proxy address>` or `Network__KnownNetworks__0=<cidr>`. Forwarded headers from anyone
  else are ignored.
- The two websites' web server must send: `Content-Security-Policy: default-src 'self'; connect-src 'self' <api>;
  frame-ancestors 'none'; object-src 'none'; base-uri 'self'`, HSTS, `X-Content-Type-Options: nosniff` and
  `Referrer-Policy: no-referrer`.

## Production (Phase 11, from 2026-12-24, D-129)
- Release builds, server settings, web server rules and go-live checks: `DEPLOYMENT_GUIDE.md` in this folder.
- Try the release server locally: `dotnet publish src/WorkerMarketplace.API -c Release -o <folder>`, then start it with
  `ASPNETCORE_ENVIRONMENT=Production`. It lists what must be set before it starts.

## Pilot content (Phase 11, from 2026-12-25, D-130)
- Areas: `dotnet run --project src/WorkerMarketplace.API -- import-areas --file C:/KaamKaaj/Database/SeedData/<file>.csv --check`
  (then without `--check`). `dotnet run` runs in the project folder, so give an absolute path. Try it on the throwaway
  `WorkerMarketplace_Race` database (`ConnectionStrings__WorkerMarketplace=…`), not the dev database: the draft valley
  file is unverified.
- Legal texts: `Backend/src/WorkerMarketplace.API/Legal/{document}-{version}.{language}.md` (README there).
- Data keeping: Admin → Settings → Data keeping; the job runs 10 minutes after start-up and every 6 hours (off in tests).
- Owner's list: `07_Deployment/PILOT_CHECKLIST.md`.

## Backups, monitoring and incidents (Phase 11, from 2026-12-24, D-128)
- Daily backup, restore drill, health / log check and incident steps: `OPERATIONS.md` in this folder.
- Local try-out: `SQLCMD="sqlcmd -S localhost\\SQLEXPRESS -E" BACKUP_DIR='C:\Users\Public\WMBackupTest' bash
  Database/Operations/backup-database.sh WorkerMarketplace_Dev`, then `restore-drill.sh <the .bak file>
  WorkerMarketplace_Dev`. The folder must be writable by the SQL Server service and readable by you.

## Secrets policy
- No secrets, connection strings with passwords, API keys, real ID documents or payment credentials in Git.
- Backend: `dotnet user-secrets`; frontend: `.env.local` (git-ignored); CI: GitHub Actions secrets.

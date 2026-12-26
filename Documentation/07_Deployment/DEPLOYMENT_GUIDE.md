# DEPLOYMENT_GUIDE — putting Worker Marketplace on a real server

Step 11.6 (D-129). How to build the release packages, set the server up, check it and update it later. The hosting
company, domain and outside services are the owner's decisions (OD-19, OD-01, OD-15, OD-03b, KI-012, KI-036, KI-046),
so this guide names what is needed rather than a product; addresses are placeholders (`api.example.org`,
`www.example.org`, `admin.example.org`). Backups, health checks and incidents: `OPERATIONS.md`.

## 1. The pieces

```
 phones (customer app, provider app) ─────────────┐
 browsers ─ https ─► web server: www.example.org  ─┤  /api/*  and  /hubs/*  (WebSocket)
                     web server: admin.example.org ┤ ─────────────────────────► API (ASP.NET Core 9) ─► SQL Server
                       (the two websites' files)   │                                 │
 phones ─ https ─► api.example.org ────────────────┘                     files folder, log folder, backups
```

| Piece | Needs |
|---|---|
| API | ASP.NET Core **runtime 9.0.21 or newer** (D-126), ~200 MB memory at pilot load, write access to its files and log folders |
| Database | SQL Server 2022 (Express is enough to start; KI-056 has its limits), a nightly backup (OPERATIONS.md) |
| Websites | any web server that serves static files, sends the headers in section 5 and forwards `/api` and `/hubs` to the API |
| Apps | built once per release with the public https addresses inside them (section 3.3) |
| Outside services | SMS company (sign-in codes: **without it nobody can sign in**), e-mail for staff links, payment company, virus scanner, map tiles |

The websites must call the API **through their own address** (`https://www.example.org/api/...`), not another host:
the sign-in renewal cookie is limited to the site's own address (`/api/v1/auth`, HttpOnly, D-067). The phone apps
call `https://api.example.org` directly (or the website address; both work).

## 2. Before the first deployment (owner)

- [ ] Hosting (OD-19) and domain (OD-01): one Windows or Linux server can hold everything for the pilot.
- [ ] SMS company account and keys (OD-15). The adapter for it is written once the company is chosen.
- [ ] E-mail sending for staff password links (KI-046), payment company (OD-03b), virus scanner (KI-012), map tile
      service (KI-036). Each can come later: the server starts without them and lists them as warnings.
- [ ] Android: a Google Play developer account. iPhone: an Apple Developer account and an Expo account (EAS).
- [ ] Who keeps the Android upload key and its passwords (section 3.3), and where its backup copy lives.

## 3. Release packages

Build from a clean checkout of the release commit on `main` (the version that passed CI).

### 3.1 Server

```bash
cd Backend
dotnet publish src/WorkerMarketplace.API -c Release -o ../out/api
```

About 29 MB. Contains `appsettings.json` and `appsettings.Production.json` (no secrets; development settings are left
out of the package). On IIS the generated `web.config` is used as is.

### 3.2 Websites

```bash
cd Frontend/web   && npm ci && npm run build    # → Frontend/web/dist    (customer website, about 3.8 MB)
cd Frontend/admin && npm ci && npm run build    # → Frontend/admin/dist  (admin website, about 2.6 MB)
```

No addresses are built in: both call `/api` on their own host. No source maps are produced.

### 3.3 Phone apps

The API and website addresses are **built into the app** and can't be changed afterwards. Every store upload needs a
higher `WM_VERSION_CODE`. `WM_RELEASE=1` refuses a build with http, localhost or LAN addresses.

**Android, local build** (from the short folder `C:\wm`, see `Frontend/mobile/maestro/README.md`):

```bash
export WM_RELEASE=1 WM_VERSION_CODE=2 APP_VARIANT=customer          # provider: APP_VARIANT=provider
export EXPO_PUBLIC_API_URL=https://api.example.org EXPO_PUBLIC_WEB_URL=https://www.example.org
export WM_UPLOAD_STORE_FILE='D:\keys\wm-upload.jks' WM_UPLOAD_KEY_ALIAS=wmupload
read -s -p 'Key password: ' WM_UPLOAD_STORE_PASSWORD; export WM_UPLOAD_STORE_PASSWORD WM_UPLOAD_KEY_PASSWORD=$WM_UPLOAD_STORE_PASSWORD
npx expo prebuild --platform android --clean --no-install
cd android && ./gradlew.bat app:bundleRelease      # → app/build/outputs/bundle/release/app-release.aab (Play Store)
                                                   #   app:assembleRelease gives an .apk for direct installs
```

- **The upload key** is made once:
  `keytool -genkeypair -keystore D:\keys\wm-upload.jks -alias wmupload -keyalg RSA -keysize 2048 -validity 10000`.
  Keep it and its password **outside the repository** (Git ignores `*.jks` and `*.keystore` anyway) and keep a backup:
  without it no update can be uploaded until Google resets it. Turn on Play App Signing so Google holds the real
  signing key and this one only uploads.
- A release build without `WM_UPLOAD_*` stops with a message; it is never signed with the public debug key
  (`plugins/with-release-signing.js`).
- Windows only, local builds: the C++ folder name trick from the maestro README (`buildStagingDirectory`) is still
  needed until long paths are turned on. The cleartext change there is **not** used for real builds (https API).

**Cloud build (EAS)**, once the owner's Expo account exists: `eas build --profile production-customer` (or
`production-provider`), with `EXPO_PUBLIC_API_URL`, `EXPO_PUBLIC_WEB_URL` and `WM_VERSION_CODE` set as EAS environment
values. EAS keeps its own signing key. This is the only way to build the iPhone apps.

## 4. Database

1. Create the database and run every numbered script, as an account allowed to change the schema:
   `SQLCMD="sqlcmd -S <server> -U <admin>" bash Database/Scripts/build-database.sh WorkerMarketplace`
   (each script is safe to run again; the API never changes the schema itself).
2. Create the API's own SQL login with only what it needs:
   ```sql
   CREATE LOGIN wm_api WITH PASSWORD = '<long random password>';
   USE WorkerMarketplace;
   CREATE USER wm_api FOR LOGIN wm_api;
   ALTER ROLE db_datareader ADD MEMBER wm_api;
   ALTER ROLE db_datawriter ADD MEMBER wm_api;
   GRANT EXECUTE TO wm_api;
   ```
   (or Windows sign-in for the service account). Never the `sa` account.
3. Load the wards with `import-areas` and enter the catalog in the admin website (`PILOT_CHECKLIST.md` §3,
   KI-009, KI-011). **Never** run `seed-dev-data` here: it refuses outside Development anyway.

## 5. Server settings

Set `ASPNETCORE_ENVIRONMENT=Production`. Secrets go in the server's secret store or the service's environment
variables (on IIS: the site's environment variables in `web.config` on the server only, or the machine's), **never
in a settings file in Git**. A `__` in a variable name is a `:` in the setting.

| Setting | Value | Kind |
|---|---|---|
| `ConnectionStrings__WorkerMarketplace` | `Server=…;Database=WorkerMarketplace;User Id=wm_api;Password=…;Encrypt=True` | secret |
| `Auth__SigningKey`, `Otp__HashKey`, `Files__LinkSigningKey` | three **different** random values, 48+ characters each (`openssl rand -base64 48`) | secret |
| `Staff__AdminSiteUrl` | `https://admin.example.org` (staff password links) | required |
| `Companies__InvitationLinkBaseUrl` | `https://www.example.org` (company invitation SMS links) | required |
| `Payments__ReturnUrlPrefixes__0` / `__1` | `https://www.example.org/` and `workermarketplace://` (in `appsettings.Production.json`) | required |
| `Files__LocalRoot` | e.g. `D:/WorkerMarketplace/files` (inside the nightly files archive) | recommended |
| `Serilog__WriteTo__0__Args__path` | e.g. `D:/WorkerMarketplace/logs/api-.json` (default: `logs/` next to the app) | recommended |
| `AllowedHosts` | `api.example.org;www.example.org;admin.example.org` | recommended |
| `Network__KnownProxies__0` | the web server's address when it forwards to the API | when behind a proxy |
| `Terms__TermsVersion`, `Terms__PrivacyVersion`, `Terms__ProviderAgreementVersion` | the versions of the owner's texts in the `Legal` folder (`Legal/README.md`, D-130) | required before sign-ups |
| `Retention__…` | data-keeping periods; better set in the admin website (Settings → Data keeping, `PILOT_CHECKLIST.md` §6) | after OD-09 |
| `WhatsApp__Provider` = `CloudApi`, `WhatsApp__PhoneNumberId`, `WhatsApp__AccessToken` | from Meta (`WHATSAPP_SETUP.md`); without them nobody can sign in | secret (token) |
| `Sms__…`, `Email__…`, `Payments__Gateway`, `Files__Scanner`, `Push__…` | per company, once chosen | later |

**Start-up check (D-129).** Outside Development the server refuses to start while a setting is unsafe, and prints
the list: a development stand-in switched on (`DevFile`, `DevSignature`), an http or localhost address in the
settings above, no database, or the same key used twice. Missing secrets or keys shorter than 32 characters stop it
too. Parts not set up yet (SMS, e-mail, payment company, scanner, file folder, allowed hosts, proxy, file logging)
are logged as **warnings** on every start ("Not ready for real users yet: …"), and the server runs. A missing English
legal text for the current version is a warning too (D-130).

Run the API as a service that restarts on failure: on Windows under IIS (ASP.NET Core Hosting Bundle 9.0.21+, the
app pool with "No Managed Code") or as a Windows service; on Linux under systemd. Only one copy of the API may run for
the pilot (the booking-request limit and live updates are kept in memory, D-127 / KI-056).

## 6. Websites on the web server

For **each** website (`dist` folder of 3.2):

| Rule | Why |
|---|---|
| https only, certificate renewed automatically, http → https redirect, `Strict-Transport-Security: max-age=31536000` | sign-in and personal data |
| `/api/*` and `/hubs/*` forwarded to the API, keeping the path, with WebSocket upgrade on `/hubs/` and `X-Forwarded-For` / `X-Forwarded-Proto` set | same-address cookie; live updates |
| any other path that is not a file → `index.html` | the sites' own page addresses (`/bookings/…`) |
| `/assets/*`: `Cache-Control: public, max-age=31536000, immutable`; `index.html`: `Cache-Control: no-cache` | files in `assets` have the version in their name; a new release shows at once |
| `Content-Security-Policy: default-src 'self'; connect-src 'self'; img-src 'self' data: blob: <map tile host>; frame-ancestors 'none'; object-src 'none'; base-uri 'self'` | blocks injected scripts (D-126). The customer site's map loads tiles from the tile service (KI-036; now `https://tile.openstreetmap.org`) |
| `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer` | D-126 |
| compression (gzip or brotli) for `.js`, `.css`, `.html`, `.svg` | first screen within 3 s on 4G (D-127) |

Then set `Network__KnownProxies__0` on the API to the web server's address, so rate limits and the audit log see each
caller's real address.

## 7. First start and go-live checks

1. Start the API. The log shows no "Unsafe production setting" lines; read every "Not ready" warning and agree which
   are acceptable for the day.
2. `curl https://api.example.org/health/ready` → `{"status":"Healthy",…}`; `/swagger` → 404 (development only).
3. First admin (once): `dotnet WorkerMarketplace.API.dll create-first-admin --name "…" --email "…" --phone "98…"` on
   the server, with the same settings. The set-up token goes to the admin privately; staff sign-in needs the SMS
   company for the phone code.
4. Open both websites: no errors in the browser console, the security headers present (browser developer tools →
   Network → the page → Headers).
5. Test booking from the customer app and website with a test customer and a test worker, then cancel it.
6. Backup: run `backup-database.sh` once by hand, then the restore drill on that file (OPERATIONS.md 2) and record it.
7. Schedule the nightly backup and the 5-minute health check; make sure a failure reaches a person (OPERATIONS.md 3).
8. Optional: the load test against the real server, from another machine (`Tools/load-test`, with test accounts).

## 8. Updating to a new version

1. Tell users if there will be a break (a few minutes).
2. **Backup first** (`backup-database.sh`); keep the previous release folder.
3. Run the new numbered scripts in `Database/Scripts` (or all of them: they are safe to repeat). Most scripts only
   add tables, columns or indexes, so the previous server version still works with the new database. When a
   release renames or removes something (its PROGRESS_LOG entry says so), rolling back needs the backup of step 2.
4. Stop the API, replace its files (keep the server-only settings), start it, check step 7.1–7.2.
5. Replace the websites' files (upload `assets` first, `index.html` last, so no visitor gets a page without its files).
6. Apps: upload the new builds to the stores; old app versions keep working because the API stays `/api/v1`.

**Roll back:** put the previous release folder back and start it. Restore the database from the backup of step 2
only if a script damaged data (OPERATIONS.md 4.1), since that loses everything after the backup.

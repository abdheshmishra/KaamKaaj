# Security review (step 11.3, D-126)

Date: 2026-12-24. Scope: the server (API), the customer website, the admin website and the phone app, against
OWASP Top 10 (2021) and NFR-SEC-001…008. The commands and their results are in PROGRESS_LOG session 89.

**Result:** no critical findings. Two high findings, both fixed and covered by a check. Three medium findings: two
fixed with tests, one accepted with a reason. The rest are low or notes for going live.

## Findings, worst first

| # | Severity | Finding | What was done |
|---|----------|---------|---------------|
| S-1 | **High** | Known-vulnerable package: `Microsoft.AspNetCore.SignalR.Common` 9.0.15 (pulled in by the test project's SignalR client). CVE-2026-70159, a denial of service through SignalR "stateful reconnect" (fixed in 9.0.21). The app never turns stateful reconnect on, so it was not reachable. | **Fixed.** All Microsoft 9.0.15 packages moved to 9.0.23 (`Directory.Packages.props`), and the `dotnet-ef` tool too. |
| S-2 | **High** | Known-vulnerable package: `Microsoft.Bcl.Cryptography` 10.0.2, pulled in by the SQL Server driver. CVE-2026-128145, high CPU use from crafted JSON or CBOR (fixed in 10.0.16). | **Fixed.** Pinned to 10.0.16 in `Directory.Packages.props`, with central "transitive pinning" turned on, so a listed version also wins when another package pulls it in. |
| S-3 | Medium | Behind a reverse proxy (the normal way to host the API) every caller would have looked like the proxy. All callers would then share one per-address limit (search, invitation preview, OTP per IP), so one person could block search for everyone. Audit rows would also store the proxy's address. | **Fixed** (`Foundation/ProxyHeaders.cs`). The real address and scheme come from `X-Forwarded-For` / `-Proto`, believed only from proxies named in `Network:KnownProxies` / `Network:KnownNetworks`. Test: `Api/ProxyHeaderTests` (named proxy believed; anyone else's header ignored). |
| S-4 | Medium | Report export (CSV): a cell starting with a tab or carriage return was not treated as a possible formula (`= + - @` already were). | **Fixed** (`Operations/CsvCell.cs`). Tab and carriage return are guarded too, and a carriage return forces quoting. Test: `Unit/CsvCellTests` (9 cases). |
| S-5 | Medium (accepted) | Phone app: `css-select` / `domutils` (high, CPU use on deeply nested HTML or CSS), pulled in by `react-native-svg`. No fixed version exists inside `react-native-svg` 15.x. | **Accepted.** The app only draws its own bundled icons (no `SvgXml` / `SvgCss` with outside text; checked by grep), so an attacker can't feed it a document. CI accepts exactly these two by name and fails on any other high advisory. Look again when `react-native-svg` updates. |
| S-6 | Low | Phone app: 23 moderate advisories, all in test and build tools (jest, glob, minimatch, expo fingerprint) or the same svg chain. None ships inside the app as running code. | Noted. CI blocks only high / critical in shipped packages. |
| S-7 | Low | The SignalR hub takes the access token in the query string (browsers can't send headers on WebSockets). | Already limited to the hub path. The request log hides secret path parts and never logs query strings (`LogRedaction`). Tokens last 15 minutes. No change. |
| S-8 | Note (going live) | The two websites have no content security policy yet: they are static files, and the header belongs to the web server that will host them. | Recorded for step 12 (hosting). Headers to set: `Content-Security-Policy: default-src 'self'; connect-src 'self' <api>; frame-ancestors 'none'; object-src 'none'; base-uri 'self'`, plus HSTS, `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer`. |
| S-9 | Note (going live) | S-1 is also fixed by the machine's runtime: the server must run ASP.NET Core runtime **9.0.21 or newer** (this PC has 9.0.23). | Recorded in SESSION_HANDOVER and ENVIRONMENT_SETUP for hosting. |

## What was checked and found sound

- **Secrets in Git (A02, A05).** All 189 commits were searched (`git log --all -p`): file names (`.env`, keys,
  certificates, `secrets.json`, production settings, `launch.json`) and content patterns (private keys, cloud and
  GitHub tokens, JWTs, `password=`, signing and hash keys). Found only test-fixture passwords, the deliberate fake
  `Password=do-not-leak` in a test, and connection-string examples with `<secret>` in place of the password. The dev
  admin's sign-in has never been committed. `.env.example` holds addresses only.
- **Security headers (A05).** API: `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`,
  `Referrer-Policy: no-referrer`, no `Server` header. Outside development: HSTS (365 days) and HTTPS redirect.
- **Cookies (A07).** The web refresh token is a cookie with `HttpOnly`, `Secure` and `SameSite=Strict`. The websites
  keep no tokens in `localStorage` (only a device id, the language and form drafts). The phone app keeps tokens in
  the device's secure store (Keychain / Keystore, this device only).
- **CORS (A05).** None outside development. In development, only the phone app's browser preview (localhost:8081).
- **Sign-in and tokens (A07).** Access tokens: HS256 only, issuer, audience and lifetime checked, 30 s clock skew,
  15 minutes. Refresh tokens rotate (30 days; staff keep the original expiry). OTP: 5 tries per code, 60 s between
  sends, at most 5 per phone, 20 per IP and 10 per device per hour. Staff: 5 wrong passwords lock the account for
  15 minutes (tested in `StaffFlowTests`).
- **Access control (A01).** Sign-in is required by default (`RequireSignInByDefault`). Owner checks are covered by
  the access sweep from step 11.2. Admin endpoints need named permissions.
- **Rate limits.** Provider search and free times: 60 a minute per address. Invitation preview: 30 a minute. Booking
  requests: 10 an hour per user. Booking code checks: 30 an hour per user. OTP limits are listed above. With S-3,
  "per address" now means the real caller.
- **Logs (A09).** Many tests already check that logs never hold OTP codes, sign-in or password-link tokens, company
  invitation tokens, file download tokens, citizenship / document numbers or bank account numbers (`CapturingLogSink`
  in AuthFlow, StaffFlow, Company, FileFlow, ApplicationFlow, KycReview and ProviderMoney tests). The request log
  writes method, path (secret parts hidden), status and time only. Error responses never show exception text
  (`TestOnlyController.Crash` test). EF sensitive-data logging is never turned on.
- **Uploads (A04, A08).** `FileInspector` checks the real file type from its first bytes (not the name or the
  browser's word) and the size limit, per purpose. Files are served only through short-lived download tokens.
- **SQL injection (A03).** All queries go through EF Core. The raw SQL is: one interpolated `SqlQuery` (parameterised
  by EF), three `SqlQueryRaw` calls that hold only our own constant sequence names, and one with `SqlParameter`s. No
  user text reaches SQL text.
- **SSRF (A10).** The only outgoing HTTP call is the Expo push service, at a fixed address. Payment return addresses
  must start with a configured prefix (`Payments:ReturnUrlPrefixes`). The server never fetches an address a user gives.
- **XSS (A03).** No `dangerouslySetInnerHTML`, `innerHTML`, `eval` or `new Function` in any app. React escapes all
  text.
- **Known-vulnerable packages (A06).** After S-1 and S-2: `dotnet list package --vulnerable --include-transitive` is
  clean for all 5 projects. `npm audit` is clean for web and admin (shipped and dev). Mobile is S-5 / S-6.

## Kept checking from now on (CI, `.github/workflows/ci.yml`)

- Server job: fails if `dotnet list package --vulnerable --include-transitive` lists anything.
- Websites and phone app jobs: `.github/scripts/npm-audit.mjs` fails on any high or critical advisory in shipped
  packages, apart from the ones accepted above by name (phone app: `css-select`, `domutils`).

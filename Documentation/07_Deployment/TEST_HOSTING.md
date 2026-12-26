# TEST_HOSTING — a free trial server on the internet

Decision D-132. For the owner and a few invited testers. **Not for real customers, identity papers or money.**
Do `WHATSAPP_SETUP.md` first: without WhatsApp codes nobody can sign in on this server.

## 1. What runs where (all free, no card asked for by the .NET host)

| Piece | Where | Address |
|---|---|---|
| Server + database + customer website | MonsterASP.NET free plan (Germany) | `https://<name>.runasp.net` |
| Admin website | Netlify free plan | `https://<name>.netlify.app` |
| Android and iPhone apps | Expo Go on the phones, code from this PC, data from the trial server | — |

Limits of the free server (read on their site, 26 Dec 2026): 1 website, 1 database of 1 GB, 256 MB memory, no
promises about uptime, no backups. **It sleeps after 30 minutes without visitors**: the first page is then slow, and
messages or timers waiting at that moment go out when someone opens the site again. Services unused for 6 months are archived.

## 2. Accounts (owner)

1. https://www.monsterasp.net → free account (e-mail and phone check). Create a **website** and a **SQL Server
   (MSSQL)** database. Note the site address and the database's server, name, user and password.
2. https://www.netlify.com → free account.

## 3. Make the upload folders (this PC, Git Bash)

```bash
cd /c/KaamKaaj
bash Tools/test-hosting/build-packages.sh https://<name>.runasp.net
```

Makes `out/test-site` (server + customer website) and `out/test-admin` (admin website). No secrets are inside.

## 4. Database

```bash
cd /c/KaamKaaj
read -s -p 'Database password: ' SQLCMDPASSWORD; export SQLCMDPASSWORD
for f in Database/Scripts/[0-9]*.sql; do echo "$f"; sqlcmd -S <db server> -U <db user> -d <db name> -C -b -I -i "$(cygpath -w "$f")" > /dev/null || break; done
```

If the host does not allow connections from outside on the free plan (their pages don't say), run the same scripts in
number order in the database tool of their control panel.

## 5. Settings (host's control panel → website → Scripting → Environment variables)

Make four **different** keys: run `openssl rand -base64 48` three times, and `openssl rand -base64 32` once for the
last one. Keep a private copy: section 6 needs the same values.

| Name | Value |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `HostedTest` |
| `ConnectionStrings__WorkerMarketplace` | `Server=…;Database=…;User Id=…;Password=…;Encrypt=True;TrustServerCertificate=True` |
| `Auth__SigningKey`, `Otp__HashKey`, `Files__LinkSigningKey` | the three 48-byte keys |
| `Payments__AccountKey` | the 32-byte key |
| `Payments__TestGatewayBaseUrl` | `https://<name>.runasp.net` |
| `Payments__ReturnUrlPrefixes__1` | `https://<name>.runasp.net/` |
| `Companies__InvitationLinkBaseUrl` | `https://<name>.runasp.net` |
| `Staff__AdminSiteUrl` | `https://<name>.netlify.app` |
| `WhatsApp__PhoneNumberId`, `WhatsApp__BusinessAccountId`, `WhatsApp__AccessToken` | from WHATSAPP_SETUP.md |

## 6. Upload and first start

1. Upload **the contents of** `out/test-site` into the website's root folder (FTP, or their web file manager).
2. **https:** on the free plan the certificate is not automatic. Open a support ticket and ask for Let's Encrypt on
   your address. Sign-in on the websites does not work without https.
3. Open `https://<name>.runasp.net/health/ready` → `Healthy`, then `https://<name>.runasp.net` → the customer website.
   If the server does not start, the newest file in its `logs` folder names the setting to fix.
4. Sample areas and services (no sample people), and your admin account. Run on this PC against the trial database, in one
   Git Bash window, with the **same** values as section 5 exported (`export Otp__HashKey='…'` and so on, all of them):
   ```bash
   cd /c/KaamKaaj/out/test-site
   dotnet WorkerMarketplace.API.dll seed-dev-data
   dotnet WorkerMarketplace.API.dll create-first-admin --name "Your Name" --email "you@example.com" --phone "98XXXXXXXX"
   ```
   The phone must be on your WhatsApp test list. Keep the set-up token it prints.
5. Netlify → *Add new site → Deploy manually* → drop the folder `out/test-admin`. Rename the site to the name used in
   `Staff__AdminSiteUrl`. Open `https://<name>.netlify.app/password/<token>` and choose a password.
   **Check the forwarding first:** `https://<name>.netlify.app/api/v1/catalog/categories` must show data (text starting with `[` or
   `{`), not the admin page. Then sign in and reload the page: you must still be signed in. Netlify's pages describe the
   forwarding (at most 26 seconds per request) but don't say whether sign-in cookies pass, or whether the `_redirects`
   file is read from a dropped folder. If either check fails, the admin site needs another free host (KI-060).

Netlify's free plan gives 300 credits; each upload of the site costs 15, so upload only when something changed.

## 7. The phone apps

In `Frontend/mobile/.env.local`:
```
EXPO_PUBLIC_API_URL=https://<name>.runasp.net
EXPO_PUBLIC_WEB_URL=https://<name>.runasp.net
```
Then start the apps as in `06_Testing/SELF_TEST_GUIDE.md` §6.2 (Expo Go, Android and iPhone). No firewall rule is needed for the
server any more, only for the app code (8081, 8082).

- **Android without this PC:** an installable APK can be built once the server address exists, because the address is built
  into the app (`DEPLOYMENT_GUIDE.md` 3.3). It can be shared as a file or through Firebase App Distribution (free).
- **iPhone without this PC:** only with the paid Apple Developer account (TestFlight).

## 8. Try the whole flow (three phones on the WhatsApp list)

- [ ] Phone A signs in on the customer website; the code comes on WhatsApp.
- [ ] Phone B: *Work with us* → apply; the admin (phone C) approves it on the admin website.
- [ ] A books B → A, B and C each get one WhatsApp message.
- [ ] B accepts → one message each. B travels, enters the arrival code, starts, presses "work finished" → one each.
- [ ] A confirms and pays with the test payment page (no real money).

## 9. New version, or stop

- New version: section 3 again, run new database scripts (section 4), stop the site, upload, start.
- Stop: delete the website and database in the host's panel, the site at Netlify, and the token at Meta.

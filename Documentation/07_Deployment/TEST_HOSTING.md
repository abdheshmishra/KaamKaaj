# TEST_HOSTING — a free trial server on the internet

Decisions D-132 and D-133. For the owner and a few invited testers. **Not for real customers, identity papers or money.**
Do `WHATSAPP_SETUP.md` steps D and 3 first: without a WhatsApp token the server does not start and nobody can sign in.

## 1. What you get

| What | Address |
|---|---|
| Customer and worker website | `https://<name>.runasp.net` |
| Admin portal | `https://<name>.runasp.net/admin` |
| Download the Android apps | `https://<name>.runasp.net/apps.html` |
| iPhone | the website; an app needs the paid Apple account |

Everything is on one free MonsterASP.NET site (Germany). Limits read on their site on 26 Dec 2026: 1 website, 1 database of 1 GB, 256 MB
memory, no backups. **It sleeps after 30 minutes without visitors**: the first page is then slow, and waiting messages go out when someone
opens the site again.

**Use the admin portal in a private window or another browser** than the customer website: on one address they share the sign-in cookie.

## 2. Account (owner)

1. https://admin.monsterasp.net → *Create a free account*. Confirm the e-mail and phone.
2. Create a **website**. If you can choose the name, take **`kaamkaaj-test`**: the Android apps are already made for that address.
3. Create a **database** of the type **MSSQL** (SQL Server). Note server, name, user and password. If there is a switch for
   **remote access**, turn it on.

## 3. Prepare everything (this PC, PowerShell)

Only if the address is **not** `https://kaamkaaj-test.runasp.net`, make the Android apps again (about 15 minutes or more):
```powershell
& "C:\Program Files\Git\bin\bash.exe" C:/KaamKaaj/Tools/test-hosting/build-apps.sh https://<name>.runasp.net
```

Then this. It asks for the address and the database details, fills the database, and makes `C:\KaamKaaj\out\test-site.zip`:
```powershell
& "C:\Program Files\Git\bin\bash.exe" C:/KaamKaaj/Tools/test-hosting/setup-server.sh
```

**The zip holds your token and database password.** Upload it only to your own site. Keep the folder
`C:\Users\ACER\KaamKaaj-keys` private too: it holds the keys for the server and for the test apps.

If the database can't be reached from this PC (their pages don't say if the free plan allows it): run the files in `Database/Scripts` in
number order with *WebSQL* in their control panel; sample services and the admin account then need another way, so ask first.

## 4. Upload and https

1. Control panel → **WebFTP** → the website's root folder → upload `test-site.zip` → extract it there. `web.config` must be directly in the root,
   not in a folder below it.
2. **https:** on the free plan this is not automatic. Open a support ticket: "Please enable a Let's Encrypt certificate for <name>.runasp.net".
   Sign-in does not work without https.
3. Open `https://<name>.runasp.net/health/ready` → `Healthy`. If not, the newest file in the folder `logs` names the problem.

## 5. Your admin account

```powershell
& "C:\Program Files\Git\bin\bash.exe" C:/KaamKaaj/Tools/test-hosting/setup-server.sh admin
```
The phone must be on your WhatsApp test list. Open the address it prints and choose a password.

## 6. Try the whole flow (three phones on the WhatsApp list)

- [ ] Phone A signs in; the code comes on WhatsApp.
- [ ] Phone B applies as a worker; the admin (phone C) approves it in the admin portal.
- [ ] A books B → A, B and C each get one WhatsApp message.
- [ ] B accepts → one message each. B travels, enters the arrival code, starts, presses "work finished" → one each.
- [ ] A confirms and pays with the test payment page (no real money).
- [ ] The Android apps install from `/apps.html` and sign in.

Testers whose phone is not on Meta's list (at most 5) can't sign in.

## 7. New version, or stop

- New version: section 3 again (same answers), stop the site, upload, extract, start. The keys stay the same.
- Stop: delete the website and database in the control panel, and the token at Meta.

# TEST_HOSTING — a free trial server on the internet

Decisions D-132, D-133 and D-134. For the owner and a few invited testers. **Not for real customers, identity papers or money.**
Do `WHATSAPP_SETUP.md` steps D and 3 first: without a WhatsApp token the server does not start.

**Signing in here: the code is always `123456`**, for every phone number (D-134). So anyone who knows the address can sign in as anyone:
use only made-up names and test photos, and give the admin account a strong password (the admin portal asks for it before the code).
The server also writes each code to `wwwroot/private/sign-in-codes.txt` in the host's *Files*; visitors can't open that file.
To go back to random codes, remove `TestCode` in `appsettings.HostedTest.json`: they are then only in that file.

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

## 2. The site and the database (made on 26 Dec 2026)

In the owner's account at https://admin.monsterasp.net: website **kaamkaaj-test.runasp.net** and SQL Server database **db90773**, both free,
in Europe. Left for the owner:
1. *Databases → db90773 → Manage → **Remote access** → Enabled*. The page then shows the public **server** name, the login (`db90773`) and the
   password (*Show*). This opens the database to the internet behind that password: switch it off again when section 5 is done. The site itself
   uses the inside name, so it keeps working.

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

Answers: address `https://kaamkaaj-test.runasp.net`; database server = the public name from section 2; database name and user = `db90773`.

## 4. Upload and https

1. Control panel → *Websites → Manage → **Files***. Stay in **Home**, the top folder: visitors can't open files there. **Never upload the zip into
   `wwwroot`**: that folder is public, and the zip holds your passwords.
   *Upload file* → `C:\KaamKaaj\out\test-site.zip`. Then **Unzip** on its row → target folder **wwwroot** ("Extract to: /wwwroot") → keep both ticks →
   *Unzip*. Afterwards delete the zip there.
2. **https:** the host turns it on only after the site has content (their answer to ticket V32E-Y62W-L97J, 26 Dec 2026). So upload first, then
   reply to that ticket under *Tickets*: "The application is uploaded. Please enable HTTPS."
   Sign-in does not work without https.
3. Open `https://<name>.runasp.net/health/ready` → `Healthy`. If not, the newest file in the folder `logs` names the problem.

## 5. Your admin account (only after https works)

```powershell
& "C:\Program Files\Git\bin\bash.exe" C:/KaamKaaj/Tools/test-hosting/setup-server.sh admin
```
For booking messages the phone must be on your WhatsApp test list. Open the address it prints and choose a password.

## 6. Try the whole flow (three phones on the WhatsApp list)

- [ ] Phone A signs in with the code 123456.
- [ ] Phone B applies as a worker; the admin (phone C) approves it in the admin portal.
- [ ] A books B → A, B and C each get one WhatsApp message (only after Meta has approved the texts).
- [ ] B accepts → one message each. B travels, enters the arrival code, starts, presses "work finished" → one each.
- [ ] A confirms and pays with the test payment page (no real money).
- [ ] The Android apps install from `/apps.html` and sign in.

Anyone can sign in; WhatsApp messages reach only the phones on Meta's list (at most 5).

## 7. New version, or stop

- New version: section 3 again (same answers), stop the site, upload, extract, start. The keys stay the same.
- Stop: delete the website and database in the control panel, and the token at Meta.

# Self-test guide: run and try everything on this PC

For the owner, to try Worker Marketplace before hosting and a real SMS company exist. Everything runs on this PC
(`C:\KaamKaaj`). Phones on the same Wi-Fi connect to it. Nothing here costs money or sends real SMS.

| What | Where you try it | Status |
|---|---|---|
| Customer website (customers, workers and companies use the same site) | Browser on this PC | Built and tested |
| Admin website (staff) | Browser on this PC | Built and tested |
| Customer app and provider app on **Android** | Your Android phone (Expo Go app) | Built and tested on an Android emulator |
| Customer app and provider app on **iPhone** | Your iPhone (Expo Go app) | Same code; **never run on an iPhone yet** (see §8) |

---

## 1. What is already set up on this PC

You do not need to install these; they are listed so you know what the steps use.

| Piece | Where | Check |
|---|---|---|
| .NET 9 SDK | installed | `dotnet --version` in `C:\KaamKaaj` → `9.0.1xx` |
| SQL Server Express with the database `WorkerMarketplace_Dev` (sample data loaded) | `localhost\SQLEXPRESS` | SSMS → connect to `localhost\SQLEXPRESS` with Windows sign-in |
| Server secrets (database address, keys) | `dotnet user-secrets` of the API project | nothing to do |
| **Node 22** (portable copy) | `C:\Users\ACER\tools\node22` | see §2 — the Node installed in `Program Files` is version 18 and is **too old** |
| Packages for the websites and the app (`node_modules`) | already installed in each folder | nothing to do |
| Visual Studio 2022 and VS Code | installed | — |

## 2. Terminals: use Git Bash with Node 22

PowerShell is blocked on this PC, so use **Git Bash**. In VS Code: *Terminal → New Terminal*, then in the terminal's
drop-down (next to the `+`) choose **Git Bash**.

In **every new Git Bash terminal**, run this first, then check the version:

```bash
export PATH="/c/Users/ACER/tools/node22:$PATH"
node --version        # must say v22.x
```

To avoid typing it every time (once):

```bash
echo 'export PATH="/c/Users/ACER/tools/node22:$PATH"' >> ~/.bashrc
```

You will keep **three or four terminals open** at once (server, customer website, admin website, phone app). Each
keeps running until you press `Ctrl+C` in it.

---

## 3. Start the server (always first)

### Option A — Visual Studio 2022 (good for watching it run)
1. *File → Open → Project/Solution* → `C:\KaamKaaj\Backend\WorkerMarketplace.sln`.
2. In the toolbar, set the start-up project to **WorkerMarketplace.API** and the launch profile (the drop-down on
   the green ▶ button) to **http**.
3. Press **F5** (or `Ctrl+F5` to run without the debugger).
4. Open http://localhost:5080/health/ready in a browser → it shows `"status":"Healthy"`.
   http://localhost:5080/swagger lists every server call.

This way the server is reachable **only from this PC**. For phones, use option B.

### Option B — terminal (needed when testing on phones)

```bash
cd /c/KaamKaaj/Backend
dotnet run --project src/WorkerMarketplace.API --launch-profile http -- --urls "http://0.0.0.0:5080"
```

Wait for `Now listening on: http://0.0.0.0:5080`. Check http://localhost:5080/health/ready as above.
`0.0.0.0` means "also accept phones on the Wi-Fi".

### Sign-in codes (no real WhatsApp or SMS)
Since 2026-12-26 codes and booking messages are meant for WhatsApp (marked `[WhatsApp]` in the file). To get them on a real
phone: `07_Deployment/WHATSAPP_SETUP.md`.

In this development mode codes are **written to a text file** instead of sent:

`C:\Users\ACER\AppData\Local\Temp\WorkerMarketplace\dev-sms.txt`

Open it in VS Code (it updates; the newest code is at the bottom). Emails for staff (password links) go to
`dev-email.txt` in the same folder. One phone number gets at most **5 codes per hour**; after that wait, or use
another test number.

### Stop
`Ctrl+C` in the terminal, or *Stop* in Visual Studio.

---

## 4. Customer website (customers, workers, companies)

New terminal:

```bash
cd /c/KaamKaaj/Frontend/web
npm run dev
```

Open **http://localhost:5173**. Sign in with any phone number from §7 (or a new one such as `9800000201`) and type
the code from `dev-sms.txt`.

- **Phone-size view**: in Chrome or Edge press `F12`, then the phone/tablet icon (`Ctrl+Shift+M`), and pick a phone.
  This is how to check the mobile layout of the website. (Opening the website from your phone's browser works
  for looking around, but the sign-in does not survive a page reload there: the sign-in cookie needs this PC or
  https. That is expected and goes away with hosting.)
- The phone apps open the help pages and "Work with us" on this website. For that to work from a phone, start it with
  `npm run dev -- --host` instead.
- **Worker / company side**: sign in as a sample worker (§7), then *Account → Switch to provider mode*, or open
  http://localhost:5173/work.
- **Second person at the same time**: use a private / InPrivate window (`Ctrl+Shift+N`) for the other side, e.g. the
  customer in the normal window and the worker in the private one.

## 5. Admin website (staff)

New terminal:

```bash
cd /c/KaamKaaj/Frontend/admin
npm run dev
```

Open **http://localhost:5174**.

**First time: create your own admin account** (in a terminal, while the server is running or not):

```bash
cd /c/KaamKaaj/Backend
dotnet run --project src/WorkerMarketplace.API -- create-first-admin --name "Your Name" --email "you@example.com" --phone "98XXXXXXXX"
```

Use test details (any email; your phone number is fine because no SMS is sent). It prints a **set-up token** once.
Open `http://localhost:5174/password/<token>`, choose a password (12+ characters), then sign in with the email,
password and the phone code from `dev-sms.txt`.

If it answers that an active admin already exists, use that admin, or ask for the old one to be switched off first.
Note: running the server's automatic tests switches all staff off; then simply run `create-first-admin` again with a
new email and phone.

---

## 6. The phone apps on your Android phone and iPhone (Expo Go)

The two apps (customer app and provider app) load from this PC through the free **Expo Go** app. Nothing is
installed from a file and no Apple or Google account is needed.

### 6.1 One-time set-up
1. **Same Wi-Fi**: the phone and this PC on the same Wi-Fi network (not mobile data, not a guest network that
   separates devices).
2. **This PC's address on the Wi-Fi**: in a terminal run `ipconfig` and note the **IPv4 Address** of the Wi-Fi
   adapter, e.g. `192.168.1.20`. (It can change after a restart; check again if the phone stops connecting.)
3. **Windows Firewall** — let the phones in. This needs administrator rights, so you do it yourself:
   Start → type `cmd` → right-click *Command Prompt* → **Run as administrator**, then:
   ```
   netsh advfirewall firewall add rule name="Worker Marketplace dev" dir=in action=allow protocol=TCP localport=5080,5173,8081,8082 profile=private
   ```
   Also make sure Windows calls your Wi-Fi a **Private** network (Settings → Network & internet → Wi-Fi → your
   network → Network profile type → Private). To remove the rule later:
   `netsh advfirewall firewall delete rule name="Worker Marketplace dev"`.
4. **Tell the app where the server is**: create the file `C:\KaamKaaj\Frontend\mobile\.env.local` (it is not saved in
   Git) with your PC's address:
   ```
   EXPO_PUBLIC_API_URL=http://192.168.1.20:5080
   EXPO_PUBLIC_WEB_URL=http://192.168.1.20:5173
   ```
5. **Install Expo Go** on each phone: Google Play Store (Android) / App Store (iPhone), "Expo Go" by Expo.
6. **Check the phone reaches the server**: on the phone's browser open `http://192.168.1.20:5080/health/live`
   → it shows `Healthy`. If not: firewall rule, Private network, same Wi-Fi, server started with option B.

### 6.2 Start an app
Server running with **option B** (§3). New terminal:

```bash
cd /c/KaamKaaj/Frontend/mobile
npm start -- --clear                   # customer app
```

or, for the provider app (workers and companies):

```bash
cd /c/KaamKaaj/Frontend/mobile
npm run provider -- --clear --port 8082
```

A QR code appears in the terminal.
- **Android**: open Expo Go → *Scan QR code*.
- **iPhone**: open the normal **Camera** app, point it at the QR code, tap the banner. Allow Expo Go to find devices
  on the *local network* when asked.

The first load takes a minute or two. Shake the phone (or press `m` in the terminal) for the Expo menu; *Reload*
there after changes. To run **both apps at once**, start both commands in two terminals (ports 8081 and 8082) and
switch between them in Expo Go's list.

### 6.3 What Expo Go can and cannot show
- Works: every screen, sign-in, booking, photos (camera and gallery, asked when you tap), location pin, chat and live
  updates, notifications list inside the app, English / Nepali.
- Not in Expo Go: **real push notifications** (they need the owner's Expo and Firebase set-up, KI-034) and the
  **online payment return** to the app (the test payment page cannot jump back into Expo Go). Test online payment on
  the website instead; use **cash** in the apps.
- The app name and icon are Expo Go's, not ours. Real apps with our name and icon come with the store builds
  (`DEPLOYMENT_GUIDE.md` §3.3).
- If Expo Go says the project's **SDK version is not supported**, Expo Go in the store has moved to a newer Expo
  version. Then Android can use a development build instead (`Frontend/mobile/maestro/README.md`, "Building the apps"),
  and iPhone has to wait for the Apple account (§8). Say so and it gets sorted.

---

## 7. Test accounts (sample data, development only)

All numbers are fake; type them without `+977`. Codes come from `dev-sms.txt`.

| Who | Phone | Use it for |
|---|---|---|
| Any new customer | e.g. `9800000201`, `9800000202` … | a fresh customer: name, terms, then booking |
| Sita S. (sample worker) | `9800000101` | worker: jobs, profile, earnings |
| Hari T. (sample worker) | `9800000102` | worker |
| Maya G. (sample worker) | `9800000103` | worker |
| Ramesh (admin of "Sample Cleaners (sample)") | `9800000111` | company: inbox, assigning jobs, team, inviting |
| Bikash, Sunita, Gita (company members) | `9800000112`, `9800000113`, `9800000114` | company member's jobs |
| Your admin | your email + password + code | admin website (§5) |

Sample catalog: categories Plumbing, Electrical, Cleaning (all "(sample)"), services such as *Tap repair*, *Ceiling
fan fitting*, *Home cleaning per hour*. Sample area: "Sample Metro", wards 1–5. Choose these when booking.

Online payment uses the **test payment company**: a fake checkout page on this PC, no real money.

---

## 8. iPhone: the honest status

The apps are one code base for Android and iPhone, so the iPhone version is the same app — but it has **never been
opened on an iPhone**. Expo Go (§6) is the first real look. A proper iPhone app (our name and icon, push
notifications, TestFlight, App Store) needs an **Apple Developer account** (USD 99 a year) and Expo's cloud build;
it cannot be built on Windows. Note anything that looks different on the iPhone so it can be fixed.

---

## 9. What to try (tick as you go)

Do these in order the first time; each line names who does it.

**Customer (website and customer app)**
- [ ] Sign in with a new number, enter your name, accept the terms, confirm 18+.
- [ ] Search a service, open a worker's profile, look at reviews.
- [ ] Book *Tap repair* for tomorrow at an address in Sample Metro, with a problem description and a photo.
- [ ] See the booking under *Bookings*; cancel a second test booking and read the fee message.
- [ ] Ask for quotes for *Bathroom refit* from several workers.
- [ ] Switch language to Nepali and back.

**Worker (Sita on the website `/work`, or the provider app)**
- [ ] See the new request, accept it.
- [ ] Next steps: *Start travel* → enter the customer's **arrival code** (shown on the customer's booking) → *Start
      work* → hand in with a photo → customer gives the **completion code** or confirms in the app.
- [ ] Chat with the customer from the job; send a photo.
- [ ] Record **cash**; the customer confirms the amount; see the receipt.
- [ ] Profile: rates, areas, hours, a day off, on / off duty.
- [ ] Answer a quote request with a price.

**After the job (customer)**
- [ ] Leave a review; the worker replies (website, *Reviews*).
- [ ] *Report a problem* on a job or *Contact support*; follow the case.
- [ ] Pay a job **online** on the website with the test payment page.

**Company (Ramesh)**
- [ ] A booking for "Sample Cleaners" arrives in the company inbox; assign it to Bikash.
- [ ] Bikash signs in (provider side) and does the job.
- [ ] Invite a new member; see the team list.

**Becoming a worker**
- [ ] With a new number: *Work with us* → fill in the steps (ID photos, services, rates, areas, hours) → send.
- [ ] Admin website: *Verification queue* → approve or ask for changes. The applicant sees the result.

**Admin website**
- [ ] Dashboard cards; Users, Providers, Bookings lists; open a booking.
- [ ] Cases: open the case from above, reply, resolve it.
- [ ] Catalog: add a category and a service, set price range and commission.
- [ ] Settings: areas on / off, reason lists, data keeping; Staff: add a support agent (link in `dev-email.txt`).
- [ ] Reports: *Pilot metrics* and *Bookings*, download CSV. Audit log shows what you did.

**Phone-only checks**
- [ ] Camera refused, then allowed from the phone's settings; photo from the gallery.
- [ ] "Use my current location" for an address pin.
- [ ] Turn Wi-Fi off in the middle of something: the app says it is offline; turn it on again.
- [ ] Send the app to the background and come back; close and reopen it — still signed in.

Write down anything wrong or confusing with: what you did, what you expected, what happened, a screenshot, and which
device. Those notes become the fix list before the real pilot.

---

## 10. Problems and fixes

| Problem | Fix |
|---|---|
| `node --version` says v18, or `npm run dev` fails with a syntax / engine error | You skipped §2 in this terminal. |
| Visual Studio: "NU1900 … Unable to load the service index for source https://api.nuget.org" | Fixed on 2026-12-25 (pull the latest code): it now shows as a yellow warning, not an error. It only means this PC could not reach nuget.org to check packages for known problems; the build still works. |
| Server does not start: "connection" or "login failed" | SQL Server is stopped: Start → *Services* → **SQL Server (SQLEXPRESS)** → Start. |
| Port already in use (5080, 5173, 5174, 8081) | That piece is already running in another terminal or in Visual Studio; stop the old one. |
| Website shows "Can't reach the server" | Start the server first (§3). |
| No code in `dev-sms.txt` / "too many codes" | Check the right file (§3); wait an hour or use another number (5 codes per number per hour). |
| Phone: Expo Go can't connect / spins for ever | Same Wi-Fi; firewall rule and Private network (§6.1); PC address unchanged (`ipconfig`); restart with `--clear`. |
| Phone app opens but every screen says it can't reach the server | `.env.local` address wrong or the server started without `-- --urls "http://0.0.0.0:5080"`; restart the app command (with `--clear`) after changing `.env.local`. |
| Booking says too many requests | The server allows 10 booking requests per person per hour; restart the server to reset. |
| Admin sign-in fails after the automatic tests were run | Run `create-first-admin` again with a new email and phone (§5). |
| Want a clean start for test data | Ask; the development database can be restored from a backup (`Database/Operations`). |

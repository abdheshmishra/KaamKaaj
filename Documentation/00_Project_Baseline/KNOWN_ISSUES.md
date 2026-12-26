# KNOWN_ISSUES — Worker Marketplace

Open bugs, risks, blockers and workarounds. Close an item by moving it to "Resolved" with the date and evidence.

## Open

### KI-061 | 2026-12-26 | Medium — .NET 9 no longer gets security updates
Microsoft's support for .NET 9 ended on 10 November 2026. Fine for testing; before real users the server should move to .NET 10
(long-term support). Needs an owner decision, because D-031 pins .NET 9 and says not to install .NET 10 on this PC.

### KI-060 | 2026-12-26 | Medium — WhatsApp: what is not finished or not proven (D-131, D-132)
- The owner's 60-day token is saved and Meta accepts it (26 Dec 2026). No message of ours has been sent through Meta yet.
- **Sign-in codes are blocked on the Meta test account** (26 Dec 2026, tried twice): Meta refused to create `wm_sign_in_code` with error 10
  "This WhatsApp business account does not have permission to create message template", while the 9 booking texts were taken (PENDING).
  Probably needs a verified business; Meta's pages don't say so. They do say codes must use this kind of template. The trial
  server uses the fixed code 123456 instead (D-134); real use still needs this solved.
- Meta says "accepted" before it delivers. A number without WhatsApp can fail afterwards, and we don't hear it: that needs a
  webhook. Such a person can't sign in, and there is no SMS fall-back.
- 2026-12-26: Meta's own "Hello World" reached the owner's phone from the test number. Our texts are not tried yet.
- The owner wants their own number and company name instead of the +1 555 test number (WHATSAPP_SETUP.md 6): needs a number that is not on
  WhatsApp, a card at Meta and business verification. The name shows in chats only after Meta has verified it.
- No way yet for a person to turn booking messages off; the terms should mention WhatsApp (KI-059).
- The trial server (TEST_HOSTING.md) was only run on this PC as the finished package, not on the real host.
- The free site and database exist (kaamkaaj-test.runasp.net, db90773) but are empty. The host turns https on only
  after the upload (ticket V32E-Y62W-L97J, answered 26 Dec 2026).
- The trial server accepts the code 123456 for every number: no real people, papers or money there (D-134).
- On the trial server the admin portal and the website share one sign-in cookie: use a private window for one of them (D-133).

### KI-059 | 2026-12-25 | Medium — Pilot readiness: what waits for the owner (D-130)
Step 11.7 is prepared; these finish it (`07_Deployment/PILOT_CHECKLIST.md` §1–§3):
- Legal texts: the owner's Terms of service, Privacy policy and provider agreement go into the server's `Legal`
  folder with their versions in the `Terms` settings. Until then the help pages say "being prepared" and the server
  warns at start-up.
- Wards: `Database/SeedData/areas-kathmandu-valley-DRAFT.csv` is **not verified** (prepared from general knowledge).
  The owner checks it against the official list, then it is loaded with `import-areas` and the pilot wards are switched
  on. It was loaded only into the throwaway `WorkerMarketplace_Race` database here, never into the dev database.
- Catalog content, Nepali reason labels, staff accounts, the pilot group and dates, the contacts table.
- Data keeping (OD-09): documents of rejected applications and booking photos are kept for ever until the owner sets
  periods (Admin → Settings → Data keeping). Chat text, case evidence and payments have no limit; a limit needs a new
  decision.

### KI-058 | 2026-12-24 | Medium — Production: what step 11.6 could not finish (D-129)
- No real server, domain or certificate yet (OD-19, OD-01). The deployment guide is written but not yet followed
  end to end on a real host.
- No SMS company adapter (OD-15): in production nobody can sign in (customers, workers, or staff, whose sign-in also
  needs a phone code) until one is added.
- iPhone builds and store uploads need the owner's Apple, Google Play and Expo accounts. Only the Android build was
  made here: a signed APK of the customer app, for one processor type, with a throwaway key.
- Local Android builds on this PC still need the short `C:\wm` folder and the C++ folder trick (long paths off).
- The API must run as a single copy (in-memory limits and live updates); more copies need shared storage for both.

### KI-057 | 2026-12-24 | Medium — Operations: what step 11.5 could not finish (D-128)
- The backup and health checks are not scheduled anywhere yet: there is no real server (OD-19). Set them up in 11.6 /
  12 as in `07_Deployment/OPERATIONS.md`, then do one restore drill on the real server and record it.
- How an alarm reaches a person (e-mail from the scheduler, or an outside uptime service) is chosen with the hosting.
- The contacts table in OPERATIONS.md section 5 is empty (owner).
- There is no switch to hide online payment while the payment company is down; customers must be told to choose cash.
  Add a setting if the pilot shows it is needed.
- No point-in-time restore (simple recovery model): up to 24 h of data can be lost, within the pilot RPO.

### KI-056 | 2026-12-24 | Low — Speed: what is left after step 11.4 (D-127)
- At stress pace (about 3× the pilot, everything on one laptop), worker search is 929 ms and free times 594 ms at
  the 95th percentile (pilot pace: 108 / 91 ms). Look again on the real server, with the load script on another
  machine.
- The "status list as a parameter" pattern is still in admin pages, background timers and payment queries. Change
  them to `EF.Constant` if one shows up as slow.
- SQL Server Express uses at most 4 cores and 1.4 GB of memory for its cache. Plan the production edition with the
  hosting (step 11.6 / 12).
- Website first screen: 1.8–1.9 s, 2.9 s on the very first visit after the API started (limit 3 s). If the site
  grows, make the first download smaller first.

### KI-055 | 2026-12-24 | Low — Accepted package advisories in the phone app (D-126)
- `css-select` and `domutils` (high: slow on deeply nested HTML or CSS) come in through `react-native-svg` 15.x, and
  no fixed version exists there yet. The app draws only its own icons, so no outside document reaches them. CI
  accepts exactly these two by name (`ci.yml`, phone app job). Remove them from that list when `react-native-svg`
  updates. 23 moderate advisories are in test and build tools only.
- The two websites still need their content security policy and other headers from the web server that will host
  them (step 12; header text in ENVIRONMENT_SETUP "Hosting notes").

### KI-054 | 2026-12-24 | Low — Left over from the Phase 10 exit check (D-123)
- Each run of the admin browser checks (`Frontend/admin`, `npm run e2e`) leaves test data in the dev database: a
  new approved worker "Bikash R." offering only "House wiring check (sample)", a sample cash booking with Sita and its
  resolved dispute, and a restriction on Maya that is lifted again. Harmless in development; the other checks never
  search that service.
- The checks need an active staff account with every permission (`WM_ADMIN_EMAIL` / `WM_ADMIN_PASSWORD`); the
  backend tests can deactivate staff, so recreate the dev admin if sign-in fails. A saved sign-in is reused; staff
  codes are limited to one a minute.
- `maestro/account-status.yaml` expects the sample customer to be restricted for "Repeated cash mismatches" first
  (done through the admin site or API, then lifted); it is not part of `run.sh`.
- The customer website's generated API types (`Frontend/web/src/api/schema.d.ts`) are far behind the server (about
  10,000 lines); the site uses its own hand-written types, so nothing breaks. Regenerate when the website next
  changes an API call.
- Running `dotnet test` after the browser checks once failed one sample-data test because an earlier version of the
  KYC check approved an ID change for Hari and renamed him; the check now uses a new applicant and Hari's name was put
  back in the dev database.

### KI-053 | 2026-12-24 | Low — Admin website gaps after step 10.8 (D-122)
- ~~A draft payout run can't be cancelled or prepared again~~ — "Cancel run" added: a cancelled draft frees its week
  (D-123). (A local run for 4–10 Dec 2026 was made and closed during the browser check; it has no lines.)
- Refund recovery from a provider shows only as "recovered so far / left" on the refund page; there is no list of
  recoveries.
- Reconciliation with a real payment company report can't be tried until OD-03b (the test payment company sends no
  report, so "Compare a day" says no report was received).
- Not tried in the browser to keep local data intact (covered by screen tests and server tests): switching an area
  off, adding or editing a reason, adding / deactivating a staff member, recording a cash commission payment (no
  provider owes any locally), recording a transfer on a run with lines.

### KI-052 | 2026-12-24 | Low — Admin website gaps after step 10.7 (D-121)
- Support agents can't open booking photos or case evidence files (only staff with `disputes.view` can); they see
  the file list only. Decided in 10.9: keep it so for the pilot (D-123).
- Photos on the booking page can't be opened there (the booking response gives the internal file number, not the
  public one); admins open them from the case's "Booking evidence" tab.
- ~~The refund approval panel (AD-11 refunds) and the payment / payout screens come in 10.8.~~ Done (D-122).
- The KYC decision page uses one server list for both "request changes" and "reject"; "under 18" and "duplicate
  account" are offered for rejection only (a fixed rule in the page).
- ~~The older admin shell test uses a permission name that doesn't exist~~ — fixed (D-123).

### KI-051 | 2026-12-24 | Low — Admin website gaps after step 10.6 (D-120)
- ~~Dashboard cards other than "Pending verification" show as text~~ — cases, bookings and fraud flags link to their
  lists now (D-121); payment and payout cards link to reconciliation and provider balances (D-122).
- Category icons and service images can't be uploaded from the admin site yet; the service card preview (AD-05) is
  not shown. The server's catalog has no "booking types this category allows" field, so every type is offered.
- The services list filters by name in the browser (the list is small); the server's name filter is not used.
- ~~No browser end-to-end checks for the admin site yet~~ — added in 10.9 (D-123).
- The dev-only cookie rename (`rt_admin`) must not be relied on in production: the admin site needs its own host
  there (Phase 12 deployment).

### KI-050 | 2026-12-24 | Low — Settings, reports and events gaps after step 10.5 (D-119)
- Review, dispute, chat and no-show windows are still fixed in the code (shown read-only on the settings page); making
  them settings needs their static checks changed.
- Settings saved on one server reach other servers within a minute (in-memory copy), not instantly.
- `quote-request-started` is never recorded: nothing reaches the server before the request is sent. The pilot report
  shows it as 0.
- Area, category and provider filters on the pilot report apply to completed bookings only (events carry no area).
- Customers are told about a disabled area only in the app (no SMS).

### KI-049 | 2026-12-24 | Low — Fraud flag gaps after step 10.4 (D-118)
- ~~Rule limits are constants~~ — now settings in the trust group (D-119).
- Wrong sign-in codes count only for numbers that already have an account; codes for a new number (sign-up) have no
  person to flag.
- Staff are not told when a rule raises a flag (no staff notification list, KI-048); they see it in the flag list
  and the dashboard count.

### KI-048 | 2026-12-24 | Low — Case handling gaps after step 10.3 (D-117)
- Staff get no notifications: an agent is not told about a case assigned to them, admins are not told about an
  escalation. They see these in their queues (tabs "mine", "escalated"). Needs a staff notification list.
- Cash recorded by the worker but not yet confirmed counts as paid: a refund on it answers
  `OUTCOME_NOT_APPLICABLE` until the cash is settled, and a price reduction is not offered.
- A completion follow-up case is not closed by itself when the customer later confirms the work; an admin closes it.
- "Request information" says who it is for at the start of the message ("For the customer: …"), because case
  messages have no recipient field; both parties can read it.

### KI-047 | 2026-12-23 | Low — Admin booking pieces waiting for later steps (D-116)
- Unpaid cancellation fees do not yet block the customer's new bookings (FR-CAN-007); this was already open for
  customer cancellations (Phase 4) and now also applies to admin cancels. Paying the fee works.
- Customers whose provider is suspended without a safety cancel are not told (their bookings simply carry on); cancelled
  bookings are announced as before.
- ~~The 48 hours before manual completion are a constant~~ — now the setting `completion.followup-hours` (D-119).

### KI-046 | 2026-12-23 | Medium (before launch) — No email service for staff links (D-115)
- New staff, reactivated staff and password resets get their link by email. No email service is chosen yet, so
  outside Development these actions answer 503. Development writes the emails to `%TEMP%\WorkerMarketplace\dev-email.txt`.
- Owner: choose an email service (like the SMS gateway, OD-15). Until then the first admin is made with the setup
  command, which prints the link.

### KI-045 | 2026-12-23 | Medium — Real online payments not built yet (step 9.9 deferred, D-113)
- The owner has no eSewa / Khalti merchant or sandbox account yet (OD-03b). Online payments work only with the
  Development test gateway; a real adapter is step 9.9. Nothing else in Phase 9 changes when it comes.
- Legal review before any real money is still open (KI-038).
- Test data left in the dev database by the exit check: bookings WM-15142…WM-15147 (Maestro) and the Playwright
  bookings, plus WM-14988 / WM-14989 with an online payment still waiting. Harmless in development.
- The server keeps the booking-request limit (10 per person per hour) in memory: running the full Playwright suite
  twice in an hour hits it (429 RATE_LIMITED on POST /bookings); restart the local API between runs.

### KI-044 | 2026-12-23 | Low — Payment screens: what step 9.8 leaves for later (D-112)
- eSewa-style payment pages (posted form) can't be opened from the apps yet; the app tells the customer to use the
  website. Comes with the real adapter in step 9.9 (OD-03b).
- The app shares the receipt as text only; no PDF in the apps.
- Online payments stay blocked for 15 minutes (`Payments:CheckoutMinutes`) after a started payment that was not
  finished; the customer sees "still checking … try again in a few minutes" or can pay in cash.
- (Done in the 9.10 exit check, D-113: Playwright `e2e/payments.spec.ts` and Maestro `maestro/payments.sh`.)

### KI-043 | 2026-12-23 | Low — Reconciliation: what step 9.7 leaves for later (D-111)
- The real report format waits for OD-03b (eSewa or Khalti); only the test company's report exists.
- A correction changes only the ledger, not the item's amount or the commission row; an online item paid with the
  wrong amount stays unpaid until staff decide (there is no "accept online amount" resolution in the design).
- Refunds in the company's report are not compared yet (only completed payments).
- `GET /admin/ledger` and the AD-01 dashboard card wait for the Phase 10 admin screens.

### KI-042 | 2026-12-23 | Low — Payouts: what step 9.6 leaves for later (D-110)
- Providers are not yet told about payouts, failures or account decisions: notifications are booking-based; they come
  with the Phase 10 notification work. Audit rows are written now.
- No recoveries list or "provider owes more than this week's earnings" collection screen; recovery not covered by a
  payout simply waits for the next one.
- Payout lines are worked out per provider in memory — fine for MVP sizes.
- Approving a run whose figures changed means cancelling and preparing it again; there is no "cancel run" endpoint
  yet, so a changed Draft stays until the next week (Phase 10 screen will add it).

### KI-041 | 2026-12-23 | Low — Refunds and exceptions: what step 9.5 leaves for later (D-109)
- Refund requests are created only by code until the dispute resolution screen (Phase 10) calls `RequestAsync`.
- Refund recovery shows as "PendingRecovery" until payouts (step 9.6) deduct it; `recoveredSoFar` is 0 until then.
  (Step 9.6: payouts now deduct it.)
- The reconciliation list, `CorrectWithReversal` and If-Match on resolving come with step 9.7. (Done in step 9.7.)
- Refund list filters for route / recovery / dates and `GET /admin/ledger` are not built yet (Phase 10 screens).

### KI-040 | 2026-12-23 | Low — Provider money: what step 9.4 leaves for later (D-108)
- Account numbers are checked as 6–20 digits; a per-bank length list does not exist yet. Wallet payouts wait for
  OD-03b.
- The "Payout account changed" security notice is not sent yet: notifications are booking-based; it comes with the
  admin account review (step 9.6) or Phase 10. The audit row is written now.
- Earnings are worked out per request in memory (at most a year, one provider) — fine for MVP sizes; revisit if a
  provider has thousands of jobs a year.
- Each environment needs its own `Payments:AccountKey`; losing it makes stored numbers unreadable (back it up with
  the host's secrets before go-live).

### KI-039 | 2026-12-23 | Low — Payment pieces waiting for later steps (D-106)
- The fraud flag "repeated cash mismatches" (FR-TRS-004) is not raised yet: the fraud-flag table comes with the
  Phase 10 admin tools. Mismatches are already listed as Open reconciliation exceptions.
- Admin cancellations marked customer-caused (L-1v) arrive with the Phase 10 admin booking tools; the charge code
  (`BookingCharges.OnCancelledAsync`) is ready for them.
- Online payments: return addresses for the real website and app hosts are not configured outside Development, and
  the test gateway works only in Development — both are settled with the real payment company in step 9.9.

### KI-038 | 2026-12-23 | High (before real money) — Payments: owner decisions and the legal review (D-104)
- Online money waits in the platform's merchant account until the weekly payout: collecting for providers. Before any
  real money is taken: legal review and an authorised payment partner (PROJECT_CONTEXT, D-008, ROADMAP Phase 9 exit).
- OD-03b: eSewa or Khalti, with the owner's merchant / sandbox account. Until then a test gateway (Development only).
- OD-04b: fee amounts and whether a visit fee is refunded when the job goes ahead; VAT and tax invoices (OD-04).
- How the platform actually sends weekly payouts (bank or wallet transfers by hand, recorded with a reference).

### KI-037 | 2026-12-23 | Low — Seen in the Phase 8 exit check (D-103)
- The development builds of the apps show React Native's warning bar ("Open debugger to view warnings") on the chat
  and other screens; the warning itself was not read (no log on the emulator). Release builds don't show the bar,
  but find and fix the warning before Phase 11.
- The emulator stalls ("System UI isn't responding") when other heavy work (Gradle, unit tests) runs at the same
  time: run the Maestro set alone; tap "Wait" if the dialog appears.
- The dev database keeps the outbox rows the real server had not sent when it was stopped; the next start sends
  them. Server tests now ignore them.

### KI-036 | 2026-12-23 | Medium — Map tiles: OpenStreetMap's public tiles are for development only (D-102)
- The website map loads tiles from tile.openstreetmap.org, whose usage policy does not allow a production app's
  traffic. Before launch: choose a tile provider (or the owner's key) and change the one address in
  `Frontend/web/src/maps/PinMap.tsx` (D-095). The apps have no map (pin from the phone's location, "Open in maps").
- No search by place name (no geocoding, D-095); the pin is placed by hand or from the current location.

### KI-035 | 2026-12-23 | Low — Notifications, live updates and chat: limits of steps 8.1–8.6 (D-096–D-101)
- Who gets a notification or live update is worked out when the event is sent (normally within 5 seconds), not when
  it happened: someone who joins or leaves a booking in between can get, or miss, that one message.
- Live updates run on one API server: who is connected and who watches which booking is kept in that server's
  memory. A second server needs a shared store (SignalR backplane, e.g. Redis) — not approved yet; decide before
  running more than one API server.
- Not done yet from API §13: removing a suspended user's or deactivated member's open connections (they keep
  receiving until they reconnect, at most one access-token lifetime; they still can't open anything); a rate limit
  on `JoinBooking`; `BookingFilesAdded` and `PaymentStatusChanged`. (`NotificationsRead` and the chat events were added in step 8.5.)
- Real phone pushes still need the owner's Expo / Firebase accounts (KI-034). The website (8.3) and the apps (8.4)
  show notifications and live updates; the apps only while on screen (no connection in the background, D-099).
- Website (D-098): no "offers and news" switch and no `/me/notification-settings` endpoints (no such messages exist
  yet); add both before any marketing message is sent (FR-NOT-005).
- Chat (D-100): no live `ChatStateChanged` when the 7 days after completion run out (an open chat page finds out
  when it next sends or reloads); how long chats are kept is still open (OD-09) — nothing is deleted; reported
  messages wait for the support tools (Phase 10). The chat events are sent from the request, so a server restart in
  that moment can miss one live update (the message itself is saved and the push still goes through the outbox).
- Critical SMS (D-101): only Development sends them (to the dev SMS file); every other environment has no gateway
  (OD-15) and queues none — an event from before a gateway is added never gets its SMS later. No link in the text yet.
  No per-person daily SMS limit (four event types per booking at most).

### KI-034 | 2026-12-21 | Low — Mobile apps: what step 7.1 leaves for later (D-086)
- ~~No Android SDK, Java or emulator on this PC yet.~~ Done in step 7.7 (D-093): Java 17, the Android SDK, an Android
  16 emulator and Maestro are installed; both apps run on the emulator and the Maestro checks pass. Still open: the apps
  must be built from the short folder `C:\wm` because Windows long paths are off (turning them on needs an
  administrator: `LongPathsEnabled` = 1); the emulator sometimes drops off adb under load (fewer problems with
  4 cores and 4 GB); the "Please wait" dialog (D-092) could not be made to appear on the emulator (the API answers
  too fast), so it is checked by app tests only.
- Phase 7 exit (D-094) is met for Android only. iOS builds need the owner's Apple Developer account (EAS Build). Push (step 7.6, D-091) is built and tested, but no
  message has reached a real phone yet: that needs the owner's free Expo account (project id → `EAS_PROJECT_ID`), a
  free Firebase project for Android, a development build (Expo Go can't receive push on Android) and, for iPhone, the
  Apple account. Until then the apps don't offer notifications. Checked so far: the API endpoints, sign-out turning
  push off, and Expo's real service answering a made-up address (PROGRESS_LOG session 56).
- Inviting and removing team members is website-only for now (D-089). Company documents can be sent as photos in
  the app; PDFs only from the website (D-090). Terms and privacy are plain text on the sign-in screen (no links yet);
  the provider agreement opens on the website.
- Team and assign screens (website and app) never mark the admin's own row "You": `GET /company/members` has no
  `isMe` field (checked 2026-12-22 as Ramesh; the screens expect one). Small API addition; not blocking.
- ~~Photo picking and upload checked by tests only.~~ Checked on the Android emulator in step 7.7 (camera refused
  and allowed, gallery photo uploaded on the booking form; D-093). In the browser view the gallery picker still
  can't be driven by the checking tool (PROGRESS_LOG session 55).
- A screen opened by its address while signed out shows "Something went wrong" instead of the sign-in card (only the
  tab screens and a few account screens show the card). Seen in the browser view, where a reload signs out.
- After cancelling, the booking screen can show the old status for a moment before it re-loads (seen once in the
  browser view; it corrects itself within a second).
- In the browser view the sign-in is forgotten on page reload (secure storage is phone-only); on phones it is kept.

### KI-033 | 2026-12-21 | Low — Small things seen in the Phase 6 exit check (D-085)
- Opening the assign page of a finished company job says the member can't be changed because travel may have
  started; the job is in fact finished. The page is only reached by typing its address (finished jobs have no assign
  link). Action: give finished and cancelled jobs their own wording when the assign page is next touched.
- Each browser test run leaves one completed and one cancelled "E2E check" booking for Sita S. (sample) in the dev
  database (as D-075 does for the customer). Harmless; clear dev data before any demo if needed.

### KI-032 | 2026-12-21 | Low — Reviews received: what step 6.7 leaves for later (D-084)
- No notice when a new review arrives ("New review" push or message): notifications come in Phase 8.
- Hiding and showing reviews and replies (with a reason) is for the admin tools (Phase 10); until then the "hidden"
  marks can only be seen with data changed in the database.
- The team list still sends no rating for each member (`ratingAverageOnJobs` is always empty), so CO-03 shows none.
  Action: fill it from the member's visible reviews when the team page is next touched.

### KI-001 | 2026-11-30 (updated) | Risk, no longer blocking — building on .NET 9 instead of .NET 10 (D-031)
Not blocking: Phase 2 will use the installed SDK 9.0.101, pinned by `global.json`. Remaining risk: .NET 9 support is
ending/ended (Nov 2026) and 9.0.101 is an early patch. Upgrade to .NET 10 LTS when allowed (change `global.json`
and `<TargetFramework>`), ideally before the pilot (Phase 11).
Original note:
Installed SDKs: 5.0.408, 6.0.321, 9.0.101. Baseline targets .NET 10 LTS.
Action: install the .NET 10 SDK (https://dotnet.microsoft.com/download), then confirm with
`dotnet --list-sdks`. Fallback if blocked by IT policy: use .NET 9 temporarily and record a decision.
Note: PowerShell is blocked by group policy on this machine; commands are run in Git Bash.

### KI-002 | 2026-11-30 | RESOLVED 2026-12-01 for development — the API uses `WorkerMarketplace_Dev` on 192.168.9.85 (KI-006 still applies); no local instance
Evidence: `/health/ready` returned `{"status":"Healthy","checks":{"database":"Healthy"}}` against the dev database.
Original note:
- `sqllocaldb` exists (instances `MSSQLLocalDB` v13.1 = SQL 2016, and `ProjectModels`), but
  `sqllocaldb start MSSQLLocalDB` fails: "SQL Server process failed to start".
- No default instance on `localhost`.
Action options: (a) install SQL Server 2022 Developer Edition (preferred) + SSMS; or (b) repair/recreate
LocalDB (`sqllocaldb delete MSSQLLocalDB` then `sqllocaldb create MSSQLLocalDB`) with a newer LocalDB;
or (c) SQL Server in Docker. Record the chosen instance in `07_Deployment/ENVIRONMENT_SETUP.md`.

### KI-004 | 2026-11-29 (updated 2026-11-30) | Risk — Remaining open business decisions
Most were answered on 2026-11-30 (D-010…D-026). Still open (SRS §13.2): OD-01 brand, OD-03b eSewa vs Khalti,
OD-04b visit fees / materials / VAT and invoices, ~~OD-06b~~ (answered 2026-12-09, D-060),
OD-09 data retention (legal), OD-15 SMS gateway. Also still needed: provider agreement/liability terms and
app store developer accounts.

### KI-005 | 2026-11-30 | Risk — Provider coverage and off-platform deals
- Launching across the whole Kathmandu Valley (D-021) may leave some areas with too few providers, giving
  "no providers available" results. Mitigation: recruit by category and area before launch; admin can disable
  areas with no coverage; measure fulfilment rate per area.
- Sharing phone numbers after acceptance (D-017) makes it easier for customers and providers to arrange
  future jobs off the platform. Mitigation: monitor repeat-booking rate; hide numbers after completion;
  consider masked calling later.

### KI-006 | 2026-11-30 | Medium — Proposed SQL Server is a shared UAT server with a sysadmin login
**Update 2026-12-13 (D-065):** on the new PC development uses a local SQL Server 2022 Express with Windows sign-in, so
the shared server and its sysadmin login are no longer used from here. The points below still apply if anyone goes back
to 192.168.9.85.
Owner supplied `192.168.9.85` (`CCOMS-UAT`), login `sanima`, database `SwiftVerification`. Connection works.
Concerns before using it for Phase 2:
- DONE 2026-11-30: separate database `WorkerMarketplace_Dev` created (empty, SIMPLE recovery). Migrations must
  target only this database; `SwiftVerification` is never used.
- The login is **sysadmin** on a shared server; a mistake could affect other databases. Prefer a dedicated
  login that owns only `WorkerMarketplace_Dev` (db_owner there, nothing server-wide).
- SQL Server 2016 reached end of extended support in July 2026. Check EF Core 10 provider compatibility
  with SQL Server 2016 (compatibility level 130) in Phase 2; SQL Server 2022 is preferred if available.
- The password was shared in chat and is weak; it must never be committed (use `dotnet user-secrets`).
  Ask the DBA to rotate it or issue a dedicated login.
- Confirm with IT/DBA that using this office UAT server for this project is permitted.

### KI-007 | 2026-11-30 | RESOLVED 2026-11-30 — company booking capacity (DR-01): rule accepted as FR-COM-019 (D-034)
The SRS doesn't say how many bookings a company may hold at the same time. Proposed rule in DATABASE_SCHEMA §7:
a company can accept a booking only if at least one active, on-duty, available member exists for that slot.
Must be decided before Phase 4 (booking engine).

### KI-022 | 2026-12-13 | Low — Dispute pieces waiting for later modules (D-064)
- Done since: reading and answering cases (Phase 5), notifications and live events (Phase 8), payout holds
  (Phase 9), resolving and rejecting disputes and the 48-hour follow-up case (step 10.3, D-117).
- Still open: the `problem-report` list has no Nepali labels (KI-016) and still offers "No-show", which really belongs to the
  separate no-show report.

### KI-023 | 2026-12-15 | RESOLVED 2026-12-24 — No test sends two accepts at the very same moment (D-066; race tests D-125)
The double-booking protection is tested piece by piece: every accept locks the provider's calendar in a transaction,
a second accept is refused, and the database refuses a second job for the same worker or member at the same start time.
The test set-up runs each test inside one database connection, so two requests can't truly run at once.
Action (Phase 11 QA): add a load-style test with separate connections against a throwaway database.

### KI-031 | 2026-12-20 | Low — Company portal: small gaps left after step 6.6 (D-083)
- The admin reads a member's extra-work note but not the photos sent with it (the job detail carries the note only).
  Action: show the photos too when the admin price page is next touched (needs the flag photos in the job detail).
- RESOLVED 2026-12-21 (6.8, D-085): switching to provider mode from a page that asked for it now stays on that page.
- One backend test depends on the shared development data: `DevSampleDataTests.Sample_workers_can_be_found…`
  expects all three sample workers free tomorrow at 10:00, but an old test booking of Sita's (WM-11505, in progress)
  held that time, so it found 2 (355 of 356 passed). Not a code fault. 2026-12-21: passes again (359 of 359) because
  that day has passed, but any new sample booking for "tomorrow 10:00" can break it again. Action: make the test pick
  a time with no sample bookings in 6.8. RESOLVED 2026-12-21 (D-085): the test now tries 3 days × 5 hours until all
  three are free.

### KI-030 | 2026-12-20 | Low — Gaps found while building doing-the-job pages (D-082)
- Providers can report a problem only after the job is completed (API rule). There is no provider report for a
  customer who doesn't show up or doesn't confirm handed-in work; "Contact support" is the way for now. Action: owner
  to decide if providers need a no-show report (would need a backend change).
- The support pages work in provider mode, but "My cases" links back to the customer Account page and a case's
  booking link opens the customer booking page (shows "switch mode"). Action: give them provider links in 6.6 or 6.8.
- ~~The company member "extra work needed" page is unit-tested only.~~ Tried 2026-12-20 (6.6, D-083): member Bikash
  flagged extra work on WM-11590, the admin read the note, sent a price, and the job left "Needs action".

### KI-029 | 2026-12-20 (updated) | Low — Some in-job price pages not yet tried in the browser (D-081, D-082)
- 2026-12-20: extra work price tried end to end in the browser (sent, hand-in held while it waited, customer approved,
  total rose). Still only unit-tested: the price after inspection (needs an inspection booking) and the on-site price
  for "starting from" services (no sample service is priced that way). Action: try them in the 6.8 exit check.
- Browser tests (2026-12-20): the screen-size test (63 page visits) can also run past its 4-minute limit on a slow
  run; it passed when re-run alone (1.6 m). Action: raise its limit or split it in Phase 11.
- Browser tests: the slowed-network loading test can time out on the customer quote form when Playwright has to
  start the API itself (cold start); it passes with the API already running. Action: start the API first, or raise
  that test's wait in Phase 11.

### KI-028 | 2026-12-17 | Low — Providers can't start a name / ID change on the web yet (D-080)
- The API supports an ID-change application (type `IdChange`, personal + documents steps, re-check while staying
  bookable), but the web profile only tells the provider to contact support. Action: add a "Change name or ID" flow
  reusing the sign-up steps, in Phase 6 if time allows or with the mobile app.
- Days off show the day and month but not the year (they are at most a year ahead). Action: none unless owner asks.

### KI-027 | 2026-12-17 | Low — Provider sign-up on the web: parts left for later (D-079)
- Experience evidence (photos of past work, certificates) can't be added on the sign-up services step yet; the API
  accepts it there. The settings API (after approval) has no evidence field, so it can only come with sign-up or an
  ID-change round. Action: add the upload to the sign-up services step when the owner wants it.
- Date of birth uses the browser's date field in AD, not a Nepali (BS) picker. Action: add a BS picker with the
  shared date tools when the owner wants it.
- The home ward and company office ward can only be picked from areas open for service (same list as customers).
  Action: when the full ward list arrives (KI-009), show all wards for addresses.

### KI-026 | 2026-12-17 | Low — Web sign-in starts a provider-only account as Customer (D-078)
- Sample workers from `seed-dev-data` hold only the worker role. A website sign-in still starts them as Customer
  (`SignInService.InitialRole` falls back to Customer), and switching back to Customer later is refused (403,
  "This role is no longer available"), so customer pages can't be used by them. Real sign-ups always get the
  Customer role, so real people are not affected. The web offers only roles a person holds.
- Action (next backend change): either give sample workers the Customer role in `seed-dev-data`, or start a web
  sign-in in the provider role when the person has no Customer role.

### KI-024 | 2026-12-15 | Low — Frontend tools still to settle in later Phase 5 steps (D-067)
- The API type generator (openapi-typescript 7) does not support TypeScript 7 yet, so `npm run api-types` runs it
  through npx with TypeScript 5. It is not a project dependency. Action: switch back when it supports TypeScript 7.
- ~~The Nepali (BS) date converter is not chosen yet.~~ Closed 2026-12-15: `nepali-date-converter` chosen (D-069).
- Node 22 is a portable copy on this PC, not on PATH (D-068). Action: owner may install Node 22 LTS normally later.
- ~~No end-to-end browser test yet (Playwright).~~ Closed 2026-12-17: `npm run e2e` (D-075). Screens the browser
  checks don't open yet because they need a booking in a special state (cancel, check the work, report a problem,
  write a review form, quote on a booking, price approval, confirm step) are covered by the screen tests (Vitest);
  the booking test passes through confirm, check and review. Action: add them when the provider web can set up
  those states (Phase 6).
- Step 5.2 left out: profile photo (C-12; with the uploads work in 5.4, which first needs photo upload), map pin on
  addresses (~~waits for the map provider~~ done in step 8.7, D-102), Contact support / My cases / Pay
  buttons on the account notice (5.7 and Phase 9), Notifications & language screen (C-13, Phase 8). ~~Provider roles
  can't be chosen on the role screen.~~ Closed 2026-12-17: provider mode opens from A-04 (D-078).
- Terms of service and Privacy policy pages say the text is being prepared (KI-013).
- Step 5.3 left out: on the home page, recent bookings and quote requests (with 5.4 and 5.5), notifications (Phase 8),
  the unpaid-fee banner (Phase 9) and the area chip (visitors choose the area on the booking form instead); reviews on
  the provider profile (step 5.6, shows "No reviews yet"); "Get quotes" buttons (5.5); choosing a provider (5.4).
  Category icons show the first letter until an admin uploads icons.
- Step 5.4 left out: changing the payment method, confirming the cash amount and the unpaid-fee block (Phase 9,
  payments); quotes and price approvals on the web (5.5); My cases and case messages (5.7); profile photo (C-12) still
  open. A booking with a reported problem stays under Upcoming until its case is closed (API grouping).
- Step 5.5 left out (D-071): service search inside the quote form; a lower budget figure; a reject reason picker
  (KI-016); Nepali text for the server's "price turned down" message; unpaid-fee and restricted-account banners on
  the quote pages (Phase 9); quote requests on the home page. The sample "Bathroom refit" service got its Rs. 500
  inspection fee by hand in the dev database; `seed-dev-data` does not set it. Action: add it to the sample data
  when the backend is next touched.
- Step 5.6 left out (D-072): the provider's review list and public reply (Phase 6, provider web); hiding reviews
  (admin tools; the rating is worked out again then); the review guidelines link on C-21 (needs the legal texts,
  KI-013); the "How did it go?" notification (Phase 8; the `review.received` outbox message is already written).
- Python is not installed on this PC, so `Database/Tools/add_append_only_triggers.py` can't run here; a Node copy
  of the same steps was used for migration 018. Action: install Python or keep a Node version of the tool.
- Step 5.7 left out (D-073): providers raising cases and company admins seeing company cases (Phase 6); the outcome
  card and full case history (Phase 10, support tools); "case.created" / "case.message" notifications (Phase 8;
  outbox messages are written); case photos open only through the case (signed links), not `/files/{id}/view-link`.
  Case numbers jump in the dev database because test runs use the number sequence too (rolled-back rows keep their
  numbers) — harmless.

## Resolved

### KI-025 | 2026-12-15 | Low — Customer booking API gaps found by the web app (D-070)
- The worker's notes on submitted work are saved only in the status history; the customer's booking detail does
  not return them, so C-18 cannot show them. Action: add them to the customer detail in a later backend step.
- Problem categories: `GET /cases/categories` lists them since step 5.7; the 5.4 problem report page still carries
  its own copy. The history line's reason label comes
  back in English in Nepali mode (e.g. "Poor quality"). Action: list endpoint + Nepali labels (with KI-016).
- `actionNeeded` on booking list items only says "review-available" (step 5.6); for everything else the web app works
  it out from the status.

### KI-021 | 2026-12-13 | RESOLVED 2026-12-15 — This PC had .NET SDK 9.0.100, whose code-style checker is broken
**Resolved:** SDK 9.0.124 installed with winget; `dotnet --version` in the repo → 9.0.124; `dotnet build --no-incremental`
with all code-style checks → 0 warnings, 0 errors, using the unchanged `global.json`.
Only SDK 9.0.100 is installed here; `global.json` asks for 9.0.101 (rolling forward within 9.0.x), so `dotnet` refuses
to run. With 9.0.100 the build's code-style checks report about 1,500 errors in code that built clean on 9.0.101
(rules IDE0022, IDE0008, IDE0046, IDE0055 on long-standing files). Session 33 worked around it with a temporary pin
and `-p:EnforceCodeStyleInBuild=false` (not committed).
Action: install a .NET 9 SDK from the 9.0.1xx band, 9.0.101 or later (https://dotnet.microsoft.com/download/dotnet/9.0),
then check `dotnet --version` in the repo and a clean `dotnet build` from `Backend/`. Needed before the Phase 4 exit check.

### KI-003 | 2026-11-30 | Low — Git identity
Global `user.name` is `11616633`; `init.defaultBranch` is not set globally (repo was initialised with `main`).
Action: set a meaningful name/email for commits if desired (`git config user.name "..."`).
Resolved 2026-11-30: repo-local author set to `abdheshmishra`; default branch `main` exists on GitHub (D-032).

### KI-008 | 2026-12-01 | Low — Office network blocks some NuGet hosts for curl, but `dotnet restore` works
`curl` to `api.nuget.org` times out on this PC, but `dotnet restore` downloads packages normally (verified
2026-12-01). If a restore ever hangs, check the network/proxy first. Also: the globally installed `dotnet-ef` is
version 10 and needs the .NET 10 runtime, which is not installed (D-031). **Handled 2026-12-01:** the repo now has a
local `dotnet-ef` 9.0.15 tool (`.config/dotnet-tools.json`, D-040); run `dotnet tool restore` once per PC.

### KI-009 | 2026-12-01 | Medium — Location list (wards) not loaded yet; needed before addresses and provider areas
`geo` tables exist but are empty. A verified official list of Kathmandu Valley provinces, districts, municipalities
and wards (English + Nepali names) is needed before the customer address and provider service-area work (next phase).
Action: owner or team supplies/approves the source (e.g. the official federal affairs list); the seed then goes into
`Database/SeedData/` with a migration.
**Update 2026-12-25 (D-130):** `import-areas --file <csv> [--check]` loads the list (adds, corrects names, never
removes; new wards switched off). A draft for the 21 valley municipalities is in `Database/SeedData`, not verified
(KI-059).

### KI-010 | 2026-12-01 | Low — Sign-in pieces waiting for other modules (D-041)
1. OTP SMS should go through `com.OutboxMessages` (FR-NOT-003 retries) — switch when the communication module's tables exist.
2. ~~New users should also get a `cus.CustomerProfiles` row~~ — done 2026-12-07 (migration 011, D-056).
3. SMS text is English only — add Nepali (FR-NOT-004) with localisation.
4. Client IP is read from the connection — add forwarded-headers handling when the API runs behind a proxy/load balancer.
5. Real SMS gateway not chosen (OD-15); outside Development send-otp answers 503 until then.
6. Staff set-up/reset links can't be emailed yet (no email sender/outbox); the first-admin command prints the token
   instead. Admin screens/endpoints to create staff and send reset links come with the admin phase.
7. The real first admin has not been created: needs the owner's name, work email and phone (run `create-first-admin`).
8. Provider/company access checks deny everyone until the provider module implements `IProviderAccess` (D-043).
9. Idempotency-Key is required but not yet stored/replayed (`ops.IdempotencyRecords` comes with the first creating endpoints).

### KI-011 | 2026-12-01 | Medium — Catalog content needed from the owner before launch
The catalog engine is ready but holds no real content: the 6 categories are inactive, there are no services yet.
Needed (entered by an admin through the admin endpoints, no code change): Nepali category names, the service list per
category with English/Nepali names, booking mode, price basis, min/max price ranges, commission % per category, and
the visit/inspection fee amounts (still open decision OD-04b).
**Update 2026-12-25 (D-130):** what to supply is listed in `07_Deployment/PILOT_CHECKLIST.md` §2; it is typed in the
admin website.

### KI-012 | 2026-12-01 | Medium — Files: storage provider and virus scanner to choose before launch
1. Files are stored on the API server's disk (private folder). Before launch choose a durable store with backups (e.g. a
   cloud object store) — only the storage class changes (D-046).
2. No real virus scanner yet: development uses an EICAR-only stand-in. Choose one (e.g. ClamAV) before real users upload.
3. ~~Unattached uploads and expired idempotency records need a clean-up job~~ — done 2026-12-25: the data-keeping job
   removes unattached uploads after 2 days and idempotency records 7 days after expiry (D-130).

### KI-013 | 2026-12-01 | Medium — Legal texts and versions needed before real sign-ups
Provider sign-up records which provider-agreement version was accepted. The setting `Terms:ProviderAgreementVersion` is a
placeholder (`draft-1`); the owner must supply the real provider agreement (and customer terms/privacy texts) and their
version labels before launch. Submit notifications to applicants and the review queue come with the notification module.
**Update 2026-12-25 (D-130):** the slot is ready: text files in `Backend/src/WorkerMarketplace.API/Legal` (README there),
`GET /api/v1/legal/{document}`, the website help pages and the apps' links. Only the owner's texts are missing (KI-059).

### KI-014 | 2026-12-01 | Low — Company invitation pieces waiting for other modules (D-052)
- The web address used in invitation SMS links (`Companies:InvitationLinkBaseUrl`) must be set once the web app has a
  real address; until then links point at the API's own address.
- Company admins are not yet notified when someone joins, and removed members are not told (notification module).
- Removing a member does not yet check for upcoming or running jobs, and the team list shows 0 jobs and no rating
  (bookings, Phase 4).

### KI-015 | 2026-12-01 | Low — Search pieces waiting for other modules (D-053)
- ~~Booked or held times are not yet taken out of search, slots and free times~~ — done in step 4.3 (D-058).
- `GET /providers/{id}/reviews` is not built yet (reviews module); ratings come from the provider's stored totals.
- Search and profile-view events (`ops.ProductEvents`) are not recorded yet.
- Search settings live in configuration until `ops.SystemSettings` exists.

### KI-016 | 2026-12-07 | Low — Reason lists are English only, and some lists are empty (D-056)
- The 35 starting reasons have no Nepali label yet; apps show the English label meanwhile. Nepali labels are needed
  from the owner; since step 10.5 an admin can add them (`PUT /admin/reason-codes/...`, D-119), the screen comes in 10.6.
- The design system gives no reasons yet for: quote-reject, refund, company-member-unavailable (an admin can now add them, D-119) (admin-cancel,
  restriction, message-report, support-escalation and review-hide were filled in steps 8–10.4). Each must be filled before the step that uses it
  (quote-reject: step 4.5).

### KI-017 | 2026-12-09 | Low — Booking pieces waiting for later steps or modules (D-057)
- ~~Step 4.3 pieces~~ — done (D-058): assignments, member job views, the start-time timer and reminder, booked
  times out of search.
- Payments: the unpaid-visit-fee check before booking (`UNPAID_FEE_BLOCKS_BOOKING`), payment status fields,
  `actionNeeded` and `visitFeeToCollect` flags, the payment-method change.
- Chat (conversation created on accept), notifications and SignalR: outbox rows are written but nothing sends them yet.
- ~~Product events (`booking-submitted`) are not recorded~~ — recorded since step 10.5 (D-119).
- List filters not built yet: `GET /bookings?status=` and the `serviceId` / `memberUserId` / `from` / `to` filters on
  `GET /company/jobs`; job-request items in the inboxes come with quotations (step 4.5).
- Viewing a booking photo through `GET /files/{id}/view-link` is not open to the provider side yet.

### KI-018 | 2026-12-09 | Low — Company admins without their own worker ID can't open a job's detail page (D-058)
- `GET /provider/jobs/{id}` uses the `ProviderWorker` access rule, which lets a company admin in only when they are
  themselves an assignable member with a checked ID. An admin who only runs the office gets
  `PROVIDER_NOT_APPROVED`. They can still use `/company/jobs`, assign and reassign. Fix when the company web screens
  are built (Phase 6): either open the detail to every company admin or add a company job-detail endpoint.
- Reminders and other outbox rows are written but nothing sends them yet (notifications module).

### KI-019 | 2026-12-09 | Low — Doing-the-job pieces waiting for later steps or modules (D-059)
- Payments: recording cash, the customer's cash amount check (`CashMismatch`), payment and commission records on
  completion, `record-cash` in `allowedActions`.
- The 48-hour "work submitted but not confirmed" follow-up case and reminders (`trs.Cases`, support module).
- Wrong-code fraud rule (`trs.FraudFlags`), notifications and SignalR `OtpIssued`: outbox rows are written, nothing
  sends them yet.
- Chat read-only 7 days after completion and the review window (later modules). The dispute window and
  `report-problem` are done (step 4.6b, D-064).
- Inspection and quote jobs (`start-inspection`, on-site quotes, extra-work blocking `submit-work`) — done in
  step 4.5b (D-062).
- `GET /bookings/{id}/files` (seeing work photos) is not built yet.
- A test that scans the logs for codes is not written; the code never passes through a log call.

### KI-020 | 2026-12-09 | Low — Quote pieces waiting for step 4.5b or later modules (D-061)
- Step 4.5b done (D-062). Still open: inspection photos (`InspectionPhoto`) and `GET /bookings/{id}/files`; an
  on-site price is not offered in `allowedActions` (the list doesn't know the service's price basis); the
  "turned down price" fee amounts wait for OD-04b; the provider review list for cancellations (D-060) waits for the
  admin module.
- If two customers' devices choose two different quotes at the same instant, the second gets the general
  "changed, please refresh" conflict instead of `JOB_REQUEST_CLOSED`. The database stops both from winning.
- A price past its validity shows as `Expired` straight away but its stored status only changes when the whole
  request expires.
- Notifications and SignalR events for requests and quotes: outbox rows are written, nothing sends them yet.
- `UNPAID_FEE_BLOCKS_BOOKING` waits for payments; quote reject reasons list (`quote-reject`) is still empty (KI-016).
- Cancellation fees (D-063) are only recorded: paying them, the `pay` button and blocking new bookings until paid
  wait for payments; chat read-only after cancel waits for chat; the `company-member-unavailable` reason list is
  empty (KI-016).

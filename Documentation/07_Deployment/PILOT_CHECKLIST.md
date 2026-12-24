# Pilot checklist (step 11.7, D-130)

What has to be decided, supplied and done before the first real customers and workers use Worker Marketplace in the
Kathmandu Valley pilot, and what to look at every week while it runs. Tick each line when it is done.

How to deploy is in `DEPLOYMENT_GUIDE.md`; backups, health checks and incidents are in `OPERATIONS.md`.

## 1. Decisions only the owner can make

| | Decision | Why it matters | Where it goes |
|---|---|---|---|
| [ ] | **SMS company** (OD-15) | Without it nobody can sign in, staff included: every sign-in needs a code by SMS. | A small adapter is written for it (KI-058). |
| [ ] | **Hosting and domain** (OD-19) | The server, both websites and the phone apps need real `https` addresses. | `DEPLOYMENT_GUIDE.md` §2 |
| [ ] | **How long data is kept** (OD-09) | A legal choice. Until it is made, identity documents and booking photos are kept for ever. See §6. | Admin website → Settings → Data keeping |
| [ ] | **Online payments for the pilot?** (OD-03b) | Without an eSewa / Khalti merchant account the pilot is cash only. That works: the apps offer cash. | Step 9.9 later |
| [ ] | **Fees** (OD-04b): visit and inspection fee amounts | Charged when a booking is cancelled after the worker set off. | Admin website → Pricing & commission |
| [ ] | **Legal review** before real money (KI-038) | Required before online payments and payouts. | — |
| [ ] | **Who keeps the Android upload key** | Losing it means asking Google to reset it. | `DEPLOYMENT_GUIDE.md` §3.3 |
| [ ] | **Pilot size and dates**: how many workers and customers, which wards, start and end | Keeps support load and the weekly review manageable. | §5 |

## 2. Content the owner supplies

| | Content | Format | How it is loaded |
|---|---|---|---|
| [ ] | **Terms of service** and **Privacy policy**, English (Nepali optional) | Plain text files, see `Backend/src/WorkerMarketplace.API/Legal/README.md` | Files in the server's `Legal` folder + the version in the `Terms` settings. Everyone accepts them at sign-up. |
| [ ] | **Provider agreement**, English (Nepali optional) | Same | Same; providers accept it when they send their application. |
| [ ] | **Ward list** for the pilot area, checked against the official list (KI-009) | `Database/SeedData/areas-kathmandu-valley-DRAFT.csv` is a ready draft of the 21 valley municipalities (247 wards), **not verified**: check every name, type and ward count, correct it, and drop "DRAFT" from the name | `import-areas --file … --check`, then without `--check` (§3). Wards arrive switched off. |
| [ ] | **Catalog** (KI-011): for each category its Nepali name; for each service its English and Nepali name, booking mode (fixed price, quotation or both), price basis, lowest and highest price, and the commission % per category | A spreadsheet is fine | Typed in the admin website (Catalog → Categories, Services, Pricing & commission); no code change. |
| [ ] | **Nepali labels** for the reason lists (cancel, turn down, problem report…) (KI-016) | A list | Admin website → Settings → Reason lists |
| [ ] | **Contacts**: support phone and email, who answers incidents, the SMS and hosting companies' support | Names and numbers | `OPERATIONS.md` §5 |

## 3. Setting up the pilot server (in this order)

1. [ ] Deploy the server, both websites and the database as in `DEPLOYMENT_GUIDE.md` §3–§6.
2. [ ] Load the areas:
   `dotnet WorkerMarketplace.API.dll import-areas --file areas.csv --check` (reads the file and says what would change,
   saves nothing), then the same without `--check`. Running it again changes nothing; it never removes an area.
3. [ ] Admin website → Settings → Areas: switch on only the pilot wards.
4. [ ] Put the legal text files in the server's `Legal` folder, set `Terms:TermsVersion`, `Terms:PrivacyVersion` and
   `Terms:ProviderAgreementVersion` to their versions, restart. The start-up log must no longer say "Legal texts: no
   English text…". Open `/help/terms`, `/help/privacy` and `/help/provider-agreement` on the website.
5. [ ] First admin: `create-first-admin` (`DEPLOYMENT_GUIDE.md` §7.3).
6. [ ] **Staff accounts** (admin website → Staff). Suggested for the pilot:
   - the owner: Admin with every permission;
   - one or two people for the verification queue (`kyc.review`);
   - support agents (Support agent role), who work from "My cases";
   - one person for money (payments, refunds, payout runs) if online payments are on.
   Each person gets a set-up link (by email once the email company is chosen, KI-046; until then the admin passes the
   link on privately) and signs in with password + phone code.
7. [ ] Catalog: enter the categories and services, set the price ranges and commission, then switch the categories on.
8. [ ] Settings → Data keeping: enter the periods once OD-09 is decided (§6).
9. [ ] Backups: schedule the nightly backup and the 5-minute health check, then do one restore drill and record it
   (`OPERATIONS.md` §1–§3).
10. [ ] Phone apps: build the release apps with the real addresses (`DEPLOYMENT_GUIDE.md` §3.3) and share them with
    the pilot group (Play Store internal testing works without a public listing).

## 4. Go / no-go before inviting anyone

- [ ] The start-up log has no "Unsafe production setting" line, and each "Not ready" warning left is one the owner
      accepts for the pilot (for example "online payment is unavailable, cash only").
- [ ] A test customer signs in with a real SMS code on a real phone.
- [ ] A test worker applies, is approved in the verification queue, and shows up in search in a pilot ward.
- [ ] One full test booking: request → accept → on the way → arrival code → work → completion code → cash recorded and
      confirmed → review. Then a second one cancelled.
- [ ] A test problem report opens a case that a support agent can see and answer.
- [ ] The help pages show the real legal texts.
- [ ] The restore drill on the pilot server passed (`OPERATIONS.md` §2).
- [ ] The pilot group has been told the support hours and phone number, and the phone is answered (below).

## 5. Running the pilot

**Support hours** (D-023, OD-16): 9:00–18:00 every day. First answer within 4 support hours; disputes resolved within
3 working days. The case queue shows what is due.

**Feedback** comes in through the apps' "Contact support" (it opens a case; customers and workers use the "Other"
topic for suggestions). Support agents answer in the case and tag suggestions in the internal note so they can be
found at the weekly review. There is no separate feedback form.

**Onboarding workers**: invite the agreed number of workers and companies, ask them to apply in the provider app, and
review them in the verification queue within a day. A worker is bookable only once approved, with services, rates,
areas and hours set ("Profile" shows what is missing).

**Every week** (suggested: Monday morning, 30 minutes):

| | What to look at | Where |
|---|---|---|
| [ ] | Pilot metrics: searches, provider views, bookings started and sent, quote requests, completed bookings, search-to-booking % | Admin → Reports → Pilot metrics (CSV export) |
| [ ] | Bookings and cancellations, provider performance | Admin → Reports → Bookings, Provider performance |
| [ ] | Open and late cases, disputes, suggestions | Admin → Cases |
| [ ] | Fraud flags | Admin → Fraud flags |
| [ ] | Cash commission owed by workers; payout run on Friday if online payments are on | Admin → Payouts |
| [ ] | Reconciliation exceptions (online payments only) | Admin → Payments & refunds |
| [ ] | Server health warnings and backups | `check-health.sh` output, backup folder |
| [ ] | What to fix next: pick the top items, agree them, record them in `KNOWN_ISSUES.md` | — |

**Every month**: a restore drill (`OPERATIONS.md` §2); check the staff list (remove people who left).

## 6. Data keeping (OD-09)

A job on the server removes old data every 6 hours (D-130). What it does today, and what waits for the owner:

| What | Kept now | Setting (Admin → Settings → Data keeping) |
|---|---|---|
| Uploads never attached to anything, or replaced since (old profile photos) | 2 days, then removed | `retention.unattached-upload-days` (0 = keep) |
| Saved answers to repeated requests (a technical record) | 7 days after expiry | `retention.idempotency-record-days` |
| Identity and business documents of **rejected** applications | **For ever, until OD-09 is decided** | `retention.rejected-application-document-days` |
| Booking, work and chat **photos** after the booking ended (never while a case is open) | **For ever, until OD-09 is decided** | `retention.booking-photo-days` |
| Chat text, case evidence, payments, receipts, the audit log, approved providers' documents | Kept | Needs a new decision and code if OD-09 asks for limits |
| Server log files | 30 daily files | `appsettings.Production.json` (Serilog `retainedFileCountLimit`) |

"Removed" means the file itself is deleted from storage; the record that pointed to it stays and shows the photo is no
longer available (nothing is hard-deleted, D-048). Backups still hold removed files until those backups expire
(14 days, `OPERATIONS.md` §1).

The periods are a legal choice: ask the legal reviewer what Nepal's Privacy Act 2075 and tax and anti-money-laundering
rules require for identity documents and transaction evidence before setting them.

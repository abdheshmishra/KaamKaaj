# API Open Questions — gaps found while writing the API contracts

Version 1.0 · 2026-11-30 · Phase 1 / M03 — **ALL ACCEPTED by owner 2026-11-30 (D-035)**; applied to SRS v1.3, database design v1.1 and the API files.

The three API detail files raised 70 questions: **A**-n = `API_AUTH_CATALOG_PROVIDERS.md` Q-n,
**B**-n = `API_BOOKINGS_COMMUNICATION.md` Q-n, **C**-n = `API_PAYMENTS_ADMIN_SUPPORT.md` question n.
They are merged here into:
- **Part 1, technical fixes:** no business rule changes. These are applied as a database design update (v1.1) and
  small contract fixes.
- **Part 2, business decisions:** each has a recommended answer, but none is decided until the owner accepts it.

---

## Part 1 — Technical fixes (no business rule)

| ID | Fix | Source |
|---|---|---|
| T-01 | Add `PublicId uniqueidentifier` (UNIQUE) to every table an API exposes by ID: `com.Messages`, `com.Notifications`, `trs.Reviews`, `trs.CaseMessages`, `bkg.ExtraWorkFlags`, `prv.DaysOff`, `prv.CompanyInvitations`, `prv.CompanyMembers`, `prv.ProviderBadges`, `prv.PayoutAccounts`, `pay.Payouts`, `pay.PayoutRuns`, `pay.CashCommissionSettlements`, `pay.ReconciliationExceptions`, `pay.LedgerEntries`, `trs.FraudFlags` | A-7, B-1, C-19 |
| T-02 | New table `idn.StaffPasswordLinks` (token hash, purpose set-up/reset, expires, used) + settings for link lifetime (24 h), password minimum length (12) and login lockout (5 failures → 15 min) | A-6 |
| T-03 | Current terms/privacy/provider-agreement versions stored as settings `terms.version.terms`, `terms.version.privacy`, `terms.version.provider-agreement` | A-5 |
| T-04 | More settings: `otp.resend-cooldown-seconds` (60), `provider.reapply-days` (30), `quote.max-lines` (50), `upload.public-link-hours` (24) | C-21, B-20 |
| T-05 | Columns the screens need: `KycDocuments.DocumentNumber`, `IssueDistrictId`; `WorkerProfiles.EmergencyContactRelation`; `CompanyProfiles.Email`; `CompanyInvitations.DisplayName`; `Services.WhatsIncludedEn/Ne`; `PayoutAccounts.BranchName`; `Cases.EscalatedAtUtc`, `InfoRequestDueAtUtc`; `JobRequests.PreferredTimeOfDay` (`{Morning, Afternoon, Evening, Any}`); `InspectionOffers.ProposedSlotStartUtc/EndUtc` | A-8, B-3, B-17, C-20 |
| T-06 | Draft changes during re-review are stored on the application (`ProviderApplications.DraftJson`) and copied to the live profile only when approved | A-9 |
| T-07 | Ledger account type `PlatformBank` for manual refunds and cash commission settlements | C-22 |
| T-08 | Status additions: `pay.Refunds.Status` + `Declined`; `pay.PayoutRuns.Status` + `PartlyFailed` | C-14, C-15 |
| T-09 | Company bookings that are accepted but not yet assigned get no `BookingAssignments` row (the member is the one blocked); the "one booking per slot" index applies only to individual providers. Company capacity (FR-COM-019) is checked in the application | B-5 |
| T-10 | Endpoints without a user (send-otp, verify-otp, refresh, logout, staff login, password links) are exempt from `Idempotency-Key`; settings rows without `RowVersion` use `UpdatedAtUtc` for ETags | A-14, A-15, C-23 |
| T-11 | Optional header `X-Anonymous-Id` (client-made GUID) for logged-out product events | A-18 |
| T-12 | Public images (category icons, provider photos) get 24-hour cacheable links; private/restricted files keep 5-minute links | A-16 |
| T-13 | API_CONTRACT wording: request bodies don't contain totals at all; sending them is rejected as an unknown field (§5) | B-16 |
| T-14 | Name fields allow 2–150 characters (schema size wins over the screen note) | A-10 |
| T-15 | Uploads: PDF allowed for skill certificates; photo location data (EXIF/GPS) is removed on upload | A-19 |
| T-16 | Missing reason lists added: `quote-reject`, `message-report`, `company-member-unavailable`, `support-escalation` | B-12, C-16 |
| T-17 | Receipts numbered from a sequence `RC-10001` (`pay.Payments.ReceiptNumber`) | C-8 |

---

## Part 2 — Business decisions (recommended answers)

### Scheduling
| ID | Question | Recommended answer | Source |
|---|---|---|---|
| Q-01 | **Time slots:** when can bookings start and how long is a slot? | Slots start on the hour or half hour. Each service has a default duration (new `Services.DefaultDurationMinutes`, default 120). Per-hour quantity lengthens the slot. | A-1 |
| Q-02 | Maximum quantity per booking | 20 units or 12 hours; larger jobs use "Get quotes" | A-2 |
| Q-03 | "New provider" rotation in search (D-022) | New = fewer than 3 reviews. One of the top 5 positions shows a randomly chosen new provider | A-3 |
| Q-04 | A selected quote needs a time and a payment method | The provider proposes a date/time in the quote (new `QuoteVersions.ProposedSlotStartUtc/EndUtc`). The customer picks the payment method when selecting the quote | B-2 |
| Q-05 | Days off limits; company-wide closed days | Up to 30 days per entry; company admins can add company-wide closed days (applies to all members) | A-20 |

### Company jobs
| ID | Question | Recommended answer | Source |
|---|---|---|---|
| Q-06 | Company capacity details (FR-COM-019) | Member weekly hours apply. Accepted-but-unassigned company bookings count against free members; Requested (not yet accepted) ones don't | A-4, B-5 |
| Q-07 | **Company misses the assign deadline** (2 h before slot) | Assigning is still allowed until the slot starts. If nobody is assigned by the slot start, the booking is cancelled automatically, with no customer fee, recorded as a provider cancellation (penalty only after review) | B-6 |
| Q-08 | Member deactivation while a job is in progress; can an admin deactivate another admin or the owner? | Deactivation waits until in-progress jobs finish. Admins can deactivate other admins but not the owner | A-13 |
| Q-09 | Members' no-show reports | Through their company admin (same as other member complaints, F-06) | B-15 |
| Q-10 | Accepting an invitation from the in-app banner without the SMS link | Allowed when the signed-in phone number matches the invitation | A-13b |

### Booking flow
| ID | Question | Recommended answer | Source |
|---|---|---|---|
| Q-11 | Provider rejects or times out on a selected quote or inspection booking; customer cancels it while Requested | The job request reopens (back to "quotes received") if it hasn't expired; other quotes become selectable again | B-4, B-22 |
| Q-12 | Cancel from `Assigned` | Allowed (same rules as `Accepted`) — add to the state machine | B-7 |
| Q-13 | Phone numbers in `Assigned` and `Disputed` | Shown in `Assigned`; hidden in `Disputed` (contact goes through the case) | B-8 |
| Q-14 | "Starting-from" services: how the on-site price is agreed | After arrival the provider submits an on-site quote (at least the starting price) → customer approves → work starts | B-11 |
| Q-15 | Provider withdraws the main quote while `QuotationPending` | Allowed; the booking returns to `Inspection` (after an inspection) or is cancelled as a provider cancellation | B-10 |
| Q-16 | Cancelled inspection booking after travel started: which fee? | The inspection fee (the visit was for the inspection). Amount still OD-04b | B-9 |
| Q-17 | Job request cancel / inspection offer withdraw | Customer can cancel an open job request; provider can withdraw an offer that wasn't selected | B-23 |
| Q-18 | Suspended provider and existing bookings (FR-TRS-007) | Existing bookings continue (provider can still act on them) unless an admin cancels them; no new bookings | B-21 |
| Q-19 | Restricted providers in search | Hidden from search | A-21 |
| Q-20 | Default role for new accounts; staff using their phone as a customer | Every new phone account gets the Customer role. Staff accounts use work email; their phone may also be a separate customer account | A-17 |
| Q-21 | Closed accounts: re-signing up before anonymisation; company owner deleting their account | Can't sign up again with the same phone until anonymised. A company owner must transfer ownership or close the company first | A-12 |
| Q-22 | Address delete while used by an active booking | Allowed (the booking keeps its own copy) | A-11 |

### Money
| ID | Question | Recommended answer | Source |
|---|---|---|---|
| Q-23 | **Dispute raised before payment** (at "work submitted"): what does a refund mean? | Before payment, the outcome is a **price reduction** (the customer pays less). Refunds apply only to money already paid | C-2 |
| Q-24 | **Who pays for refunds, and is commission reversed?** | If the provider is at fault: the refund comes from the provider's next payouts and commission is reversed in proportion. If the platform is at fault: the platform pays and keeps no commission on the refunded part | C-3 |
| Q-25 | **Commission on fees** (visit, inspection, cancellation) | No commission on cancellation and visit fees (they compensate the provider). Normal commission on inspection fees | C-4 |
| Q-26 | Cash mismatch | Commission uses the amount the admin accepts when resolving the mismatch | C-5 |
| Q-27 | Disputed booking with no refund | Ends `Completed` (completion method: admin) | C-6 |
| Q-28 | Payout account review | A new or changed payout account is checked by an admin before the first payout to it; payouts are held meanwhile | C-7 |
| Q-29 | Receipt for paid cancellation fees | Yes | C-8 |
| Q-30 | Weekly payout day | Every Friday, covering Friday–Thursday | C-15 |
| Q-31 | Admins recording payments (SRS §3) | Not in the MVP; admins resolve cash mismatches instead | C-17 |
| Q-32 | `Failed` payment status | Only after the provider confirms failure **and** the customer abandons; otherwise stays Pending (UX-09) | C-13 |

### Trust, cases and admin
| ID | Question | Recommended answer | Source |
|---|---|---|---|
| Q-33 | Review after a dispute | Allowed if the booking ended `Completed`; not if fully refunded | B-13 |
| Q-34 | Can the other party see a case raised against them? | Yes: they see that it exists and the messages marked for both parties. Company admins see cases about their company's jobs | B-14 |
| Q-35 | NoShow cases | Resolved like disputes; included in admin and support filters | C-12 |
| Q-36 | Badges | Admins can revoke any badge with a reason. "Skill checked" is per category (schema) — the AD-03 screen records the check per category. Failed checks are stored as application checks | C-10 |
| Q-37 | Activating a service under an inactive category | Blocked | C-11 |
| Q-38 | Provider-level suspend for companies (in addition to users) | Yes | C-9 |
| Q-39 | Chat messages in the notification list | Push yes; the notification list shows one grouped "new messages" entry per booking | B-18 |
| Q-40 | Company CSV export | Hidden in MVP | C-18 |
| Q-41 | Photo limit counting for cases | Up to 5 photos per message in a case, 20 per case | B-25, B-19 |

### Already-assumed items to confirm
F-04 (member attached without status change), F-06 (members act through their company), F-07 (choosing an inspection
offer closes the other quotes/offers), F-10 (reviewer sees "Not shown publicly"), F-01 (staff raising a complaint for a
user — not in MVP). Source: B-24, C-1.

---

## Part 3 — Small follow-ups left after applying D-035
Found by the API writers while updating their files. Two were fixed straight away in the database design (T-18, T-19);
the rest are small and are handled in the phase named. G-12 and G-13 were confirmed by the owner (D-036).

| ID | Item | Handling | When |
|---|---|---|---|
| T-18 | Staff and customer accounts couldn't share a phone number (Q-20) | **Fixed:** phone unique separately among staff and among non-staff accounts | Done (schema v1.1) |
| T-19 | No quote type for on-site prices of "starting-from" services (Q-14) | **Fixed:** `Quotes.Purpose` gains `OnSite` | Done (schema v1.1) |
| G-01 | No endpoint to transfer company ownership or close a company (needed by Q-21) | Design with the company module | Phase 3 |
| G-02 | Per-hour slot length assumed = max(default duration, quantity × 60 min) | Assumption; confirm in Phase 4 tests | Phase 4 |
| G-03 | Member weekly hours (`scope=Self`) have no screen; P-07 shows members only "Days off" | Update screen spec P-07 | Before Phase 6 |
| G-04 | Inspection photo limit; inspection-offer default validity (uses job request expiry); response window when the slot starts sooner than the window | Defaults: 5 inspection photos; offer valid until request expiry; window = min(setting, time until slot − 30 min) | Phase 4 |
| G-05 | Members report problems through their company admin (FR-COM-023) but there is no in-app path to their admin | Add a "report to my company" message (case visible to the company admin) | Phase 6 |
| G-06 | Grouped chat notification keeps its original position | Sort the list by last activity (index on `UpdatedAtUtc`) | Phase 8 |
| G-07 | Screen specs to touch up: C-16 (payment method at selection), P-12 (proposed time, on-site mode), C-10 (cancel request), P-11 (withdraw offer), C-26 (report reasons), AD-15 (reason codes tab), AD-04 (drop per-category booking type — booking mode is per service) | Update screen specs | Before Phases 5, 6, 10 |
| G-08 | Fraud-flag note history, penalty details, reconciliation-run summary have no tables | Kept in audit log / resolution note for MVP | Revisit Phase 10 |
| G-09 | IDs that stay numeric or code-based: audit log entries, geo areas, reason codes, permission codes | Accepted (staff-only or reference data) | — |
| G-10 | Small A-8 fields kept without columns (consent tick in audit note, one experience value per provider, one change-request reason per round, category icon used for services, representative = applicant) | Accepted for MVP | — |
| G-11 | How "customer abandons a payment" is detected (Q-32) | Depends on the payment provider's signals | OD-03b |
| **G-12** | A cancelled **inspection** booking charges the inspection fee (Q-16). Is that charge treated as a cancellation fee (**no commission**) or an inspection fee (**commission**, Q-25)? | **Confirmed by owner 2026-11-30: no commission** (D-036) | Done |
| **G-13** | In a dispute, cash the provider recorded but the customer hasn't confirmed: is it "already paid" (→ refund) or "not paid" (→ price reduction)? | **Confirmed by owner 2026-11-30: refund** (D-036) | Done |

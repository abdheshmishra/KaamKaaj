# UX Open Issues — gaps found while writing screen specs

Version 1.0 · 2026-11-30 · Phase 1 (UI/UX design) — **ALL PART 1 ANSWERS ACCEPTED by owner 2026-11-30 (D-029)**

While writing the 80 screen specifications, the three spec files reported 63 gaps or contradictions in SRS v1.0,
the screen inventory and the design system. They are merged and de-duplicated here.
Source tags: **C**-n = `SCREEN_SPECS_CUSTOMER.md` issue n, **P**-n = `SCREEN_SPECS_PROVIDER_COMPANY.md`,
**A**-n (I-nn) = `SCREEN_SPECS_ADMIN_SUPPORT.md`.

- **Part 1** lists business-rule questions. Each has a recommended answer, but none is decided until the owner
  accepts it. Accepted answers go into `DECISIONS.md` and an SRS v1.1 change.
- **Part 2** lists documentation fixes that change no business rule. They are applied after Part 1.

---

## Part 1 — Business rules needing a decision

### Booking and quotation flow
| ID | Gap | Recommended answer | Source |
|---|---|---|---|
| UX-01 | **Inspection before quoting.** FR-QUO-003 puts the inspection on the job request (no booking yet), but the state machine only has Inspection inside a booking. Specs used different endpoints. | A provider answers a job request with either a quote **or** an "inspection needed" offer showing the fee. When the customer picks an inspection offer, a booking is created and goes Accepted → WorkerEnRoute → Arrived → Inspection → QuotationPending (a quote is made after inspecting) → QuotationApproved. No inspection state exists outside a booking. | C-3, P-3 |
| UX-02 | **Quote-job status order** in §6.3 is inconsistent (Accepted, then approval from "QuotationPending"). | Selecting a quote creates the booking in `Requested` (the provider confirms the schedule within the response window). Provider confirms → `QuotationApproved`, because the selected version is the customer's approval. Later revisions → `QuotationPending` → approve → `QuotationApproved`. | C-2 |
| UX-03 | **Completion code.** FR-BKF-009 allows confirmation by code, but no provider screen accepts it, and US-05 says the worker can't complete. | The customer confirms in their app **or** reads their completion code to the provider, who enters it. A valid customer code counts as the customer's confirmation, like the arrival code. The worker alone can still never complete. | C-1 |
| UX-04 | Can work be submitted while an extra-work quote is still pending? | No. The pending quote must be approved, rejected or withdrawn first. | P-21 |
| UX-05 | Quote validity: no default or maximum. | Default 7 days; maximum 30 days. | P-17 |
| UX-06 | Quantity for per-unit/per-hour services is missing from the booking form. | Add a quantity field (units or hours), used for the estimated total. | C-9 |
| UX-07 | Inviting specific providers to quote (FR-QUO-002) has no flow. | Defer to a later release. MVP uses system matching only. | C-8 |

### Money
| ID | Gap | Recommended answer | Source |
|---|---|---|---|
| UX-08 | **Visit fee on cancellation.** Online payment only happens after completion (D-010), and a cancelled booking never completes. | The visit fee becomes a payable item on the cancelled booking. The customer pays it online, or in cash to the provider (provider records it). Unpaid fees block new bookings until paid. | C-4 |
| UX-09 | Online payment fails after completion. | The customer may retry or switch to cash. Payment stays Pending, with reminders. | C-5 |
| UX-10 | **Refunds on cash jobs.** FR-PAY-010 assumes an online payment exists. | Admin records a manual refund (bank or wallet transfer) with a reference. The amount is recovered from the provider's next payouts. | A-I02 |
| UX-11 | **Payouts and cash-commission settlement** (D-014) have no screens. | Add AD-19 "Payouts & settlements" (weekly payout run, commission owed on cash jobs, settlement records) and P-21 "Payout details" (provider bank/wallet account, payout history). | A-I20, P-9 |
| UX-12 | When can cash be recorded? | At `WorkSubmitted` or later. The customer confirms the amount when confirming completion. | P-10 |
| UX-13 | Does an admin cancellation after travel started charge the visit fee? | Only if the admin marks the reason as customer-caused. Otherwise no fee. | A-I08 |
| UX-14 | Provider rates that fall outside a newly changed min/max. | Those rates become inactive, and the provider is told to update them. The provider isn't bookable for that service until fixed. Existing bookings keep their price. | A-I05 |

### Companies
| ID | Gap | Recommended answer | Source |
|---|---|---|---|
| UX-15 | **When is a member assigned** on company jobs, and is there a deadline? | The company may accept without assigning, but must assign a member at least 2 hours before the slot. Otherwise the company admin is reminded and admins are alerted. The same rule applies to quotation jobs after the provider confirms. | P-4, P-5 |
| UX-16 | Extra-work quotes on company jobs (members can't quote — D-016). | The member flags "extra work needed" with notes and photos. The company admin creates the quote. | P-4 |
| UX-17 | Member availability and off-duty. | Members have their own off-duty toggle and days off. Only available members can be assigned. Off-duty never affects jobs already accepted (same for individuals). | P-6, P-7 |
| UX-18 | Phone sharing on company jobs (D-017). | The customer sees the assigned member's phone and the company phone. The member and the company admin see the customer's phone while the booking is active. | P-8 |
| UX-19 | Can a company admin be assigned jobs? | Yes, but only after completing personal ID verification like a member. | P-13 |
| UX-20 | Deactivating a member who has upcoming jobs; invitation expiry. | Allow reassigning to another member before `WorkerEnRoute` (moves reassignment into MVP). Otherwise cancel with no provider penalty, and notify the customer. Invitations expire after 7 days. | P-23 |
| UX-21 | Can a company admin view members' ID documents? | No. Only company documents. Member ID documents are visible only to the member and verification admins. | P-15 |

### Trust, disputes and accounts
| ID | Gap | Recommended answer | Source |
|---|---|---|---|
| UX-22 | **Dispute window after Completed**, and how outcomes map to booking status. | 7 days after completion. Outcomes can be combined (e.g. partial refund + provider penalty). Final booking status: `Refunded` if any refund, otherwise `Completed`. Rework creates a linked follow-up booking at no charge. | C-12, A-I10 |
| UX-23 | Effect on in-progress bookings when a provider is suspended, an area is disabled or a category is deactivated. | No new bookings. Existing bookings continue unless an admin cancels them (always for safety suspensions), and customers are notified. | A-I07 |
| UX-24 | What a **Restricted** account can't do (FR-AUTH-007). | Restricted: can log in, view, chat and pay on active bookings, and raise complaints. Cannot create bookings, accept jobs or quote. Suspended: can only log in to see the notice, pay outstanding amounts and contact support. | A-I06 |
| UX-25 | Users without a booking (or restricted users) can't contact support. | Add a general "Contact support" case type that isn't tied to a booking. | C-13, P-16 |
| UX-26 | Account deletion rules. | Blocked while there are active bookings, open disputes or unpaid amounts. Requires a fresh OTP (new purpose: account deletion). | C-15 |
| UX-27 | Provider bookable while changed ID data is re-reviewed; re-applying after rejection. | Stays bookable during re-review unless the change is to the ID document itself. Rejected applicants can re-apply after 30 days. | P-14 |
| UX-28 | Hidden reviews and rating. | Hidden reviews don't count toward the rating. Admins can unhide (audited). Provider replies are moderated the same way. | A-I17 |
| UX-29 | Admin access to booking chat outside a dispute. | Only through a dispute or complaint case (same as support). Aligns D-018 and NFR-PRV-003 wording to "dispute or complaint case". | A-I09, A-I19 |
| UX-30 | Who assigns cases to support agents. | New permission `cases.assign` (admins). | A-I04 |
| UX-31 | Support follow-up for bookings waiting more than 48 h for confirmation (D-015). | The system automatically creates a "Completion follow-up" case after 48 h. | A-I18 |
| UX-32 | Staff safeguards. | Admins can't change their own permissions. The last holder of `staff.manage` can't be removed. | A-I16 |
| UX-33 | Staff sign-in ID and password reset (FR-AUTH-008). | Work email + password + OTP to phone. Reset only by an admin with `staff.manage`. | C-16 |

### Product scope and settings
| ID | Gap | Recommended answer | Source |
|---|---|---|---|
| UX-34 | **Browsing without logging in.** | Allow browsing the catalog and provider search without logging in, on web and app. Login is required to book or request quotes. | C-20 |
| UX-35 | Chat after cancellation. | Read-only immediately after cancellation. Phone numbers are hidden. | C-14 |
| UX-36 | Photo limits beyond bookings. | Job request 5, case 5, chat 1 per message, work evidence 10. | C-19 |
| UX-37 | Which timers are admin-configurable. | All timers (response windows, no-show grace, chat window, review window, request expiry, dispute window, 48 h follow-up, invitation expiry). Changes apply to new items only. | A-I14 |
| UX-38 | Nepali catalog text mandatory? | Nepali name required before a category or service can be activated. Description may fall back to English. | A-I11 |
| UX-39 | Fixed-price service activation. | A min/max price range is required before activation. | A-I12 |
| UX-40 | Tracking data for pilot metrics. | Add a requirement for first-party product events (search, provider viewed, booking started/submitted), with no third-party trackers. | A-I13 |
| UX-41 | Storing terms acceptance and the 18+ declaration. | Store both with version and timestamp. | C-17 |
| UX-42 | Mobile-only provider job screens (P-14/15/16). | Also available on responsive web. | P-11 |

---

## Part 2 — Documentation fixes (no business-rule change)
Applied 2026-11-30 to DESIGN_SYSTEM v0.2, SCREEN_INVENTORY v0.2 and the spec files v0.2. M03 items (search in POST body, endpoint unification) carry into the API contract work. Also added: permission `payouts.manage` for running payouts (AD-19).
- DESIGN_SYSTEM §4: add labels for job-request statuses (Open, Quotes received, Booked, Expired, Cancelled) and quote-version statuses (Submitted, Selected, Not selected, Approved, Rejected, Expired, Superseded, Withdrawn). (C-11, P-18)
- DESIGN_SYSTEM §3 admin sidebar: add Trust & Safety (fraud flags, review moderation) and Staff groups. (A-I01)
- SCREEN_INVENTORY: add Account hub, Messages list, My reviews (customer), Invitation accept, Company public profile preview, member reviews view, AD-19, P-21; fix P-11 roles to include company admin; add missing requirement IDs to A-03, C-15. A-04 on mobile = hand-off to the other app (D-019). (C-6, C-7, C-18, P-2, P-12, P-19)
- Provider application type: add `member` alongside `individual` and `company`. (P-1)
- Define reason lists (provider reject, provider cancel, customer cancel, problem categories, KYC rejection). (P-20)
- Admin search: send search terms in a POST body, not the query string, to keep personal data out of URLs (decide in M03). (A-I15)
- Unify endpoint names across the three spec files during M03. Known mismatch: inspection endpoints (resolved by UX-01).
- Support `bookings.view-limited` field list: adopt the one proposed in SP-02. (A-I19)


---

## Part 3 — Small follow-ups found while applying D-029 (2026-11-30)
These are assumptions the spec writers made, or small gaps. None blocks the ERD. Confirm or change them before
API contracts (M03) or the phase named.

| ID | Item | Current assumption in specs | Confirm by |
|---|---|---|---|
| F-01 | SRS §3 lets admins and support raise a complaint for a user. No screen exists for it. | Not designed; support uses notes and escalation on existing cases | M03 |
| F-02 | How providers settle commission they owe on cash jobs | Placeholder methods: bank transfer, wallet, cash at office (AD-19, P-21) | Phase 9 (with OD-03b) |
| F-03 | Staff password set-up and reset | One-time link sent to the work email, issued by a `staff.manage` admin | M03 |
| F-04 | Company quotation and inspection bookings: does the Assigned step apply? | The member is attached without a status change (CO-06) | Phase 4 |
| F-05 | Payout account checks | Number masked, changes audited; a holder-name mismatch is a warning for admin review, not a block (P-21) | Phase 9 |
| F-06 | Company members can't cancel or complain directly | "Tell my company admin" notification plus the general support case (P-20) | Phase 6 |
| F-07 | Does choosing an inspection offer close the other quotes and offers? | Yes, decided by the server (C-16) | Phase 4 |
| F-08 | Receipt for a paid cancellation visit fee | Shown only if the API returns one (C-20) | Phase 9 |
| F-09 | Does the customer confirm a cash visit fee? | Same cash-confirm step as normal jobs (C-19) | Phase 9 |
| F-10 | Is a reviewer told their review was hidden? | Shown as "Not shown publicly" on C-30 | M03 |
| F-11 | Endpoint naming pass | Spec-only endpoints to unify in M03: `/bookings/{id}/verify-completion`, `/quotes/{id}/withdraw`, `/support-cases` vs `/cases`, `/job-requests/{id}/decline`, `/company/invitations/{token}`, `/provider/days-off/{id}`, `/bookings/{id}/payment-method`, `/catalog/services/{id}/slots`, `/bookings/price-preview`, `GET /job-requests`, `GET /me/reviews`, `POST /admin/{resource}/search` for every admin search, rename `request-inspection` → `start-inspection` | M03 |

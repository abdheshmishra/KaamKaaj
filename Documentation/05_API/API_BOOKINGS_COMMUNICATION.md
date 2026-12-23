# API Contracts — Bookings, Quotes and Communication

Version 1.0 · 2026-11-30 · **APPROVED by owner (D-037)** — content as v0.2 (updated for D-035)

- **Rules:** every endpoint follows `API_CONTRACT.md` (§1 basics, §3 policies, §4 errors, §6 paging, §7 idempotency,
  §8 concurrency, §9 booking actions, §10 files, §12 SignalR, §13 rate limits, §15 names). Where this file and
  `API_CONTRACT.md` disagree, `API_CONTRACT.md` wins.
- **Sources:** SRS v1.3 (§6.3 as amended, §15, §16), SCHEMA_TABLES v1.1 (D-034, D-035), DECISIONS up to D-035,
  `API_OPEN_QUESTIONS.md` (all accepted, D-035; this file's questions are B-1…B-25), UX_OPEN_ISSUES (UX-01…UX-42,
  F-01…F-11), SCREEN_SPECS_CUSTOMER v0.2, SCREEN_SPECS_PROVIDER_COMPANY v0.2.
- **Other files:** auth, catalog, slots, provider search, provider onboarding, company members/invitations →
  `API_AUTH_CATALOG_PROVIDERS.md`. Payments, cash record/confirm, receipts, uploads processing details, admin and
  support handling (case assignment, dispute resolution, admin cancel/complete, refunds) → `API_PAYMENTS_ADMIN_SUPPORT.md`.
- **Confirmed rules (D-035, formerly assumptions):** **F-04** — company quotation and inspection bookings keep their
  status when a member is attached (no `Assigned` step). **F-07** — choosing an inspection offer closes the other quotes
  and offers. **F-06 / FR-COM-023** — company members can't cancel or raise booking complaints or no-shows; they go
  through their company admin. **F-10** — reviewers see "Not shown publicly" (`isHidden`) with no reason.

---

## 0. How to read this file

### 0.1 Shared shapes (used in examples)
- `BookingSummary` — returned by every booking action (API_CONTRACT §9):
  `{ "publicId", "bookingNumber", "bookingType", "status", "allowedActions": [] }`.
- `ProviderRef` — `{ "publicId", "displayName", "type": "Individual|Company", "photoUrl"|null }` (no phone, no full name).
- `ServiceRef` — `{ "publicId", "name" }` (name in the request language, English fallback).
- `QuoteVersion` — see §6.0.
- Money: number in NPR; all totals calculated by the server. Request bodies have no total fields; sending one is
  rejected as an unknown field with 400 (API_CONTRACT §1/§5, T-13).
- IDs: every resource is addressed by its `PublicId` GUID, including messages, notifications, reviews, case messages
  and extra-work flags (schema v1.1, T-01).

### 0.2 `allowedActions` vocabulary
`accept`, `reject`, `assign`, `reassign`, `start-travel`, `verify-arrival`, `start-inspection`, `start-work`,
`submit-work`, `verify-completion`, `confirm-completion`, `report-problem`, `cancel`, `submit-quote`, `revise-quote`,
`approve-quote`, `reject-quote`, `withdraw-quote`, `withdraw-offer`, `cancel-request`, `flag-extra-work`, `change-payment-method`, `show-arrival-code`,
`show-completion-code`, `chat`, `review`, `report-no-show`, `pay`, `record-cash` (last two: payments file).
Computed for the **caller** (role + assignment + status + timers). Apps show only these buttons.

### 0.3 Resource checks used here (API_CONTRACT §3)
| Name | Passes when |
|---|---|
| Own | Caller is the booking's / job request's / case's customer (or raiser) |
| Provider-scoped | IW: booking/request belongs to caller's provider. CA: belongs to caller's company. CM: booking has (or had, for past jobs) an assignment to the caller |
| Booking party | Own **or** Provider-scoped |
| Assigned worker | IW of the booking's provider, **or** the user on the booking's active assignment (member, or CA assigned to themself) |
| Recipient | Caller's provider is in `bkg.JobRequestRecipients` for that request |

Failed resource check → **404 `NOT_FOUND`**. A company user requesting another company's record is also logged (US-09).
A visible record where the caller may not act (e.g. CA not assigned calls `start-travel`) → **403 `FORBIDDEN`**.

### 0.4 Standard errors and tests (referenced as E-STD and T-STD)
- **E-STD:** 400 `BAD_REQUEST` (malformed / unknown property) · 401 `UNAUTHENTICATED` / `TOKEN_EXPIRED` · 403 `FORBIDDEN`
  / `ACCOUNT_SUSPENDED` (policy) · 404 `NOT_FOUND` (resource check) · 429 `RATE_LIMITED`. Endpoints with
  `Idempotency: required` add 428 `IDEMPOTENCY_KEY_REQUIRED` and 422 `IDEMPOTENCY_KEY_REUSED`.
- **State errors (409)** return Problem Details plus `currentStatus` and `allowedActions` so apps refresh:
  `{ "code": "INVALID_STATE_TRANSITION", "currentStatus": "Cancelled", "allowedActions": [] , … }`.
- **T-STD:** no token → 401 · wrong active role → 403 · another customer's / provider's / company's record → 404 (company
  attempt logged) · idempotent endpoints: missing key → 428; same key + same body → identical response, no second
  side effect (one history row, one notification); same key + different body → 422.

### 0.5 Visibility rules (server-enforced in every booking read)
| Data | Customer sees | Provider side sees |
|---|---|---|
| Exact address (street/landmark, pin) | Always (own) | From company accept/`Assigned` or `Accepted` onward; before that municipality + ward only (D-026, P-11). As built (D-102): the **pin** only in the phone statuses below (gone after completion, cancellation or dispute) |
| Customer name | — | First name only, always |
| Phones (D-017, UX-18 / FR-COM-015, FR-COMM-004) | Statuses `Assigned, Accepted, WorkerEnRoute, Arrived, Inspection, QuotationPending, QuotationApproved, InProgress, WorkSubmitted`: individual → provider phone; company → company `ContactPhone` + assigned member phone (or `null` "Not assigned yet") | Same statuses: IW, assigned member and company admins see customer phone |
| Phones in `Requested`, `Completed`, `Cancelled`, `Refunded`, `Disputed` | Hidden (`null`); in `Disputed` contact goes through the case (FR-COMM-004) | Hidden |
| Chat | See §9.0 | See §9.0 |
| Commission, net | Never | IW and CA only; never CM (D-016) |
| Arrival / completion code | Customer only (§5) | Never (entered, never displayed or logged) |

### 0.6 Status groups
- **Active:** `Requested, Assigned, Accepted, WorkerEnRoute, Arrived, Inspection, QuotationPending, QuotationApproved,
  InProgress, WorkSubmitted, Disputed`.
- **Cancellable:** `Requested, Assigned, Accepted, WorkerEnRoute, Arrived, Inspection, QuotationPending,
  QuotationApproved` (SRS §6.3 cancel row incl. `Assigned`, FR-CAN-009).
- **Before travel:** `EnRouteAtUtc IS NULL` (used by `reassign`, free cancellation).

---

## 1. Booking action matrix

Every row is one endpoint (API_CONTRACT §9). Status is never sent by a client. Each successful row writes
`bkg.BookingStatusHistory` (`Action` = the action name), an outbox event and SignalR `BookingStatusChanged` (§13).
Idempotency-Key is **required** on every row.

| Action → endpoint | Allowed from (booking type) | To | Who (policy · resource) |
|---|---|---|---|
| create → `POST /bookings` | — (FixedPrice) | `Requested` | `Customer` · own address |
| select quote → `POST /job-requests/{id}/quotes/{quoteId}/select` | — (job request `Open`/`QuotesReceived`); slot = version's proposed time, payment method chosen here (FR-QUO-016) | `Requested` (Quotation) | `Customer` · Own |
| select inspection → `POST /job-requests/{id}/inspection-offers/{offerId}/select` | — (job request `Open`/`QuotesReceived`); slot = offer's proposed time | `Requested` (Inspection) | `Customer` · Own |
| accept → `POST /bookings/{id}/accept` | `Requested` | FixedPrice: individual → `Accepted`, company → `Assigned` · Quotation → `QuotationApproved` (selected version becomes Approved, FR-QUO-013) · Inspection → `Accepted` (company too, F-04) | `Provider` (IW; CA for company) · Provider-scoped |
| reject → `POST /bookings/{id}/reject` | `Requested` | `Cancelled` (provider declined); quote/inspection booking: job request reopens (FR-QUO-017) | `Provider` · Provider-scoped |
| (system) response timeout | `Requested` | `Cancelled` (timeout); job request reopens as above | System |
| assign → `POST /bookings/{id}/assign` | Until slot start (FR-COM-021): `Assigned` (FixedPrice) · company `Accepted` (Inspection) / `QuotationApproved` (Quotation) with no member | `Accepted` · unchanged (F-04) | `CompanyAdmin` · Provider-scoped |
| (system) company booking still unassigned at slot start | `Assigned`, member-less `Accepted` / `QuotationApproved` | `Cancelled` (provider cancellation, no customer fee, FR-COM-021) | System |
| reassign → `POST /bookings/{id}/reassign` | `Accepted`, `QuotationApproved` with a member and before travel | unchanged | `CompanyAdmin` · Provider-scoped |
| start-travel → `POST /bookings/{id}/start-travel` | `Accepted`; `QuotationApproved` before visit (`ArrivedAtUtc` null) | `WorkerEnRoute` | `ProviderWorker` · Assigned worker |
| verify-arrival → `POST /bookings/{id}/verify-arrival` | `WorkerEnRoute` | `Arrived` | `ProviderWorker` · Assigned worker + customer's arrival code |
| start-inspection → `POST /bookings/{id}/start-inspection` | `Arrived` (Inspection) | `Inspection` | `ProviderWorker` · Assigned worker |
| submit quote after inspection → `POST /bookings/{id}/quotes` (`AfterInspection`) | `Inspection` | `QuotationPending` | `Provider` (IW / CA) · Provider-scoped |
| on-site quote → `POST /bookings/{id}/quotes` (`Initial`, Starting-from service) | `Arrived` (FixedPrice with price basis `StartingFrom`) | `QuotationPending` (total ≥ starting price, FR-BKF-016) | `Provider` (IW / CA) · Provider-scoped |
| revise quote → `POST /quotes/{quoteId}/versions` | `QuotationApproved`, `QuotationPending` (main quote) · `InProgress` (extra-work thread) | `QuotationPending` · `InProgress` | `Provider` (IW / CA) · Provider-scoped |
| extra-work quote → `POST /bookings/{id}/quotes` (`ExtraWork`) | `InProgress` | `InProgress` (quote pending) | `Provider` (IW / CA) · Provider-scoped |
| approve quote version → `POST /quotes/{quoteId}/versions/{n}/approve` | `QuotationPending` · `InProgress` (extra work) | `QuotationApproved` · `InProgress` | `Customer` · Own |
| reject quote version → `POST /quotes/{quoteId}/versions/{n}/reject` | `QuotationPending` · `InProgress` (extra work) | Customer's choice (D-060): `Cancelled` (end, fee due) or `Inspection` / `Arrived` (new price within 24 h, max 3) · `InProgress` | `Customer` · Own |
| withdraw quote version → `POST /quotes/{quoteId}/versions/{n}/withdraw` | job request stage · `QuotationPending` (main quote, FR-QUO-018) · `InProgress` (extra work) | unchanged · `Inspection` (after-inspection quote) or `Cancelled` (provider cancellation) · unchanged | `Provider` (IW / CA) · Provider-scoped |
| start-work → `POST /bookings/{id}/start-work` | `Arrived` (FixedPrice except Starting-from, Quotation); `QuotationApproved` after arrival (`ArrivedAtUtc` set) | `InProgress` | `ProviderWorker` · Assigned worker |
| submit-work → `POST /bookings/{id}/submit-work` | `InProgress` and no pending extra-work quote (UX-04) | `WorkSubmitted` | `ProviderWorker` · Assigned worker |
| verify-completion → `POST /bookings/{id}/verify-completion` | `WorkSubmitted` | `Completed` (`CustomerCodeViaProvider`) | `ProviderWorker` · Assigned worker + customer's completion code |
| confirm-completion → `POST /bookings/{id}/confirm-completion` | `WorkSubmitted` | `Completed` (`CustomerApp`) | `Customer` · Own |
| report-problem → `POST /bookings/{id}/report-problem` | `WorkSubmitted` (customer) · `Completed` within 7 days (customer, IW, CA) | `Disputed` | `Customer` / `Provider` · Booking party |
| cancel → `POST /bookings/{id}/cancel` | Cancellable group (§0.6) | `Cancelled` | `Customer` (Own) / `Provider` (IW, CA; Provider-scoped). Admin cancel → payments/admin file |
| no-show report → `POST /cases` (`type: NoShow`) | `Accepted`, `QuotationApproved`, `WorkerEnRoute`, after slot start + 30 min | unchanged; case resolved like a dispute (FR-DSP-015), no penalty before review (FR-CAN-004) | `Customer` / `Provider` (IW, CA; members via their company admin, FR-COM-023) |
| resolve dispute, refund, admin complete, admin cancel | per SRS §6.3 | `Completed` / `Refunded` / `Cancelled` | Admin — `API_PAYMENTS_ADMIN_SUPPORT.md` |

**Forbidden transitions (each has a test, SRS §6.3):** provider → `Completed` without the customer's code; any skip
(e.g. `Requested` → `InProgress`, `Accepted` → `Arrived`); any action after `Completed` except dispute/refund; `cancel`
in `InProgress` / `WorkSubmitted` (dispute instead, D-026); `start-work` on an Inspection or Starting-from booking
before its quote is approved; `submit-work` while an extra-work quote is pending; customer calling provider actions and
vice versa.

**Suspended providers (FR-TRS-008):** a provider whose `Providers.Status` is `Suspended` can't accept, quote or offer,
and gets no new requests, but its people keep every work action on existing bookings (start-travel … verify-completion,
cancel, chat) unless an admin cancels the booking. A suspended **user account** is still blocked by API_CONTRACT §2.

## 2. System transitions and timers (no endpoint)
All timer values come from `ops.SystemSettings` and are copied onto the record when it is created (UX-37).
| Timer | Effect | Writes |
|---|---|---|
| `ResponseDueAtUtc` passed in `Requested` | → `Cancelled`, reason provider-timeout, `ActorRole = System`; slot released; customer notified (FR-BKF-004); quote/inspection booking: job request reopens (FR-QUO-017, §6.0) | history, outbox, `booking.expired`, SignalR `BookingStatusChanged`, `JobRequestUpdated` |
| `AssignDueAtUtc` (slot − 120 min) with no member | Reminder to company admins; alert to admins; flagged `assignmentOverdue` (FR-COM-012). No status change; assigning stays allowed until slot start (FR-COM-021) | outbox, `assignment.reminder`, `assignment.overdue` |
| `SlotStartUtc` reached on a company booking with no member (`Assigned`, member-less `Accepted`/`QuotationApproved`) | → `Cancelled`, `ActorRole = System`, `CancelledByRole = Provider`, policy `company-unassigned-at-slot-start`, no customer fee; recorded as a provider cancellation (penalty only after review, OD-06b); quote/inspection booking: job request reopens if not expired (FR-COM-021, FR-QUO-017) | history, outbox, `booking.cancelled` to customer and company admins, SignalR `BookingStatusChanged` |
| Quote version `ValidUntilUtc` passed while `Submitted` | Version → `Expired` (FR-QUO-008) | outbox |
| Job request `ExpiresAtUtc` passed while `Open`/`QuotesReceived` | → `Expired`; open offers → `Expired` (FR-QUO-011) | outbox, `job-request.expired` |
| `WorkSubmitted` + 48 h | Reminders; `trs.Cases` `CompletionFollowUp` created (FR-DSP-011, D-015). Never auto-completes | case, notifications |
| `CompletedAtUtc` + 7 days | Chat read-only (`com.Conversations.ReadOnlyFromUtc`) | SignalR `ChatStateChanged` |

---

## 3. Fixed-price bookings — create and read

Customer flow C-05 → C-06 → C-08 → C-15. Slots and provider search are in the catalog file.

### POST /bookings/price-preview — price summary before sending a booking request
- Screens: C-08 · Requirements: FR-BKF-002, FR-BKF-012, FR-CAT-005, FR-QUO-010, D-010, D-011, D-012
- Policy: `Customer` · Resource check: own address (if sent)
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request:
```json
{ "serviceId": "0193a400-3333-7aaa-8bbb-000000000003", "providerId": "0193a5b0-2222-7aaa-8bbb-000000000002",
  "addressId": "0193a4f0-4444-7aaa-8bbb-000000000004", "slotStartUtc": "2026-12-02T08:15:00Z",
  "slotEndUtc": "2026-12-02T10:15:00Z", "quantity": 2 }
```
  - `quantity` required for PerUnit/PerHour (integer ≥ 1; PerHour ≥ `MinHours`), forbidden for Fixed/StartingFrom (FR-BKF-012).
- Response 200:
```json
{ "priceBasis": "PerHour", "unitPrice": 400, "quantity": 2, "unitName": "hour",
  "lines": [ { "label": "Rs. 400 × 2 hours", "amount": 800 } ],
  "estimatedTotal": 800, "visitFee": 200, "visitFeeDisclosure": "Charged if you cancel after the provider starts travelling.",
  "isStartingPrice": false, "paymentTiming": "AfterCompletion",
  "cancellation": { "freeUntil": "ProviderStartsTravel", "feeAfter": 200 },
  "responseWindowMinutes": 240, "providerResponseDueAtUtc": "2026-11-30T09:00:00Z" }
```
  - Tax lines: Depends on OD-04b (not returned in v0.1). Visit fee amount and refund/credit: Depends on OD-04b.
- Errors: E-STD · 422 `VALIDATION_FAILED` (quantity rules) · 422 `AREA_NOT_SERVED` (ward disabled) · 409
  `SERVICE_NOT_BOOKABLE` (inactive / quotation-only) · 409 `PROVIDER_UNAVAILABLE` (not eligible, rate `OutOfRange`, off
  duty, not covering ward) · 409 `SLOT_TAKEN`.
- Side effects: none (read-only calculation).
- Tables: cat.Services, prv.ProviderServices, prv.ProviderServiceAreas, prv.Providers, cus.Addresses, ops.SystemSettings
- Tests: T-STD (no idempotency) · per-hour qty 2 → 800 · qty below MinHours → 422 · Fixed with quantity → 422 · rate
  OutOfRange → 409 `PROVIDER_UNAVAILABLE` · same-day slot → `responseWindowMinutes` 30 · another user's address → 404.

### POST /bookings — send a fixed-price booking request
- Screens: C-08 · Requirements: FR-BKF-001…003, FR-BKF-012, FR-PAY-001, FR-CAN-007, FR-AUTH-012, FR-COM-019, NFR-REL-001, NFR-SEC-007, D-012, UX-08
- Policy: `Customer` · Resource check: own address; uploads owned by caller
- Idempotency: required · Concurrency: n/a (server transaction + slot lock) · Audit: no
- Request:
```json
{ "serviceId": "0193a400-3333-7aaa-8bbb-000000000003", "providerId": "0193a5b0-2222-7aaa-8bbb-000000000002",
  "addressId": "0193a4f0-4444-7aaa-8bbb-000000000004", "slotStartUtc": "2026-12-02T08:15:00Z",
  "slotEndUtc": "2026-12-02T10:15:00Z", "quantity": 2,
  "description": "Kitchen tap leaking at the base.", "uploadIds": ["0193a5c0-aaaa-7aaa-8bbb-00000000000a"],
  "paymentMethod": "Cash", "expectedEstimatedTotal": 800 }
```
  - `description` 1–2000 chars · `uploadIds` ≤ 5, purpose `BookingPhoto`, scan `Clean`, not attached elsewhere (UX-36)
  - `paymentMethod` `Cash|Online` · slot in the future, end > start · `expectedEstimatedTotal` = preview value.
- Response 201 (`Location: /api/v1/bookings/{publicId}`):
```json
{ "publicId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10", "bookingNumber": "WM-10001", "bookingType": "FixedPrice",
  "status": "Requested", "responseDueAtUtc": "2026-11-30T09:00:00Z", "estimatedTotal": 800,
  "allowedActions": ["cancel", "change-payment-method"] }
```
- Errors: E-STD · 403 `ACCOUNT_RESTRICTED` · 409 `UNPAID_FEE_BLOCKS_BOOKING` (a cancelled booking has an unpaid
  visit fee; body adds `unpaidBookingId`, `amount`) · 409 `SLOT_TAKEN` (provider holds another `Requested`/active
  booking in an overlapping slot) · 409 `PROVIDER_UNAVAILABLE` (incl. provider suspended or restricted, FR-TRS-008) ·
  409 `COMPANY_NO_AVAILABLE_MEMBER` (company capacity, §4 accept) · 409 `PRICE_CHANGED` (body adds the new preview) · 409
  `SERVICE_NOT_BOOKABLE` · 422 `AREA_NOT_SERVED` · 422 `VALIDATION_FAILED` · 429 `RATE_LIMITED` (10/h).
- Side effects: booking `Requested` with price snapshot (`UnitPrice`, `EstimatedTotal`, `VisitFee`, `CommissionPercent`),
  address snapshot, `ResponseDueAtUtc` (30 min same-day / 240 min scheduled, D-012), `AssignDueAtUtc` (company: slot − 120 min);
  slot held for the provider until response or timeout; `bkg.BookingFiles` `CustomerIssuePhoto`; history (null →
  `Requested`, action `create`); notification `booking.requested` to IW or every company admin; SignalR
  `InboxItemAdded`; `ops.ProductEvents` `booking-submitted`.
- Tables: bkg.Bookings, bkg.BookingFiles, bkg.BookingStatusHistory, fil.Files, pay.Payments (fee check), com.Notifications, com.OutboxMessages, ops.IdempotencyRecords, ops.ProductEvents
- Tests: T-STD · happy path → 201 `Requested` + one history row · restricted customer → 403 · unpaid visit fee → 409 and
  no booking row · price changed between preview and send → 409 `PRICE_CHANGED` · two customers book the same slot in
  parallel → one 201, one 409 `SLOT_TAKEN` · company with all members off duty → 409 `COMPANY_NO_AVAILABLE_MEMBER` · 6
  photos → 422 · someone else's uploadId → 422 · 11th booking in an hour → 429 · client sends `status` or `total` → 400.

### GET /bookings — my bookings (customer)
- Screens: C-25, C-02, C-23 (picker) · Requirements: FR-CUS-004, FR-BKS-005, FR-CAN-007
- Policy: `Customer` · Resource check: Own (filter)
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?group=upcoming|past|cancelled` or `?status=Completed,WorkSubmitted` · `&cursor=&limit=20` (max 100) ·
  `sort=slotStartUtc:asc` (upcoming default) | `createdAtUtc:desc`. Groups: upcoming = Active (§0.6); past = `Completed,
  Refunded`; cancelled = `Cancelled`.
- Response 200:
```json
{ "items": [ { "publicId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10", "bookingNumber": "WM-10001",
    "bookingType": "FixedPrice", "status": "WorkSubmitted",
    "service": { "publicId": "0193a400-3333-7aaa-8bbb-000000000003", "name": "Tap repair" },
    "provider": { "publicId": "0193a5b0-2222-7aaa-8bbb-000000000002", "displayName": "Hari T.", "type": "Individual", "photoUrl": null },
    "slotStartUtc": "2026-12-02T08:15:00Z", "amount": 800, "actionNeeded": "confirm-completion" } ],
  "nextCursor": null }
```
  - `actionNeeded`: `quote-to-review | confirm-completion | payment-pending | unpaid-visit-fee | review-available | null`.
- Errors: E-STD · 422 `VALIDATION_FAILED` (unknown group/status).
- Side effects: none.
- Tables: bkg.Bookings, bkg.QuoteVersions, pay.Payments, trs.Reviews
- Tests: T-STD · only own bookings returned (seed another customer's) · `group=cancelled` returns only Cancelled · cursor
  paging stable across inserts · unpaid fee booking flagged `unpaid-visit-fee`.

### GET /bookings/{id} — booking detail (customer view)
- Screens: C-15, C-18, C-21, C-22, C-23, C-26 · Requirements: FR-BKS-005, FR-BKF-003, FR-COMM-001/002, FR-COM-015, FR-PAY-001, FR-DSP-009, FR-REV-001, D-017, UX-18, UX-35
- Policy: `Customer` · Resource check: Own
- Idempotency: not needed · Concurrency: returns `ETag` (used by `PUT …/payment-method`) · Audit: no
- Request: none.
- Response 200 (abridged; fields absent when not applicable are `null`):
```json
{ "publicId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10", "bookingNumber": "WM-10001", "bookingType": "FixedPrice",
  "status": "Accepted", "allowedActions": ["cancel", "chat", "change-payment-method"],
  "service": { "publicId": "0193a400-3333-7aaa-8bbb-000000000003", "name": "Tap repair" }, "quantity": 2,
  "slotStartUtc": "2026-12-02T08:15:00Z", "slotEndUtc": "2026-12-02T10:15:00Z",
  "address": { "label": "Home", "text": "Jhamsikhel, Lalitpur-3, near Café 22", "wardId": 1203, "latitude": null, "longitude": null },
  "description": "Kitchen tap leaking at the base.",
  "photos": [ { "fileId": "0193a5c0-aaaa-7aaa-8bbb-00000000000a", "kind": "CustomerIssuePhoto" } ],
  "provider": { "publicId": "0193a5b0-2222-7aaa-8bbb-000000000002", "displayName": "Hari T.", "type": "Individual", "photoUrl": null },
  "member": null,
  "contact": { "providerPhone": "+9779841000001", "memberPhone": null, "companyPhone": null },
  "paymentMethod": "Cash",
  "priceSummary": { "baseAmount": 800, "approvedQuotes": [], "currentTotal": 800, "pendingQuotes": [], "visitFee": 200 },
  "responseDueAtUtc": null, "assignDueAtUtc": null,
  "cancellation": null,
  "chat": { "state": "Open", "openUntilUtc": null },
  "completedAtUtc": null, "reviewDueAtUtc": null, "reviewed": false, "disputeDueAtUtc": null,
  "caseId": null, "followUpBookingId": null, "parentBookingId": null }
```
  - `contact` follows §0.5 (all `null` outside the phone window). `cancellation` = `{ byRole, reasonLabel, cancelledAtUtc,
    fee, feeStatus: "Unpaid|Paid|None" }`. `member` = `{ publicId, firstName }` on company jobs.
- Errors: E-STD.
- Side effects: none.
- Tables: bkg.Bookings, bkg.BookingAssignments, bkg.BookingFiles, bkg.QuoteVersions, prv.Providers, prv.CompanyProfiles, idn.Users, com.Conversations, pay.Payments, trs.Reviews, trs.Cases
- Tests: T-STD · phones `null` in `Requested` and after `Completed`/`Cancelled` · company job: member + company phone,
  member `null` until assigned · `allowedActions` for each status match §1 for the customer role · provider token → 403.

### GET /bookings/{id}/timeline — status history
- Screens: C-15, P-13 · Requirements: FR-BKS-002, FR-BKS-005
- Policy: `Authenticated` · Resource check: Booking party
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?cursor=&limit=50` (oldest first).
- Response 200:
```json
{ "items": [
  { "occurredAtUtc": "2026-11-30T05:00:00Z", "fromStatus": null, "toStatus": "Requested", "action": "create", "actorRole": "Customer", "reasonLabel": null },
  { "occurredAtUtc": "2026-11-30T05:12:00Z", "fromStatus": "Requested", "toStatus": "Accepted", "action": "accept", "actorRole": "Provider", "reasonLabel": null } ],
  "nextCursor": null }
```
  - `actorRole`: `Customer | Provider | CompanyAdmin | Member | Support | Admin | System`. No staff names, no free-text notes.
- Errors: E-STD.
- Side effects: none.
- Tables: bkg.BookingStatusHistory, ops.ReasonCodes
- Tests: T-STD · CM of the assigned job can read; CM of another job → 404 · history is append-only (UPDATE rejected by trigger).

### PUT /bookings/{id}/payment-method — change cash/online
- Defined once in `API_PAYMENTS_ADMIN_SUPPORT.md` §1 (payments own this endpoint). Listed here only so booking screens can find it.

### GET /bookings/{id}/cancel-preview — fee and reasons before cancelling
- Screens: C-22, P-20 · Requirements: FR-CAN-001…003, FR-CAN-007, D-012, UX-08
- Policy: `Customer` or `Provider` · Resource check: Own (customer) / Provider-scoped (IW, CA; CM → 403, F-06)
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: none.
- Response 200 (customer):
```json
{ "cancellable": true, "fee": 200, "feeApplies": true, "policyCode": "customer-after-travel-visit-fee",
  "feeReasonText": "A visit fee of Rs. 200 applies because Hari T. started travelling at 1:40 PM.",
  "travelStartedAtUtc": "2026-12-02T07:55:00Z",
  "reasonList": "customer-cancel",
  "reasons": [ { "code": "changed-my-mind", "label": "Changed my mind", "requiresText": false },
               { "code": "other", "label": "Other", "requiresText": true } ] }
```
  - Customer: free while `EnRouteAtUtc` is null; after it, the booking's `VisitFee` (D-012) — for an Inspection booking
    the `InspectionFee` instead (FR-CAN-010; amount OD-04b; `policyCode` `customer-after-travel-inspection-fee`).
    `Assigned` follows the same rules as `Accepted` (FR-CAN-009). Provider caller: `fee` 0, `reasonList`
    `provider-cancel` (company admins also get list `company-member-unavailable`, no penalty, FR-COM-017),
    `consequenceText` "recorded and reviewed" (penalties Depends on OD-06b). Not cancellable → `cancellable: false`, `reasons: []`.
- Errors: E-STD.
- Side effects: none.
- Tables: bkg.Bookings, ops.ReasonCodes
- Tests: T-STD · before travel → fee 0 · after travel → visit fee · inspection booking after travel → inspection fee ·
  `Assigned` → cancellable, fee 0 · `InProgress` → `cancellable:false` · CM → 403.

---

## 4. Booking actions (state machine)

Common to every action in this section: `Idempotency: required` · `Concurrency: n/a` (state check in a transaction
with the booking `rowversion`; losing a race → 409 with `currentStatus`) · Response 200 = `BookingSummary`
(+ fields named per action) · Audit: no for customers/providers (history is the record) · E-STD always applies ·
history row + outbox + SignalR `BookingStatusChanged` on every success · notifications per FR-NOT-001.

### POST /bookings/{id}/accept — provider accepts a request or confirms the schedule
- Screens: P-11, CO-05 · Requirements: FR-BKF-004/005, FR-QUO-012, FR-QUO-013, FR-COM-007, FR-COM-012, FR-COM-019, FR-WRK-007, FR-CAT-009, FR-AUTH-012, NFR-REL-002, S-2
- Policy: `Provider` (IW; for company bookings `CompanyAdmin` only) · Resource check: Provider-scoped
- Idempotency: required · Concurrency: n/a (sp_getapplock on provider + booking rowversion) · Audit: no
- Request: `{}`
- Response 200:
```json
{ "publicId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10", "bookingNumber": "WM-10001", "bookingType": "FixedPrice",
  "status": "Assigned", "assignDueAtUtc": "2026-12-02T06:15:00Z", "allowedActions": ["assign", "cancel", "chat"] }
```
  - Resulting status per §1 row "accept". Quotation: selected version → `Approved` (`DecidedByUserId` = customer, time and
    channel of the selection, FR-QUO-009); `ApprovedQuoteVersionId` and `EstimatedTotal` set.
- Errors: E-STD · 403 `ACCOUNT_RESTRICTED` · 403 `PROVIDER_NOT_APPROVED` · 409 `ALREADY_ACCEPTED` (another accept won;
  body `currentStatus`) · 409 `INVALID_STATE_TRANSITION` (cancelled/expired) · 409 `RESPONSE_WINDOW_EXPIRED` (now >
  `ResponseDueAtUtc`, before the timeout job ran) · 409 `SLOT_TAKEN` (individual already holds the slot) · 409
  `COMPANY_NO_AVAILABLE_MEMBER` · 409 `PROVIDER_UNAVAILABLE` (rate `OutOfRange`, area removed, ID change pending
  review, provider suspended — FR-TRS-008).
- **Company capacity (FR-COM-019, FR-COM-020):** accept succeeds only if, for the slot, the number of active,
  ID-approved, on-duty members who are free (weekly hours, days off, company closed days, no overlapping assignment)
  is greater than the number of the company's **accepted but unassigned** bookings overlapping that slot. `Requested`
  bookings don't count. Checked in the application under the provider applock (T-09).
- Side effects: `AcceptedAtUtc`; individual: `bkg.BookingAssignments` row (`ProviderType = Individual`, slot blocked);
  company: no assignment row until `assign` (T-09); conversation created (chat opens, §9.0); phones visible from now
  (incl. `Assigned`, FR-COMM-004); notification `booking.accepted` to the customer; SignalR `BookingStatusChanged`,
  `InboxItemRemoved` (other company admins).
- Tables: bkg.Bookings, bkg.BookingAssignments, bkg.QuoteVersions, bkg.BookingStatusHistory, com.Conversations, com.ConversationMembers, prv.CompanyMembers, prv.AvailabilityRules, prv.DaysOff
- Tests: T-STD · IW fixed → `Accepted` · company fixed → `Assigned` · quotation → `QuotationApproved` and version
  `Approved` with customer as decider · inspection → `Accepted` · CM → 403 · restricted → 403 · after window → 409 ·
  **concurrency:** two company admins call accept at the same moment with different keys → exactly one 200, the other 409
  `ALREADY_ACCEPTED`; one history row, one customer notification · IW accepts two bookings with overlapping slots in
  parallel → one 200, one 409 `SLOT_TAKEN` · double-tap with the same key → same 200, one history row · company with 2
  free members and 2 accepted-unassigned bookings in the slot → 409 `COMPANY_NO_AVAILABLE_MEMBER`; with 2 `Requested`
  bookings instead → 200 · suspended provider → 409 `PROVIDER_UNAVAILABLE`.

### POST /bookings/{id}/reject — provider declines a request
- Screens: P-11 · Requirements: FR-BKF-004, FR-CAN-001/002, FR-QUO-013
- Policy: `Provider` (company: `CompanyAdmin`) · Resource check: Provider-scoped
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "reasonCode": "not-available", "note": null }` — list `provider-reject`; `note` ≤ 500, required when the reason `requiresText`.
- Response 200: `BookingSummary` with `status: "Cancelled"`, `allowedActions: []`.
- Errors: E-STD · 409 `INVALID_STATE_TRANSITION` / `ALREADY_ACCEPTED` · 422 `VALIDATION_FAILED` (unknown reason, missing text).
- Side effects: `Cancelled` with `CancelledByRole = Provider`, `CancelPolicyCode = provider-reject`, no fee; slot released;
  quotation/inspection booking: selected version/offer → `NotSelected` and the job request reopens (§6.0 "Reopening",
  FR-QUO-017); customer notified `booking.rejected` ("choose another provider" / "back to your request", FR-BKF-004).
- Tables: bkg.Bookings, bkg.BookingStatusHistory, bkg.QuoteVersions, bkg.InspectionOffers, bkg.JobRequests, ops.ReasonCodes
- Tests: T-STD · reason "other" without note → 422 · reject after accept → 409 · customer token → 403 · reject a selected
  quote → request back to `QuotesReceived`, other quotes selectable again · same after request expiry → request stays `Expired`.

### POST /bookings/{id}/assign — company admin assigns a member
- Screens: CO-06, P-11 · Requirements: FR-COM-005, FR-COM-007, FR-COM-012, FR-COM-014, FR-COM-016, FR-COM-019, FR-BKS-003, UX-15, UX-17, UX-19, F-04
- Policy: `CompanyAdmin` · Resource check: Provider-scoped (own company); member must be in the same company
- Idempotency: required · Concurrency: n/a (unique active assignment + member slot index + applock) · Audit: no
- Request: `{ "memberUserId": "0193a5b0-8888-7aaa-8bbb-000000000008" }` (a CA may pick themself if ID-verified, UX-19).
- Response 200:
```json
{ "publicId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10", "bookingNumber": "WM-10001", "bookingType": "FixedPrice",
  "status": "Accepted", "member": { "publicId": "0193a5b0-8888-7aaa-8bbb-000000000008", "firstName": "Bikash" },
  "assignmentOverdue": false, "allowedActions": ["reassign", "cancel", "chat"] }
```
- Errors: E-STD · 409 `INVALID_STATE_TRANSITION` (not `Assigned` and not a member-less company Accepted/QuotationApproved
  booking; or the slot has started — the system cancels it, FR-COM-021) · 409 `ALREADY_ASSIGNED` (use reassign) · 422 `MEMBER_NOT_ELIGIBLE` (body `reason`: `ID_NOT_APPROVED |
  DEACTIVATED | OFF_DUTY | DAY_OFF | OUTSIDE_HOURS`) · 409 `SLOT_TAKEN` (member already holds an overlapping job) · 404
  member not in this company.
- Side effects: assignment row (`MemberUserId`), member slot blocked (FR-COM-019); FixedPrice `Assigned` → `Accepted`
  (history), Quotation/Inspection: no status change (F-04, history row with `Action = assign`, same from/to); member added
  to conversation; notifications member `booking.assigned-to-you`, customer `booking.member-assigned`; SignalR
  `BookingAssignmentChanged`. Assigning after `AssignDueAtUtc` and before slot start is accepted and returns
  `assignmentOverdue: true` (FR-COM-021). Member eligibility uses member weekly hours, days off and company closed days
  (FR-COM-020, FR-WRK-013).
- Tables: bkg.BookingAssignments, bkg.Bookings, bkg.BookingStatusHistory, prv.CompanyMembers, prv.AvailabilityRules, prv.DaysOff, com.ConversationMembers
- Tests: T-STD · member off duty → 422 `OFF_DUTY` · member KYC pending → 422 · two admins assign two different members
  at once → one 200, one 409 `ALREADY_ASSIGNED` · member double-booked by two parallel assigns → one 409 `SLOT_TAKEN` ·
  CA not ID-verified assigns self → 422 · member of company B → 404 · quotation booking keeps `QuotationApproved` (F-04) ·
  assign at slot − 30 min → 200 with `assignmentOverdue: true` · at slot start the system job cancels an unassigned
  booking (no fee, provider cancellation) and a later assign → 409.

### POST /bookings/{id}/reassign — move a job to another member before travel
- Screens: CO-06, CO-03 · Requirements: FR-COM-017, FR-COM-014, FR-COM-019, UX-20
- Policy: `CompanyAdmin` · Resource check: Provider-scoped
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "memberUserId": "0193a5b0-9999-7aaa-8bbb-000000000009", "note": "Bikash is unwell" }` (note optional ≤ 500).
- Response 200: as `assign` with the new `member`.
- Errors: E-STD · 409 `INVALID_STATE_TRANSITION` (no active member, or `EnRouteAtUtc` set — "Travel already started") ·
  422 `MEMBER_NOT_ELIGIBLE` · 409 `SLOT_TAKEN` · 422 `VALIDATION_FAILED` (same member).
- Side effects: old assignment ended (`EndReason = Reassigned`), new one active; status unchanged (history row `reassign`);
  old member removed from conversation and from the SignalR booking group; notifications old member
  `booking.reassigned-away`, new member, customer; SignalR `BookingAssignmentChanged`.
- Tables: bkg.BookingAssignments, bkg.BookingStatusHistory, com.ConversationMembers
- Tests: T-STD · after start-travel → 409 · old member's `GET /provider/jobs/{id}` → 404 afterwards · new member clash → 409.

### POST /bookings/{id}/start-travel — worker is on the way
- Screens: P-14 · Requirements: FR-BKF-006, FR-CAN-003, D-012
- Policy: `ProviderWorker` · Resource check: Assigned worker
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{}`
- Response 200: `BookingSummary` (`WorkerEnRoute`, `allowedActions: ["verify-arrival","cancel","chat"]`).
- Errors: E-STD · 409 `INVALID_STATE_TRANSITION` · 409 `MEMBER_NOT_ASSIGNED` (company booking without member) · 403
  `FORBIDDEN` (CA not assigned to this job).
- Side effects: `EnRouteAtUtc` (customer cancellation now costs the visit fee, D-012); arrival code created
  (`bkg.BookingOtps` `Arrival`, encrypted + HMAC, expiry `otp.expiry-seconds`, 5 attempts — DB-06); notification
  `booking.en-route` to customer; SignalR `OtpIssued` (customer only).
- Tables: bkg.Bookings, bkg.BookingOtps, bkg.BookingStatusHistory
- Tests: T-STD · from `Requested` → 409 · QuotationApproved after arrival (`ArrivedAtUtc` set) → 409 · CA not assigned → 403 ·
  member of another job → 404 · cancel-preview afterwards shows the fee.

### POST /bookings/{id}/verify-arrival — enter the customer's arrival code
- Screens: P-14 · Requirements: FR-BKF-006, FR-AUTH-002, FR-TRS-004, NFR-SEC-006, US-05
- Policy: `ProviderWorker` · Resource check: Assigned worker
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "code": "482913" }` — 6 digits; Devanagari digits accepted and normalised.
- Response 200: `BookingSummary` (`Arrived`; `allowedActions` `start-work` or `start-inspection`).
- Errors: E-STD · 422 `OTP_INVALID` (body `attemptsLeft`) · 422 `OTP_EXPIRED` · 422 `OTP_ATTEMPTS_EXCEEDED` (code
  invalidated; customer must get a new code) · 409 `INVALID_STATE_TRANSITION` · 429 `RATE_LIMITED` (30 code checks/h/user).
- Side effects: code consumed (`ConsumedByUserId`), `ArrivedAtUtc`; failed attempts counted and feed the OTP-failure fraud
  rule (no automatic penalty); customer notified `booking.arrived`. The code is never logged or echoed.
- Tables: bkg.BookingOtps, bkg.Bookings, bkg.BookingStatusHistory, trs.FraudFlags (rule)
- Tests: T-STD · correct code → `Arrived` · completion code used here → 422 `OTP_INVALID` (purpose-bound) · 5 wrong →
  `OTP_ATTEMPTS_EXCEEDED`, correct code afterwards still rejected · expired → 422 · log scan contains no code.

### POST /bookings/{id}/start-inspection — begin the inspection visit
- Screens: P-13 · Requirements: FR-QUO-012, UX-01
- Policy: `ProviderWorker` · Resource check: Assigned worker
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{}`
- Response 200: `BookingSummary` (`Inspection`; `allowedActions` include `submit-quote` for IW / CA).
- Errors: E-STD · 409 `INVALID_STATE_TRANSITION` (not `Arrived`, or booking type not Inspection).
- Side effects: customer notified `booking.inspecting`.
- Tables: bkg.Bookings, bkg.BookingStatusHistory
- Tests: T-STD · FixedPrice booking → 409 · from `WorkerEnRoute` → 409.

### POST /bookings/{id}/start-work — work begins
- Screens: P-13 · Requirements: FR-BKF-006/007, FR-QUO-006, SRS §6.3
- Policy: `ProviderWorker` · Resource check: Assigned worker
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{}`
- Response 200: `BookingSummary` (`InProgress`; `allowedActions` `submit-work`, `submit-quote` (IW/CA) or `flag-extra-work` (CM)).
- Errors: E-STD · 409 `INVALID_STATE_TRANSITION` (Inspection booking without an approved quote; Starting-from booking in
  `Arrived` without an approved on-site quote — FR-BKF-016; `QuotationApproved` before arrival; `QuotationPending`).
- Side effects: `WorkStartedAtUtc`; customer notified `booking.in-progress`. From this point the booking can't be cancelled (dispute only).
- Tables: bkg.Bookings, bkg.BookingStatusHistory
- Tests: T-STD · `Requested` → `InProgress` skip → 409 · Inspection booking in `Arrived` → 409 · Starting-from booking in
  `Arrived` → 409 · on-site `QuotationApproved` → 200.

### POST /bookings/{id}/submit-work — submit completion evidence
- Screens: P-15 · Requirements: FR-BKF-008, FR-QUO-015, UX-04, UX-36, FR-DSP-011, D-015
- Policy: `ProviderWorker` · Resource check: Assigned worker
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "photoUploadIds": ["0193a5c0-bbbb-7aaa-8bbb-00000000000b"], "notes": "Replaced washer and tested for 10 minutes." }`
  - ≥ 1 photo **or** notes ≥ 10 chars; photos ≤ 10, purpose `WorkEvidence`; notes ≤ 1000.
- Response 200: `BookingSummary` (`WorkSubmitted`; `allowedActions` `verify-completion`, `record-cash` for cash jobs).
- Errors: E-STD · 409 `EXTRA_WORK_QUOTE_PENDING` (a submitted extra-work version awaits the customer — approve, reject
  or withdraw first) · 409 `INVALID_STATE_TRANSITION` · 422 `VALIDATION_FAILED` / `PHOTO_LIMIT_REACHED`.
- Side effects: `WorkSubmittedAtUtc`; `bkg.BookingFiles` `WorkEvidence` (immutable evidence, FR-DSP-004); completion code
  created (`BookingOtps` `Completion`); 48 h follow-up and reminders scheduled (§2); cash can now be recorded
  (FR-PAY-016); customer notified `booking.work-submitted`; SignalR `OtpIssued` (customer).
- Tables: bkg.Bookings, bkg.BookingFiles, bkg.BookingOtps, bkg.QuoteVersions, bkg.BookingStatusHistory
- Tests: T-STD · pending extra-work quote → 409 and status unchanged · withdraw it → submit succeeds · 11 photos → 422 ·
  no photo and 5-char notes → 422 · from `Arrived` → 409.

### POST /bookings/{id}/verify-completion — provider enters the customer's completion code
- Screens: P-15 · Requirements: FR-BKF-009, FR-BKF-013, FR-AUTH-002, UX-03, US-05
- Policy: `ProviderWorker` · Resource check: Assigned worker
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "code": "771204" }`
- Response 200: `BookingSummary` (`Completed`; `allowedActions` `record-cash` for cash jobs).
- Errors: E-STD · 422 `OTP_INVALID` / `OTP_EXPIRED` / `OTP_ATTEMPTS_EXCEEDED` · 409 `INVALID_STATE_TRANSITION` (e.g.
  customer already confirmed in the app) · 429 `RATE_LIMITED`.
- Side effects: as confirm-completion with `CompletionMethod = CustomerCodeViaProvider` (the valid code counts as the
  customer's confirmation). Cash amount is confirmed later by the customer on C-19 (payments file).
- Tables: as confirm-completion + bkg.BookingOtps
- Tests: T-STD · arrival code used here → 422 · there is no provider endpoint that completes without a code (US-05: provider
  calling `confirm-completion` → 403) · race: customer confirms while provider enters code → one 200, other 409.

### POST /bookings/{id}/confirm-completion — customer confirms in the app
- Screens: C-18 · Requirements: FR-BKF-009, FR-BKF-011, FR-BKF-013, FR-PAY-002, FR-PAY-016, D-010, UX-12, US-05
- Policy: `Customer` · Resource check: Own
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "cashAmountConfirmed": 1000 }`
  - Required when payment method is Cash **and** the provider has recorded cash; must be absent otherwise (422). > 0, 2 decimals.
- Response 200:
```json
{ "publicId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10", "bookingNumber": "WM-10001", "bookingType": "FixedPrice",
  "status": "Completed", "finalAmount": 1500, "paymentStatus": "CashMismatch",
  "allowedActions": ["review", "report-problem", "chat"] }
```
- Errors: E-STD · 409 `INVALID_STATE_TRANSITION` (no longer `WorkSubmitted`, e.g. admin completed or disputed) · 422 `VALIDATION_FAILED`.
- Side effects: `CompletedAtUtc`, `CompletionMethod = CustomerApp`, `FinalAmount` (base or approved main quote + approved
  extra work; visit/inspection fee inclusion Depends on OD-04b); live completion code invalidated; payment record and
  commission per payments file (online payment only now, D-010); cash: `CustomerConfirmedAmount`, mismatch →
  `CashMismatch` flagged for review, no penalty (S-6); chat read-only at +7 days; phones hidden; review window
  (14 d) and dispute window (7 d) start; `Providers.CompletedJobCount` +1; notifications `booking.completed`,
  `review.request`, `payment.due`; follow-up case job cancelled.
- Tables: bkg.Bookings, bkg.BookingOtps, bkg.BookingAssignments (`EndReason = Completed`), bkg.BookingStatusHistory, pay.Payments, pay.Commissions, com.Conversations, prv.Providers
- Tests: T-STD · provider token → 403 (US-05) · cash recorded 1500, confirmed 1000 → `CashMismatch` · cash recorded but
  amount missing → 422 · online booking with amount → 422 · from `InProgress` → 409 · any action after `Completed`
  except report-problem → 409.

### POST /bookings/{id}/report-problem — open a dispute
- Screens: C-18, C-23, P-20 · Requirements: FR-BKF-009, FR-DSP-001…004, FR-DSP-009, UX-22
- Policy: `Customer` or `Provider` (IW, CA; CM → 403, F-06) · Resource check: Booking party
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "categoryCode": "work-not-completed", "description": "Tap still drips after the visit.", "uploadIds": [] }`
  - list `problem-report`; description 10–2000; photos ≤ 5 (`CaseEvidence`).
- Response 200:
```json
{ "publicId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10", "bookingNumber": "WM-10001", "bookingType": "FixedPrice",
  "status": "Disputed", "case": { "publicId": "0193a5e0-cccc-7aaa-8bbb-00000000000c", "caseNumber": "CS-1001" },
  "allowedActions": [] }
```
- Errors: E-STD · 409 `INVALID_STATE_TRANSITION` (other statuses — use `POST /cases` for complaints) · 422
  `DISPUTE_WINDOW_CLOSED` (> `CompletedAtUtc` + 7 days) · 403 `FORBIDDEN` (provider at `WorkSubmitted`).
- Side effects: `trs.Cases` `Dispute` (`Open`, SLA dates per D-023, `AgainstUserId` = other party); description and photos
  stored as `trs.CaseMessages` (Parties); `HasOpenDispute = 1` pauses payout/refund (FR-DSP-003); completion code
  invalidated; follow-up job cancelled; phones hidden while `Disputed` — contact goes through the case (FR-COMM-004);
  the other party and the provider's company admins can see the case (FR-DSP-014, §12); notifications to the other
  party and support queue; SignalR `BookingStatusChanged`, `CaseUpdated`. Money outcomes: price reduction before
  payment, refund after (FR-DSP-012 — admin file).
- Tables: trs.Cases, trs.CaseMessages, bkg.Bookings, bkg.BookingOtps, bkg.BookingStatusHistory
- Tests: T-STD · WorkSubmitted → `Disputed`, completion not recorded (US-05) · Completed day 6 → 200, day 8 → 422 ·
  provider at WorkSubmitted → 403 · CM → 403 · payout attempt afterwards blocked (US-10, payments file) · booking detail
  in `Disputed` has `contact` all `null`.

### POST /bookings/{id}/cancel — cancel with a reason
- Screens: C-22, P-20, CO-03 · Requirements: FR-CAN-001…003, FR-CAN-007, FR-CAN-009, FR-CAN-010, FR-COMM-001 (amended), FR-COM-017, FR-QUO-017, FR-TRS-008, D-012, D-026, UX-08, UX-35
- Policy: `Customer` or `Provider` (IW, CA — also when the provider is suspended, FR-TRS-008) · Resource check: Own / Provider-scoped
- Idempotency: required · Concurrency: n/a · Audit: no (admin cancel is audited — other file)
- Request: `{ "reasonCode": "changed-my-mind", "note": null, "expectedFee": 200 }`
  - Customer: list `customer-cancel`, `expectedFee` required (from cancel-preview). Provider: list `provider-cancel`, or
    (company admins) `company-member-unavailable` (T-16); `expectedFee` must be absent. `note` ≤ 500, required when
    `requiresText`. Allowed from every Cancellable status, including `Assigned` (FR-CAN-009).
- Response 200:
```json
{ "publicId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10", "bookingNumber": "WM-10001", "bookingType": "FixedPrice",
  "status": "Cancelled", "cancellationFee": 200, "feeStatus": "Unpaid", "allowedActions": ["pay"] }
```
- Errors: E-STD · 409 `CANCELLATION_FEE_CHANGED` (body adds the new preview) · 409 `INVALID_STATE_TRANSITION`
  (`InProgress`, `WorkSubmitted`, already cancelled — "report a problem instead") · 403 `FORBIDDEN` (CM) · 422 `VALIDATION_FAILED`.
- Side effects: `CancelledAtUtc/ByUserId/ByRole`, `CancelReasonCodeId`, `CancelNote`, `CancelPolicyCode`
  (`customer-before-travel-free` | `customer-after-travel-visit-fee` | `customer-after-travel-inspection-fee` |
  `provider-cancel` | `company-member-unavailable`), `CancellationFee` (visit fee; inspection fee for Inspection bookings,
  FR-CAN-010, amount OD-04b); assignment ended (`Cancelled`), slot released; live codes invalidated; chat read-only
  immediately, phones hidden; fee → `pay.Payments` `CancellationFee` `Pending` (payable online or cash, UX-08; blocks new
  bookings until paid; no commission on it, FR-PAY-018); provider cancellations recorded for review (penalties Depends on
  OD-06b; none for `company-member-unavailable`, FR-COM-017); quotation/inspection booking cancelled by the customer while
  `Requested`: job request reopens (FR-QUO-017, §6.0); other party notified `booking.cancelled`.
- Tables: bkg.Bookings, bkg.BookingAssignments, bkg.BookingOtps, bkg.BookingStatusHistory, bkg.JobRequests, bkg.QuoteVersions, com.Conversations, pay.Payments, ops.ReasonCodes
- Tests: T-STD · before travel → fee 0 · after travel → fee = VisitFee and `UNPAID_FEE_BLOCKS_BOOKING` on next `POST
  /bookings` · inspection booking after travel → fee = InspectionFee · cancel from `Assigned` → 200, fee 0 · provider
  starts travel between preview and cancel → 409 `CANCELLATION_FEE_CHANGED` · `InProgress` → 409 · CM → 403 · chat send
  afterwards → 409 `CHAT_READ_ONLY` · customer cancels selected-quote booking in `Requested` → request reopens ·
  `Cancelled` row has actor, role, reason (DB CHECK).

---

## 5. Arrival and completion codes (customer display)

Codes are 6 digits, purpose-bound (`Arrival` / `Completion`), single-use, expire after `otp.expiry-seconds` (default
300 s) and allow 5 attempts (FR-AUTH-002). Stored encrypted (so the customer's app can show them again) plus an HMAC for
verification (DB-06). Never logged, never sent by push/SignalR, never visible to the provider side. Responses carry
`Cache-Control: no-store`.

### GET /bookings/{id}/otp/{purpose} — show my current code
- Screens: C-15 (`arrival`), C-18 (`completion`) · Requirements: FR-BKF-006, FR-BKF-013, FR-AUTH-002, DB-06
- Policy: `Customer` · Resource check: Own
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `purpose` = `arrival` (only in `WorkerEnRoute`) | `completion` (only in `WorkSubmitted`).
- Response 200: `{ "purpose": "arrival", "code": "482913", "expiresAtUtc": "2026-12-02T08:05:00Z", "attemptsLeft": 5 }`
  — when the live code expired or is locked: `{ "purpose": "arrival", "code": null, "state": "Expired|Locked", "expiresAtUtc": … }`.
- Errors: E-STD · 409 `OTP_NOT_AVAILABLE` (status doesn't use this purpose) · 404 unknown purpose.
- Side effects: none (decrypts the live code only).
- Tables: bkg.BookingOtps
- Tests: T-STD · provider token → 403 · `completion` during `WorkerEnRoute` → 409 · response has `no-store` · code absent from logs.

### POST /bookings/{id}/otp/{purpose}/regenerate — get a new code (new endpoint)
- Screens: C-15, C-18 ("Get a new code") · Requirements: FR-AUTH-002, FR-BKF-013
- Policy: `Customer` · Resource check: Own
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{}`
- Response 201: same body as GET with the new code.
- Errors: E-STD · 409 `OTP_NOT_AVAILABLE` · 429 `RATE_LIMITED` (shares the code-check limit).
- Side effects: current live code `InvalidatedAtUtc`; new row (filtered UNIQUE keeps one live code per purpose).
- Tables: bkg.BookingOtps
- Tests: T-STD · old code rejected after regenerate · two parallel regenerates with different keys → one live code only.

---

## 6. Job requests and quotations

Quote-job flow: C-09 → C-10 → C-16/C-17 → C-15 (customer); P-10 → P-11 → P-12 (provider). Matching is by the system
only, up to 5 providers (FR-QUO-002 as changed by UX-07, D-026). A provider gives **one** response per request: a quote,
an inspection offer or a decline (P-11).

### 6.0 Quote model
- A **quote** (`bkg.Quotes`, `quoteId` = PublicId) is one provider's thread for one job request or booking, with
  `purpose` `Initial | AfterInspection | ExtraWork`. Each change is a new immutable **version** (`versionNo` 1, 2, …;
  FR-QUO-007). Amounts, items, validity and terms never change after insert (DB trigger); only status/decision columns do.
- Version statuses: `Submitted → Selected → Approved` (quote job), `Submitted → Approved | Rejected` (booking),
  `Superseded` (a newer version was submitted while this one was `Submitted`, or a newer version was approved while this
  one was `Approved`), `NotSelected`, `Expired`, `Withdrawn`.
- `QuoteVersion` shape:
```json
{ "quoteId": "0193a5d1-6666-7aaa-8bbb-000000000006", "purpose": "Initial", "versionNo": 2, "status": "Submitted",
  "items": [ { "lineNo": 1, "itemType": "Labour", "description": "Damp treatment, 2 walls", "quantity": 2, "unit": "wall", "unitPrice": 1500, "amount": 3000 },
             { "lineNo": 2, "itemType": "Materials", "description": "Waterproof primer", "quantity": 4, "unit": "litre", "unitPrice": 450, "amount": 1800 } ],
  "subtotalsByType": { "labour": 3000, "materials": 1800, "travel": 0, "other": 0 },
  "subtotal": 4800, "discount": 300, "total": 4500, "estimatedDuration": "2 days",
  "validUntilUtc": "2026-12-07T05:00:00Z", "isExpired": false, "termsText": "Customer provides ladder access.",
  "proposedSlotStartUtc": "2026-12-04T03:15:00Z", "proposedSlotEndUtc": "2026-12-04T11:15:00Z",
  "submittedAtUtc": "2026-11-30T05:00:00Z",
  "decision": { "decidedByRole": null, "decidedAtUtc": null, "channel": null } }
```
- Quote request body (create and revise): `{ items[1..quote.max-lines]{ itemType, description 2–200, quantity > 0,
  unit? ≤ 30, unitPrice ≥ 0 }, discount ≥ 0 and ≤ subtotal, estimatedDuration? ≤ 50, validUntilUtc?, termsText? ≤ 1000,
  proposedSlotStartUtc?, proposedSlotEndUtc? }`. No total fields (T-13).
  - `validUntilUtc` default now + `quote.validity-default-days` (7), max now + `quote.validity-max-days` (30), must be in
    the future (UX-05) → else 422 `VALIDITY_OUT_OF_RANGE`. Max lines `quote.max-lines` (50, T-04) → 422 `VALIDATION_FAILED`.
  - **Proposed time (FR-QUO-016):** required on job-request quotes (v1 and revisions), inside the request's preferred
    window, in the future, end > start; selecting the quote books this time. Not used on booking quotes (must be absent).
  - Tax lines: Depends on OD-04b. Materials handling: Depends on OD-04b.
- **Reopening a job request (FR-QUO-017):** when a quote/inspection booking made from a request is rejected or times out
  in `Requested`, cancelled by the customer while `Requested`, or the system cancels it, and the request has not expired:
  request → `QuotesReceived`, `BookedBookingId` cleared; the selected version/offer → `NotSelected`; every other
  version/offer that was set `NotSelected` by that selection and is still valid goes back to `Submitted` / `Offered`
  (expired ones → `Expired`); customer notified `job-request.reopened`; SignalR `JobRequestUpdated`. If the request has
  expired it stays `Expired`.

### POST /job-requests — ask for quotes
- Screens: C-09 · Requirements: FR-QUO-001, FR-QUO-002, FR-QUO-011, FR-QUO-012, FR-CAN-007, FR-AUTH-012, NFR-SEC-007, UX-07, UX-08, UX-36
- Policy: `Customer` · Resource check: own address; own uploads
- Idempotency: required · Concurrency: n/a · Audit: no
- Request:
```json
{ "serviceId": "0193a400-3333-7aaa-8bbb-00000000000d", "description": "Two bedroom walls have damp patches; repaint needed.",
  "uploadIds": ["0193a5c0-dddd-7aaa-8bbb-00000000000e"], "addressId": "0193a4f0-4444-7aaa-8bbb-000000000004",
  "preferredFromUtc": "2026-12-03T02:15:00Z", "preferredToUtc": "2026-12-05T12:15:00Z", "preferredTimeOfDay": "Morning",
  "budgetMin": null, "budgetMax": 15000 }
```
  - Service must allow quotation (`Quotation|Both`) · description 10–2000 · photos ≤ 5 (`BookingPhoto`) · address own,
    ward enabled · window start in the future, end ≥ start · `preferredTimeOfDay` `Morning|Afternoon|Evening|Any`
    (optional, default `Any`; `JobRequests.PreferredTimeOfDay`, T-05) · budgets > 0, min ≤ max (C-09's single budget →
    `budgetMax`).
- Response 201:
```json
{ "publicId": "0193a5d0-5555-7aaa-8bbb-000000000005", "status": "Open", "expiresAtUtc": "2026-12-07T05:00:00Z", "invitedCount": 4 }
```
- Errors: E-STD · 403 `ACCOUNT_RESTRICTED` · 409 `UNPAID_FEE_BLOCKS_BOOKING` · 409 `SERVICE_NOT_BOOKABLE` · 422
  `AREA_NOT_SERVED` · 422 `VALIDATION_FAILED` · 429 `RATE_LIMITED` (10/h, shared with bookings).
- Side effects: `ExpiresAtUtc` = now + `jobrequest.expiry-days`; up to `jobrequest.max-recipients` eligible providers
  (FR-SRC-002 rules) written to `JobRequestRecipients` (`Pending`); `invitedCount` may be 0 (C-10 empty state);
  `BookingFiles` (`JobRequestId`, `CustomerIssuePhoto`); notifications `job-request.new` to each IW / company admin;
  SignalR `InboxItemAdded`; product event `quote-request-submitted`.
- Tables: bkg.JobRequests, bkg.JobRequestRecipients, bkg.BookingFiles, fil.Files, com.Notifications, ops.ProductEvents
- Tests: T-STD · max 5 recipients with 9 eligible · ineligible providers (off duty, rate inactive, other ward) not invited ·
  restricted → 403 · unpaid fee → 409 · service without quotation → 409 · 6 photos → 422.

### GET /job-requests — my quote requests
- Screens: C-25, C-02 · Requirements: FR-CUS-004, FR-QUO-011
- Policy: `Customer` · Resource check: Own
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?status=Open,QuotesReceived&cursor=&limit=20` (default all, newest first).
- Response 200:
```json
{ "items": [ { "publicId": "0193a5d0-5555-7aaa-8bbb-000000000005", "status": "QuotesReceived",
  "service": { "publicId": "0193a400-3333-7aaa-8bbb-00000000000d", "name": "Room painting" },
  "expiresAtUtc": "2026-12-07T05:00:00Z", "quotesCount": 3, "inspectionOffersCount": 1, "bookedBookingId": null } ],
  "nextCursor": null }
```
- Errors: E-STD · 422 `VALIDATION_FAILED`.
- Side effects: none.
- Tables: bkg.JobRequests, bkg.Quotes, bkg.InspectionOffers
- Tests: T-STD · only own requests · status filter.

### GET /job-requests/{id} — request detail with responses and inspection offers
- Screens: C-10, C-16, C-17 · Requirements: FR-QUO-002, FR-QUO-005, FR-QUO-011, FR-QUO-012, FR-SRC-006, D-017
- Policy: `Customer` · Resource check: Own
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: none.
- Response 200:
```json
{ "publicId": "0193a5d0-5555-7aaa-8bbb-000000000005", "status": "QuotesReceived",
  "service": { "publicId": "0193a400-3333-7aaa-8bbb-00000000000d", "name": "Room painting" },
  "description": "Two bedroom walls have damp patches; repaint needed.", "photos": [ { "fileId": "0193a5c0-dddd-7aaa-8bbb-00000000000e" } ],
  "address": { "label": "Home", "text": "Jhamsikhel, Lalitpur-3, near Café 22" },
  "preferredFromUtc": "2026-12-03T02:15:00Z", "preferredToUtc": "2026-12-05T12:15:00Z", "preferredTimeOfDay": "Morning",
  "budgetMin": null, "budgetMax": 15000,
  "expiresAtUtc": "2026-12-07T05:00:00Z", "invitedCount": 4, "declinedCount": 1,
  "quotes": [ { "quoteId": "0193a5d1-6666-7aaa-8bbb-000000000006",
      "provider": { "publicId": "0193a5b0-2222-7aaa-8bbb-000000000002", "displayName": "Hari T.", "type": "Individual", "photoUrl": null },
      "latestVersionNo": 2, "total": 4500, "validUntilUtc": "2026-12-07T05:00:00Z", "status": "Submitted",
      "proposedSlotStartUtc": "2026-12-04T03:15:00Z", "proposedSlotEndUtc": "2026-12-04T11:15:00Z" } ],
  "inspectionOffers": [ { "offerId": "0193a5d2-7777-7aaa-8bbb-000000000007",
      "provider": { "publicId": "0193a5b0-aaaa-7aaa-8bbb-00000000000f", "displayName": "Bright Paints", "type": "Company", "photoUrl": null },
      "fee": 500, "termsText": "Fee covers a 1-hour inspection.", "proposedSlotStartUtc": "2026-12-03T04:15:00Z",
      "proposedSlotEndUtc": "2026-12-03T05:15:00Z", "validUntilUtc": "2026-12-07T05:00:00Z", "status": "Offered" } ],
  "bookedBookingId": null, "allowedActions": ["select-quote", "select-inspection", "cancel-request"] }
```
  - No provider phone or contact details (no accepted booking). Inspection fee refund/credit: Depends on OD-04b.
    Proposed slots from `QuoteVersions` / `InspectionOffers` `ProposedSlotStart/EndUtc` (v1.1).
- Errors: E-STD.
- Side effects: none.
- Tables: bkg.JobRequests, bkg.JobRequestRecipients, bkg.Quotes, bkg.QuoteVersions, bkg.InspectionOffers, prv.Providers
- Tests: T-STD · another customer's request → 404 · body contains no phone fields.

### GET /job-requests/{id}/quotes — full quotes for comparison
- Screens: C-16, C-17, C-10 · Requirements: FR-QUO-004, FR-QUO-005, FR-QUO-007, FR-QUO-008, FR-QUO-014
- Policy: `Customer` · Resource check: Own
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?sort=total:asc|rating:desc`.
- Response 200: `{ "items": [ { "quoteId": "…", "provider": { …ProviderRef, "labels": ["IdVerified"], "ratingAverage": 4.6,
  "ratingCount": 23, "completedJobCount": 41 }, "latest": QuoteVersion, "versions": [QuoteVersion, …] } ] }` — all
  versions with items (history for C-17; at most 5 threads).
- Errors: E-STD.
- Side effects: none.
- Tables: bkg.Quotes, bkg.QuoteVersions, bkg.QuoteItems, prv.Providers, prv.ProviderBadges
- Tests: T-STD · total = Σ item amounts − discount · v1 unchanged after v2 submitted (v1 `Superseded`) · `isExpired`
  true after `ValidUntilUtc`.

### POST /job-requests/{id}/quotes/{quoteId}/select — choose a quote (creates booking)
- Screens: C-16, C-17 · Requirements: FR-QUO-005, FR-QUO-008, FR-QUO-009, FR-QUO-013, FR-QUO-016, FR-CAN-007, FR-AUTH-012, D-012, UX-02
- Policy: `Customer` · Resource check: Own (quote must belong to this request)
- Idempotency: required · Concurrency: n/a (job request rowversion) · Audit: no
- Request:
```json
{ "versionNo": 2, "paymentMethod": "Cash" }
```
  - `versionNo` must be the latest version, `Submitted`, not expired. The booking slot is the version's
    `proposedSlotStartUtc/EndUtc`; the customer chooses `paymentMethod` here (FR-QUO-016). Sending a slot → 400.
- Response 201:
```json
{ "publicId": "0193a5c3-0b2c-7d4e-8f50-6a7b8c9d0e21", "bookingNumber": "WM-10002", "bookingType": "Quotation",
  "status": "Requested", "responseDueAtUtc": "2026-11-30T09:10:00Z", "allowedActions": ["cancel"] }
```
- Errors: E-STD · 403 `ACCOUNT_RESTRICTED` · 409 `UNPAID_FEE_BLOCKS_BOOKING` · 409 `QUOTE_EXPIRED` · 409
  `QUOTE_SUPERSEDED` · 409 `QUOTE_NOT_AVAILABLE` (withdrawn / not selectable) · 409 `JOB_REQUEST_CLOSED` (expired,
  booked, cancelled) · 409 `SLOT_TAKEN` (provider no longer free at the proposed time) · 409 `PROVIDER_UNAVAILABLE`
  (provider suspended/restricted since quoting) · 422 `VALIDATION_FAILED` (proposed time already passed).
- Side effects: booking `Requested`, type `Quotation`, `JobRequestId`, slot = proposed time, price snapshot = version total, response window per
  D-012; version → `Selected` with `DecidedByUserId` (customer), `DecidedAtUtc`, `DecisionChannel` (App/Web from the
  session); other threads' live versions → `NotSelected`, open offers → `NotSelected` (FR-QUO-005); request → `Booked`,
  `BookedBookingId`; notifications: chosen provider `quote.selected` (confirm schedule), others `quote.not-selected`;
  SignalR `InboxItemAdded` / `InboxItemRemoved`, `JobRequestUpdated`.
- Tables: bkg.Bookings, bkg.QuoteVersions, bkg.InspectionOffers, bkg.JobRequests, bkg.BookingStatusHistory, com.Notifications
- Tests: T-STD · expired version → 409 · v1 while v2 exists → 409 · two parallel selects of different quotes → one 201,
  one 409 `JOB_REQUEST_CLOSED` · other quotes `NotSelected` · booking slot equals the version's proposed time · body with
  `slotStartUtc` → 400 · provider `accept` → `QuotationApproved` · provider `reject` → request reopens and the other
  quotes are selectable again (FR-QUO-017).

### POST /job-requests/{id}/inspection-offers/{offerId}/select — choose an inspection visit (creates booking)
- Screens: C-16, C-17 · Requirements: FR-QUO-012, FR-CAN-007, FR-AUTH-012, UX-01, F-07
- Policy: `Customer` · Resource check: Own
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "paymentMethod": "Cash" }` — slot = the offer's `ProposedSlotStart/EndUtc` (v1.1, T-05).
- Response 201: `BookingSummary` (`bookingType: "Inspection"`, `status: "Requested"`) + `responseDueAtUtc`.
- Errors: E-STD · 403 `ACCOUNT_RESTRICTED` · 409 `UNPAID_FEE_BLOCKS_BOOKING` · 409 `OFFER_NOT_AVAILABLE` (withdrawn,
  expired) · 409 `JOB_REQUEST_CLOSED` · 409 `SLOT_TAKEN`.
- Side effects: booking `Requested`, type `Inspection`, `InspectionOfferId`, `InspectionFee` snapshot (amount and payment
  Depends on OD-04b; normal commission on inspection fees, FR-PAY-018); offer → `Selected`; **F-07 (confirmed):** all
  other quotes' live versions and offers → `NotSelected`, request → `Booked`; notifications as for select quote. If the
  booking later ends in `Requested` (reject, timeout, customer cancel) the request reopens (§6.0).
- Tables: bkg.Bookings, bkg.InspectionOffers, bkg.QuoteVersions, bkg.JobRequests, bkg.BookingStatusHistory
- Tests: T-STD · withdrawn offer → 409 · other quotes become `NotSelected` (F-07) · accept → `Accepted`, then inspection
  path (§1) · timeout → request reopens, other offers back to `Offered`.

### POST /job-requests/{id}/cancel — customer cancels an open quote request (new endpoint)
- Screens: C-10 (new "Cancel request" action) · Requirements: FR-QUO-019
- Policy: `Customer` · Resource check: Own
- Idempotency: required · Concurrency: n/a (job request rowversion) · Audit: no
- Request: `{ "note": null }` (optional ≤ 500; no reason list).
- Response 200: `{ "publicId": "0193a5d0-5555-7aaa-8bbb-000000000005", "status": "Cancelled", "allowedActions": [] }`
- Errors: E-STD · 409 `JOB_REQUEST_CLOSED` (`Booked`, `Expired`, `Cancelled` — a booking made from it is cancelled on
  the booking instead).
- Side effects: request → `Cancelled`; live quote versions → `NotSelected`, open offers → `NotSelected`; recipients
  notified `job-request.cancelled`; SignalR `InboxItemRemoved` (reason `Cancelled`), `JobRequestUpdated`.
- Tables: bkg.JobRequests, bkg.QuoteVersions, bkg.InspectionOffers, com.Notifications
- Tests: T-STD · `Booked` request → 409 · quoting on a cancelled request → 409 `JOB_REQUEST_CLOSED` · provider token → 403.

### GET /provider/job-requests/{id} — provider view of a job request
- Screens: P-11, P-12, CO-05 · Requirements: FR-QUO-002, FR-QUO-011, FR-QUO-012, FR-SRC-006, D-017, D-026
- Policy: `Provider` (IW, CA) · Resource check: Recipient
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: none.
- Response 200:
```json
{ "publicId": "0193a5d0-5555-7aaa-8bbb-000000000005", "status": "Open",
  "service": { "publicId": "0193a400-3333-7aaa-8bbb-00000000000d", "name": "Room painting" },
  "description": "Two bedroom walls have damp patches; repaint needed.", "photos": [ { "fileId": "0193a5c0-dddd-7aaa-8bbb-00000000000e" } ],
  "area": { "municipality": "Lalitpur Metropolitan City", "wardNo": 3 }, "customer": { "firstName": "Sita" },
  "preferredFromUtc": "2026-12-03T02:15:00Z", "preferredToUtc": "2026-12-05T12:15:00Z", "budgetMin": null, "budgetMax": 15000,
  "expiresAtUtc": "2026-12-07T05:00:00Z", "inspectionFee": 500,
  "myResponse": { "response": "Pending", "quote": null, "inspectionOffer": null },
  "allowedActions": ["submit-quote", "offer-inspection", "decline"] }
```
  - Never: exact address, customer phone, other providers' quotes or offers.
- Errors: E-STD (CM → 403).
- Side effects: none.
- Tables: bkg.JobRequests, bkg.JobRequestRecipients, bkg.Quotes, bkg.InspectionOffers, cat.Services
- Tests: T-STD · non-recipient provider → 404 · no address text or competitor data · CM → 403.

### POST /job-requests/{id}/decline — provider not interested
- Screens: P-11 · Requirements: FR-QUO-002
- Policy: `Provider` (IW, CA) · Resource check: Recipient
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "reasonCode": "price-not-suitable", "note": null }` — both optional; list `provider-reject`.
- Response 200: `{ "jobRequestId": "0193a5d0-5555-7aaa-8bbb-000000000005", "response": "Declined" }`
- Errors: E-STD · 409 `ALREADY_RESPONDED` · 409 `JOB_REQUEST_CLOSED`.
- Side effects: recipient `Response = Declined`, `DeclineReasonCodeId`; SignalR `InboxItemRemoved`; customer sees
  `declinedCount` (no notification).
- Tables: bkg.JobRequestRecipients
- Tests: T-STD · decline after quoting → 409 · non-recipient → 404.

### POST /job-requests/{id}/quotes — submit quote v1
- Screens: P-12 · Requirements: FR-QUO-004, FR-QUO-007, FR-QUO-014, FR-QUO-016, FR-AUTH-012, FR-TRS-008, D-016, UX-05
- Policy: `Provider` (IW, CA; CM → 403, D-016; suspended provider → 403) · Resource check: Recipient
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: quote body (§6.0), e.g. `{ "items": [ { "itemType": "Labour", "description": "Damp treatment, 2 walls",
  "quantity": 2, "unit": "wall", "unitPrice": 1500 } ], "discount": 0, "estimatedDuration": "2 days",
  "validUntilUtc": "2026-12-07T05:00:00Z", "termsText": null,
  "proposedSlotStartUtc": "2026-12-04T03:15:00Z", "proposedSlotEndUtc": "2026-12-04T11:15:00Z" }`
- Response 201: `QuoteVersion` (`purpose: Initial`, `versionNo: 1`, `status: Submitted`, server totals, proposed time).
- Errors: E-STD · 403 `ACCOUNT_RESTRICTED` · 403 `PROVIDER_NOT_APPROVED` · 409 `ALREADY_RESPONDED` · 409
  `JOB_REQUEST_CLOSED` · 422 `VALIDITY_OUT_OF_RANGE` · 422 `VALIDATION_FAILED` (discount > subtotal, no lines, more than
  `quote.max-lines`, qty ≤ 0, proposed time missing / outside the preferred window / in the past).
- Side effects: `bkg.Quotes` + `QuoteVersions` + `QuoteItems`; recipient `Quoted`; request `Open` → `QuotesReceived`;
  customer notified `quote.received`; SignalR `QuoteVersionSubmitted`.
- Tables: bkg.Quotes, bkg.QuoteVersions, bkg.QuoteItems, bkg.JobRequestRecipients, bkg.JobRequests
- Tests: T-STD · server totals (2 × 1500 = 3000) · body with `total` → 400 · validity 31 days → 422 · CM → 403 ·
  restricted → 403 · second quote by the same provider → 409 · no proposed time → 422 · 51 lines → 422.

### POST /job-requests/{id}/inspection-offers — offer an inspection instead of a quote
- Screens: P-11 · Requirements: FR-QUO-003 (changed), FR-QUO-012, FR-CAT-005, UX-01
- Policy: `Provider` (IW, CA) · Resource check: Recipient
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "termsText": "Fee covers a 1-hour inspection.", "proposedSlotStartUtc": "2026-12-03T04:15:00Z",
  "proposedSlotEndUtc": "2026-12-03T05:15:00Z" }` — terms 1–1000; proposed time required, inside the request window,
  in the future (P-11; `InspectionOffers.ProposedSlotStart/EndUtc`, T-05).
- Response 201: `{ "offerId": "0193a5d2-7777-7aaa-8bbb-000000000007", "fee": 500, "status": "Offered",
  "validUntilUtc": "2026-12-07T05:00:00Z" }` — `fee` = the service's `InspectionFee` (amount Depends on OD-04b; never
  sent by the client); `validUntilUtc` = request expiry (contract default; no separate offer validity is defined).
- Errors: E-STD · 403 `ACCOUNT_RESTRICTED` · 409 `ALREADY_RESPONDED` · 409 `JOB_REQUEST_CLOSED` · 409
  `INSPECTION_NOT_OFFERED` (service has no inspection fee configured) · 422 `VALIDATION_FAILED`.
- Side effects: `bkg.InspectionOffers` `Offered`; recipient `InspectionOffered`; request → `QuotesReceived`; customer
  notified `inspection-offer.received`; SignalR `InspectionOfferSubmitted`.
- Tables: bkg.InspectionOffers, bkg.JobRequestRecipients, bkg.JobRequests, cat.Services
- Tests: T-STD · offer after quoting → 409 · client-sent `fee` → 400 · service without fee → 409 · proposed time
  outside the window → 422.

### POST /job-requests/{id}/inspection-offers/{offerId}/withdraw — provider withdraws an unselected offer (new endpoint)
- Screens: P-11 (new "Withdraw offer" action) · Requirements: FR-QUO-019
- Policy: `Provider` (IW, CA) · Resource check: Recipient (offer belongs to the caller's provider)
- Idempotency: required · Concurrency: n/a (offer rowversion) · Audit: no
- Request: `{}`
- Response 200: `{ "offerId": "0193a5d2-7777-7aaa-8bbb-000000000007", "status": "Withdrawn" }`
- Errors: E-STD · 409 `OFFER_NOT_AVAILABLE` (status not `Offered` — selected, not selected, expired or already withdrawn).
- Side effects: offer → `Withdrawn`; recipient stays `InspectionOffered` (one response per provider, P-11); customer
  notified `inspection-offer.withdrawn`; SignalR `JobRequestUpdated`.
- Tables: bkg.InspectionOffers
- Tests: T-STD · withdraw a selected offer → 409 · customer selecting a withdrawn offer → 409 `OFFER_NOT_AVAILABLE` ·
  another provider's offer → 404.

### POST /quotes/{quoteId}/versions — submit a revised version
- Screens: P-12 · Requirements: FR-QUO-007, FR-QUO-008, FR-QUO-014, SRS §6.3 (revision rows)
- Policy: `Provider` (IW, CA) · Resource check: Provider-scoped (quote's provider)
- Idempotency: required · Concurrency: n/a (`CurrentVersionNo` checked in the transaction) · Audit: no
- Request: quote body (§6.0).
- Response 201: `QuoteVersion` (`versionNo` = previous + 1) + `booking` `BookingSummary` when the quote is on a booking.
- Allowed contexts:
  - Job request stage (request `Open`/`QuotesReceived`, latest version not `Selected`) — e.g. after expiry (FR-QUO-008);
    proposed time required.
  - Main quote (Initial, AfterInspection or Starting-from on-site) on a booking in `QuotationApproved` (before
    `start-work`) or `QuotationPending` → booking `QuotationPending`; on-site quote total ≥ starting price (FR-BKF-016).
  - Extra-work thread on a booking in `InProgress` → booking stays `InProgress`.
- Errors: E-STD · 403 `ACCOUNT_RESTRICTED` · 409 `INVALID_STATE_TRANSITION` (main quote while `InProgress`,
  `WorkSubmitted`, …) · 409 `JOB_REQUEST_CLOSED` · 422 `VALIDITY_OUT_OF_RANGE` / `VALIDATION_FAILED`.
- Side effects: new immutable version + items; previous `Submitted` → `Superseded`; history row (action
  `revise-quote`) when the booking status changes; customer notified `quote.revised`; SignalR `QuoteVersionSubmitted`.
- Tables: bkg.Quotes, bkg.QuoteVersions, bkg.QuoteItems, bkg.Bookings, bkg.BookingStatusHistory
- Tests: T-STD · **quote immutability:** v1 items/total identical before and after v2; SQL UPDATE of v1 total rejected
  by the trigger; `PUT`/`PATCH /quotes/{id}` → 405 · revision on `QuotationApproved` → `QuotationPending` · main-quote
  revision in `InProgress` → 409 · after selection → 409.

### POST /bookings/{id}/quotes — quote after inspection, on-site quote, or extra-work quote
- Screens: P-12, P-13, CO-05 · Requirements: FR-QUO-004, FR-QUO-012, FR-QUO-015, FR-BKF-007, FR-BKF-016, FR-COM-013, D-016, UX-16, S-1, S-3
- Policy: `Provider` (IW, CA; CM → 403) · Resource check: Provider-scoped
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "purpose": "ExtraWork", "extraWorkFlagId": "0193a5f0-1212-7aaa-8bbb-000000000012", …quote body }`
  - `AfterInspection`: booking `Inspection` (type Inspection), one such thread per booking (later changes are versions).
  - `Initial` (on-site quote, FR-BKF-016): FixedPrice booking whose service price basis is `StartingFrom`, status
    `Arrived`; total ≥ the booking's starting price (`EstimatedTotal`); one such thread per booking.
  - `ExtraWork`: booking `InProgress`; `extraWorkFlagId` optional (company member flag it resolves).
  - Proposed time fields must be absent (booking already has a slot).
- Response 201: `QuoteVersion` + `booking` `BookingSummary` (`QuotationPending` or `InProgress`).
- Errors: E-STD · 403 `ACCOUNT_RESTRICTED` · 409 `INVALID_STATE_TRANSITION` · 409 `QUOTE_EXISTS` (second
  AfterInspection / on-site thread) · 422 `QUOTE_BELOW_STARTING_PRICE` · 404 flag not on this booking · 422
  `VALIDATION_FAILED` / `VALIDITY_OUT_OF_RANGE`.
- Side effects: AfterInspection and on-site `Initial` → `QuotationPending` (history); approval → `QuotationApproved` →
  `start-work`; ExtraWork → status unchanged and `submit-work` blocked
  until decided (UX-04); flag `ResolvedQuoteVersionId` / `ResolvedAtUtc`; customer notified `quote.after-inspection` /
  `quote.extra-work`; SignalR `QuoteVersionSubmitted`.
- Tables: bkg.Quotes, bkg.QuoteVersions, bkg.QuoteItems, bkg.ExtraWorkFlags, bkg.Bookings, bkg.BookingStatusHistory
- Tests: T-STD · AfterInspection from `Arrived` → 409 · ExtraWork keeps `InProgress` and blocks submit-work · CM → 403 ·
  flag marked resolved by the company admin's quote · Starting-from booking in `Arrived`: on-site quote 400 with starting
  price 500 → 422, 800 → `QuotationPending`; `Initial` on a Fixed-basis booking → 409.

### GET /bookings/{id}/quotes — quotes and approvals on a booking
- Screens: C-15, C-17, P-12, P-13 · Requirements: FR-QUO-007, FR-QUO-009, FR-QUO-015
- Policy: `Authenticated` · Resource check: Booking party
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: none.
- Response 200: `{ "items": [ { "quoteId": "…", "purpose": "Initial|AfterInspection|ExtraWork", "latest": QuoteVersion,
  "versions": [QuoteVersion…] } ], "pendingCount": 1, "currentTotal": 4500 }` — approvals as
  `decision { decidedByRole: "Customer", decidedAtUtc, channel }`; for a selected quote the decision is the selection
  (FR-QUO-013).
- Errors: E-STD.
- Side effects: none.
- Tables: bkg.Quotes, bkg.QuoteVersions, bkg.QuoteItems
- Tests: T-STD · CM of the assigned job can read · pending extra work excluded from `currentTotal`.

### POST /quotes/{quoteId}/versions/{versionNo}/approve — customer approves a version
- Screens: C-17 · Requirements: FR-QUO-006, FR-QUO-008, FR-QUO-009, FR-BKF-007, US-04, S-1, S-3
- Policy: `Customer` · Resource check: Own (booking's customer)
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{}`
- Response 200: `{ "quote": QuoteVersion (Approved), "booking": BookingSummary }`.
- Errors: E-STD · 409 `QUOTE_EXPIRED` (FR-QUO-008) · 409 `QUOTE_SUPERSEDED` · 409 `INVALID_STATE_TRANSITION` (version not
  `Submitted`; booking not `QuotationPending`/`InProgress`; job-request stage → use select).
- Side effects: version `Approved` with customer, time, channel and total (FR-QUO-009); the thread's previous `Approved`
  version → `Superseded`; main quote: `QuotationPending` → `QuotationApproved`, `ApprovedQuoteVersionId` updated; extra
  work: status unchanged, total increases, submit-work unblocked; provider notified `quote.approved`; history row.
- Tables: bkg.QuoteVersions, bkg.Bookings, bkg.BookingStatusHistory
- Tests: T-STD · approve v2 → v1 amounts unchanged, status `Superseded` (US-04) · expired → 409 · provider token → 403 ·
  second approve with a new key → 409.

### POST /quotes/{quoteId}/versions/{versionNo}/reject — customer rejects a version
- Screens: C-17 · Requirements: FR-QUO-006, FR-QUO-009, SRS §6.3, OD-06b, S-1
- Policy: `Customer` · Resource check: Own
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "reasonCode": "too-expensive", "note": null }` — list `quote-reject` (T-16); `note` ≤ 500, required when
  the reason `requiresText`.
- Response 200: `{ "quote": QuoteVersion (Rejected), "booking": BookingSummary, "outcomeText": "Hari T. will finish only the original work." }`.
- Errors: E-STD · 409 `INVALID_STATE_TRANSITION` · 409 `QUOTE_SUPERSEDED`.
- Side effects: version `Rejected` (decision recorded); extra work: booking stays `InProgress`, provider finishes the
  original scope (S-1), submit-work unblocked; main / after-inspection / on-site quote (D-060): the request also carries
  `"outcome": "end" | "ask-new-price"` — `end` → booking `Cancelled` (customer's choice; inspection or visit fee due,
  amounts OD-04b); `ask-new-price` → back to `Inspection` (or `Arrived` for an on-site quote), new price due within
  24 h (timer cancels otherwise), the 3rd rejected price cancels. Provider notified `quote.rejected`.
- Tables: bkg.QuoteVersions, bkg.Bookings, bkg.BookingStatusHistory
- Tests: T-STD · extra-work reject keeps `InProgress` · after-inspection reject with `end` → `Cancelled` + fee recorded · with `ask-new-price` → `Inspection` · no new price in 24 h → `Cancelled` · 3rd rejection → `Cancelled`.

### POST /quotes/{quoteId}/versions/{versionNo}/withdraw — provider withdraws a version
- Screens: P-12, P-13, P-15 · Requirements: FR-QUO-015, FR-QUO-018, UX-04
- Policy: `Provider` (IW, CA) · Resource check: Provider-scoped
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "reasonCode": null, "note": null }` — optional; required only for a main quote on a `QuotationPending`
  booking that will be cancelled (list `provider-cancel`).
- Response 200: `QuoteVersion` (`Withdrawn`) + `booking` when applicable.
- Errors: E-STD · 409 `INVALID_STATE_TRANSITION` (version not `Submitted`) · 422 `VALIDATION_FAILED` (reason missing
  when the withdrawal cancels the booking).
- Side effects:
  - Job-request stage: customer notified `quote.withdrawn` (recipient stays `Quoted`).
  - Extra work: booking stays `InProgress`, submit-work unblocked.
  - Main quote while `QuotationPending` (FR-QUO-018): after-inspection quote → booking back to `Inspection` (provider may
    send a new quote); any other main quote (quotation booking revision, Starting-from on-site quote) → booking
    `Cancelled` as a **provider cancellation** (no customer fee, reviewed before any penalty, OD-06b); history row; customer
    notified.
  - SignalR `QuoteVersionStatusChanged` (+ `BookingStatusChanged` when the status changes).
- Tables: bkg.QuoteVersions, bkg.Bookings, bkg.BookingStatusHistory
- Tests: T-STD · withdraw pending extra work, then submit-work → 200 · withdraw approved version → 409 · customer → 403 ·
  withdraw after-inspection quote → booking `Inspection` · withdraw revision on a quotation booking → `Cancelled`,
  `CancelledByRole = Provider`, fee 0.

---

## 7. Booking files and extra-work flags

Files are uploaded first with `POST /uploads` (API_CONTRACT §10) and attached by `uploadId`; viewed only through
`GET /files/{publicId}/view-link` (5-minute signed link, access checked per purpose). Evidence can't be deleted by
either party (FR-DSP-004) — there is no DELETE endpoint.

| Kind (`bkg.BookingFiles.Kind`) | Upload purpose | Added by | How | Limit (UX-36) |
|---|---|---|---|---|
| `CustomerIssuePhoto` | `BookingPhoto` | Customer | `POST /bookings`, `POST /job-requests`, or `POST /bookings/{id}/files` | 5 per booking / per job request |
| `WorkEvidence` | `WorkEvidence` | Assigned worker | `submit-work` only | 10 |
| `ExtraWorkPhoto` | `BookingPhoto` | Company member | `POST /bookings/{id}/extra-work-flags` | 5 per flag (P-13) |
| `InspectionPhoto` | `BookingPhoto` | Assigned worker | `POST /bookings/{id}/files` | not set by D-035 (see §17 "Not reconciled") |
| Chat photo | `ChatPhoto` | Chat member | `POST /bookings/{id}/messages` | 1 per message |
| Case evidence | `CaseEvidence` | Case parties | `POST /cases`, `POST /cases/{id}/messages` | 5 per message, 20 per case (FR-DSP-016) |

### GET /bookings/{id}/files — photos and evidence on a booking
- Screens: C-15, C-18, P-11, P-13, P-15 · Requirements: FR-BKF-001, FR-BKF-008, FR-DSP-004, NFR-SEC-005, UX-36
- Policy: `Authenticated` · Resource check: Booking party
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?kind=WorkEvidence` (optional).
- Response 200:
```json
{ "items": [ { "fileId": "0193a5c0-bbbb-7aaa-8bbb-00000000000b", "kind": "WorkEvidence", "uploadedByRole": "Provider",
  "contentType": "image/jpeg", "createdAtUtc": "2026-12-02T09:50:00Z" } ],
  "notes": "Replaced washer and tested for 10 minutes." }
```
- Errors: E-STD.
- Side effects: none (view links are requested separately).
- Tables: bkg.BookingFiles, fil.Files
- Tests: T-STD · CM of another job → 404 · files with `ScanStatus` ≠ `Clean` are not listed.

### POST /bookings/{id}/files — add issue or inspection photos
- Screens: none in screen specs v0.2 (C-15 / P-13 candidates) · Requirements: FR-BKF-001, FR-QUO-012, UX-36
- Policy: `Customer` (CustomerIssuePhoto) or `ProviderWorker` (InspectionPhoto) · Resource check: Own / Assigned worker
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "kind": "CustomerIssuePhoto", "uploadIds": ["0193a5c0-eeee-7aaa-8bbb-000000000013"] }`
  - CustomerIssuePhoto: status before `InProgress`, total ≤ 5. InspectionPhoto: status `Inspection`.
- Response 201: `{ "items": [ { "fileId": "…", "kind": "CustomerIssuePhoto" } ] }`
- Errors: E-STD · 409 `INVALID_STATE_TRANSITION` (wrong status for the kind) · 422 `PHOTO_LIMIT_REACHED` · 422
  `UPLOAD_INVALID` (unknown, not owned, wrong purpose, not clean, already attached) · 422 `VALIDATION_FAILED` (kind not
  allowed here).
- Side effects: `bkg.BookingFiles` rows; SignalR `BookingFilesAdded` (booking group).
- Tables: bkg.BookingFiles, fil.Files
- Tests: T-STD · 6th issue photo → 422 · `WorkEvidence` via this endpoint → 422 · provider adding CustomerIssuePhoto → 403.

### POST /bookings/{id}/extra-work-flags — company member flags extra work
- Screens: P-13 · Requirements: FR-COM-013, D-016, UX-16
- Policy: `CompanyMember` · Resource check: Assigned worker
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "note": "Pipe behind sink is cracked; needs replacing.", "uploadIds": ["0193a5c0-ffff-7aaa-8bbb-000000000014"] }`
  — note 1–1000, photos ≤ 5.
- Response 201: `{ "flagId": "0193a5f0-1212-7aaa-8bbb-000000000012", "bookingId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10",
  "createdAtUtc": "2026-12-02T09:10:00Z", "resolved": false }`
- Errors: E-STD · 409 `INVALID_STATE_TRANSITION` (not `InProgress`) · 422 `VALIDATION_FAILED` / `PHOTO_LIMIT_REACHED`.
- Side effects: `bkg.ExtraWorkFlags`; `BookingFiles` `ExtraWorkPhoto`; notification `extra-work.flagged` to every company
  admin; SignalR `ExtraWorkFlagged`; resolved when a CA submits an `ExtraWork` quote with `extraWorkFlagId`. Does not
  block submit-work (only a pending quote does, UX-04).
- Tables: bkg.ExtraWorkFlags, bkg.BookingFiles
- Tests: T-STD · IW → 403 (quotes directly) · member not assigned → 404 · flag appears in CO-05 needs-action.

---

## 8. Provider and company job inbox

Feeds use cursor paging (API_CONTRACT §6). "Today/upcoming" use the Asia/Kathmandu date. Inbox items never contain the
exact address or phone numbers (§0.5).

### GET /provider/jobs — my jobs (individual worker, member, company admin's own assigned jobs)
- Screens: P-10 · Requirements: FR-BKF-003/004, FR-QUO-002, FR-QUO-012, FR-QUO-013, FR-COM-014, FR-CAN-007, D-016, D-017, D-026
- Policy: `ProviderWorker` · Resource check: Provider-scoped (IW: own provider; CM and CA: jobs assigned to the caller)
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?view=inbox|today|upcoming|past&cursor=&limit=20`
  - `inbox` (IW only; CM and CA → 403 — CA uses `GET /company/jobs`): `Requested` bookings incl. selected quotes/offers,
    sorted by `responseDueAtUtc`; open job requests where the caller's provider is a recipient (with own response).
  - `today` / `upcoming`: active statuses (§0.6) by slot date. `past`: `Completed, Cancelled, Disputed, Refunded`.
- Response 200:
```json
{ "items": [
  { "kind": "booking", "publicId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10", "bookingNumber": "WM-10001",
    "bookingType": "FixedPrice", "status": "Requested", "origin": "Direct",
    "service": { "publicId": "0193a400-3333-7aaa-8bbb-000000000003", "name": "Tap repair" },
    "area": { "municipality": "Lalitpur Metropolitan City", "wardNo": 3 }, "customer": { "firstName": "Sita" },
    "slotStartUtc": "2026-12-02T08:15:00Z", "amount": 800, "responseDueAtUtc": "2026-11-30T09:00:00Z",
    "visitFeeToCollect": false, "allowedActions": ["accept", "reject"] },
  { "kind": "jobRequest", "publicId": "0193a5d0-5555-7aaa-8bbb-000000000005", "status": "Open",
    "service": { "publicId": "0193a400-3333-7aaa-8bbb-00000000000d", "name": "Room painting" },
    "area": { "municipality": "Lalitpur Metropolitan City", "wardNo": 3 },
    "preferredFromUtc": "2026-12-03T02:15:00Z", "preferredToUtc": "2026-12-05T12:15:00Z", "budgetMax": 15000,
    "preferredTimeOfDay": "Morning", "expiresAtUtc": "2026-12-07T05:00:00Z", "myResponse": "Pending" } ],
  "nextCursor": null, "onDuty": true }
```
  - `origin`: `Direct | SelectedQuote | SelectedInspectionOffer` (P-10 hints). Commission/net never in the list.
  - Suspended provider (FR-TRS-008): `inbox` is empty (no new requests); `today/upcoming/past` still list existing bookings.
- Errors: E-STD · 403 `FORBIDDEN` (inbox for CM/CA) · 403 `PROVIDER_NOT_APPROVED` (never approved) · 422 `VALIDATION_FAILED` (view).
- Side effects: none.
- Tables: bkg.Bookings, bkg.BookingAssignments, bkg.JobRequests, bkg.JobRequestRecipients, pay.Payments
- Tests: T-STD · CM sees only assigned jobs; reassigned-away job disappears · CM `view=inbox` → 403 · expired requests
  absent · no address/phone in items · cancelled cash booking with unpaid fee flagged `visitFeeToCollect`.

### GET /provider/jobs/{bookingId} — job detail (provider view)
- Screens: P-11, P-13, P-14, P-15, P-16, P-20, CO-05, CO-06 · Requirements: FR-BKS-005, FR-COM-012, FR-COM-013, FR-COM-015, FR-QUO-015, FR-PAY-016, D-014, D-016, D-017, D-026
- Policy: `ProviderWorker` or `CompanyAdmin` · Resource check: Provider-scoped (CM: active or past own assignment)
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: none.
- Response 200 (company admin view, `Accepted`):
```json
{ "publicId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10", "bookingNumber": "WM-10001", "bookingType": "FixedPrice",
  "status": "Accepted", "allowedActions": ["reassign", "cancel", "chat"],
  "service": { "publicId": "0193a400-3333-7aaa-8bbb-000000000003", "name": "Tap repair" }, "quantity": 2,
  "slotStartUtc": "2026-12-02T08:15:00Z", "slotEndUtc": "2026-12-02T10:15:00Z",
  "address": { "text": "Jhamsikhel, Lalitpur-3, near Café 22", "municipality": "Lalitpur Metropolitan City", "wardNo": 3, "latitude": 27.6789, "longitude": 85.3101 },
  "customer": { "firstName": "Sita", "phone": "+9779801000002" },
  "description": "Kitchen tap leaking at the base.", "photos": [ { "fileId": "0193a5c0-aaaa-7aaa-8bbb-00000000000a" } ],
  "member": { "publicId": "0193a5b0-8888-7aaa-8bbb-000000000008", "firstName": "Bikash" },
  "assignDueAtUtc": "2026-12-02T06:15:00Z", "assignmentOverdue": false,
  "priceSummary": { "baseAmount": 800, "approvedQuotes": [], "currentTotal": 800, "pendingQuotes": [], "visitFee": 200,
                    "commissionPercent": 10, "estimatedNet": 720 },
  "paymentMethod": "Cash", "paymentStatus": null, "cashRecorded": false,
  "extraWorkFlags": [], "pendingExtraWorkQuote": false,
  "chat": { "state": "Open", "openUntilUtc": null }, "caseId": null,
  "cancellation": null, "responseDueAtUtc": null }
```
  - Before acceptance: `address` = municipality + ward only, `customer.phone` null (§0.5). `commissionPercent` /
    `estimatedNet` omitted for CM (D-016). Reassigned-away member → 404.
- Errors: E-STD.
- Side effects: none.
- Tables: bkg.Bookings, bkg.BookingAssignments, bkg.BookingFiles, bkg.ExtraWorkFlags, bkg.QuoteVersions, pay.Payments, com.Conversations, idn.Users
- Tests: T-STD · `Requested` hides street/landmark/pin and phone · CM response has no commission fields · company B admin
  → 404 and logged (US-09) · phone hidden after `Completed`.

### GET /company/jobs — company job inbox
- Screens: CO-05 · Requirements: FR-COM-007, FR-COM-009, FR-COM-012, FR-COM-013, FR-COM-017, FR-CAN-007, FR-AUTH-012
- Policy: `CompanyAdmin` · Resource check: Provider-scoped (own company)
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?view=new|needs-action|active|past&serviceId=&memberUserId=&from=&to=&cursor=&limit=20`
  - `new`: `Requested` company bookings + open job requests with the company as recipient.
  - `needs-action`: no member (`Assigned`, or member-less `Accepted`/`QuotationApproved`) with `assignDueAtUtc` /
    `assignmentOverdue`; open extra-work flags; cancelled cash bookings with an unpaid visit fee.
  - `active`: other active statuses. `past`: `Completed, Cancelled, Disputed, Refunded`.
- Response 200: items as `GET /provider/jobs` plus `member { publicId, firstName } | null`, `paymentStatus`,
  `needsAction: "assign-member" | "assignment-overdue" | "extra-work-flag" | "collect-visit-fee" | null`,
  `extraWorkFlag { flagId, notePreview, memberFirstName } | null`.
- Errors: E-STD · 403 `PROVIDER_NOT_APPROVED` · 422 `VALIDATION_FAILED`.
- Side effects: none.
- Tables: bkg.Bookings, bkg.BookingAssignments, bkg.ExtraWorkFlags, bkg.JobRequests, bkg.JobRequestRecipients, pay.Payments
- Tests: T-STD · only own company's bookings (seed company B) · overdue assignment flagged after slot − 2 h · item leaves
  `needs-action` and appears in `past` as `Cancelled` once the slot starts unassigned (FR-COM-021) · CM → 403 · member filter.

---

## 9. Chat

### 9.0 Chat rules
- One conversation per booking (`com.Conversations`), created when the booking is first accepted (`Assigned`,
  `Accepted` or `QuotationApproved`, FR-COMM-001 "from assignment"). Members: customer, IW, assigned member, every
  company admin of the company. A reassigned-away member is removed.
- `chat.state`: `NotOpen` (`Requested`) · `Open` · `ReadOnly` (immediately on cancellation — UX-35; or from
  `CompletedAtUtc` + `chat.after-completion-days` (7), D-026) · read-only conversations stay readable.
- Text ≤ 2000 chars and/or exactly one photo (`ChatPhoto`, UX-36). Restricted users can chat; suspended **users** can't.
  People of a suspended **provider** keep chat on existing bookings (FR-TRS-008).
- Phone numbers are not part of chat; they are fields on the booking detail, shown only in the window in §0.5 (D-017,
  FR-COM-015, FR-COMM-004 — hidden in `Disputed`, where contact goes through the case; chat itself stays open).
  Support/admin read chat only through an assigned dispute or complaint case (D-018, FR-ADM-011) — other file.
- Messages are never edited or deleted by users; reported messages are kept as evidence (FR-COMM-003). Retention: OD-09.
- **As built (step 8.5, D-100):** membership is checked against the booking's parties on every call (no stored member
  list; `ConversationMembers` only keeps read pointers); the conversation row is made with the first message; chat
  state is worked out from the booking. Staff tokens get 403 (`Marketplace` rule). `MessageCreated` / `MessagesRead`
  are sent straight from the request; `ChatStateChanged` with the booking's accepted / cancelled / completed events.
  New: `GET /messages/report-reasons` → `[{ code, label, requiresText }]` (the `message-report` list).

### GET /messages/threads — my conversations
- Screens: C-29, P-13 (provider message list) · Requirements: FR-COMM-001, FR-COMM-002, NFR-SEC-003
- Policy: `Authenticated` (Customer, ProviderWorker, CompanyAdmin) · Resource check: conversation member
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?cursor=&limit=20` (newest activity first); as built also `side=customer|provider` (default: the active role's side, D-100).
- Response 200:
```json
{ "items": [ { "bookingId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10", "bookingNumber": "WM-10001",
    "counterpart": { "displayName": "Hari T." }, "service": { "name": "Tap repair" }, "slotStartUtc": "2026-12-02T08:15:00Z",
    "lastMessage": { "preview": "I'm 10 minutes away", "hasPhoto": false, "sentAtUtc": "2026-12-02T07:58:00Z", "fromMe": false },
    "unreadCount": 1, "chatState": "Open" } ],
  "nextCursor": null }
```
  - `counterpart.displayName`: customer side → provider display name or "{member first name} · {company}"; provider side
    → customer first name. Preview ≤ 80 chars.
- Errors: E-STD.
- Side effects: none.
- Tables: com.Conversations, com.ConversationMembers, com.Messages, bkg.Bookings
- Tests: T-STD · only own conversations · cancelled booking shows `ReadOnly` · unread count drops after mark-read.

### GET /bookings/{id}/messages — messages in a booking chat
- Screens: C-26, P-13 · Requirements: FR-COMM-001…003, NFR-SEC-005
- Policy: `Authenticated` · Resource check: conversation member (Booking party)
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?cursor=&limit=30` (newest first, cursor → older) or `?afterMessageId=` (catch-up after a SignalR event).
- Response 200:
```json
{ "items": [ { "messageId": "0193a6a0-1414-7aaa-8bbb-000000000014", "clientMessageId": "6f1c2a7e-3b4d-4e5f-8a9b-0c1d2e3f4a5b",
    "senderRole": "Provider", "fromMe": false, "body": "I'm 10 minutes away", "photo": null,
    "sentAtUtc": "2026-12-02T07:58:00Z", "reportedByMe": false } ],
  "nextCursor": "eyJpZCI6MTIzNH0", "chatState": "Open", "lastReadMessageId": "0193a69f-1313-7aaa-8bbb-000000000013" }
```
  - `photo` = `{ fileId }` (view link via `/files/{id}/view-link`). `messageId` = `com.Messages.PublicId` (v1.1, T-01).
  - As built (D-100): `photo` = `{ fileId, url, expiresAtUtc }` (signed view link, as on cases); the page also has
    `readByOthersUpTo` (newest message the other side has seen), `readOnlyFromUtc`, `bookingNumber`, `counterpart`.
- Errors: E-STD.
- Side effects: none.
- Tables: com.Messages, com.ConversationMembers, fil.Files
- Tests: T-STD · CM not assigned → 404 · reassigned-away member → 404 · paging returns no duplicates.

### POST /bookings/{id}/messages — send a message
- Screens: C-26, P-13 · Requirements: FR-COMM-001, FR-COMM-002, UX-35, UX-36, NFR-SEC-007
- Policy: `Authenticated` · Resource check: conversation member
- Idempotency: via `clientMessageId` (UNIQUE `SenderUserId, ClientMessageId`); `Idempotency-Key` header not needed ·
  Concurrency: n/a · Audit: no
- Request: `{ "clientMessageId": "6f1c2a7e-3b4d-4e5f-8a9b-0c1d2e3f4a5b", "body": "I'm 10 minutes away", "uploadId": null }`
  — `clientMessageId` uuid required; `body` ≤ 2000 and/or one `uploadId` (`ChatPhoto`).
- Response 201: the message (as in GET). Retry with the same `clientMessageId` → 200 with the original message.
- Errors: E-STD · 409 `CHAT_NOT_OPEN` (`Requested`) · 409 `CHAT_READ_ONLY` (cancelled, or 7 days after completion) · 422
  `VALIDATION_FAILED` (empty, too long, 2 photos) · 422 `UPLOAD_INVALID` · 429 `RATE_LIMITED` (60/min).
- Side effects: `com.Messages`; SignalR `MessageCreated` to the booking group and members' user groups; push
  `message.new` to the other members for every message (lock-screen safe, no message text); in the notification list
  only one grouped `message.new` entry per booking and recipient (FR-NOT-006, §10.0).
- Tables: com.Messages, com.Conversations, com.ConversationMembers, fil.Files, com.Notifications, com.OutboxMessages
- Tests: T-STD (no key) · same `clientMessageId` twice → one row, 201 then 200 · after cancel → 409 `CHAT_READ_ONLY` ·
  day 8 after completion → 409 · `Requested` → 409 `CHAT_NOT_OPEN` · 61st message in a minute → 429 · support token → 403 ·
  3 messages while the recipient hasn't read → 3 pushes, 1 unread list entry ("3 new messages").

### POST /bookings/{id}/messages/read — mark messages as read (new endpoint)
- Screens: C-26, C-29, P-13 · Requirements: FR-COMM-001
- Policy: `Authenticated` · Resource check: conversation member
- Idempotency: not needed (moves a pointer forward only) · Concurrency: n/a · Audit: no
- Request: `{ "lastReadMessageId": "0193a6a0-1414-7aaa-8bbb-000000000014" }`
- Response 204.
- Errors: E-STD · 422 `VALIDATION_FAILED` (message not in this conversation). An older id than the stored one is ignored.
- Side effects: `ConversationMembers.LastReadMessageId`; the caller's unread grouped `message.new` notification for this
  booking marked read (FR-NOT-006); SignalR `MessagesRead` (booking group), `NotificationsRead` (caller).
- Tables: com.ConversationMembers
- Tests: T-STD · pointer never moves backwards · unread count in threads updated.

### POST /messages/{id}/report — report a message
- Screens: C-26, P-13 · Requirements: FR-COMM-003
- Policy: `Authenticated` · Resource check: conversation member; message sent by someone else
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "reasonCode": "off-platform-payment", "note": null }` — list `message-report` (T-16); `note` ≤ 500,
  required when the reason `requiresText`.
- Response 200: `{ "messageId": "0193a6a0-1414-7aaa-8bbb-000000000014", "reportedAtUtc": "2026-12-02T08:01:00Z" }`
- Errors: E-STD · 409 `ALREADY_REPORTED` (one report per message — single `ReportedAtUtc` column) · 422 `VALIDATION_FAILED`
  (own message).
- Side effects: `ReportedAtUtc`, `ReportedByUserId`; message kept as evidence even after normal chat retention (OD-09);
  outbox event for staff review (handling in the admin file).
- Tables: com.Messages, com.OutboxMessages, ops.ReasonCodes
- Tests: T-STD · report own message → 422 · second report → 409 · unknown reason code → 422 · message still returned and unchanged.

---

## 10. Notifications

### 10.0 Notification and push rules
- Saved in `com.Notifications` before sending, delivered through the outbox (push, SMS for critical events per OD-15,
  SignalR `NotificationCreated`), retried on failure; retries never repeat the business action (FR-NOT-003).
- **As built (step 8.6, D-101):** SMS goes for `booking.accepted`, `booking.cancelled` (other side only),
  `booking.en-route` and `booking.disputed` — the notification body after "Worker Marketplace: ", one outbox row per
  notification (`Channel = Sms`, key `sms:<notificationId>`, payload = notification id only), retried on its own;
  none is queued when no gateway is configured (every environment but Development until OD-15).
- Title/body rendered in the user's preferred language at creation (FR-NOT-004, DB-10).
- Push payload: `{ "title", "body", "data": { "notificationId", "type", "deepLink", "bookingId"?, "caseId"? } }`.
  Lock-screen safe: first name and service only (DESIGN_SYSTEM §5.5); never phone numbers, addresses, codes, chat text or
  amounts. Transactional types can't be turned off; only marketing (FR-NOT-005). Device tokens: auth file.
- **Grouped chat entries (FR-NOT-006):** every chat message sends a push, but the list keeps at most one **unread**
  `message.new` row per (recipient, booking): a new message updates that row's title/body ("3 new messages from Hari T.")
  and `UpdatedAtUtc` instead of adding a row; once it is read, the next message creates a new row. Opening the chat
  (`POST /bookings/{id}/messages/read`) also marks that row read.
- `notificationId` = `com.Notifications.PublicId` (v1.1, T-01).
- `deepLink` is a relative app path (`/bookings/{id}`, `/job-requests/{id}`, `/quotes/{quoteId}`, `/cases/{id}`,
  `/bookings/{id}/chat`, `/bookings/{id}/payment`, `/bookings/{id}/review`, `/account/status`).
- Types used by this file: `booking.requested, booking.accepted, booking.rejected, booking.expired,
  booking.member-assigned, booking.assigned-to-you, booking.reassigned-away, booking.en-route, booking.arrived,
  booking.inspecting, booking.in-progress, booking.work-submitted, booking.completed, booking.disputed,
  booking.cancelled, booking.payment-method-changed, assignment.reminder, assignment.overdue, completion.reminder,
  job-request.new, job-request.expired, job-request.reopened, job-request.cancelled, quote.received, quote.revised,
  quote.after-inspection, quote.on-site, quote.extra-work, quote.selected, quote.not-selected, quote.approved,
  quote.rejected, quote.withdrawn, inspection-offer.received, inspection-offer.withdrawn, extra-work.flagged,
  message.new (grouped), review.request, review.received, case.created, case.about-you, case.updated, case.message`.
  Payment types: payments file.

### GET /notifications — my notifications
- Screens: C-27, P-10 (bell) · Requirements: FR-NOT-001…004
- Policy: `Authenticated` · Resource check: Own
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?cursor=&limit=20&unreadOnly=false&side=` — `side` (`customer` | `provider`, D-096) defaults to the session's app: customer app → customer entries, provider app → provider entries; the website sees both unless it asks. Each item also has `side`. `deepLink` is the website path (`/bookings/{id}` for customers, `/work/jobs/{id}` and `/work/requests/{id}` for providers); the push carries the app link.
- Response 200:
```json
{ "items": [ { "notificationId": "0193a6b0-1515-7aaa-8bbb-000000000015", "type": "booking.accepted",
    "title": "Booking confirmed", "body": "Hari T. accepted your tap repair.", "bookingId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10",
    "caseId": null, "deepLink": "/bookings/0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10", "createdAtUtc": "2026-11-30T05:12:00Z", "readAtUtc": null } ],
  "nextCursor": null, "unreadCount": 3 }
```
- Errors: E-STD.
- Side effects: none.
- Tables: com.Notifications
- Tests: T-STD · only own notifications · text in the language at creation time (change language → old items unchanged).

### POST /notifications/{id}/read — mark one as read
- Screens: C-27 · Requirements: FR-NOT-001
- Policy: `Authenticated` · Resource check: Own
- Idempotency: not needed (repeat is harmless) · Concurrency: n/a · Audit: no
- Request: none.
- Response 204.
- Errors: E-STD.
- Side effects: `ReadAtUtc` (first time only); SignalR `NotificationsRead` to the user's other devices.
- Tables: com.Notifications
- Tests: T-STD · another user's notification → 404 · second call keeps the first `ReadAtUtc`.

### POST /notifications/read-all — mark all as read (new endpoint)
- Screens: C-27 · Requirements: FR-NOT-001
- Policy: `Authenticated` · Resource check: Own
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `{ "upToNotificationId": "0193a6b0-1515-7aaa-8bbb-000000000015" }` (optional; items created later stay unread).
- Response 200: `{ "markedCount": 3 }`
- Errors: E-STD.
- Side effects: `ReadAtUtc` on own unread rows; SignalR `NotificationsRead`.
- Tables: com.Notifications
- Tests: T-STD · other users' rows untouched · notification arriving during the call stays unread.

---

## 11. Reviews

Customer → provider only in MVP (provider → customer is later, FR-REV-003). One review per booking per reviewer, within
`review.window-days` (14) of `CompletedAtUtc`, never editable (FR-REV-001/002). Company bookings: counts for the company,
linked to the member (FR-REV-006). Hidden reviews don't count towards the rating (UX-28). Public provider review lists:
`GET /providers/{id}/reviews` in the catalog file.

### POST /bookings/{id}/review — write a review
- Screens: C-21 · Requirements: FR-REV-001, FR-REV-002, FR-REV-006, FR-REV-007, D-026, US-07
- Policy: `Customer` · Resource check: Own
- Idempotency: required · Concurrency: n/a (UNIQUE `BookingId, ReviewerUserId`) · Audit: no
- Request: `{ "rating": 5, "comment": "On time and tidy." }` — rating 1–5 integer; comment ≤ 1000.
- Response 201:
```json
{ "reviewId": "0193a6c0-1616-7aaa-8bbb-000000000016", "bookingId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10",
  "rating": 5, "comment": "On time and tidy.", "createdAtUtc": "2026-12-03T04:00:00Z", "isHidden": false }
```
- Eligibility (FR-REV-001, FR-REV-007): booking status is `Completed` — including a booking that was disputed and resolved
  back to `Completed` — and now ≤ `CompletedAtUtc` + 14 days. Not allowed while `Disputed` (wait for the outcome) or when
  the booking ended `Refunded`.
- Errors: E-STD · 409 `DUPLICATE_REVIEW` · 422 `REVIEW_WINDOW_CLOSED` · 422 `REVIEW_NOT_ALLOWED` (not `Completed`, incl.
  `Disputed` and `Refunded`) · 422 `VALIDATION_FAILED`.
- Side effects: `trs.Reviews` (`ProviderId`, `MemberUserId` from the completed assignment); provider `RatingAverage` /
  `RatingCount` recalculated; notification `review.received` to IW / company admins and the member; SignalR `ReviewReceived`.
- Tables: trs.Reviews, prv.Providers, bkg.Bookings, bkg.BookingAssignments
- Tests: T-STD · **duplicate review:** second submit (new key) → 409, parallel submits → one 201 · day 15 → 422 ·
  `WorkSubmitted` → 422 · rating 6 → 422 · company booking stores the member · dispute resolved `Completed` within the
  window → 201 · booking ended `Refunded` → 422 · booking currently `Disputed` → 422. `reviewId` = `trs.Reviews.PublicId` (T-01).

### GET /me/reviews — reviews I wrote
- Screens: C-30 · Requirements: FR-CUS-004, FR-REV-004, FR-REV-005, F-10
- Policy: `Customer` · Resource check: Own
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?cursor=&limit=20`.
- Response 200:
```json
{ "items": [ { "reviewId": "0193a6c0-1616-7aaa-8bbb-000000000016",
    "booking": { "publicId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10", "bookingNumber": "WM-10001", "slotStartUtc": "2026-12-02T08:15:00Z" },
    "provider": { "publicId": "0193a5b0-2222-7aaa-8bbb-000000000002", "displayName": "Hari T.", "type": "Individual", "photoUrl": null },
    "service": { "name": "Tap repair" }, "rating": 5, "comment": "On time and tidy.", "createdAtUtc": "2026-12-03T04:00:00Z",
    "isHidden": false, "reply": { "body": "Thank you, Sita!", "createdAtUtc": "2026-12-03T06:00:00Z" } } ],
  "nextCursor": null }
```
  - `isHidden` shown with no reason (F-10, confirmed D-035); hidden replies are omitted.
- Errors: E-STD.
- Side effects: none.
- Tables: trs.Reviews, trs.ReviewReplies, bkg.Bookings, prv.Providers
- Tests: T-STD · hidden review returned with `isHidden: true` and no reason.

### GET /me/reviews/pending — bookings waiting for my review
- Screens: C-30, C-15 · Requirements: FR-REV-001
- Policy: `Customer` · Resource check: Own
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: none (max 50 items; window limits the count).
- Response 200: `{ "items": [ { "bookingId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10", "bookingNumber": "WM-10001",
  "provider": { …ProviderRef }, "service": { "name": "Tap repair" }, "completedAtUtc": "2026-12-02T10:05:00Z",
  "reviewDueAtUtc": "2026-12-16T10:05:00Z" } ] }`
- Errors: E-STD.
- Side effects: none.
- Tables: bkg.Bookings, trs.Reviews
- Tests: T-STD · reviewed booking excluded · booking past 14 days excluded · `Disputed` / `Refunded` bookings excluded;
  a dispute resolved `Completed` reappears while inside the window (FR-REV-007).

### GET /provider/reviews — reviews received (provider, company, member)
- Screens: P-19, P-24 · Requirements: FR-REV-004…006, UX-28, D-016
- Policy: `ProviderWorker` or `CompanyAdmin` · Resource check: IW → own provider; CA → own company (with member
  attribution); CM → only reviews where `MemberUserId` = caller
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?cursor=&limit=20`.
- Response 200:
```json
{ "summary": { "ratingAverage": 4.6, "ratingCount": 23, "distribution": { "5": 15, "4": 6, "3": 1, "2": 1, "1": 0 } },
  "items": [ { "reviewId": "0193a6c0-1616-7aaa-8bbb-000000000016", "rating": 5, "comment": "On time and tidy.",
    "customer": { "firstName": "Sita" }, "service": { "name": "Tap repair" }, "createdAtUtc": "2026-12-03T04:00:00Z",
    "bookingId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10", "member": null, "isHidden": false,
    "reply": null, "allowedActions": ["reply"] } ],
  "nextCursor": null }
```
  - Summary excludes hidden reviews. IW/CA: hidden reviews listed with `isHidden: true`, `comment: null`; hidden reply
    shows `reply.isHidden` + `hiddenReasonLabel` where given (P-19). CM: hidden reviews omitted, no `reply` action, no
    company totals (P-24).
- Errors: E-STD.
- Side effects: none.
- Tables: trs.Reviews, trs.ReviewReplies, prv.Providers, ops.ReasonCodes
- Tests: T-STD · CM sees only own-job reviews · company B reviews never returned · hidden excluded from summary.

### POST /provider/reviews/{id}/reply — public reply to a review
- Screens: P-19 · Requirements: FR-REV-004, FR-REV-005
- Policy: `Provider` (IW, CA) · Resource check: Provider-scoped (review's provider)
- Idempotency: required · Concurrency: n/a (UNIQUE `ReviewId`) · Audit: no
- Request: `{ "body": "Thank you, Sita!" }` — 2–500 chars (P-19).
- Response 201: `{ "reviewId": "0193a6c0-1616-7aaa-8bbb-000000000016", "body": "Thank you, Sita!", "createdAtUtc": "2026-12-03T06:00:00Z" }`
- Errors: E-STD · 409 `REPLY_EXISTS` · 422 `VALIDATION_FAILED`.
- Side effects: `trs.ReviewReplies`; reply public on the provider profile; replies moderated like reviews (UX-28).
- Tables: trs.ReviewReplies
- Tests: T-STD · second reply → 409 · CM → 403 · another provider's review → 404.

---

## 12. Cases for customers and providers

One resource for complaints, disputes, support contacts and no-shows (API_CONTRACT §15, DB-03). Assignment, internal
notes, recommendations and resolution are in `API_PAYMENTS_ADMIN_SUPPORT.md`. The description and each evidence photo
are stored as `trs.CaseMessages` rows (`Visibility = Parties`, `PublicId` per T-01); `trs.Cases` has no description column.

**Who can see a case (FR-DSP-014, SRS §3):** (1) the raiser; (2) the **other party** of a booking case
(`AgainstUserId`, and for company bookings the company side) — they see that the case exists, its status, outcome and
the `Parties` messages, and may add messages and evidence; (3) **company admins** see every case about their company's
jobs, whichever side raised it. Company members don't see cases (FR-COM-023). Internal notes are never shown.
Photo limits (FR-DSP-016): up to 5 photos per message (the initial report counts as one message) and 20 per case in total.

| `type` | Booking | Who | Rule |
|---|---|---|---|
| `Complaint` | required | Customer, IW, CA (CM → 403, FR-COM-023) | any booking status |
| `Dispute` | required | Customer (`WorkSubmitted`, or `Completed` ≤ 7 days); IW/CA (`Completed` ≤ 7 days) | same action as `POST /bookings/{id}/report-problem` (→ `Disputed`) |
| `ContactSupport` | must be null | any signed-in user incl. Restricted, Suspended and CM (FR-DSP-010, UX-25) | categories `contact-support` |
| `NoShow` | required | Customer, IW, CA; members report through their company admin (FR-COM-023) → CM 403 | status `Accepted`, `QuotationApproved` or `WorkerEnRoute`; now ≥ slot start + `noshow.grace-minutes` (30) (FR-CAN-004); no booking status change; **resolved like a dispute** (FR-DSP-015 — outcomes and SLA in the admin file); no penalty before review |
| `CompletionFollowUp` | — | System only (FR-DSP-011) | not creatable through the API |

### POST /cases — raise a complaint, dispute, no-show or support contact
- Screens: C-23, C-15, P-09, P-14, P-20, A-06, CO-05 · Requirements: FR-DSP-001…004, FR-DSP-008…010, FR-DSP-014…016, FR-CAN-004, FR-COM-023, FR-AUTH-012, D-023, UX-25, UX-36
- Policy: `Authenticated` (rules per type above) · Resource check: Booking party for booking types
- Idempotency: required · Concurrency: n/a · Audit: no
- Request:
```json
{ "type": "Complaint", "bookingId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10", "categoryCode": "charged-more-than-agreed",
  "description": "Asked for Rs. 300 extra in cash for parts.", "uploadIds": ["0193a5c0-1717-7aaa-8bbb-000000000017"] }
```
  - `categoryCode` from list `problem-report` (booking types; `no-show` implied for NoShow) or `contact-support`;
    description 10–2000; photos ≤ 5 (`CaseEvidence`, FR-DSP-016).
- Response 201:
```json
{ "publicId": "0193a5e0-cccc-7aaa-8bbb-00000000000c", "caseNumber": "CS-1002", "type": "Complaint", "status": "Open",
  "firstResponseDueAtUtc": "2026-12-03T07:15:00Z", "booking": null }
```
  - `booking` = `BookingSummary` for `Dispute` (now `Disputed`).
- Errors: E-STD · 403 `ACCOUNT_SUSPENDED` (non-ContactSupport) · 403 `FORBIDDEN` (CM booking types) · 409
  `INVALID_STATE_TRANSITION` (Dispute/NoShow wrong status) · 422 `DISPUTE_WINDOW_CLOSED` · 422 `NO_SHOW_TOO_EARLY` ·
  422 `VALIDATION_FAILED` (bookingId on ContactSupport, missing on others, `CompletionFollowUp`, unknown category) ·
  422 `PHOTO_LIMIT_REACHED`.
- Side effects: `trs.Cases` (`RaisedByRole`, `AgainstUserId` = other party for booking types, `FirstResponseDueAtUtc` /
  `ResolutionDueAtUtc` per D-023 support hours); `CaseMessages` for description and photos; Dispute: booking transition
  as report-problem; NoShow: queued and filtered with disputes (FR-DSP-015); support queue notified; raiser notified
  `case.created`; other party and the company admins of a company booking notified `case.about-you` (FR-DSP-014);
  SignalR `CaseUpdated` to everyone who can see the case.
- Tables: trs.Cases, trs.CaseMessages, fil.Files, bkg.Bookings, ops.ReasonCodes
- Tests: T-STD · suspended user: ContactSupport → 201, Complaint → 403 · restricted customer complaint → 201 · NoShow at
  slot + 20 min → 422, + 31 min → 201 and status unchanged · Dispute 8 days after completion → 422 · CM complaint or
  NoShow → 403 · ContactSupport with bookingId → 422 · 6 photos → 422 · other party gets `case.about-you`.

### GET /cases — my cases
- Screens: C-24, A-06, P-09, CO-05 · Requirements: FR-DSP-005, FR-DSP-014, FR-CUS-004, SRS §3 ("Own / Co")
- Policy: `Authenticated` · Resource check: Case-scoped for parties — raised by the caller, raised about the caller
  (other party), or (CA) about their company's jobs (FR-DSP-014)
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?status=open|closed&side=raised|about-me|all&cursor=&limit=20` — open = `Open, UnderReview,
  AwaitingInformation`; closed = `Resolved, Rejected`; `side` default `all`.
- Response 200: `{ "items": [ { "publicId": "0193a5e0-cccc-7aaa-8bbb-00000000000c", "caseNumber": "CS-1002",
  "type": "Complaint", "status": "AwaitingInformation", "side": "Raised",
  "category": { "code": "charged-more-than-agreed", "label": "Charged more than agreed" },
  "booking": { "publicId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10", "bookingNumber": "WM-10001", "serviceName": "Tap repair" },
  "lastUpdateAtUtc": "2026-12-03T06:30:00Z" } ], "nextCursor": null }` — `side`: `Raised | AboutMe | Company`.
- Errors: E-STD.
- Side effects: none.
- Tables: trs.Cases, bkg.Bookings, ops.ReasonCodes
- Tests: T-STD · unrelated users' cases absent · provider sees the customer's complaint about their job with `side:
  AboutMe` · company admin sees cases on any company job; company B admin doesn't · CM sees none · system
  `CompletionFollowUp` cases not listed for the customer.

### GET /cases/{id} — case detail
- Screens: C-24 · Requirements: FR-DSP-004…007, FR-DSP-009, FR-ADM-006
- Policy: `Authenticated` · Resource check: Case-scoped for parties (as `GET /cases`)
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: none.
- Response 200:
```json
{ "publicId": "0193a5e0-cccc-7aaa-8bbb-00000000000c", "caseNumber": "CS-1002", "type": "Dispute", "status": "Resolved",
  "category": { "code": "work-not-completed", "label": "Work not completed" },
  "booking": { "publicId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a7b10", "bookingNumber": "WM-10001", "status": "Refunded" },
  "createdAtUtc": "2026-12-02T11:00:00Z", "firstResponseDueAtUtc": "2026-12-02T15:00:00Z",
  "messages": [ { "messageId": "0193a6d0-1818-7aaa-8bbb-000000000018", "authorRole": "You", "body": "Tap still drips after the visit.", "photo": null, "createdAtUtc": "2026-12-02T11:00:00Z" },
                { "messageId": "0193a6d0-1919-7aaa-8bbb-000000000019", "authorRole": "SupportTeam", "body": "Please send a photo of the tap.", "photo": null, "createdAtUtc": "2026-12-02T12:30:00Z" } ],
  "timeline": [ { "status": "Open", "atUtc": "2026-12-02T11:00:00Z" }, { "status": "Resolved", "atUtc": "2026-12-04T09:00:00Z" } ],
  "outcome": { "outcomes": [ { "outcome": "PartialRefund", "amount": 300 }, { "outcome": "ProviderPenalty", "amount": null } ],
               "reasonNote": "Repair did not fix the leak.", "finalBookingStatus": "Refunded", "followUpBookingId": null } }
```
  - Only `Parties` messages; never internal notes, recommendations, staff names or the other party's private data
    (`authorRole`: `You | OtherParty | SupportTeam`). Customers see a provider penalty only as the outcome code (apps
    label it "Action taken with the provider", C-24). Outcomes include `PriceReduction` when nothing was paid yet
    (FR-DSP-012). `infoRequestDueAtUtc` is returned while `AwaitingInformation` (v1.1).
- Errors: E-STD.
- Side effects: none.
- Tables: trs.Cases, trs.CaseMessages, trs.DisputeResolutions, trs.DisputeOutcomes, bkg.Bookings
- Tests: T-STD · `Internal` messages never returned · rework outcome returns `followUpBookingId` · other party can read
  the case; an unrelated provider → 404.

### POST /cases/{id}/messages — reply or add evidence
- Screens: C-24 · Requirements: FR-DSP-004, FR-DSP-005, FR-DSP-014, FR-DSP-016, UX-36
- Policy: `Authenticated` · Resource check: Case-scoped for parties (raiser, other party, company admins)
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "body": "Photo attached.", "uploadIds": ["0193a5c0-2020-7aaa-8bbb-000000000020"] }` — body ≤ 2000 and/or
  up to 5 photos per message; 20 photos per case in total (FR-DSP-016).
- Response 201: `{ "items": [ { "messageId": "…", "authorRole": "You", "body": "Photo attached.", "photo": null, "createdAtUtc": "…" },
  { "messageId": "…", "authorRole": "You", "body": null, "photo": { "fileId": "0193a5c0-2020-7aaa-8bbb-000000000020" }, "createdAtUtc": "…" } ] }`
  (one row per photo — `CaseMessages.FileId` holds one file).
- Errors: E-STD · 409 `CASE_CLOSED` (`Resolved`/`Rejected`) · 422 `VALIDATION_FAILED` · 422 `PHOTO_LIMIT_REACHED` · 422 `UPLOAD_INVALID`.
- Side effects: `CaseMessages` (Parties); assigned agent (or queue) notified; status changes only by support (other file).
- Tables: trs.CaseMessages, fil.Files
- Side effects (addition): everyone else who can see the case gets SignalR `CaseMessageCreated` and `case.message`.
- Tests: T-STD · closed case → 409 · 6 photos in one message → 422 · 21st photo on the case → 422 · other party can
  reply · messages can't be edited or deleted (no endpoint; append-only trigger).

---

## 13. Real-time (SignalR)

Hub `/hubs/realtime` (API_CONTRACT §12; built in step 8.2, D-097). Sign-in: the normal access token, sent as the
`access_token` query value (browsers can't set headers on WebSockets; accepted on the hub path only). Events carry **IDs and status only** — never names, phones, addresses, amounts,
codes or message text. On every event the app calls the REST endpoint listed; offline users catch up from notifications
and normal reads (every event also has an outbox row, FR-NOT-003).

### 13.1 Hub methods
| Method | Rule |
|---|---|
| `JoinBooking(bookingId)` | Allowed only for the booking's customer, the IW of the provider, the member on the **active** assignment, and admins of the booking's company (Booking party, §0.3). Otherwise `HubException` with code `NOT_FOUND` (no existence leak). Rate-limited with the user's general limit. Staff never join booking groups |
| `LeaveBooking(bookingId)` | Always allowed |
| Errors | A refused call fails with a hub error whose message contains the code, e.g. `… HubException: NOT_FOUND`; clients look for the code |
| Server-side removal | On `reassign`, member deactivation or a user's suspension the server removes that user's connections from `booking:{id}` (and the conversation) immediately |
| `user:{userPublicId}` | Joined automatically on connect; used for inbox, notifications and anything that must reach a user who hasn't opened the booking |

### 13.2 Event catalog
| Event | Group(s) | Payload | App then calls |
|---|---|---|---|
| `BookingStatusChanged` | `booking:{id}`, `user:` customer and provider-side people | `bookingId, status, previousStatus, action, occurredAtUtc` | `GET /bookings/{id}` or `GET /provider/jobs/{id}`; `…/timeline` |
| `BookingAssignmentChanged` | `booking:{id}`, `user:` old and new member, company admins | `bookingId, memberUserId \| null, change: Assigned\|Reassigned\|Removed` | `GET /provider/jobs/{id}` / `GET /bookings/{id}`; removed member → `GET /provider/jobs?view=upcoming` |
| `InboxItemAdded` | `user:` IW or each company admin | `kind: booking\|jobRequest, id` | `GET /provider/jobs?view=inbox` / `GET /company/jobs?view=new` |
| `InboxItemRemoved` | same | `kind, id, reason: Expired\|Taken\|Cancelled\|Declined\|Closed` | same |
| `JobRequestUpdated` | `user:` customer | `jobRequestId, status` (also on reopen, cancel, offer withdrawn) | `GET /job-requests/{id}` |
| `QuoteVersionSubmitted` | `user:` customer (request stage) or `booking:{id}` | `quoteId, versionNo, jobRequestId \| null, bookingId \| null` | `GET /job-requests/{id}/quotes` or `GET /bookings/{id}/quotes` |
| `QuoteVersionStatusChanged` | `booking:{id}` or `user:` provider side (request stage) | `quoteId, versionNo, status, bookingId \| null` | `GET /bookings/{id}/quotes` / `GET /provider/job-requests/{id}` |
| `InspectionOfferSubmitted` | `user:` customer | `jobRequestId, offerId` | `GET /job-requests/{id}` |
| `ExtraWorkFlagged` | `user:` each company admin | `bookingId, flagId` | `GET /company/jobs?view=needs-action` |
| `OtpIssued` | `user:` customer only (from the `booking.code-issued` outbox event, which never holds the code) | `bookingId, purpose: arrival\|completion, expiresAtUtc` | `GET /bookings/{id}/otp/{purpose}` |
| `BookingFilesAdded` | `booking:{id}` | `bookingId, kind` | `GET /bookings/{id}/files` |
| `MessageCreated` | `booking:{id}`, `user:` other conversation members | `bookingId, messageId` | `GET /bookings/{id}/messages?afterMessageId=`; `GET /messages/threads` |
| `MessagesRead` | `booking:{id}` | `bookingId, readerRole, lastReadMessageId` | none (update ticks) |
| `ChatStateChanged` | `booking:{id}` | `bookingId, chatState` | `GET /bookings/{id}` |
| `NotificationCreated` | `user:{id}` | `notificationId, type, bookingId \| null, caseId \| null` | `GET /notifications` (badge) |
| `NotificationsRead` | `user:{id}` | `upToNotificationId \| notificationId` | refresh badge |
| `ReviewReceived` | `user:` IW / company admins / member | `reviewId, bookingId` | `GET /provider/reviews` |
| `CaseUpdated` | `user:` raiser, other party, company admins of a company booking (FR-DSP-014) | `caseId, status` | `GET /cases/{id}` |
| `CaseMessageCreated` | same as `CaseUpdated`, except the author (`Parties` messages only) | `caseId, messageId` | `GET /cases/{id}` |
| `PaymentStatusChanged` | `booking:{id}`, `user:` customer | `bookingId, paymentId, purpose, status` | `GET /bookings/{id}/payment` (payments file) |

Delivery (D-097): the outbox worker sends these right after an event's notifications, so they arrive within seconds; a
connection in both a booking group and a user group gets each event once. After a booking ends (cancelled / completed)
the member who had it still counts as a party; a member it was moved away from does not.

Tests: customer of booking A calling `JoinBooking(B)` → `NOT_FOUND`; reassigned-away member stops receiving events;
company B admin can't join; payloads contain no personal fields (schema check in CI); `OtpIssued` never sent to the
provider side and never carries the code.

---

## 14. Endpoint index

Idem: R = Idempotency-Key required · — = not needed · C = `clientMessageId` (API_CONTRACT §7 exemptions as listed there).

| # | Method | Path | Policy | Idem | Screens |
|---|---|---|---|---|---|
| 1 | POST | /bookings/price-preview | Customer | — | C-08 |
| 2 | POST | /bookings | Customer | R | C-08 |
| 3 | GET | /bookings | Customer | — | C-25, C-02, C-23 |
| 4 | GET | /bookings/{id} | Customer | — | C-15, C-18, C-21, C-22, C-23, C-26 |
| 5 | GET | /bookings/{id}/timeline | Authenticated (party) | — | C-15, P-13 |
| 6 | PUT | /bookings/{id}/payment-method — pointer only, defined in `API_PAYMENTS_ADMIN_SUPPORT.md` §1 | Customer | (payments file) | C-15, C-19 |
| 7 | GET | /bookings/{id}/cancel-preview | Customer / Provider | — | C-22, P-20 |
| 8 | POST | /bookings/{id}/accept | Provider | R | P-11, CO-05 |
| 9 | POST | /bookings/{id}/reject | Provider | R | P-11 |
| 10 | POST | /bookings/{id}/assign | CompanyAdmin | R | CO-06, P-11 |
| 11 | POST | /bookings/{id}/reassign | CompanyAdmin | R | CO-06, CO-03 |
| 12 | POST | /bookings/{id}/start-travel | ProviderWorker | R | P-14 |
| 13 | POST | /bookings/{id}/verify-arrival | ProviderWorker | R | P-14 |
| 14 | POST | /bookings/{id}/start-inspection | ProviderWorker | R | P-13 |
| 15 | POST | /bookings/{id}/start-work | ProviderWorker | R | P-13 |
| 16 | POST | /bookings/{id}/submit-work | ProviderWorker | R | P-15 |
| 17 | POST | /bookings/{id}/verify-completion | ProviderWorker | R | P-15 |
| 18 | POST | /bookings/{id}/confirm-completion | Customer | R | C-18 |
| 19 | POST | /bookings/{id}/report-problem | Customer / Provider | R | C-18, C-23, P-20 |
| 20 | POST | /bookings/{id}/cancel | Customer / Provider | R | C-22, P-20, CO-03 |
| 21 | GET | /bookings/{id}/otp/{purpose} | Customer | — | C-15, C-18 |
| 22 | POST | /bookings/{id}/otp/{purpose}/regenerate | Customer | R | C-15, C-18 |
| 23 | POST | /job-requests | Customer | R | C-09 |
| 24 | GET | /job-requests | Customer | — | C-25, C-02 |
| 25 | GET | /job-requests/{id} | Customer | — | C-10, C-16, C-17 |
| 26 | GET | /job-requests/{id}/quotes | Customer | — | C-10, C-16, C-17 |
| 27 | POST | /job-requests/{id}/quotes/{quoteId}/select | Customer | R | C-16, C-17 |
| 28 | POST | /job-requests/{id}/inspection-offers/{offerId}/select | Customer | R | C-16, C-17 |
| 28a | POST | /job-requests/{id}/cancel | Customer | R | C-10 (new action) |
| 29 | GET | /provider/job-requests/{id} | Provider | — | P-11, P-12, CO-05 |
| 30 | POST | /job-requests/{id}/decline | Provider | R | P-11 |
| 31 | POST | /job-requests/{id}/quotes | Provider | R | P-12 |
| 32 | POST | /job-requests/{id}/inspection-offers | Provider | R | P-11 |
| 32a | POST | /job-requests/{id}/inspection-offers/{offerId}/withdraw | Provider | R | P-11 (new action) |
| 33 | POST | /quotes/{quoteId}/versions | Provider | R | P-12 |
| 34 | POST | /bookings/{id}/quotes | Provider | R | P-12, P-13, CO-05 |
| 35 | GET | /bookings/{id}/quotes | Authenticated (party) | — | C-15, C-17, P-12, P-13 |
| 36 | POST | /quotes/{quoteId}/versions/{versionNo}/approve | Customer | R | C-17 |
| 37 | POST | /quotes/{quoteId}/versions/{versionNo}/reject | Customer | R | C-17 |
| 38 | POST | /quotes/{quoteId}/versions/{versionNo}/withdraw | Provider | R | P-12, P-13, P-15 |
| 39 | GET | /bookings/{id}/files | Authenticated (party) | — | C-15, C-18, P-11, P-13, P-15 |
| 40 | POST | /bookings/{id}/files | Customer / ProviderWorker | R | — (no screen yet) |
| 41 | POST | /bookings/{id}/extra-work-flags | CompanyMember | R | P-13 |
| 42 | GET | /provider/jobs | ProviderWorker | — | P-10 |
| 43 | GET | /provider/jobs/{bookingId} | ProviderWorker / CompanyAdmin | — | P-11, P-13…P-16, P-20, CO-05, CO-06 |
| 44 | GET | /company/jobs | CompanyAdmin | — | CO-05 |
| 45 | GET | /messages/threads | Authenticated | — | C-29, P-13 |
| 46 | GET | /bookings/{id}/messages | Authenticated (member) | — | C-26, P-13 |
| 47 | POST | /bookings/{id}/messages | Authenticated (member) | C | C-26, P-13 |
| 48 | POST | /bookings/{id}/messages/read | Authenticated (member) | — | C-26, C-29, P-13 |
| 49 | POST | /messages/{id}/report | Authenticated (member) | R | C-26, P-13 |
| 50 | GET | /notifications | Authenticated | — | C-27, P-10 |
| 51 | POST | /notifications/{id}/read | Authenticated | — | C-27 |
| 52 | POST | /notifications/read-all | Authenticated | — | C-27 |
| 53 | POST | /bookings/{id}/review | Customer | R | C-21 |
| 54 | GET | /me/reviews | Customer | — | C-30 |
| 55 | GET | /me/reviews/pending | Customer | — | C-30, C-15 |
| 56 | GET | /provider/reviews | ProviderWorker / CompanyAdmin | — | P-19, P-24 |
| 57 | POST | /provider/reviews/{id}/reply | Provider | R | P-19 |
| 58 | POST | /cases | Authenticated (per type) | R | C-23, C-15, P-09, P-14, P-20, A-06, CO-05 |
| 59 | GET | /cases | Authenticated (case party) | — | C-24, A-06, P-09, CO-05 |
| 60 | GET | /cases/{id} | Authenticated (case party) | — | C-24 |
| 61 | POST | /cases/{id}/messages | Authenticated (case party) | R | C-24 |

**63 endpoint entries** (62 defined here + the payment-method pointer, #6; v0.2 added #28a and #32a) + 2 hub methods +
20 SignalR events.

## 15. Error codes used in this file

| HTTP | Code | Where |
|---|---|---|
| 400 | `BAD_REQUEST` | all writes (unknown property, e.g. client `status`/`total`/`fee`) |
| 401 | `UNAUTHENTICATED`, `TOKEN_EXPIRED` | all |
| 403 | `FORBIDDEN` | wrong role, CM on company-only actions, CA not assigned, inbox for CM/CA |
| 403 | `ACCOUNT_RESTRICTED` | create booking / job request, select, accept, quote, offer |
| 403 | `ACCOUNT_SUSPENDED` | everything except ContactSupport case (and payments file items) |
| 403 | `PROVIDER_NOT_APPROVED` | accept, quote, offer, inbox (never-approved providers; suspended providers get `PROVIDER_UNAVAILABLE` on new work only, FR-TRS-008) |
| 404 | `NOT_FOUND` | failed resource check, unknown id, `JoinBooking` |
| 409 | `INVALID_STATE_TRANSITION` | every booking action, quote decisions, dispute/no-show wrong status |
| 409 | `ALREADY_ACCEPTED` | accept / reject race |
| 409 | `SLOT_TAKEN` | create, select, accept, assign, reassign |
| 409 | `RESPONSE_WINDOW_EXPIRED` | accept after `ResponseDueAtUtc` |
| 409 | `PROVIDER_UNAVAILABLE` | price-preview, create, select, accept |
| 409 | `COMPANY_NO_AVAILABLE_MEMBER` | create, accept (FR-COM-019, FR-COM-020) |
| 409 | `SERVICE_NOT_BOOKABLE` | price-preview, create, job request |
| 409 | `PRICE_CHANGED` | create |
| 409 | `UNPAID_FEE_BLOCKS_BOOKING` | create, job request, select quote/offer |
| 409 | `ALREADY_ASSIGNED` | assign |
| 409 | `MEMBER_NOT_ASSIGNED` | start-travel on a company job without member |
| 409 | `EXTRA_WORK_QUOTE_PENDING` | submit-work (UX-04) |
| 409 | `CANCELLATION_FEE_CHANGED` | cancel |
| 409 | `OTP_NOT_AVAILABLE` | otp read / regenerate |
| 409 | `QUOTE_EXPIRED`, `QUOTE_SUPERSEDED`, `QUOTE_NOT_AVAILABLE`, `QUOTE_EXISTS` | select, approve, booking quotes |
| 409 | `OFFER_NOT_AVAILABLE`, `INSPECTION_NOT_OFFERED` | inspection select / offer / withdraw |
| 409 | `JOB_REQUEST_CLOSED`, `ALREADY_RESPONDED` | job request responses, select, cancel request |
| 409 | `CHAT_NOT_OPEN`, `CHAT_READ_ONLY`, `ALREADY_REPORTED` | chat |
| 409 | `DUPLICATE_REVIEW`, `REPLY_EXISTS` | reviews |
| 409 | `CASE_CLOSED` | case messages |
| 422 | `VALIDATION_FAILED` | all writes |
| 422 | `QUOTE_BELOW_STARTING_PRICE` | on-site quote for Starting-from services (FR-BKF-016) |
| 422 | `AREA_NOT_SERVED` | price-preview, create, job request |
| 422 | `MEMBER_NOT_ELIGIBLE` (+ `reason`) | assign, reassign |
| 422 | `OTP_INVALID`, `OTP_EXPIRED`, `OTP_ATTEMPTS_EXCEEDED` | verify-arrival, verify-completion |
| 422 | `VALIDITY_OUT_OF_RANGE` | quotes |
| 422 | `PHOTO_LIMIT_REACHED`, `UPLOAD_INVALID` | uploads attached anywhere |
| 422 | `DISPUTE_WINDOW_CLOSED`, `NO_SHOW_TOO_EARLY` | report-problem, cases |
| 422 | `REVIEW_WINDOW_CLOSED`, `REVIEW_NOT_ALLOWED` | review |
| 422 | `IDEMPOTENCY_KEY_REUSED` | R endpoints |
| 428 | `IDEMPOTENCY_KEY_REQUIRED` | R endpoints |
| 429 | `RATE_LIMITED` | create booking / job request, chat, code checks |
| 500/503 | `INTERNAL_ERROR`, `SERVICE_UNAVAILABLE` | all |

New codes (not in API_CONTRACT §4's common list) must be added to the shared error catalog when approved.
`PAYMENT_METHOD_LOCKED`, `PRECONDITION_FAILED` and `PRECONDITION_REQUIRED` for `PUT /bookings/{id}/payment-method` are
listed in `API_PAYMENTS_ADMIN_SUPPORT.md`.

## 16. Coverage per screen

Endpoints in other files: `API_AUTH_CATALOG_PROVIDERS.md` (auth, me, addresses, catalog, slots, provider search,
company members) = **[A]**; `API_PAYMENTS_ADMIN_SUPPORT.md` (uploads, files view-link, payments, cash, receipts) = **[P]**.

| Screen | Endpoints (this file) | Other files | Renames / notes |
|---|---|---|---|
| C-05 | — (form state only) | [A] me/addresses, geo/areas, catalog services, slots, auth/me · [P] uploads | slots `areaId` → `wardId` (§15 API_CONTRACT); upload purpose `booking-photo` → `BookingPhoto` |
| C-08 | 1, 2 | [A] me/addresses, auth/me · [P] uploads | `providerPublicId` → `providerId`; `slotStart/slotEnd` → `slotStartUtc/slotEndUtc`; adds `expectedEstimatedTotal`; `unpaid-fees` → `UNPAID_FEE_BLOCKS_BOOKING` |
| C-09 | 23 | [A] catalog, me/addresses, auth/me · [P] uploads | `windowFrom/windowTo` → `preferredFromUtc/preferredToUtc`; `timeOfDay` → `preferredTimeOfDay`; `budget` → `budgetMax` (`budgetMin` optional); `job-request-photo` → `BookingPhoto` |
| C-10 | 25, 26, 28a | — | new: cancel request (28a, FR-QUO-019); shows reopened requests (FR-QUO-017) |
| C-15 | 4, 5, 6 (pointer), 7, 21, 22, 35, 39, 55 | [P] bookings/{id}/payment, `PUT …/payment-method` | new: otp `regenerate` (22); phones shown in `Assigned`, hidden in `Disputed` |
| C-16 | 25, 26, 27, 28 | — | select body = `versionNo` + `paymentMethod` (slot comes from the quote/offer's proposed time, FR-QUO-016) — C-16 needs a payment-method choice |
| C-17 | 25, 26, 28, 35, 36, 37 | — | `POST /bookings/{id}/quotes/{quoteId}/approve\|reject` → `POST /quotes/{quoteId}/versions/{versionNo}/approve\|reject` |
| C-18 | 4, 21, 22, 18, 19, 39 | [P] bookings/{id}/payment | — |
| C-21 | 4, 53 | — | — |
| C-22 | 7, 20 | — | — |
| C-23 | 3, 4, 19, 58 | [P] uploads | `type: "complaint"/"contact-support"` → `Complaint`/`ContactSupport`; no-show → `type: NoShow` |
| C-24 | 59, 60, 61 | [P] uploads | message `text` → `body` |
| C-25 | 3, 24 | — | `GET /bookings?status=upcoming\|past\|cancelled` → `?group=…`; page → cursor |
| C-26 | 4, 46, 47, 48, 49 | [P] uploads | `?before=` → `?cursor=`; `text` → `body`; `uploadId` kept; report `{reason}` → `{reasonCode, note}` (list `message-report`); new: messages/read (48) |
| C-27 | 50, 51, 52 | — | `?page=` → cursor; new: read-all (52); chat shown as one grouped entry per booking |
| C-29 | 45 | — | — |
| C-30 | 54, 55 | — | `GET /me/reviews?pending=true` → `GET /me/reviews/pending` |
| P-10 | 42, 50 | [A] duty-status, provider/profile | — |
| P-11 | 43, 29, 8, 9, 32, 32a, 30, 10, 39 | — | confirm schedule = `accept`; decline of a selected quote/offer = `reject`; new: withdraw offer (32a) |
| P-12 | 29, 31, 33, 34, 35, 38 | — | revisions via `POST /quotes/{quoteId}/versions`; `POST /bookings/{id}/quotes/{quoteId}/withdraw` → `POST /quotes/{quoteId}/versions/{versionNo}/withdraw` (§15); job-request quotes need a proposed date/time; on-site quote mode for Starting-from services |
| P-13 | 43, 5, 14, 15, 34, 35, 38, 41, 45, 46, 47, 48, 49, 39 | [P] uploads | `request-inspection` → `start-inspection` (§15); `extra-work-flag` → `extra-work-flags`; `Arrived` on a Starting-from booking → "Send on-site quote" (34) |
| P-14 | 43, 12, 13, 58 (NoShow) | — | "Customer not here?" → `POST /cases` `NoShow` (IW / CA); members report through their company admin (FR-COM-023) |
| P-15 | 16, 17, 38, 39 | [P] uploads | — |
| P-16 | 43 | [P] `POST /bookings/{id}/cash/record`, `…/cancellation-fee/cash/record` | cash endpoints belong to the payments file |
| P-19 | 56, 57 | — | — |
| P-20 | 43, 7, 20, 19, 58 | [P] uploads | non-dispute reports → `POST /cases` (`Complaint`/`NoShow`); `POST /support-cases` → `POST /cases` `ContactSupport`; CA reason list `company-member-unavailable` |
| P-24 | 56 | — | — |
| CO-05 | 44, 43, 29, 8, 9, 31, 32, 32a, 33, 34, 58, 59 | — | needs-action until slot start; unassigned at slot start → auto-cancelled; company job cases (FR-DSP-014) and member no-shows raised here |
| CO-06 | 10, 11, 43 | [A] company/members | `{memberId}` → `{memberUserId}` (user publicId) |

## 17. Resolved questions (D-035)

All 25 questions this file raised (B-1…B-25 in `API_OPEN_QUESTIONS.md`) were answered on 2026-11-30 (D-035).

| B-n | Topic | Answer | Applied in |
|---|---|---|---|
| B-1 | PublicIds on messages, notifications, reviews, case messages, extra-work flags | T-01 — `PublicId` columns added (schema v1.1) | §0.1, §9, §10, §11, §12 |
| B-2 | Slot and payment method for a selected quote | Q-04 / FR-QUO-016 — provider proposes the time in the quote; customer picks the payment method when selecting | §6.0, select quote |
| B-3 | Proposed inspection time | T-05 — `InspectionOffers.ProposedSlotStart/EndUtc` | inspection offers, select inspection |
| B-4 | Provider rejects / times out on a selected quote or inspection booking | Q-11 / FR-QUO-017 — request reopens if not expired; other quotes selectable again | §2, §6.0, reject, cancel |
| B-5 | Company capacity; unassigned company bookings and the slot index | Q-06 / FR-COM-020 + T-09 — accepted-unassigned bookings count, `Requested` don't; no assignment row until a member is assigned | accept, assign |
| B-6 | Assigning after the 2-hour deadline; unassigned at slot start | Q-07 / FR-COM-021 — assign allowed until slot start; then automatic cancellation (no customer fee, provider cancellation) | §1, §2, assign, CO-05 |
| B-7 | Cancel from `Assigned` | Q-12 / FR-CAN-009 — allowed, same rules as `Accepted` | §0.6, cancel |
| B-8 | Phones in `Assigned` / `Disputed` | Q-13 / FR-COMM-004 — shown in `Assigned`, hidden in `Disputed` | §0.5, report-problem |
| B-9 | Fee for a cancelled inspection booking | Q-16 / FR-CAN-010 — inspection fee (amount OD-04b) | cancel-preview, cancel |
| B-10 | Withdraw main quote while `QuotationPending` | Q-15 / FR-QUO-018 — allowed; back to `Inspection` or provider cancellation | §1, withdraw |
| B-11 | Starting-from services | Q-14 / FR-BKF-016 — on-site quote ≥ starting price after arrival, then approval | §1, booking quotes, start-work |
| B-12 | Missing reason lists | T-16 — `quote-reject`, `message-report`, `company-member-unavailable` | quote reject, message report, cancel |
| B-13 | Review after a dispute | Q-33 / FR-REV-007 — allowed if it ended `Completed`, not if refunded | review, pending reviews |
| B-14 | Case visibility | Q-34 / FR-DSP-014 — other party sees the case and `Parties` messages; company admins see their company's job cases | §12, SignalR |
| B-15 | Member no-show reports | Q-09 / FR-COM-023 — through the company admin | §1, §12, P-14 |
| B-16 | Client-sent totals | T-13 — no total fields; rejected as unknown (400) | §0.1, §6.0 |
| B-17 | Job request time of day / budget | T-05 — `JobRequests.PreferredTimeOfDay`; budget min/max optional | POST /job-requests |
| B-18 | Chat messages in the notification list | Q-39 / FR-NOT-006 — push every message; one grouped list entry per booking | §9, §10 |
| B-19 | Inspection photo limit; customer photos after booking | Q-41 covers case photos only — see "Not reconciled" | §7 |
| B-20 | Max quote lines | T-04 — `quote.max-lines` = 50 | §6.0 |
| B-21 | Suspended providers and existing bookings | Q-18 / FR-TRS-008 — can still act on existing bookings; no new work | §1, accept, inbox, chat |
| B-22 | Customer cancels a quote booking while `Requested` | Q-11 / FR-QUO-017 — request reopens | cancel |
| B-23 | Job request cancel; offer withdraw | Q-17 / FR-QUO-019 — new endpoints #28a, #32a | §6 |
| B-24 | F-04, F-06, F-07, F-10 | Confirmed | header, §6, §11, §12 |
| B-25 | Case photo counting | Q-41 / FR-DSP-016 — 5 per message, 20 per case | §7, §12 |

### Not reconciled (needs a decision or another file)
- **Inspection photo limit (B-19):** D-035 (Q-41) set case photo limits only; `InspectionPhoto` still has no limit, and
  no screen uses `POST /bookings/{id}/files`.
- **Inspection offer validity:** no default exists; this file uses the job request's expiry.
- **Response window vs. near slots** (part of B-20): only `quote.max-lines` was answered; the response window is still
  not capped when the slot starts sooner than the window.
- **Member "tell my company admin" (FR-COM-023):** no API exists for a member to send a no-show or problem report to
  their company admin; members currently have only `ContactSupport`.
- **Quote purpose for on-site quotes:** `bkg.Quotes.Purpose` has no on-site value; Starting-from on-site quotes use
  `Initial` on the booking.
- **Grouped chat notification ordering:** the list is sorted by `Id`, so an updated grouped row keeps its first
  position. Sorting by last activity needs an index on `UpdatedAtUtc`.
- **Screens to update:** C-16 (payment-method choice, no slot input), P-12 (proposed date/time, on-site mode), C-10
  (cancel request), P-11 (withdraw offer), C-26 (report reason list).

## 18. Change log
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-30 | First draft: 61 endpoints, 20 SignalR events, 25 questions |
| 0.2 | 2026-11-30 | Updated for D-035 (SRS v1.3, schema v1.1): proposed time + payment method at quote selection; job request reopen/cancel; offer withdraw; company capacity and auto-cancel at slot start; cancel from `Assigned`; phones in `Assigned`/`Disputed`; inspection fee on cancel; main-quote withdraw; Starting-from on-site quote; suspended providers; review after dispute; case visibility and photo limits; grouped chat notifications; new reason lists; PublicIds; payment-method moved to the payments file. 62 endpoints + 1 pointer |

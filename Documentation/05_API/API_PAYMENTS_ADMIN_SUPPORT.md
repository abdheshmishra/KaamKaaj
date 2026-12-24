# API Contracts — Payments, Admin and Support

Version 1.0 · 2026-11-30 · **APPROVED by owner (D-037)** — content as v0.2 (updated for D-035)

**Rules:** every endpoint follows `API_CONTRACT.md` (§1–§15). Where this file and `API_CONTRACT.md` disagree,
`API_CONTRACT.md` wins. Paths are shown without the `/api/v1` prefix.
Based on SRS v1.3 (§16 amendments), SCHEMA_TABLES v1.1 (D-034, D-035), DECISIONS up to D-035, UX_OPEN_ISSUES (D-029),
screen specs v0.2. Questions raised by v0.1 (C-1…C-24) are answered in `API_OPEN_QUESTIONS.md` and applied here (§20).

**Other files (referenced, not repeated here):**
- `API_AUTH_CATALOG_PROVIDERS.md` — staff login (A-05), uploads, `GET /files/{publicId}/view-link`, public catalog,
  provider onboarding/KYC submission, public reason lists.
- `API_BOOKINGS_COMMUNICATION.md` — bookings and booking actions (incl. `confirm-completion`, `cancel`), job requests,
  quotes, chat, notifications, SignalR, customer/provider cases (`POST /cases`, `POST /cases/{id}/messages`),
  `GET /provider/jobs/{bookingId}`.

---

## 0. Conventions used in this file

- **Common errors** (not repeated per endpoint): 400 `BAD_REQUEST`, 401 `UNAUTHENTICATED`/`TOKEN_EXPIRED`,
  403 `FORBIDDEN` (policy/permission fails), 404 `NOT_FOUND` (missing or not yours), 412 `PRECONDITION_FAILED`,
  422 `IDEMPOTENCY_KEY_REUSED`, 428 `PRECONDITION_REQUIRED`/`IDEMPOTENCY_KEY_REQUIRED`, 429 `RATE_LIMITED`.
- **Common tests** (apply to every endpoint, in addition to the ones listed): no token → 401; wrong role/permission
  → 403; another user's / provider's / agent's record → 404; `Idempotency-Key` missing where required → 428; same key +
  same body → original response, no second action; same key + different body → 422; stale `If-Match` → 412.
- **Admin policy:** every `/admin/*` endpoint uses `Staff:<permission>` with the exact permission named. Permission
  codes come from SCHEMA_TABLES `idn.Permissions`. Permissions are re-read per request (a change applies on the staff
  member's next request, AD-16).
- **Support policy:** `/support/*` uses `Support` (= `Staff:cases.assigned`) plus a *case-scoped* resource check:
  only cases with `AssignedToUserId` = caller. Any other case (exists or not) → 404 `NOT_FOUND` (D-018, NFR-SEC-003).
- **Reason block** — required on every sensitive admin action (spec "Sensitive actions", NFR-SEC-004):
  `"reason": { "code": "policy-breach", "text": "Repeated off-platform payment requests reported in CS-1042." }`
  `code` is an active `ops.ReasonCodes.Code` from the list named per endpoint (omitted where no list exists);
  `text` 10–1,000 characters. Missing/short → 422 `VALIDATION_FAILED` (`errors.reason.text: ["REQUIRED"]`).
- **Audit:** "Audit: yes" = one `ops.AuditLogs` row in the same transaction: actor, role, `Action` (named per
  endpoint), entity, before/after summary (personal data minimised), reason, IP, correlation ID. Never document
  contents, OTPs, tokens or full account numbers (NFR-SEC-006).
- **Idempotency:** required (§7) on every payment, refund, payout and every state-changing admin/support call,
  including admin `PUT`s (so a retried save returns the first response instead of 412). Search `POST`s and
  `reveal-phone` are reads and do not need it. Endpoints without a signed-in user (webhooks here; staff login and
  password links in the auth file) are exempt (T-10).
- **Concurrency:** `If-Match` (§8) on catalog, pricing, commission, settings, staff, reason-code and payout-account
  edits. Rows without `RowVersion` (`ops.SystemSettings`, `ops.ReasonCodes`, current commission rule) use an ETag
  built from `UpdatedAtUtc` / rule id (T-10). Admin state actions (approve, cancel, resolve…) check state inside a
  transaction; losing a race → 409 with the current status.
- **IDs in URLs:** always `publicId` GUIDs (§1, T-01) — including payouts, payout runs, payout accounts, badges,
  fraud flags, reviews, reconciliation exceptions, settlements and ledger entries (schema v1.1). Exceptions, which
  are not GUID-keyed in the schema: geo areas (seeded reference data, numeric ward/municipality ids), reason codes
  (`{listCode}/{code}`), permissions (`code`) and audit entries (see §20).
- **Staff accounts (T-02):** set-up and reset links are one-time, 24 h (`staff.password-link-hours`), stored in
  `idn.StaffPasswordLinks`, issued only by `POST /admin/staff` and `POST /admin/staff/{id}/reset-password`; the link
  and set-password endpoints live in `API_AUTH_CATALOG_PROVIDERS.md`. Staff login lockout: 5 failures → 15 min
  (`staff.lockout-failures`, `staff.lockout-minutes`; `Users.FailedLoginCount`, `LockedUntilUtc`), shown on AD-16.
- **Lists:** admin/support tables use `page`/`pageSize` (§6); free text with personal data only in
  `POST /admin/{resource}/search` bodies. Dates in filters: `from`/`to` as `YYYY-MM-DD` (Kathmandu local dates),
  `from ≤ to`, range ≤ 366 days unless stated → else 422 `DATE_RANGE_INVALID`.
- **Files for staff:** documents and photos are opened only with `GET /files/{publicId}/view-link` (§10, defined in
  `API_AUTH_CATALOG_PROVIDERS.md`). Staff rules enforced there: `KycDocument` → `Staff:kyc.review` (audited
  `document.view`); `BookingPhoto`/`WorkEvidence` → `Staff:bookings.view` or `Staff:disputes.view`; `CaseEvidence` →
  `Staff:disputes.view`; support agents → only files of their assigned case and its booking (case-scoped, audited).
  Company admins never get member ID documents (FR-COM-018).
- **Money:** NPR numbers; all amounts calculated by the server (§1). Commission =
  `round(gross × Bookings.CommissionPercent / 100, 2)` using the snapshot taken at booking time (FR-PAY-008, D-014).
  Commission applies to the job price and inspection fees only — never to cancellation or visit fees (FR-PAY-018,
  Q-25). Refunds and price reductions are fault-based (FR-PAY-017, Q-24): `Provider` fault → borne by the provider
  with commission reversed in proportion; `Platform` fault → borne by the platform, no commission kept on that part.
  Proportional commission on an amount X of a gross G: `round(C × X / G, 2)`.
- **Example IDs:** GUID v7 strings; booking `WM-10234`; case `CS-1042`.

---

## 1. Payments — customer and provider

Online payment happens only **after** completion is confirmed (D-010, FR-PAY-005), or for a payable cancellation
visit fee (UX-08, FR-CAN-007) or inspection fee (timing Depends on OD-04b). A payment is Paid only after server-side
verification with the payment provider (FR-PAY-003); the redirect result is never trusted (§11). Provider-specific
fields (eSewa or Khalti) Depend on OD-03b.

**Payment item lifecycle** (`pay.Payments.Status`): a `Pending` item is created by the server when an amount becomes
due (booking `Completed` → `BookingPayment`; cancellation with fee → `CancellationFee`). Online: each attempt is a
`pay.PaymentTransactions` row; a failed attempt leaves the item `Pending` (FR-PAY-013, UX-09). The item becomes
`Failed` only when the payment provider confirms the failure **and** the customer abandons the payment (cancels at
the provider's checkout); a later "Try again" or "Pay in cash instead" creates a new `Pending` item for the same
purpose (`Failed` is not a live item) (FR-PAY-024, Q-32). Cash: provider records → customer confirms → `Paid` if
recorded = confirmed = amount due, otherwise `CashMismatch` (FR-PAY-002) until an admin accepts an amount (§11).
Admins never record payments themselves in the MVP (FR-PAY-023, Q-31). Every `Paid` item gets a receipt number
`RC-10001…` (`pay.Payments.ReceiptNumber`, T-17) — booking payments, inspection fees and cancellation fees alike
(FR-PAY-021, Q-29). Refunds move it to `PartiallyRefunded`/`Refunded`. While the booking has an open dispute, payment
actions return 409 `DISPUTE_OPEN` (FR-DSP-003). Restricted and Suspended users may still pay outstanding amounts
(FR-AUTH-012).

### GET /bookings/{id}/payment — What the customer owes on a booking and how to pay it
- Screens: C-19, C-15 · Requirements: FR-PAY-001…005, FR-PAY-013, FR-PAY-016, FR-CAN-007, FR-DSP-003, D-010
- Policy: `Customer` (also allowed while Restricted/Suspended) · Resource check: own
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: path `id` = booking publicId.
- Response 200:
```json
{
  "bookingPublicId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a1b20",
  "bookingNumber": "WM-10234",
  "bookingStatus": "Completed",
  "paymentActionsPaused": false,
  "items": [
    {
      "paymentPublicId": "0193a5d0-11aa-7c2e-8f10-5b7c9e2d4a61",
      "purpose": "BookingPayment",
      "method": "Online",
      "onlineProvider": null,
      "status": "Pending",
      "amountDue": 2500,
      "lines": [
        { "label": "Kitchen tap replacement (fixed price)", "amount": 2000 },
        { "label": "Extra work — quote v2 (approved)", "amount": 500 }
      ],
      "cashRecordedAmount": null,
      "customerConfirmedAmount": null,
      "attemptCount": 1,
      "lastAttempt": { "status": "Failed", "atUtc": "2026-11-30T08:51:12Z", "reference": "TXN-7Q2K9" },
      "paidAtUtc": null,
      "receiptAvailable": false,
      "allowedActions": ["payOnline", "switchToCash"]
    }
  ]
}
```
  `onlineProvider` (`eSewa`/`Khalti`) Depends on OD-03b. `allowedActions` ⊂ `payOnline, switchToCash, switchToOnline,
  confirmCash, viewReceipt`. `items` is empty when nothing is due (C-19 "Nothing to pay").
- Errors: 404 `NOT_FOUND` — not the caller's booking.
- Side effects: none.
- Tables: pay.Payments, pay.PaymentTransactions, bkg.Bookings, bkg.QuoteVersions.
- Tests: OK — completed online booking shows one Pending item with server-calculated lines; cancelled booking with fee
  shows a `CancellationFee` item; open dispute → `paymentActionsPaused: true`, `allowedActions` empty; Suspended
  customer can still read; Fail — provider role → 403; another customer's booking → 404.

### PUT /bookings/{id}/payment-method — Change cash/online (incl. "pay in cash instead" after a failed online payment)
- Screens: C-19, C-08, C-15 · Requirements: FR-PAY-001, FR-PAY-013, UX-09, §15 naming
- Policy: `Customer` (also Restricted/Suspended for outstanding amounts) · Resource check: own
- Idempotency: not needed (PUT, same body = same result) · Concurrency: n/a (state checked in transaction) · Audit: no
- Request: `{ "method": "Cash" }` — `Cash` | `Online`.
- Response 200: the payment summary as in `GET /bookings/{id}/payment`.
- Errors: 409 `PAYMENT_ALREADY_PAID` — item already Paid; 409 `PAYMENT_VERIFICATION_PENDING` — an online attempt is
  still unconfirmed (prevents paying twice); 409 `DISPUTE_OPEN`; 409 `INVALID_STATE_TRANSITION` — booking Cancelled
  with no unpaid fee, or Refunded.
- Side effects: before completion → `Bookings.PaymentMethod`. After completion → also `Payments.Method` of the unpaid
  item (a `Failed` item is left as history and a new `Pending` item is created, Q-32) and `Commissions.CollectionMethod` (`DeductedFromOnline` ↔ `OwedFromCash`); provider notified ("Customer will
  pay cash"); outbox event `payment.method-changed`.
- Tables: bkg.Bookings, pay.Payments, pay.Commissions, com.OutboxMessages, com.Notifications.
- Tests: OK — failed online attempt then switch to Cash → item Pending/Cash, provider can now record cash; Fail —
  unknown method → 422; already Paid → 409; switch while a verify is in flight → 409
  `PAYMENT_VERIFICATION_PENDING`; not own → 404.

### POST /payments/initiate — Start an online payment for a due item
- Screens: C-19 · Requirements: FR-PAY-003, FR-PAY-005, FR-PAY-013, FR-CAN-007, D-010, §11, OD-03b
- Policy: `Customer` (also Restricted/Suspended) · Resource check: own booking
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "bookingId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a1b20", "purpose": "BookingPayment", "returnUrl": "https://app.example/pay/return" }`
  `purpose`: `BookingPayment` | `CancellationFee` | `InspectionFee` (when an inspection fee is due Depends on OD-04b).
  `returnUrl` must match an allow-listed app/web origin. The amount is never sent by the client.
- Response 201:
```json
{
  "paymentPublicId": "0193a5d0-11aa-7c2e-8f10-5b7c9e2d4a61",
  "attemptId": "0193a5d4-2b3c-7d4e-9a8b-1c2d3e4f5a6b",
  "amount": 2500,
  "onlineProvider": "Khalti",
  "launch": { "httpMethod": "GET", "url": "https://pay.provider.example/checkout?pidx=Hc7x…", "formFields": {} },
  "expiresAtUtc": "2026-11-30T09:20:00Z"
}
```
  `onlineProvider` and `launch` shape Depend on OD-03b (eSewa uses a form POST, Khalti a redirect URL).
- Errors: 409 `PAYMENT_NOT_DUE` — booking not Completed (D-010) and no payable fee; 409 `PAYMENT_ALREADY_PAID`;
  409 `PAYMENT_METHOD_IS_CASH` — item method is Cash (switch first); 409 `DISPUTE_OPEN`;
  409 `PAYMENT_VERIFICATION_PENDING` — previous attempt still unconfirmed; 503 `PAYMENT_PROVIDER_UNAVAILABLE`.
- Side effects: `PaymentTransactions` row `Kind=Initiate` (payload stripped of secrets); no status change, no ledger.
- Tables: pay.Payments, pay.PaymentTransactions, ops.IdempotencyRecords.
- Tests: OK — completed booking returns launch data; retry after a failed attempt creates a second Initiate row on
  the same payment; Fail — booking at WorkSubmitted → 409 `PAYMENT_NOT_DUE` (payment before completion is impossible);
  client-sent amount ignored/rejected (unknown property → 400); Cash item → 409; provider down → 503 and item stays
  Pending; not own → 404.

### POST /payments/{id}/verify — Ask the server to confirm a payment with the provider
- Screens: C-19 (return from provider, "Check again") · Requirements: FR-PAY-003, FR-PAY-004, FR-PAY-013, §11
- Policy: `Customer` (also Restricted/Suspended) · Resource check: own
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "attemptId": "0193a5d4-2b3c-7d4e-9a8b-1c2d3e4f5a6b", "providerReturn": { "pidx": "Hc7x…" } }`
  `providerReturn` = raw query values from the redirect, used only to look up the transaction (fields Depend on
  OD-03b). The status inside it is ignored.
- Response 200: `{ "paymentPublicId": "0193a5d0-11aa-7c2e-8f10-5b7c9e2d4a61", "status": "Paid", "verification": "Verified", "paidAtUtc": "2026-11-30T09:02:41Z", "receiptAvailable": true }`
  `verification`: `Verified` | `Failed` (item stays `Pending`, retry or switch to cash; item `status` becomes `Failed`
  only when the provider confirms failure and the customer abandoned the checkout — FR-PAY-024, Q-32) |
  `StillPending` (C-19 "Still checking").
- Errors: 409 `INVALID_STATE_TRANSITION` — payment Refunded; 503 `PAYMENT_PROVIDER_UNAVAILABLE` (→ `StillPending` on
  retry).
- Side effects: server calls the provider's verify API; `PaymentTransactions` `Kind=Verify`. If verified and amount =
  due: `Payments.Status=Paid`, `VerifiedAtUtc`, `ReceiptNumber` from `pay.ReceiptNumberSeq` (T-17); ledger journal
  L-2 (§2); `Commissions.Status` stays Pending until payout;
  notifications to customer ("Payment received") and provider; outbox `payment.paid`; for `CancellationFee` the
  unpaid-fee block is lifted. Amount differs → not Paid; `ReconciliationExceptions` `AmountMismatch`. Already Paid
  (e.g. by webhook first) → 200 with current status, no new ledger lines.
- Tables: pay.Payments, pay.PaymentTransactions, pay.LedgerEntries, pay.ReconciliationExceptions, com.Notifications,
  com.OutboxMessages.
- Tests: OK — provider says success → Paid + one balanced journal; Fail — redirect says "success" but provider verify
  says failed → item Pending, `verification: Failed`, no ledger (success only after verify); provider confirms failure
  and customer cancelled at checkout → item `Failed`, next initiate uses a new Pending item; amount tampered at
  provider → not Paid + exception; verify after webhook already marked Paid → same result, ledger lines count
  unchanged; not own → 404.

### POST /payments/webhook/{provider} — Payment provider callback
- Screens: none (server-to-server) · Requirements: FR-PAY-003, FR-PAY-004, §11, OD-03b
- Policy: `Anonymous` + provider signature/secret check · Resource check: none (looked up by provider reference)
- Idempotency: natural — `UNIQUE (ProviderName, ProviderTxnRef, Kind)` on `pay.PaymentTransactions` · Concurrency:
  n/a · Audit: no (transaction log kept in `PaymentTransactions`)
- Request: `{provider}` = `esewa` | `khalti` (only the provider chosen in OD-03b is enabled). Body/headers exactly as
  the provider sends them; fields Depend on OD-03b. Example (illustrative):
  `{ "pidx": "Hc7x…", "transaction_id": "7Q2K9", "status": "Completed", "total_amount": 250000, "purchase_order_id": "0193a5d4-2b3c-7d4e-9a8b-1c2d3e4f5a6b" }`
- Response 200: `{ "received": true }` — also for duplicates and unknown references (so the provider stops retrying).
- Errors: 401 `WEBHOOK_SIGNATURE_INVALID` — signature/secret wrong (logged, nothing stored beyond a security log);
  404 for a disabled `{provider}`.
- Side effects: store `PaymentTransactions` `Kind=Callback` (secrets stripped) → server re-verifies with the provider's
  verify API → same effects as `verify`. Duplicate callback (same reference) → unique index hit → 200, no new rows,
  no ledger. Unknown reference → 200 + `ReconciliationExceptions` `MissingOnPlatform`.
- Tables: pay.PaymentTransactions, pay.Payments, pay.LedgerEntries, pay.ReconciliationExceptions, com.OutboxMessages.
- Tests: OK — valid callback + verify success → Paid, one journal; Fail — bad signature → 401, payment unchanged;
  valid signature but provider verify says not paid → stays Pending; **duplicate webhook (same body twice, and
  concurrently) → exactly one Callback row and one journal**; callback then app `verify` → no duplicate ledger;
  unknown reference → exception row.

### POST /bookings/{id}/cash/record — Provider records cash received (job payment or cancellation visit fee)
- Screens: P-16, P-13 · Requirements: FR-PAY-002, FR-PAY-007, FR-PAY-016, FR-CAN-007, UX-08, UX-12, D-014
- Policy: `ProviderWorker` · Resource check: provider-scoped — individual worker, or the assigned member, or the
  company admin only when assigned to themself (P-16)
- Idempotency: required · Concurrency: n/a · Audit: no (actor stored on the payment)
- Request: `{ "purpose": "BookingPayment", "amount": 2500 }` — `purpose`: `BookingPayment` | `CancellationFee` | `InspectionFee`;
  `amount` > 0, 2 decimals.
- Response 200: `{ "paymentPublicId": "…4a61", "purpose": "BookingPayment", "status": "Pending", "amountDue": 2500, "cashRecordedAmount": 2500, "differsFromDue": false, "awaitingCustomerConfirmation": true }`
- Errors: 409 `PAYMENT_METHOD_IS_ONLINE`; 409 `INVALID_STATE_TRANSITION` — `BookingPayment` before `WorkSubmitted`
  (FR-PAY-016) or `CancellationFee` with no unpaid fee; 409 `CASH_ALREADY_RECORDED` (one record per item);
  409 `DISPUTE_OPEN`; 422 `VALIDATION_FAILED` — amount ≤ 0 / > 2 decimals.
- Side effects: `CashRecordedAmount/By/AtUtc`. At `WorkSubmitted` the `BookingPayment` item is created Pending with the
  amount due if it does not exist yet. If the customer already confirmed (fee case or confirm-completion carried the
  amount) → evaluate match (see `cash/confirm`). Customer notified "Cash recorded — please confirm".
- Tables: pay.Payments, bkg.Bookings, com.Notifications, com.OutboxMessages.
- Tests: OK — WorkSubmitted cash job records 2500; visit fee recorded on a Cancelled booking; amount ≠ due accepted
  with `differsFromDue: true`; Fail — at InProgress → 409; second record → 409; company member not assigned → 404;
  customer role → 403.

### POST /bookings/{id}/cash/confirm — Customer confirms the cash amount paid
- Screens: C-19 (also C-18 via `confirm-completion` in the bookings file) · Requirements: FR-PAY-002, FR-PAY-016,
  FR-TRS-004, F-09
- Policy: `Customer` (also Restricted/Suspended) · Resource check: own
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "purpose": "BookingPayment", "amount": 2500 }` — the amount the customer says they paid.
- Response 200: `{ "paymentPublicId": "…4a61", "status": "Paid", "cashRecordedAmount": 2500, "customerConfirmedAmount": 2500 }`
  or `"status": "CashMismatch"` with message "We'll review this. Nobody is penalised automatically."
- Errors: 409 `CASH_NOT_RECORDED` — provider has not recorded yet; 409 `PAYMENT_ALREADY_PAID`; 409 `DISPUTE_OPEN`;
  409 `INVALID_STATE_TRANSITION` — booking payment before `Completed` (confirmation happens with completion);
  422 `VALIDATION_FAILED`.
- Side effects: recorded = confirmed = due → `Paid`, `ReceiptNumber` (T-17) + ledger journal L-3 (§2); unpaid-fee
  block lifted for fees.
  Otherwise → `CashMismatch` + `ReconciliationExceptions` (`CashMismatch`) for AD-17; fraud rule "repeated cash
  mismatches" evaluated (flag only, never a penalty, FR-TRS-004); no ledger until an admin resolves it (§11).
- Tables: pay.Payments, pay.LedgerEntries, pay.ReconciliationExceptions, trs.FraudFlags, com.Notifications.
- Tests: OK — equal amounts → Paid, one balanced journal; different amount → CashMismatch, exception row, no ledger, no
  account restriction; fee confirm lifts `UNPAID_FEE_BLOCKS_BOOKING`; Fail — before provider records → 409; amount
  0 → 422; not own → 404.

### GET /bookings/{id}/receipt — Receipt for a paid item (job, inspection fee or cancellation fee; JSON or PDF)
- Screens: C-20, C-19 · Requirements: FR-PAY-006, FR-PAY-014, FR-PAY-021, FR-CUS-004, FR-LOC-003/004, D-017, D-024,
  Q-29, T-17, OD-04b
- Policy: `Customer` · Resource check: own
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?paymentId={paymentPublicId}&format=json|pdf` (default json). Without `paymentId`: the booking's
  `BookingPayment` receipt, or the `CancellationFee` receipt on a cancelled booking. `Accept-Language` sets labels and
  BS+AD dates (ne).
- Response 200 (json):
```json
{
  "receiptNumber": "RC-10001",
  "paymentPublicId": "0193a5d0-11aa-7c2e-8f10-5b7c9e2d4a61",
  "purpose": "BookingPayment",
  "documentType": "Receipt",
  "bookingNumber": "WM-10234",
  "issuedAtUtc": "2026-11-30T09:02:41Z",
  "customerName": "Sita Sharma",
  "provider": { "displayName": "Hari T.", "type": "Individual", "companyRegistrationNo": null, "panVatNo": null },
  "service": "Kitchen tap replacement",
  "area": "Lalitpur Metropolitan City, Ward 3",
  "lines": [
    { "label": "Kitchen tap replacement (fixed price)", "amount": 2000 },
    { "label": "Extra work — quote v2", "amount": 500 }
  ],
  "total": 2500,
  "payment": { "method": "Online", "onlineProvider": "Khalti", "status": "Paid", "paidAtUtc": "2026-11-30T09:02:41Z", "transactionReference": "7Q2K9" },
  "refunds": [],
  "taxNote": null
}
```
  PDF: `application/pdf`, `Content-Disposition: inline; filename="RC-10001.pdf"`. No phone numbers (D-017).
  `receiptNumber` = `pay.Payments.ReceiptNumber`, set when the item became Paid (T-17). A cancellation-fee receipt has
  one line ("Visit fee for cancelled booking WM-10234") plus the cancellation reason/time (Q-29, F-08).
  `documentType` "Receipt" vs "Tax invoice", company PAN/VAT details and `taxNote` Depend on OD-04b.
- Errors: 404 `RECEIPT_NOT_ISSUED` — item not Paid yet (C-20 "Your receipt will be ready after the payment is
  recorded"); 404 `NOT_FOUND` — booking or `paymentId` not the caller's.
- Side effects: none (PDF rendered on request; never stored with personal data beyond the booking).
- Tables: bkg.Bookings, pay.Payments, pay.PaymentTransactions, pay.Refunds, prv.Providers, prv.CompanyProfiles.
- Tests: OK — paid online booking JSON and PDF with `RC-` number; paid cancellation fee (cash or online) has its own
  `RC-` number; numbers are unique and increasing; refunded booking lists refunds incl. manual transfer reference;
  Nepali labels with BS + AD dates; Fail — unpaid → 404 `RECEIPT_NOT_ISSUED`; another customer's `paymentId` → 404;
  provider role → 403.

---

## 2. Ledger postings

Double-entry, append-only (`pay.LedgerEntries`, FR-PAY-007, DB-05). Each business event writes one journal
(`JournalId`) whose debits equal its credits; the posting service rejects unbalanced journals and a nightly job
re-checks every journal. Accounts are `pay.LedgerAccounts` types; *(p)* = the provider-specific account
(`ProviderId` set). Symbols: **F** = amount due (job price or inspection fee), **C** = commission on F, **V** =
cancellation/visit fee, **D** = price reduction, **Cd** = `round(C × D / F, 2)`, **R** = refund, **Cr** =
`round(C × R / F, 2)` (commission share of the refunded part), **A** = cash amount accepted by an admin,
**X** = payout amount, **K** = cash commission deducted from a payout, **S** = settlement received.
Commission only on job price and inspection fees (Q-25); fault rules per FR-PAY-017 (Q-24).

| # | Business event (trigger) | Debit | Credit | Balances because |
|---|---|---|---|---|
| L-1 | **Job price or inspection fee becomes due** — booking `Completed` (customer, code, admin manual or dispute resolution) | CustomerReceivable F | ProviderPayable(p) F − C; PlatformCommission C | F = (F − C) + C |
| L-1v | **Cancellation / visit fee becomes due** — customer cancel after "Start travel", or admin cancel marked customer-caused. No commission (FR-PAY-018) | CustomerReceivable V | ProviderPayable(p) V | V = V |
| L-1p | **Price reduction, provider fault** — dispute resolved before payment (FR-DSP-012): L-1 posted on the reduced amount F − D, commission on F − D | CustomerReceivable F − D | ProviderPayable(p) (F − D) − C′; PlatformCommission C′ (C′ = commission on F − D) | F − D = F − D |
| L-1q | **Price reduction, platform fault** — customer pays F − D; provider still gets F − C; platform keeps no commission on D | CustomerReceivable F − D; PlatformRefundExpense D − Cd | ProviderPayable(p) F − C; PlatformCommission C − Cd | F − Cd = F − Cd |
| L-2 | **Online payment received** — verified (`verify` or webhook); amount P = the item's amount | PaymentClearing P | CustomerReceivable P | P = P |
| L-3 | **Cash paid** — recorded = confirmed = due, or mismatch accepted (P = amount, Cp = its commission; Cp = 0 for fees) | CashHeldByProvider(p) P; ProviderPayable(p) P − Cp; ProviderCashCommissionDue(p) Cp | CustomerReceivable P; CashHeldByProvider(p) P | 2P = 2P (provider keeps its share; owes Cp) |
| L-4 | **Commission** — part of L-1/L-1p/L-1q (booking's percent snapshot). Online: collected when the payout pays F − C. Cash: becomes ProviderCashCommissionDue in L-3. Commissions row `Reversed`/reduced by refunds | — | — | see L-1/L-3 |
| L-5 | **Cancellation fee paid** — L-1v, then L-2 (online) or L-3 with Cp = 0 (cash). Inspection-fee items use L-1 + L-2/L-3 (with commission) | as L-1v/L-2/L-3 | as L-1v/L-2/L-3 | as above |
| L-6a | **Refund approved or recorded, provider fault** — recovered from the provider's payouts, commission reversed in proportion | ProviderPayable(p) R − Cr; PlatformCommission Cr | RefundsPayable R | R = R |
| L-6c | **Refund approved or recorded, platform fault** — platform pays, keeps no commission on R | PlatformCommission Cr; PlatformRefundExpense R − Cr | RefundsPayable R | R = R |
| L-6b | **Online refund processed** — payment provider confirms the reversal | RefundsPayable R | PaymentClearing R | R = R |
| L-7 | **Manual refund transferred** (cash-paid booking, reference recorded; FR-PAY-014) — after L-6a or L-6c | RefundsPayable R | PlatformBank R | R = R |
| L-8 | **Cash commission deducted from payout** (payout line Paid; settlement row `DeductedFromPayout`) | ProviderPayable(p) K | ProviderCashCommissionDue(p) K | K = K |
| L-9 | **Payout paid** (line `record-transfer`) | ProviderPayable(p) X | PaymentClearing X | X = X |
| L-10 | **Cash commission settlement received** outside a payout (Bank / Wallet / Cash at office — F-02 placeholders) | PlatformBank S | ProviderCashCommissionDue(p) S | S = S |
| L-11 | **Reversal** (reconciliation correction, failed payout, failed refund, cash mismatch re-basing) | each original line's credit, as a debit | each original line's debit, as a credit | mirror of a balanced journal; every line sets `ReversesEntryId`; then the correct journal is posted |

Worked check (F = 2500, 10 %): C = 250. Provider-fault refund R = 800 → Cr = 80: Dr ProviderPayable 720 + Dr
PlatformCommission 80 = Cr RefundsPayable 800. Platform-fault price reduction D = 800 → Cd = 80: Dr CustomerReceivable
1700 + Dr PlatformRefundExpense 720 = 2420 = Cr ProviderPayable 2250 + Cr PlatformCommission 170.

Notes:
- Payout amount `X = GrossPayable − CashCommissionDeducted − RefundRecoveryDeducted` (`pay.Payouts`); provider-fault
  recovery is already a debit on ProviderPayable(p) (L-6a), so a negative balance simply carries to later runs.
- Entries for a booking with `HasOpenDispute = 1` are excluded from payout and settlement until resolved (FR-DSP-003).
  Lines whose payout account is under review are held (FR-PAY-020).
- Rework follow-up bookings are free (no payment item, no journal).
- `CashMismatch` items post nothing until resolved on AD-17. When the admin accepts amount A (FR-PAY-019, Q-26):
  A = F → L-3 with P = F; A ≠ F → L-11 reverses the booking's L-1, L-1 is re-posted with F = A (commission on A),
  then L-3 with P = A.
- Every line carries `BookingId`/`PaymentId`/`RefundId`/`PayoutId`/`SettlementId` as applicable.
- Tests (posting service): every journal in the table sums to zero; duplicate webhook/verify/record calls produce one
  journal; reversal of a journal + correction leaves account balances equal to the corrected value; nightly check
  flags an injected unbalanced journal.

---

## 3. Provider and company money

Individual workers and company admins see earnings per booking (FR-PAY-011) using the commission snapshot at booking
time. Company members have no access (D-016) → 403. Figures come from the ledger and `pay.Commissions`, so they
equal what admins see on AD-19.

### GET /provider/earnings — Per-booking earnings for a period
- Screens: P-17 · Requirements: FR-PAY-008, FR-PAY-009, FR-PAY-011, FR-PAY-014, FR-DSP-003, D-014, D-016
- Policy: `Provider` · Resource check: provider-scoped (caller's provider; company admin gets company rows)
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?from=2026-11-24&to=2026-11-30&page=1&pageSize=20` (range ≤ 1 year).
- Response 200:
```json
{
  "items": [
    {
      "bookingPublicId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a1b20", "bookingNumber": "WM-10234",
      "completedAtUtc": "2026-11-30T08:40:00Z", "service": "Kitchen tap replacement", "method": "Cash",
      "gross": 2500, "commissionPercent": 10, "commission": 250, "net": 2250,
      "paymentStatus": "Paid", "payoutStatus": "CommissionOwed", "payoutDate": null
    },
    {
      "bookingPublicId": "0193a1f0-0c3d-7e21-a1b2-6f7e8d9c0b1a", "bookingNumber": "WM-10198",
      "completedAtUtc": "2026-11-27T11:10:00Z", "service": "Ceiling fan installation", "method": "Online",
      "gross": 1800, "commissionPercent": 10, "commission": 180, "net": 1620,
      "paymentStatus": "Paid", "payoutStatus": "OnHoldDispute", "payoutDate": null
    }
  ],
  "deductions": [ { "type": "RefundRecovered", "bookingNumber": "WM-10077", "amount": -600, "payoutDate": "2026-11-28" } ],
  "page": 1, "pageSize": 20, "totalCount": 2
}
```
  `payoutStatus`: `Pending` | `IncludedInPayout` | `OnHoldDispute` | `OnHoldAccountReview` (FR-PAY-020) |
  `CommissionOwed` (cash) | `RefundRecovered`. Cancellation/visit-fee rows show `commission: 0` (FR-PAY-018); a
  dispute price reduction shows the reduced gross (FR-DSP-012); provider-fault refunds appear as deductions net of
  the reversed commission (FR-PAY-017).
- Errors: 422 `DATE_RANGE_INVALID`; 403 `FORBIDDEN` — company member.
- Side effects: none.
- Tables: pay.Commissions, pay.Payments, pay.LedgerEntries, pay.Payouts, bkg.Bookings.
- Tests: OK — mixed cash/online rows with gross − commission = net; disputed booking shows OnHoldDispute; manual refund
  appears as a deduction; Fail — range > 1 year → 422; company member → 403; another provider's data never returned.

### GET /provider/earnings/summary — Totals, commission owed and next payout estimate
- Screens: P-17, P-21, P-10 banner · Requirements: FR-PAY-009, FR-PAY-011, FR-PAY-015, D-014
- Policy: `Provider` · Resource check: provider-scoped
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?from=2026-11-24&to=2026-11-30`.
- Response 200: `{ "from": "2026-11-24", "to": "2026-11-30", "gross": 4300, "commission": 430, "net": 3870, "cashCommissionOwed": 250, "cashCommissionJobs": [ { "bookingNumber": "WM-10234", "commission": 250 } ], "settlements": [ { "recordedAtUtc": "2026-11-21T06:00:00Z", "amount": 400, "method": "DeductedFromPayout", "reference": "PO-2026-W47" } ], "nextPayout": { "expectedDate": "2026-12-04", "periodStart": "2026-11-27", "periodEnd": "2026-12-03", "estimatedAmount": 1370, "heldAmount": 1620, "payoutAccountStatus": "Active" } }`
  `cashCommissionOwed` = current balance of ProviderCashCommissionDue(p) (not period-filtered). Payouts run every
  Friday for Friday–Thursday (FR-PAY-022, Q-30; setting `payout.weekday`); `expectedDate` is the next Friday.
  `payoutAccountStatus` `PendingReview` → the whole estimate is held until an admin accepts the account (FR-PAY-020).
- Errors: 422 `DATE_RANGE_INVALID`; 403 — company member.
- Side effects: none.
- Tables: pay.LedgerEntries, pay.LedgerAccounts, pay.Commissions, pay.CashCommissionSettlements, prv.PayoutAccounts.
- Tests: OK — summary equals the sum of `GET /provider/earnings` rows for the same range; commission owed equals the
  ledger balance; Fail — member → 403; invalid range → 422.

### GET /provider/payouts — Weekly payout history
- Screens: P-21 · Requirements: FR-PAY-014, FR-PAY-015, D-014
- Policy: `Provider` · Resource check: provider-scoped
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?page=1&pageSize=20`.
- Response 200: `{ "items": [ { "payoutPublicId": "0193a0b1-55e2-7f3a-8c9d-0e1f2a3b4c5d", "periodStart": "2026-11-20", "periodEnd": "2026-11-26", "grossPayable": 5400, "cashCommissionDeducted": 400, "refundRecoveryDeducted": 600, "amount": 4400, "status": "Paid", "holdReason": null, "transferReference": "NIBL-88213", "paidAtUtc": "2026-11-27T05:30:00Z", "accountLast4": "4821" } ], "page": 1, "pageSize": 20, "totalCount": 1 }`
  Periods are Friday–Thursday (Q-30). Status `Held` is shown as "On hold" with `holdReason` `OpenDispute` |
  `AccountUnderReview` | `NoPayoutAccount`. `payoutPublicId` = `pay.Payouts.PublicId` (T-01).
- Errors: 403 — company member.
- Side effects: none.
- Tables: pay.Payouts, pay.PayoutRuns, prv.PayoutAccounts.
- Tests: OK — amounts satisfy `amount = grossPayable − deductions`; Fail — member → 403; no payouts → empty list.

### GET /provider/payouts/{id} — Bookings included in one payout
- Screens: P-21 (detail sheet), CO-07 · Requirements: FR-PAY-011, FR-PAY-015
- Policy: `Provider` · Resource check: provider-scoped
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: path `id` = payout publicId.
- Response 200: `{ "payoutPublicId": "…4c5d", "status": "Paid", "amount": 4400, "lines": [ { "bookingNumber": "WM-10150", "net": 2700 }, { "bookingNumber": "WM-10161", "net": 2700 } ], "deductions": [ { "type": "CashCommission", "amount": 400 }, { "type": "RefundRecovery", "bookingNumber": "WM-10077", "amount": 600 } ] }`
- Errors: 404 — other provider's payout.
- Side effects: none. · Tables: pay.Payouts, pay.LedgerEntries, pay.CashCommissionSettlements.
- Tests: OK — lines + deductions add up to the amount; Fail — other provider's payout → 404; member → 403.

### GET /provider/payout-account — Current payout account (masked)
- Screens: P-21, CO-07 · Requirements: FR-PAY-015, NFR-SEC-006, F-05, OD-03b
- Policy: `Provider` · Resource check: provider-scoped (company admin → company account)
- Idempotency: not needed · Concurrency: n/a (returns `ETag`) · Audit: no
- Response 200: `{ "active": { "payoutAccountPublicId": "0193a2c4-6b7c-7d8e-9f0a-1b2c3d4e5f60", "method": "BankTransfer", "accountHolderName": "Hari Thapa", "bankOrWalletName": "Nabil Bank", "branchName": "Kupondole", "accountNumberMasked": "•••• 4821", "status": "Active", "holderNameMismatch": false }, "pending": null, "lastRejected": null }`
  `pending` = a new/changed account in `PendingReview` (payouts held until accepted, FR-PAY-020); `lastRejected`
  carries the admin's reason when the latest change was `Rejected`. Full number never returned. `Wallet` method
  Depends on OD-03b. 404 `PAYOUT_ACCOUNT_MISSING` when none (P-21 banner).
- Errors: 404 `PAYOUT_ACCOUNT_MISSING`; 403 — member.
- Side effects: none. · Tables: prv.PayoutAccounts.
- Tests: OK — masked number only (no field holds the full number); Fail — member → 403; none set → 404 code.

### PUT /provider/payout-account — Add or replace the payout account
- Screens: P-21 · Requirements: FR-PAY-015, FR-PAY-020, NFR-SEC-006, F-05, Q-28, D-014
- Policy: `Provider` · Resource check: provider-scoped (individual worker or company admin of that company)
- Idempotency: required · Concurrency: If-Match required when an account exists (none → `If-None-Match: *`) ·
  Audit: yes (`payout-account.change`; last 4 digits only)
- Request: `{ "method": "BankTransfer", "accountHolderName": "Hari Thapa", "bankOrWalletName": "Nabil Bank", "branchName": "Kupondole", "accountNumber": "01234567894821" }`
  All required except `branchName` (bank only, ≤ 100); holder ≤ 150, bank ≤ 100; account number digits only, length
  checked per bank (server list).
- Response 200: `{ "pending": { …masked account…, "status": "PendingReview", "holderNameMismatch": true }, "message": "We'll check this account before your next payout. Payouts are held until then." }`
  plus warning "This name doesn't match your verified name." when it differs from the verified legal name / company
  legal name.
- Errors: 422 `VALIDATION_FAILED` (`accountNumber: ["INVALID_FORMAT"]`); 412 / 428 (If-Match); 403 — member.
- Side effects: number encrypted in the app (key outside DB) → `AccountNumberEncrypted` + `Last4`; new row
  `PendingReview` — every new or changed account is reviewed by an admin before the first payout to it, and payouts
  are held meanwhile (FR-PAY-020, Q-28); an earlier `PendingReview` row is superseded (`Replaced`); the current
  `Active` row stays until the new one is accepted; mismatch never blocks saving (F-05); appears in the admin review
  queue (§12); notification "Payout account changed" to the provider (security notice); audit row.
- Tables: prv.PayoutAccounts, ops.AuditLogs, com.Notifications.
- Tests: OK — first save → PendingReview, response masked; change while Active → old stays Active, new PendingReview,
  next payout line Held `AccountUnderReview`; mismatch saves with warning flag; full number absent from response,
  logs and audit JSON; Fail — letters in number → 422; stale ETag → 412; member → 403.

### GET /company/earnings — Company earnings per booking (with member)
- Screens: CO-07 · Requirements: FR-PAY-008, FR-PAY-009, FR-PAY-011, FR-PAY-014, FR-COM-009, D-016
- Policy: `CompanyAdmin` · Resource check: provider-scoped (own company only)
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?from=&to=&memberId=&page=&pageSize=` (range ≤ 1 year).
- Response 200: as `GET /provider/earnings` with `"member": { "userPublicId": "…", "name": "Ram K." }` per row and a
  `summary` object (`gross, commission, net, cashCommissionOwed, nextPayout`).
- Errors: 422 `DATE_RANGE_INVALID`; 403 — member or individual worker.
- Side effects: none. · Tables: as provider earnings + bkg.BookingAssignments.
- Tests: OK — rows only for own company; summary = sum of rows; Fail — member → 403; other company's data never
  returned.

### GET /company/reports — Simple company reports
- Screens: CO-07 (Reports tab) · Requirements: SRS §3 "Co reports only", FR-COM-009
- Policy: `CompanyAdmin` · Resource check: provider-scoped
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?from=2026-11-01&to=2026-11-30`.
- Response 200: `{ "jobsCompletedByMember": [ { "member": "Ram K.", "completed": 14 } ], "cancellationsByCompany": 2, "averageRating": 4.6, "ratingCount": 21, "medianAcceptMinutes": 12, "medianAssignLeadHours": 9.5 }`
  No CSV export for companies in the MVP (FR-ADM-015, Q-40).
- Errors: 422 `DATE_RANGE_INVALID`; 403.
- Side effects: none. · Tables: bkg.Bookings, bkg.BookingStatusHistory, bkg.BookingAssignments, trs.Reviews.
- Tests: OK — counts equal the company's bookings for the range; hidden reviews excluded from rating (UX-28); Fail —
  member → 403.

---

## 4. Admin — dashboard

### GET /admin/dashboard — Needs-action queues, KPIs and active bookings by status
- Screens: AD-01 · Requirements: FR-ADM-001, FR-DSP-011, FR-COM-012, FR-PAY-012, FR-PAY-015, FR-TRS-004, D-015
- Policy: `Staff:dashboard.view` · Resource check: none (counts only)
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?from=2026-11-24&to=2026-11-30` (KPIs only; queues are always "now"). Range ≤ 366 days, no future dates.
- Response 200:
```json
{
  "generatedAtUtc": "2026-11-30T09:15:00Z",
  "needsAction": [
    { "key": "pendingKyc", "count": 7, "split": { "workers": 4, "companies": 1, "members": 2 }, "oldestAgeMinutes": 2890,
      "drillDown": { "resource": "kyc-applications", "query": "status=Submitted,UnderReview" } },
    { "key": "openCases", "count": 5, "oldestAgeMinutes": 410, "drillDown": { "resource": "cases", "query": "status=Open,UnderReview,AwaitingInformation" } },
    { "key": "unassignedCases", "count": 2, "oldestAgeMinutes": 95, "drillDown": { "resource": "cases", "query": "assignee=none&status=Open" } },
    { "key": "completionFollowUps", "count": 1, "oldestAgeMinutes": 3000, "drillDown": { "resource": "cases", "query": "type=CompletionFollowUp&status=Open,UnderReview,AwaitingInformation" } },
    { "key": "companyJobsUnassigned", "count": 1, "oldestAgeMinutes": 30, "drillDown": { "resource": "bookings", "query": "unassignedWithinHours=2" } },
    { "key": "paymentExceptions", "count": 3, "oldestAgeMinutes": 1500, "drillDown": { "resource": "payments/reconciliation", "query": "status=Open" } },
    { "key": "payoutsDue", "count": 18, "oldestAgeMinutes": null, "drillDown": { "resource": "payouts/balances", "query": "payable=true" } },
    { "key": "openFraudFlags", "count": 2, "oldestAgeMinutes": 700, "drillDown": { "resource": "fraud-flags", "query": "status=Open" } }
  ],
  "kpis": {
    "newUsers": { "value": 143, "drillDown": { "resource": "users", "query": "joinedFrom=2026-11-24&joinedTo=2026-11-30" } },
    "completedBookings": { "value": 212, "drillDown": { "resource": "bookings", "query": "status=Completed&completedFrom=2026-11-24&completedTo=2026-11-30" } },
    "gmv": { "value": 498750, "drillDown": { "resource": "bookings", "query": "status=Completed&completedFrom=2026-11-24&completedTo=2026-11-30" } },
    "cancellations": { "value": 19, "byParty": { "Customer": 11, "Provider": 5, "Admin": 2, "System": 1 },
      "drillDown": { "resource": "bookings", "query": "status=Cancelled&cancelledFrom=2026-11-24&cancelledTo=2026-11-30" } },
    "activeBookings": { "value": 64 }
  },
  "activeByStatus": [ { "status": "Requested", "count": 9 }, { "status": "Accepted", "count": 21 }, { "status": "WorkSubmitted", "count": 6 } ]
}
```
  Each `drillDown` is the exact filter of the target list; that list's `totalCount` equals the figure. A card is
  omitted when the caller lacks the target list's permission. GMV = sum of `FinalAmount` of bookings completed in
  range. Cancellations grouped by `CancelledByRole`.
- Errors: 422 `DATE_RANGE_INVALID`.
- Side effects: none.
- Tables: idn.Users, prv.ProviderApplications, trs.Cases, bkg.Bookings, pay.ReconciliationExceptions,
  pay.LedgerEntries, trs.FraudFlags.
- Tests: OK — **every figure equals the `totalCount` of its drill-down list with the same filters** (seeded data incl.
  records at the range edges in Kathmandu time); GMV equals the sum of drill-down booking totals; all-zero data →
  zeros; card hidden without the target permission; Fail — `from > to` or > 366 days → 422; no `dashboard.view` → 403.

**As built (step 10.5, D-119):** `from` / `to` are optional (default: the last 30 Nepal days); an end date in the
future also answers 422 `DATE_RANGE_INVALID`. Cards use these permissions: pendingKyc `kyc.review` (split into
workers, companies, members and ID changes), openCases / unassignedCases / completionFollowUps `cases.assign`,
companyJobsUnassigned `bookings.view` (company jobs starting within 2 hours with no member), paymentExceptions /
payoutsDue `payments.view` (payoutsDue counts providers whose next payout would pay something), openFraudFlags
`fraud.manage`. KPI `newUsers` needs `users.view`; the booking KPIs and `activeByStatus` need `bookings.view`.
Each KPI is `{ value, drillDown, byParty? }`; cancellations are grouped Customer / Provider / Admin / System.

---

## 5. Admin — verification (KYC) and badges

KYC submission is in `API_AUTH_CATALOG_PROVIDERS.md`. Here: queue and decisions (FR-ADM-002, D-013).
Flow: `Submitted → UnderReview → Approved | Rejected | ChangesRequested`. Documents open only via
`GET /files/{publicId}/view-link` (audited, §0).

### GET /admin/kyc-applications — Verification queue (non-personal filters)
- Screens: AD-02 · Requirements: FR-ADM-002, FR-WRK-006, FR-WRK-012, FR-COM-016
- Policy: `Staff:kyc.review` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?type=Individual,Company,Member,IdChange&status=Submitted,UnderReview&from=&to=&rereview=true&idChanged=true&page=1&pageSize=20&sort=submittedAtUtc:asc`
  Sort: `submittedAtUtc` (default oldest first).
- Response 200: `{ "items": [ { "applicationPublicId": "0193a3e1-6d2c-7a10-b3c4-d5e6f7a8b9c0", "type": "Member", "isCompanyAdminIdCheck": false, "applicantName": "Ram Karki", "companyName": "Valley Plumbers Pvt. Ltd.", "phoneMasked": "98XX-XXX-123", "status": "Submitted", "submittedAtUtc": "2026-11-28T10:02:00Z", "rereview": false, "bookable": null, "reviewerName": null, "documentCount": 3 } ], "page": 1, "pageSize": 20, "totalCount": 7 }`
  No DOB, ID numbers or thumbnails.
- Errors: 422 `DATE_RANGE_INVALID`, `VALIDATION_FAILED` (unknown status).
- Side effects: none. · Tables: prv.ProviderApplications, prv.KycDocuments, idn.Users, prv.CompanyProfiles.
- Tests: OK — oldest first; `idChanged=true` returns only IdChange rows marked not bookable; total equals AD-01
  pending KYC; Fail — unknown status → 422; no `kyc.review` → 403.

### POST /admin/kyc-applications/search — Free-text search of applications
- Screens: AD-02 · Requirements: FR-ADM-002, §6, §15
- Policy: `Staff:kyc.review` · Resource check: none
- Idempotency: not needed (read) · Concurrency: n/a · Audit: no
- Request: `{ "q": "Karki", "filters": { "type": ["Member"], "status": ["Submitted"] }, "page": 1, "pageSize": 20 }`
  `q` ≥ 2 chars: name, phone last 4, application ref, company registration no.
- Response 200: same shape as the GET list.
- Errors: 422 `VALIDATION_FAILED` — `q` < 2 chars.
- Side effects: none (search text never logged). · Tables: as GET.
- Tests: OK — finds by phone last 4 and registration no.; term absent from URL/request logs; Fail — 1-char q → 422; 403.

### GET /admin/kyc-applications/{id} — Application detail for review
- Screens: AD-03 · Requirements: FR-ADM-002, FR-WRK-002, FR-WRK-012, FR-COM-018, FR-AUTH-011, D-013, D-025
- Policy: `Staff:kyc.review` · Resource check: none
- Idempotency: not needed · Concurrency: n/a (returns `ETag`) · Audit: yes (`kyc.view`)
- Response 200 (abridged):
```json
{
  "applicationPublicId": "0193a3e1-6d2c-7a10-b3c4-d5e6f7a8b9c0", "type": "Individual", "status": "UnderReview",
  "reviewer": { "userPublicId": "0192ff10-3a4b-7c5d-8e9f-0a1b2c3d4e5f", "name": "Anita Admin" },
  "applicant": { "legalFullName": "Hari Thapa", "dateOfBirth": "1994-05-12", "age": 32, "under18": false,
    "addressText": "Kupondole, Lalitpur", "emergencyContactPhoneMasked": "98XX-XXX-551", "phoneMasked": "98XX-XXX-123", "phoneVerified": true },
  "documents": [
    { "fileId": "0193a3e2-aa01-7b02-9c03-d4e5f6a7b8c9", "documentType": "CitizenshipFront", "uploadedAtUtc": "2026-11-28T09:55:00Z", "contentType": "image/jpeg", "sizeBytes": 812004 },
    { "fileId": "0193a3e3-aa02-7b03-9c04-e5f6a7b8c9d0", "documentType": "Selfie", "uploadedAtUtc": "2026-11-28T09:57:00Z", "contentType": "image/jpeg", "sizeBytes": 402311 }
  ],
  "missingSlots": ["CitizenshipBack"],
  "services": [ { "service": "Tap repair", "rate": 600, "minPrice": 400, "maxPrice": 900 } ],
  "serviceAreas": ["Lalitpur Metropolitan City, Ward 3"],
  "checks": [ { "checkCode": "name-dob-match", "passed": true, "checkedBy": "Anita Admin", "checkedAtUtc": "2026-11-29T05:10:00Z" } ],
  "skillBadges": [],
  "rereviewDiff": null,
  "history": [ { "status": "Submitted", "atUtc": "2026-11-28T10:02:00Z" }, { "status": "UnderReview", "atUtc": "2026-11-29T05:00:00Z" } ],
  "allowedActions": ["approve", "requestChanges", "reject", "recordCheck"]
}
```
- Errors: 404 `NOT_FOUND`.
- Side effects: audit row (personal data viewed).
- Tables: prv.ProviderApplications, prv.KycDocuments, prv.ApplicationChecks, prv.WorkerProfiles, prv.CompanyProfiles,
  prv.ProviderServices, prv.ProviderServiceAreas, prv.ProviderBadges.
- Tests: OK — `missingSlots` lists absent D-013 slots; under-18 flagged; re-review shows changed fields; Fail — unknown
  id → 404; no permission → 403.

### POST /admin/kyc-applications/{id}/start-review — Take an application for review
- Screens: AD-03 · Requirements: FR-ADM-002
- Policy: `Staff:kyc.review` · Resource check: none
- Idempotency: required · Concurrency: state check (409) · Audit: yes (`kyc.start-review`)
- Request: `{}`
- Response 200: `{ "applicationPublicId": "0193a3e1-6d2c-7a10-b3c4-d5e6f7a8b9c0", "status": "UnderReview", "reviewer": { "name": "Anita Admin" }, "allowedActions": ["approve","requestChanges","reject","recordCheck"] }`
- Errors: 409 `INVALID_STATE_TRANSITION` — not `Submitted` (body has current status and reviewer).
- Side effects: `ReviewStartedAtUtc`, `ReviewedByUserId`; first applications: `Providers.Status=UnderReview`.
- Tables: prv.ProviderApplications, prv.Providers, ops.AuditLogs.
- Tests: OK — Submitted → UnderReview; Fail — two admins at once → one 200, one 409; 403.

### POST /admin/kyc-applications/{id}/checks — Record a verification check result
- Screens: AD-03 (checklist aids) · Requirements: FR-ADM-002, D-013, D-025
- Policy: `Staff:kyc.review` · Resource check: none
- Idempotency: required · Concurrency: n/a (append-only) · Audit: yes (`kyc.check`)
- Request: `{ "checkCode": "selfie-match", "passed": true, "note": "Face matches ID photo." }`
  `checkCode` ∈ `doc-type-valid, name-dob-match, selfie-match, age-18, no-duplicate`; note ≤ 500.
- Response 201: `{ "checkCode": "selfie-match", "passed": true, "checkedAtUtc": "2026-11-30T09:20:00Z" }`
- Errors: 409 `INVALID_STATE_TRANSITION` — not `UnderReview`; 422 — unknown code.
- Side effects: row appended. Checks are aids and don't gate decisions (age is re-checked on approve).
- Tables: prv.ApplicationChecks, ops.AuditLogs.
- Tests: OK — appended, earlier rows unchanged; Fail — unknown code → 422; application still Submitted → 409; 403.

### POST /admin/kyc-applications/{id}/approve — Approve the application
- Screens: AD-03 · Requirements: FR-ADM-002, FR-WRK-006…008, FR-WRK-012, FR-COM-016, FR-TRS-001, FR-AUTH-011, D-013
- Policy: `Staff:kyc.review` · Resource check: none
- Idempotency: required · Concurrency: If-Match required (application `ETag`) · Audit: yes (`kyc.approve`)
- Request: `{ "note": "All documents clear." }` (optional, ≤ 1,000)
- Response 200: `{ "applicationPublicId": "0193a3e1-6d2c-7a10-b3c4-d5e6f7a8b9c0", "status": "Approved", "badgesGranted": ["IdVerified"] }`
- Errors: 409 `INVALID_STATE_TRANSITION` — not `UnderReview`; 422 `KYC_DOCUMENTS_MISSING` (`errors.documents` lists the
  slots); 422 `APPLICANT_UNDER_18` (D-025).
- Side effects: Individual/Company: `Providers.Status=Approved`, `ApprovedAtUtc`; labels only for checks done
  (`IdVerified` for ID + selfie, `BusinessVerified` for company documents; FR-TRS-001). Member: membership can be
  assigned. Company admin personal ID: `CompanyMembers.CanBeAssigned=1` (FR-COM-016). IdChange:
  `IdDocumentChangedPendingReview=0` (bookable again). `WorkerProfiles.IdVerifiedAtUtc`. Applicant notified
  (FR-NOT-001); outbox `kyc.approved`.
- Tables: prv.ProviderApplications, prv.Providers, prv.WorkerProfiles, prv.CompanyMembers, prv.ProviderBadges,
  ops.AuditLogs, com.Notifications, com.OutboxMessages.
- Tests: OK — Individual approved → in search with `IdVerified` only; IdChange approved → bookable again; Fail — selfie
  missing → 422 naming the slot; DOB under 18 → 422; stale ETag → 412; already Approved → 409; 403.

### POST /admin/kyc-applications/{id}/reject — Reject the application
- Screens: AD-03 · Requirements: FR-ADM-002, FR-WRK-012, UX-27
- Policy: `Staff:kyc.review` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`kyc.reject`)
- Request: `{ "reason": { "code": "selfie-mismatch", "text": "The selfie does not match the citizenship photo." } }`
  Reason list `kyc-decision`; `text` is shown to the applicant.
- Response 200: `{ "status": "Rejected", "reapplyAllowedAfterUtc": "2026-12-30T09:30:00Z" }`
- Errors: 409 `INVALID_STATE_TRANSITION`; 422 `VALIDATION_FAILED` (reason).
- Side effects: `DecisionReasonCodeId`, `DecisionNote`; `Providers.Status=Rejected`, `ReapplyAllowedAfterUtc` = now +
  re-apply wait (setting `provider.reapply-days`, default 30, UX-27, T-04); applicant notified with the message.
- Tables: prv.ProviderApplications, prv.Providers, ops.AuditLogs, com.Notifications.
- Tests: OK — re-apply date = +30 days; Fail — no reason → 422; not UnderReview → 409; 403.

### POST /admin/kyc-applications/{id}/request-changes — Ask the applicant to fix something
- Screens: AD-03 · Requirements: FR-ADM-002, FR-WRK-006
- Policy: `Staff:kyc.review` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`kyc.request-changes`)
- Request: `{ "reason": { "code": "document-unreadable", "text": "The back of your citizenship certificate is blurred. Please upload a clearer photo." } }`
- Response 200: `{ "status": "ChangesRequested" }`
- Errors: 409 `INVALID_STATE_TRANSITION`; 422 `VALIDATION_FAILED`.
- Side effects: first applications: `Providers.Status=ChangesRequested`; applicant notified; resubmission is a new
  round (`PreviousApplicationId`).
- Tables: prv.ProviderApplications, prv.Providers, ops.AuditLogs, com.Notifications.
- Tests: OK — status + message visible to applicant; Fail — missing message → 422; 403.

### POST /admin/providers/{id}/badges — Record a skill check per category (grants "Skill checked" when passed)
- Screens: AD-03 ("Record skill check", per category) · Requirements: FR-TRS-001, FR-TRS-009, D-013, Q-36
- Policy: `Staff:kyc.review` · Resource check: none
- Idempotency: required · Concurrency: n/a · Audit: yes (`badge.grant` / `skill-check.not-passed`)
- Request: `{ "badge": "SkillChecked", "categoryId": "0192f0aa-1b2c-7d3e-8f4a-5b6c7d8e9f01", "checkType": "TradeCheck", "checkedOn": "2026-11-29", "outcome": "Passed", "evidenceNote": "Practical tap fitting test at office." }`
  Only `SkillChecked` is granted here (`PhoneVerified`/`IdVerified`/`BusinessVerified` come from OTP/KYC). The check is
  per **category** (Q-36). `checkType`: `Interview` | `TradeCheck`; `checkedOn` not in the future; provider must be
  `Approved`.
- Response 201: `{ "badgePublicId": "0193ab10-7c8d-7e9f-8a0b-1c2d3e4f5a6b", "badge": "SkillChecked", "category": "Plumbing", "grantedAtUtc": "2026-11-30T09:40:00Z" }`.
  `outcome: "NotPassed"` → 201 `{ "badgeGranted": false, "checkRecorded": true }`.
- Errors: 409 `ALREADY_IN_STATE` — active badge for that category; 409 `PROVIDER_NOT_APPROVED`; 422 (badge ≠
  SkillChecked).
- Side effects: every outcome writes a `prv.ApplicationChecks` row on the provider's latest approved application
  (`CheckCode` `skill-check:<category>`, `Passed` 0/1) — failed checks are kept there (Q-36); Passed → `ProviderBadges`
  row, label on public profile, provider notified.
- Tables: prv.ProviderBadges, prv.ApplicationChecks, prv.ProviderApplications, prv.Providers, ops.AuditLogs,
  com.Notifications.
- Tests: OK — Passed → label visible + check row; NotPassed → no label, check row with `Passed=0`; Fail — `IdVerified`
  requested → 422; duplicate → 409; provider not Approved → 409; 403.

### POST /admin/providers/{id}/badges/{badgeId}/revoke — Revoke any badge
- Screens: AD-03, AD-07 · Requirements: FR-TRS-001, FR-TRS-009, Q-36
- Policy: `Staff:kyc.review` · Resource check: badge belongs to the provider (else 404)
- Idempotency: required · Concurrency: state check · Audit: yes (`badge.revoke`)
- Request: `{ "reason": { "text": "Business registration certificate found to be expired." } }` — any badge type
  (`PhoneVerified`, `IdVerified`, `BusinessVerified`, `SkillChecked`); reason required (FR-TRS-009). `badgeId` =
  `ProviderBadges.PublicId` (T-01).
- Response 200: `{ "badgePublicId": "0193ab10-…", "badge": "BusinessVerified", "revokedAtUtc": "2026-11-30T10:00:00Z" }`
- Errors: 409 `ALREADY_IN_STATE`; 422 (reason).
- Side effects: `RevokedAtUtc/ByUserId`; label removed from the public profile; provider notified. Revoking a label
  doesn't change `Providers.Status` (use suspend for that).
- Tables: prv.ProviderBadges, ops.AuditLogs, com.Notifications.
- Tests: OK — `SkillChecked` and `IdVerified` both revocable, label disappears; Fail — no reason → 422; already
  revoked → 409; badge of another provider → 404; 403.

---

## 6. Admin — catalog, pricing and commission

New categories/services are created **Inactive**. Activation needs a Nepali name (UX-38) and, for fixed-price
services, a min/max range (UX-39) — also DB CHECKs. Deactivation stops new bookings only; existing bookings continue
and their customers are notified (FR-TRS-007). Price and commission changes apply to new bookings only (FR-CAT-006,
FR-CAT-009).

### GET /admin/catalog/categories — Categories with counts
- Screens: AD-04 · Requirements: FR-CAT-001, FR-CAT-002
- Policy: `Staff:catalog.manage` · Resource check: none
- Idempotency: not needed · Concurrency: n/a (`etag` per item) · Audit: no
- Response 200: `{ "items": [ { "categoryPublicId": "0192f0aa-1b2c-7d3e-8f4a-5b6c7d8e9f01", "nameEn": "Plumbing", "nameNe": "प्लम्बिङ", "descriptionEn": "Taps, pipes, leaks", "descriptionNe": null, "iconFileId": "0192f0ab-…", "sortOrder": 1, "isActive": true, "servicesActive": 5, "servicesTotal": 6, "commissionPercent": 10, "etag": "AAAAAAAAB9E=" } ] }`
  `commissionPercent` only when the caller also holds `pricing.manage`. AD-04's per-category booking type is not a
  column in schema v1.1 (not covered by T-05) — still open, see §20.
- Errors: none specific. · Side effects: none. · Tables: cat.ServiceCategories, cat.Services, cat.CommissionRules.
- Tests: OK — ordered by `sortOrder`; commission hidden without `pricing.manage`; Fail — 403 without permission.

### POST /admin/catalog/categories — Create a category (Inactive)
- Screens: AD-04 · Requirements: FR-CAT-001, FR-CAT-002, FR-LOC-002
- Policy: `Staff:catalog.manage` · Resource check: none
- Idempotency: required · Concurrency: n/a · Audit: yes (`catalog.category.create`)
- Request: `{ "nameEn": "Painting", "nameNe": "रङरोगन", "descriptionEn": "Interior and exterior painting", "descriptionNe": null, "iconUploadId": "0193a6f0-…" }`
  Names 2–60, unique per language; descriptions ≤ 300 (spec; DB allows 500); icon PNG/SVG/JPEG ≤ 1 MB.
- Response 201: category as in list with `isActive: false`, `ETag`; `warnings: ["NEPALI_DESCRIPTION_MISSING"]` when
  `descriptionNe` is null (allowed).
- Errors: 409 `DUPLICATE_NAME`; 422 `VALIDATION_FAILED`; 415/413 icon.
- Side effects: temporal history row. · Tables: cat.ServiceCategories, fil.Files, ops.AuditLogs.
- Tests: OK — created inactive; Fail — duplicate name → 409; 1-char name → 422; 403.

### PUT /admin/catalog/categories/{id} — Edit a category
- Screens: AD-04 · Requirements: FR-CAT-001, FR-CAT-002, FR-CAT-010
- Policy: `Staff:catalog.manage` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`catalog.category.update`, before/after)
- Request: same fields as create (full replace).
- Response 200: updated category + new `ETag`.
- Errors: 412; 409 `DUPLICATE_NAME`; 422 `NEPALI_NAME_REQUIRED` — clearing `nameNe` on an active category.
- Side effects: temporal history. · Tables: cat.ServiceCategories, ops.AuditLogs.
- Tests: OK — saved; Fail — stale ETag → 412; remove Nepali name while active → 422; 403.

### PUT /admin/catalog/categories/order — Reorder categories
- Screens: AD-04 · Requirements: FR-CAT-001
- Policy: `Staff:catalog.manage` · Resource check: none
- Idempotency: required · Concurrency: If-Match required (list ETag) · Audit: yes (`catalog.category.reorder`)
- Request: `{ "orderedIds": ["0192f0aa-…", "0192f0ac-…", "0192f0ab-…"] }` — every category exactly once.
- Response 200: list with new `sortOrder`.
- Errors: 412; 422 `VALIDATION_FAILED` — missing/duplicate ids.
- Side effects: none beyond order. · Tables: cat.ServiceCategories, ops.AuditLogs.
- Tests: OK — public catalog shows new order; Fail — one id missing → 422; 403.

### POST /admin/catalog/categories/{id}/activate — Activate a category
- Screens: AD-04 · Requirements: FR-CAT-001, FR-CAT-010, UX-38
- Policy: `Staff:catalog.manage` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`catalog.category.activate`)
- Request: `{ "reason": { "text": "Launching painting category in Kathmandu Valley." } }`
- Response 200: `{ "categoryPublicId": "…", "isActive": true }`
- Errors: 422 `ACTIVATION_BLOCKED` (`errors.nameNe: ["NEPALI_NAME_REQUIRED"]`); 409 `ALREADY_IN_STATE`.
- Side effects: visible in public catalog. · Tables: cat.ServiceCategories, ops.AuditLogs.
- Tests: OK — activates with Nepali name; Fail — no Nepali name → 422 `ACTIVATION_BLOCKED`; already active → 409; 403.

### POST /admin/catalog/categories/{id}/deactivate — Deactivate a category
- Screens: AD-04 · Requirements: FR-CAT-007, FR-TRS-007, UX-23
- Policy: `Staff:catalog.manage` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`catalog.category.deactivate`)
- Request: `{ "reason": { "text": "Category paused while pricing is reviewed." } }`
- Response 200: `{ "isActive": false, "activeBookingsContinuing": 3, "bookingsDrillDown": { "resource": "bookings", "query": "categoryId=0192f0aa-…&active=true" } }`
- Errors: 409 `ALREADY_IN_STATE`; 422 (reason).
- Side effects: no new bookings or job requests for its services; existing bookings continue; customers with active
  bookings notified; outbox `catalog.category-deactivated`.
- Tables: cat.ServiceCategories, bkg.Bookings, com.Notifications, com.OutboxMessages, ops.AuditLogs.
- Tests: OK — new booking for its service rejected by the booking API; existing booking still progresses; customers
  notified; Fail — no reason → 422; 403.

### GET /admin/catalog/services — Services list
- Screens: AD-05 · Requirements: FR-CAT-001…003
- Policy: `Staff:catalog.manage` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?categoryId=&status=Active|Inactive&name=` (catalog text, not personal data).
- Response 200: `{ "items": [ { "servicePublicId": "0192f1b0-2c3d-7e4f-9a5b-6c7d8e9f0a12", "categoryPublicId": "0192f0aa-…", "nameEn": "Tap repair", "nameNe": "धारा मर्मत", "bookingMode": "FixedPrice", "priceBasis": "Fixed", "minPrice": 400, "maxPrice": 900, "visitFee": 300, "isActive": true, "activationBlockedBy": [], "sortOrder": 1, "etag": "AAAAAAAAB+A=" } ] }`
  `activationBlockedBy` ⊂ `NEPALI_NAME_REQUIRED, PRICE_RANGE_REQUIRED`.
- Errors: none specific. · Side effects: none. · Tables: cat.Services.
- Tests: OK — blocked reasons shown for incomplete inactive services; Fail — 403.

### GET /admin/catalog/services/{id} — Service detail
- Screens: AD-05 · Requirements: FR-CAT-002, FR-CAT-003
- Policy: `Staff:catalog.manage` · Resource check: none
- Idempotency: not needed · Concurrency: n/a (`ETag`) · Audit: no
- Response 200: all `cat.Services` fields (names/descriptions EN/NE, `whatsIncludedEn/Ne`, `bookingMode`, `priceBasis`, `unitNameEn/Ne`,
  `minHours`, read-only price range and fees, `isActive`, `sortOrder`).
- Errors: 404. · Side effects: none. · Tables: cat.Services.
- Tests: OK — returns ETag; Fail — unknown → 404; 403.

### POST /admin/catalog/services — Create a service (Inactive)
- Screens: AD-05 · Requirements: FR-CAT-001…003, FR-BKF-012
- Policy: `Staff:catalog.manage` · Resource check: none
- Idempotency: required · Concurrency: n/a · Audit: yes (`catalog.service.create`)
- Request: `{ "categoryId": "0192f0aa-…", "nameEn": "Wall painting (per room)", "nameNe": "भित्ता रङ (प्रति कोठा)", "descriptionEn": "Two coats, customer supplies paint.", "descriptionNe": null, "whatsIncludedEn": "Wall preparation, two coats, clean-up.", "whatsIncludedNe": null, "bookingMode": "FixedPrice", "priceBasis": "PerUnit", "unitNameEn": "room", "unitNameNe": "कोठा", "minHours": null }`
  `whatsIncludedEn/Ne` ≤ 1,000 each, optional (`Services.WhatsIncludedEn/Ne`, T-05).
  Names 2–80 unique within category; `PerUnit` needs unit names; `PerHour` needs `minHours` > 0 (1 decimal);
  `priceBasis` required unless `bookingMode = Quotation`. Prices/fees are set via pricing rules (`pricing.manage`).
- Response 201: service with `isActive: false`, `ETag`.
- Errors: 409 `DUPLICATE_NAME`; 422 `VALIDATION_FAILED`.
- Side effects: temporal history. · Tables: cat.Services, ops.AuditLogs.
- Tests: OK — PerUnit with unit names; Fail — PerHour without minHours → 422; 403.

### PUT /admin/catalog/services/{id} — Edit a service
- Screens: AD-05 · Requirements: FR-CAT-001…003, FR-CAT-007
- Policy: `Staff:catalog.manage` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`catalog.service.update`)
- Request: as create (price fields not accepted here → 400 unknown property).
- Response 200: service + new `ETag`.
- Errors: 412; 409 `DUPLICATE_NAME`; 422 (incl. `NEPALI_NAME_REQUIRED` when clearing it on an active service).
- Side effects: existing bookings keep their snapshot. · Tables: cat.Services, ops.AuditLogs.
- Tests: OK — edit doesn't change existing bookings; Fail — stale ETag → 412; `minPrice` sent → 400; 403.

### PUT /admin/catalog/services/order — Reorder services in a category
- Screens: AD-05 · Requirements: FR-CAT-001
- Policy: `Staff:catalog.manage` · Resource check: none
- Idempotency: required · Concurrency: If-Match required (list ETag) · Audit: yes (`catalog.service.reorder`)
- Request: `{ "categoryId": "0192f0aa-…", "orderedIds": ["0192f1b0-…", "0192f1b1-…"] }`
- Response 200: services with new order. · Errors: 412; 422 — ids not exactly the category's services.
- Side effects: none. · Tables: cat.Services, ops.AuditLogs.
- Tests: OK — order saved; Fail — id from another category → 422; 403.

### POST /admin/catalog/services/{id}/activate — Activate a service
- Screens: AD-05 · Requirements: FR-CAT-010, UX-38, UX-39
- Policy: `Staff:catalog.manage` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`catalog.service.activate`)
- Request: `{ "reason": { "text": "Service ready: Nepali text and price range checked." } }`
- Response 200: `{ "isActive": true }`
- Errors: 422 `ACTIVATION_BLOCKED` (`errors`: `NEPALI_NAME_REQUIRED`, `PRICE_RANGE_REQUIRED`); 409 `ALREADY_IN_STATE`;
  409 `CATEGORY_INACTIVE` — parent category inactive (FR-CAT-011, Q-37).
- Side effects: bookable in public catalog. · Tables: cat.Services, ops.AuditLogs.
- Tests: OK — complete fixed-price service activates; Quotation service needs no range; Fail — fixed-price without
  min/max → 422 `PRICE_RANGE_REQUIRED`; missing Nepali name → 422; **category inactive → 409 `CATEGORY_INACTIVE`**;
  403.

### POST /admin/catalog/services/{id}/deactivate — Deactivate a service
- Screens: AD-05 · Requirements: FR-CAT-007, FR-TRS-007
- Policy: `Staff:catalog.manage` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`catalog.service.deactivate`)
- Request: `{ "reason": { "text": "Service retired; replaced by per-room painting." } }`
- Response 200: `{ "isActive": false, "activeBookingsContinuing": 2, "bookingsDrillDown": { "resource": "bookings", "query": "serviceId=0192f1b0-…&active=true" } }`
- Errors: 409 `ALREADY_IN_STATE`; 422.
- Side effects: as category deactivation, for one service. · Tables: cat.Services, bkg.Bookings, com.Notifications,
  ops.AuditLogs.
- Tests: OK — stays on past bookings, not bookable; customers with active bookings notified; Fail — no reason → 422; 403.

### GET /admin/pricing-rules — Price ranges and fees per service
- Screens: AD-06 · Requirements: FR-CAT-004, FR-CAT-005, FR-CAT-009, OD-04b
- Policy: `Staff:pricing.manage` · Resource check: none
- Idempotency: not needed · Concurrency: n/a (`etag` per row) · Audit: no
- Request: `?categoryId=`
- Response 200: `{ "items": [ { "servicePublicId": "0192f1b0-…", "service": "Tap repair", "category": "Plumbing", "priceBasis": "Fixed", "minPrice": 400, "maxPrice": 900, "visitFee": 300, "inspectionFee": null, "feeDisclosureEn": "A visit fee applies if you cancel after the worker starts travelling.", "feeDisclosureNe": "…", "providersWithRates": 23, "inactiveRates": 1, "lastChanged": { "by": "Anita Admin", "atUtc": "2026-11-20T04:00:00Z" }, "etag": "AAAAAAAAB+A=" } ], "feeAmountsNote": "Depends on OD-04b" }`
- Errors: none specific. · Side effects: none. · Tables: cat.Services (+ temporal history), prv.ProviderServices.
- Tests: OK — counts equal ProviderServices rows by `RateStatus`; Fail — caller with only `catalog.manage` → 403.

### POST /admin/pricing-rules/{serviceId}/preview — Affected-provider preview before a range change
- Screens: AD-06 · Requirements: FR-CAT-009, UX-14
- Policy: `Staff:pricing.manage` · Resource check: none
- Idempotency: not needed (no change) · Concurrency: n/a · Audit: no
- Request: `{ "minPrice": 500, "maxPrice": 900 }`
- Response 200: `{ "affectedProviderCount": 2, "affectedProviders": [ { "providerPublicId": "0193a0c1-…", "displayName": "Hari T.", "rate": 450 }, { "providerPublicId": "0193a0c2-…", "displayName": "Valley Plumbers", "rate": 480 } ], "existingBookingsKeepPrice": true }`
  Display names only.
- Errors: 422 — min > max, max ≤ 0, > 2 decimals.
- Side effects: none. · Tables: prv.ProviderServices, prv.Providers.
- Tests: OK — count = providers whose active rate is outside the new range; Fail — min > max → 422; 403.

### PUT /admin/pricing-rules/{serviceId} — Change a service's range, visit fee or inspection fee
- Screens: AD-06 · Requirements: FR-CAT-004, FR-CAT-005, FR-CAT-009, D-011, UX-14, OD-04b
- Policy: `Staff:pricing.manage` · Resource check: none
- Idempotency: required · Concurrency: If-Match required (service ETag) · Audit: yes (`pricing.update`, old → new)
- Request: `{ "minPrice": 500, "maxPrice": 900, "visitFee": 300, "inspectionFee": null, "feeDisclosureEn": "…", "feeDisclosureNe": "…", "expectedAffectedProviderCount": 2, "reason": { "text": "Market rate review for tap repair, Nov 2026." } }`
  Amounts ≥ 0, 2 decimals; min ≤ max; max > 0. Fee amounts are placeholders until OD-04b (no refund/credit options).
- Response 200: `{ "servicePublicId": "…", "minPrice": 500, "maxPrice": 900, "ratesMadeInactive": 2, "etag": "…" }`
- Errors: 409 `PREVIEW_OUTDATED` — affected count changed since preview (body has the new count); 412; 422.
- Side effects: temporal history = new rule version; out-of-range `ProviderServices.RateStatus=OutOfRange` (not
  bookable for this service until updated); those providers notified; existing bookings keep their snapshot.
- Tables: cat.Services, prv.ProviderServices, com.Notifications, com.OutboxMessages, ops.AuditLogs.
- Tests: OK — two out-of-range rates become OutOfRange and those providers drop out of search for this service only;
  existing bookings unchanged; Fail — count changed between preview and save → 409 `PREVIEW_OUTDATED`; min > max →
  422; stale ETag → 412; 403.

### GET /admin/commission-rules — Current commission per category
- Screens: AD-06 · Requirements: FR-CAT-006, D-014
- Policy: `Staff:pricing.manage` · Resource check: none
- Idempotency: not needed · Concurrency: n/a (`etag` per category = current rule) · Audit: no
- Response 200: `{ "items": [ { "categoryPublicId": "0192f0aa-…", "category": "Plumbing", "commissionPercent": 10, "effectiveFromUtc": "2026-11-01T00:00:00Z", "changedBy": "Anita Admin", "etag": "\"rule-17\"" } ] }` — every category, `null` % if none yet.
- Errors: none. · Side effects: none. · Tables: cat.CommissionRules, cat.ServiceCategories.
- Tests: OK — one current rule per category; Fail — 403.

### POST /admin/commission-rules — New commission rule for a category (new row)
- Screens: AD-06 · Requirements: FR-CAT-006, FR-PAY-008, D-014
- Policy: `Staff:pricing.manage` · Resource check: none
- Idempotency: required · Concurrency: If-Match required (ETag of current rule; `If-None-Match: *` for the first) ·
  Audit: yes (`commission.change`)
- Request: `{ "categoryId": "0192f0aa-…", "commissionPercent": 12.5, "reason": { "text": "Owner-approved change for new bookings from December." } }`
  0–100, 2 decimals. Applies to bookings created from now.
- Response 201: `{ "categoryPublicId": "…", "commissionPercent": 12.5, "effectiveFromUtc": "2026-11-30T10:05:00Z", "previousPercent": 10 }`
- Errors: 412 — another change happened; 422.
- Side effects: one transaction: current rule `EffectiveToUtc = now`, new row inserted (append-only); existing bookings
  keep their `CommissionPercent` snapshot.
- Tables: cat.CommissionRules, ops.AuditLogs.
- Tests: OK — new booking uses 12.5 %, existing booking still 10 %; history has both rows; Fail — 101 → 422; stale
  ETag → 412; 403.

### GET /admin/commission-rules/{categoryId}/history — All commission versions
- Screens: AD-06 · Requirements: FR-CAT-006
- Policy: `Staff:pricing.manage` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Response 200: `{ "items": [ { "commissionPercent": 12.5, "effectiveFromUtc": "2026-11-30T10:05:00Z", "effectiveToUtc": null, "createdBy": "Anita Admin" }, { "commissionPercent": 10, "effectiveFromUtc": "2026-11-01T00:00:00Z", "effectiveToUtc": "2026-11-30T10:05:00Z", "createdBy": "Anita Admin" } ] }`
- Errors: 404. · Side effects: none. · Tables: cat.CommissionRules.
- Tests: OK — periods don't overlap; Fail — unknown category → 404; 403.

---

## 7. Admin — users, providers and companies

Search text with names/phones goes in a POST body (§6). Restriction levels follow FR-AUTH-012 / UX-24; history is
kept in `trs.AccountRestrictions`, current value in `Users.Status`. Admins can't act on their own account. Penalties
use resolved outcomes only, never complaint counts (FR-TRS-003). Company details are returned by the provider detail
(`Type = Company`).

### POST /admin/users/search — Search users
- Screens: AD-07, AD-12 (flag target) · Requirements: FR-ADM-003, §6, §15
- Policy: `Staff:users.view` · Resource check: none
- Idempotency: not needed (read) · Concurrency: n/a · Audit: no
- Request: `{ "q": "98XXXXX123", "filters": { "role": ["Customer"], "status": ["Restricted"], "kycStatus": null, "hasOpenFraudFlag": true, "joinedFrom": "2026-11-24", "joinedTo": "2026-11-30" }, "page": 1, "pageSize": 20, "sort": "createdAtUtc:desc" }`
  `q` (optional, ≥ 2 chars): name, phone (normalised), user publicId.
- Response 200: `{ "items": [ { "userPublicId": "0193a7d1-4e5f-7a6b-8c9d-0e1f2a3b4c5d", "name": "Sita Sharma", "roles": ["Customer"], "phoneMasked": "98XX-XXX-123", "status": "Restricted", "kycStatus": null, "joinedAtUtc": "2026-11-25T03:12:00Z", "lastActiveAtUtc": "2026-11-30T07:40:00Z" } ], "page": 1, "pageSize": 20, "totalCount": 1 }`
- Errors: 422 `VALIDATION_FAILED`, `DATE_RANGE_INVALID`.
- Side effects: none; `q` never logged. · Tables: idn.Users, idn.UserRoles, prv.ProviderApplications, trs.FraudFlags.
- Tests: OK — phone in any format finds the user; `joinedFrom/To` total equals AD-01 new users; staff accounts excluded;
  Fail — 1-char q → 422; 403.

### GET /admin/users/{id} — User detail (overview, roles, restrictions)
- Screens: AD-07 · Requirements: FR-ADM-003, FR-AUTH-012, FR-TRS-002
- Policy: `Staff:users.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a (`ETag`) · Audit: yes (`user.view`)
- Request: `?include=bookings,cases,payments,flags` (lazy tabs; `payments` needs `payments.view`, `flags` needs
  `fraud.manage`, else omitted).
- Response 200: `{ "userPublicId": "…4c5d", "name": "Sita Sharma", "roles": ["Customer"], "status": "Restricted", "preferredLanguage": "ne", "phoneMasked": "98XX-XXX-123", "joinedAtUtc": "2026-11-25T03:12:00Z", "restriction": { "level": "Restricted", "reasonCode": "cash-mismatch-pattern", "by": "Anita Admin", "sinceUtc": "2026-11-29T06:00:00Z", "endsAtUtc": null, "blocks": ["createBooking"] }, "provider": null, "bookingsSummary": { "asCustomer": 6, "active": 1 }, "cases": [ { "caseNumber": "CS-1042", "type": "Complaint", "status": "Resolved" } ], "payments": { "unpaidCancellationFees": 0 }, "restrictionHistory": [ … ], "allowedActions": ["reactivate", "addFraudFlag", "revealPhone"] }`
- Errors: 404.
- Side effects: audit (personal data viewed). · Tables: idn.Users, idn.UserRoles, trs.AccountRestrictions, trs.Cases,
  bkg.Bookings, pay.Payments, trs.FraudFlags.
- Tests: OK — Payments tab omitted without `payments.view`; Fail — unknown → 404; 403.

### POST /admin/users/{id}/reveal-phone — Show a user's full phone number once
- Screens: AD-07 · Requirements: NFR-PRV-001, NFR-SEC-004
- Policy: `Staff:users.view` · Resource check: none
- Idempotency: not needed (read) · Concurrency: n/a · Audit: yes (`user.reveal-phone`)
- Request: `{ "reason": { "text": "Calling customer about failed refund transfer CS-1042." } }`
- Response 200: `{ "phoneNumber": "+9779812345123" }` (`Cache-Control: no-store`).
- Errors: 422 — reason missing; 404.
- Side effects: audit row (number not stored in the audit). · Tables: idn.Users, ops.AuditLogs.
- Tests: OK — full number returned, audit row without the number; Fail — no reason → 422; 403.

### POST /admin/users/{id}/restrict — Restrict an account
- Screens: AD-07, AD-12 · Requirements: FR-AUTH-012, FR-TRS-002, UX-24
- Policy: `Staff:users.restrict` · Resource check: not the caller's own account
- Idempotency: required · Concurrency: If-Match required (user ETag) · Audit: yes (`user.restrict`)
- Request: `{ "reason": { "code": "cash-mismatch-pattern", "text": "Three unresolved cash mismatches in November." }, "tellUser": true, "endsAtUtc": null }`
  Reason list `restriction`. `tellUser` default true ("where safe", FR-TRS-002).
- Response 200: `{ "userPublicId": "…", "status": "Restricted", "restrictionId": "…" }`
- Errors: 409 `INVALID_STATE_TRANSITION` — Suspended/Deactivated/already Restricted; 422 `SELF_ACTION_NOT_ALLOWED`;
  422 (reason).
- Side effects: `AccountRestrictions` row; `Users.Status=Restricted` (status cache ≤ 60 s, §2); notification with the
  reason if `tellUser`; outbox `user.restricted`. Active bookings continue.
- Tables: idn.Users, trs.AccountRestrictions, com.Notifications, ops.AuditLogs.
- Tests: OK — restricted user gets 403 `ACCOUNT_RESTRICTED` on create booking but can still pay and chat; Fail — own
  account → 422; no reason → 422; 403 without `users.restrict`.

### POST /admin/users/{id}/suspend — Suspend an account (optionally safety-cancel its bookings)
- Screens: AD-07, AD-12 · Requirements: FR-AUTH-012, FR-TRS-002, FR-TRS-007, UX-23, UX-24
- Policy: `Staff:users.restrict` (+ `Staff:bookings.cancel` when `cancelActiveBookings` is true) · Resource check: not own
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`user.suspend` + one `booking.cancel` per booking)
- Request: `{ "reason": { "code": "safety-concern", "text": "Customer reported threatening behaviour during job WM-10230." }, "tellUser": false, "cancelActiveBookings": true }`
  Reason code `safety-concern` → `cancelActiveBookings` must be true (UX-23).
- Response 200: `{ "status": "Suspended", "cancelledBookings": [ { "bookingNumber": "WM-10241", "status": "Cancelled" } ], "continuingBookings": 0 }`
- Errors: 403 `FORBIDDEN` — cancelling bookings without `bookings.cancel`; 422 `SAFETY_CANCEL_REQUIRED`;
  422 `SELF_ACTION_NOT_ALLOWED`; 409 `INVALID_STATE_TRANSITION`.
- Side effects: `Users.Status=Suspended`, sessions revoked; provider not bookable; each listed booking cancelled in the
  same transaction (no visit fee, admin-cancel reason "provider suspended for safety"), status history, other
  parties notified; non-safety: bookings continue and customers notified (FR-TRS-007).
- Tables: idn.Users, idn.UserSessions, trs.AccountRestrictions, bkg.Bookings, bkg.BookingStatusHistory,
  bkg.BookingAssignments, com.Notifications, com.OutboxMessages, ops.AuditLogs.
- Tests: OK — safety suspension cancels all active bookings with no fee and notifies customers; non-safety leaves them
  active; suspended user can only see notice, pay and contact support; Fail — safety without `bookings.cancel` → 403;
  safety with `cancelActiveBookings=false` → 422; own account → 422.

### POST /admin/users/{id}/reactivate — Lift a restriction or suspension
- Screens: AD-07 · Requirements: FR-ADM-003, FR-TRS-002
- Policy: `Staff:users.restrict` · Resource check: not own
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`user.reactivate`)
- Request: `{ "reason": { "text": "Mismatches resolved in the customer's favour after review." } }`
- Response 200: `{ "status": "Active" }`
- Errors: 409 `INVALID_STATE_TRANSITION` — not Restricted/Suspended; 422.
- Side effects: `AccountRestrictions.LiftedAtUtc/ByUserId`; `Users.Status=Active`; user notified.
- Tables: idn.Users, trs.AccountRestrictions, com.Notifications, ops.AuditLogs.
- Tests: OK — user can book again; Fail — already Active → 409; no reason → 422; 403.

### POST /admin/providers/search — Search providers (individuals and companies)
- Screens: AD-07 · Requirements: FR-ADM-003, §15
- Policy: `Staff:users.view` · Resource check: none
- Idempotency: not needed (read) · Concurrency: n/a · Audit: no
- Request: `{ "q": "Valley Plumbers", "filters": { "type": ["Company"], "status": ["Approved"], "categoryId": null, "wardId": null }, "page": 1, "pageSize": 20 }`
  `q`: display/legal/trade name, registration no., PAN/VAT no., owner phone.
- Response 200: `{ "items": [ { "providerPublicId": "0193a0c2-5d6e-7f8a-9b0c-1d2e3f4a5b6c", "type": "Company", "displayName": "Valley Plumbers", "status": "Approved", "ratingAverage": 4.6, "ratingCount": 21, "completedJobCount": 58, "badges": ["PhoneVerified", "BusinessVerified"], "memberCount": 4 } ], "page": 1, "pageSize": 20, "totalCount": 1 }`
- Errors: 422. · Side effects: none. · Tables: prv.Providers, prv.CompanyProfiles, prv.ProviderBadges.
- Tests: OK — finds a company by registration no.; Fail — 1-char q → 422; 403.

### GET /admin/providers/{id} — Provider or company detail
- Screens: AD-07 · Requirements: FR-ADM-003, FR-COM-008, FR-COM-009, FR-WRK-007
- Policy: `Staff:users.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a (`ETag`) · Audit: yes (`provider.view`)
- Response 200: `{ "providerPublicId": "…5b6c", "type": "Company", "displayName": "Valley Plumbers", "status": "Approved", "owner": { "userPublicId": "…", "name": "Bikash Shrestha" }, "company": { "legalName": "Valley Plumbers Pvt. Ltd.", "tradeName": "Valley Plumbers", "registrationNo": "123456/079/080", "panVatNo": "609876543", "contactPhoneMasked": "98XX-XXX-777", "members": [ { "name": "Ram Karki", "memberRole": "Member", "status": "Active", "kycStatus": "Approved", "isOnDuty": true } ] }, "badges": [ { "badgePublicId": "0193ab11-…", "badge": "BusinessVerified" } ], "services": [ { "service": "Tap repair", "rate": 600, "rateStatus": "Active" } ], "earnings": { "onlineUnpaid": 3870, "cashCommissionOwed": 250, "refundRecoveryPending": 0 }, "payoutAccount": { "payoutAccountPublicId": "0193a2c4-…", "accountNumberMasked": "•••• 4821", "status": "Active", "holderNameMismatch": false, "pendingReview": null }, "allowedActions": ["suspendProvider"] }`
  `earnings`/`payoutAccount` only with `payments.view`. No KYC documents here.
- Errors: 404. · Side effects: audit. · Tables: prv.Providers, prv.CompanyProfiles, prv.CompanyMembers,
  prv.ProviderBadges, prv.ProviderServices, prv.PayoutAccounts, pay.LedgerEntries.
- Tests: OK — company returns members and company block; money block hidden without `payments.view`; Fail — 404; 403.

### POST /admin/providers/{id}/suspend — Suspend a provider (individual or company) from taking jobs
- Screens: AD-07 (provider/company detail) · Requirements: FR-ADM-003, FR-ADM-014, FR-TRS-007, FR-TRS-008, UX-23, Q-38
- Policy: `Staff:users.restrict` (+ `Staff:bookings.cancel` with `cancelActiveBookings`) · Resource check: none
- Idempotency: required · Concurrency: If-Match required (provider ETag) · Audit: yes (`provider.suspend`)
- Request: `{ "reason": { "code": "policy-breach", "text": "Company registration expired; renewal not provided." }, "cancelActiveBookings": false }`
- Response 200: `{ "status": "Suspended", "cancelledBookings": [], "continuingBookings": 3 }`
- Errors: as user suspend (`SAFETY_CANCEL_REQUIRED`, 403 without `bookings.cancel`, 409).
- Side effects: `Providers.Status=Suspended` → not in search, can't accept new jobs; member/owner accounts unchanged;
  existing bookings continue and the provider can still act on them unless an admin cancels them (FR-TRS-008);
  customers notified.
- Tables: prv.Providers, bkg.Bookings, com.Notifications, ops.AuditLogs.
- Tests: OK — company disappears from search, members keep logging in; Fail — safety without cancel → 422; 403.

### POST /admin/providers/{id}/reactivate — Lift a provider suspension
- Screens: AD-07 · Requirements: FR-ADM-003, FR-ADM-014, Q-38
- Policy: `Staff:users.restrict` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`provider.reactivate`)
- Request: `{ "reason": { "text": "Renewed registration certificate checked." } }`
- Response 200: `{ "status": "Approved" }`
- Errors: 409 `INVALID_STATE_TRANSITION` — not Suspended; 422.
- Side effects: bookable again (if rates/areas valid); owner notified. · Tables: prv.Providers, ops.AuditLogs.
- Tests: OK — back in search; Fail — not suspended → 409; 403.

---

## 8. Admin — bookings

Admins see bookings but never chat here (FR-ADM-011). Cancel and manual completion are booking actions (§9): the
response returns `{ publicId, bookingNumber, status, allowedActions[] }` plus the action's extra fields.

### GET /admin/bookings — Booking list (non-personal filters)
- Screens: AD-08, AD-01 drill-downs · Requirements: FR-ADM-004, FR-COM-012, D-015
- Policy: `Staff:bookings.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?status=WorkSubmitted&type=FixedPrice|Quotation|Inspection|Rework&categoryId=&serviceId=&wardId=&municipalityId=&providerType=&paymentMethod=&createdFrom=&createdTo=&scheduledFrom=&scheduledTo=&completedFrom=&completedTo=&cancelledFrom=&cancelledTo=&awaitingConfirmationHours=48&unassignedWithinHours=2&hasOpenCase=true&unpaidCancellationFee=true&active=true&page=1&pageSize=20&sort=slotStartUtc:asc`
  Sort: `createdAtUtc`, `slotStartUtc`, `completedAtUtc`.
- Response 200: `{ "items": [ { "bookingPublicId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a1b20", "bookingNumber": "WM-10234", "service": "Kitchen tap replacement", "customerName": "Sita S.", "providerName": "Hari T.", "memberName": null, "slotStartUtc": "2026-11-30T05:00:00Z", "status": "WorkSubmitted", "total": 2500, "paymentMethod": "Cash", "paymentStatus": "Pending", "hasOpenCase": true } ], "page": 1, "pageSize": 20, "totalCount": 6 }`
- Errors: 422 `VALIDATION_FAILED`, `DATE_RANGE_INVALID`.
- Side effects: none. · Tables: bkg.Bookings, bkg.BookingAssignments, pay.Payments, trs.Cases.
- Tests: OK — `awaitingConfirmationHours=48` returns only WorkSubmitted ≥ 48 h; totals equal AD-01 figures for the
  same filters; Fail — unknown status → 422; 403.

### POST /admin/bookings/search — Free-text booking search
- Screens: AD-08 · Requirements: FR-ADM-004, §15
- Policy: `Staff:bookings.view` · Resource check: none
- Idempotency: not needed (read) · Concurrency: n/a · Audit: no
- Request: `{ "q": "WM-10234", "filters": { "status": ["WorkSubmitted"] }, "page": 1, "pageSize": 20 }` — booking ref,
  customer/provider name, phone.
- Response 200: same shape as GET list. · Errors: 422.
- Side effects: none. · Tables: as GET + idn.Users.
- Tests: OK — finds by customer phone; Fail — 1-char q → 422; 403.

### GET /admin/bookings/{id} — Booking detail (timeline, quotes, price, payments, cancellation, related)
- Screens: AD-08 · Requirements: FR-ADM-004, FR-BKS-002, FR-QUO-013, FR-CAN-002, FR-DSP-009, FR-COM-017
- Policy: `Staff:bookings.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: yes (`booking.view`)
- Response 200 (abridged):
```json
{
  "bookingPublicId": "0193a5c2-7f1e-7b3a-9c41-2d8e5f6a1b20", "bookingNumber": "WM-10234", "bookingType": "FixedPrice",
  "status": "WorkSubmitted", "createdAtUtc": "2026-11-29T04:00:00Z", "slotStartUtc": "2026-11-30T05:00:00Z",
  "parties": { "customer": { "userPublicId": "…", "name": "Sita Sharma", "phoneMasked": "98XX-XXX-123", "area": "Lalitpur-3", "addressText": "Kupondole, near Hotel Himalaya" },
    "provider": { "providerPublicId": "…", "displayName": "Hari T.", "type": "Individual" }, "assignments": [] },
  "timeline": [ { "from": "Accepted", "to": "WorkerEnRoute", "action": "start-travel", "actorRole": "IndividualWorker", "atUtc": "2026-11-30T04:40:00Z" } ],
  "quotes": [], "inspectionOffer": null,
  "price": { "priceBasis": "Fixed", "quantity": null, "unitPrice": 2000, "extraWork": 500, "visitFee": 300, "estimatedTotal": 2000, "finalAmount": null, "commissionPercent": 10, "commissionRuleVersion": "2026-11-01" },
  "payments": [ { "paymentPublicId": "…", "purpose": "BookingPayment", "method": "Cash", "status": "Pending", "amount": 2500, "cashRecordedAmount": 2500, "customerConfirmedAmount": null } ],
  "cancellation": null,
  "disputeWindowEndsUtc": null,
  "related": { "cases": [ { "casePublicId": "…", "caseNumber": "CS-1050", "type": "CompletionFollowUp", "status": "Open" } ], "parentBooking": null, "followUpBooking": null, "reviews": [], "fraudFlags": [] },
  "photos": [ { "fileId": "…", "kind": "WorkEvidence" } ],
  "chatNote": "Chat is available inside a dispute or complaint case.",
  "allowedActions": ["completeManual"]
}
```
  Full address only from `Accepted` onward; `payments` only with `payments.view`; no chat.
- Errors: 404. · Side effects: audit.
- Tables: bkg.Bookings, bkg.BookingStatusHistory, bkg.BookingAssignments, bkg.Quotes, bkg.QuoteVersions,
  bkg.InspectionOffers, bkg.BookingFiles, pay.Payments, pay.Refunds, trs.Cases, trs.Reviews, trs.FraudFlags.
- Tests: OK — `allowedActions` matches state (cancel hidden at InProgress/WorkSubmitted); payments omitted without
  `payments.view`; address hidden before Accepted; Fail — 404; 403.

### POST /admin/bookings/{id}/cancel — Admin cancels a booking (customer-caused flag)
- Screens: AD-08 · Requirements: FR-CAN-002, FR-CAN-006, FR-CAN-007, FR-CAN-008, UX-13, §6.3
- Policy: `Staff:bookings.cancel` · Resource check: none
- Idempotency: required · Concurrency: state check (409) · Audit: yes (`booking.cancel`)
- Request: `{ "reason": { "code": "customer-not-reachable", "text": "Customer unreachable for 2 hours after worker arrived." }, "customerCaused": true }`
  Reason list `admin-cancel`. `customerCaused` required once travel started (`EnRouteAtUtc` set), ignored before.
  Allowed from Requested, Assigned, Accepted, WorkerEnRoute, Arrived, Inspection, QuotationPending, QuotationApproved.
- Response 200: `{ "publicId": "…", "bookingNumber": "WM-10234", "status": "Cancelled", "cancellationFee": 300, "feePayable": true, "allowedActions": [] }`
- Errors: 409 `INVALID_STATE_TRANSITION` — InProgress/WorkSubmitted ("Use a dispute"), Disputed, Completed,
  Cancelled; 422 `VALIDATION_FAILED` — `customerCaused` missing after travel.
- Side effects: cancellation fields (`CancelledByRole=Admin`, `CancelCustomerCaused`, `CancelPolicyCode`); fee only
  when customer-caused after travel → `CancellationFee` payment item Pending (the visit fee; for an inspection
  booking the inspection fee, FR-CAN-010) + ledger L-1v, no commission (§2, FR-PAY-018); unpaid fee blocks the
  customer's new bookings (FR-CAN-007); status history; assignment ended; chat read-only, phones hidden (UX-35); both
  parties notified; SignalR `booking.status-changed`.
- Tables: bkg.Bookings, bkg.BookingStatusHistory, bkg.BookingAssignments, pay.Payments, pay.LedgerEntries,
  com.Conversations, com.Notifications, com.OutboxMessages, ops.AuditLogs.
- Tests: OK — after travel + customerCaused → fee payable and booking creation blocked for customer; not customer
  caused → no fee, no ledger; before travel → no fee; Fail — InProgress → 409; missing flag after travel → 422; no
  reason → 422; 403.

### POST /admin/bookings/{id}/complete-manual — Admin completes a booking without customer confirmation
- Screens: AD-08, AD-10 (link) · Requirements: D-015, FR-DSP-011, FR-BKF-011, UX-31
- Policy: `Staff:bookings.complete-manual` · Resource check: none
- Idempotency: required · Concurrency: state check · Audit: yes (`booking.complete-manual`)
- Request: `{ "followUpCaseId": "0193a8e0-…", "reason": { "text": "Customer confirmed by phone to support that the work is done (see CS-1050 notes)." } }`
- Response 200: `{ "publicId": "…", "bookingNumber": "WM-10234", "status": "Completed", "completionMethod": "AdminManual", "amountDue": 2500, "allowedActions": [] }`
- Errors: 409 `MANUAL_COMPLETE_NOT_ALLOWED` — not WorkSubmitted, < follow-up hours (48 h, setting
  `completion.followup-hours`), or Disputed; 422 `FOLLOW_UP_CASE_REQUIRED` — case missing or not this booking's
  `CompletionFollowUp` case.
- Side effects: `Status=Completed`, `CompletedAtUtc`, `CompletionMethod=AdminManual`, `FinalAmount`; commission row;
  ledger L-1; payment item Pending (customer then pays per FR-BKF-011); dispute window starts; review request;
  notifications; status history.
- Tables: bkg.Bookings, bkg.BookingStatusHistory, pay.Payments, pay.Commissions, pay.LedgerEntries, trs.Cases,
  com.Notifications, ops.AuditLogs.
- Tests: OK — 49 h after WorkSubmitted with follow-up case → Completed + one balanced L-1; Fail — 47 h → 409; open
  dispute → 409; no follow-up case → 422; 403 without `bookings.complete-manual`.

**As built (step 10.2, D-116):** search text is optional for users and providers (at least 2 characters when
given) and required for bookings. User detail also returns `lastActiveAtUtc`, the restriction id and a `provider`
list (owned provider and company memberships); `payments` is `{ unpaidCancellationFees, unpaidCancellationFeeCount }`.
Safety suspension cancels only bookings not yet started; the rest are counted in `continuingBookings`. Provider
detail `earnings` also has `heldForDispute`. Booking detail returns `followUpBookings` (list) and no
`inspectionOffer` block (quotes are listed with their versions). Manual completion waits 48 h (a constant until step
10.5). A suspended provider still does the job steps of existing bookings.

---

## 9. Admin — cases, disputes and refunds

One case resource for all types (§15): `Complaint`, `Dispute`, `ContactSupport`, `CompletionFollowUp`, `NoShow`.
Users raise cases with `POST /cases` (bookings file); the system creates `CompletionFollowUp` cases 48 h after
`WorkSubmitted` (UX-31). Status flow (FR-DSP-005): `Open → UnderReview → AwaitingInformation → Resolved | Rejected`.
Open dispute → `Bookings.HasOpenDispute = 1` pauses payout, settlement and refund actions (FR-DSP-003). Support only
recommends; admins resolve (FR-DSP-006). `NoShow` cases are resolved like disputes (FR-DSP-015, Q-35) and appear
in every admin and support filter. Staff raising a case on a user's behalf (F-01) is **not in the MVP** (D-035) — no
endpoint. Money outcomes (FR-DSP-012, FR-PAY-017): before any money is paid → `PriceReduction`; after payment →
`PartialRefund`/`FullRefund`; each money outcome names a `faultParty` (`Provider` | `Platform`). A dispute that ends
without a refund leaves the booking `Completed`, completion method `AdminManual` (FR-DSP-013, Q-27). Money counts as
paid when the item is `Paid`/`CashMismatch` or the provider has recorded cash for it.

### GET /admin/cases — Case queue
- Screens: AD-09, AD-01 · Requirements: FR-DSP-005, FR-DSP-008, FR-DSP-010, FR-DSP-011, FR-DSP-015, D-023
- Policy: `Staff:disputes.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?tab=unassigned|open|escalated|resolved|rejected|all&type=Complaint,Dispute,ContactSupport,CompletionFollowUp,NoShow&status=&categoryCode=&raisedBy=Customer|Provider|System&assignee={userPublicId}|none&slaAtRisk=true&from=&to=&page=1&pageSize=20&sort=resolutionDueAtUtc:asc`
- Response 200: `{ "items": [ { "casePublicId": "0193a8e1-2a3b-7c4d-8e5f-6a7b8c9d0e1f", "caseNumber": "CS-1042", "type": "Dispute", "bookingNumber": "WM-10198", "raisedBy": { "role": "Customer", "firstName": "Sita" }, "parties": ["Sita S.", "Hari T."], "status": "UnderReview", "assignedAgent": { "userPublicId": "…", "name": "Mina Support" }, "recommendation": "PartialRefund", "escalated": false, "firstResponseDueAtUtc": "2026-11-29T08:00:00Z", "firstRespondedAtUtc": "2026-11-29T06:20:00Z", "resolutionDueAtUtc": "2026-12-02T12:15:00Z", "overdue": false, "paymentsPaused": true } ], "page": 1, "pageSize": 20, "totalCount": 5 }`
  SLA due times computed by the server from support hours 9:00–18:00 daily (D-023). `tab=escalated` /
  `escalated: true` = `Cases.EscalatedAtUtc` set by support (T-05).
- Errors: 422. · Side effects: none. · Tables: trs.Cases, trs.CaseRecommendations, bkg.Bookings, idn.Users.
- Tests: OK — `tab=unassigned` total equals AD-01 card; SLA excludes out-of-hours time; Fail — 403 without
  `disputes.view`; support agent token → 403.

### POST /admin/cases/search — Free-text case search
- Screens: AD-09 · Requirements: §15
- Policy: `Staff:disputes.view` · Resource check: none
- Idempotency: not needed (read) · Concurrency: n/a · Audit: no
- Request: `{ "q": "CS-1042", "filters": { "type": ["Dispute"] }, "page": 1, "pageSize": 20 }` — case ref, booking ref, name.
- Response 200: as GET list. · Errors: 422. · Side effects: none. · Tables: as GET.
- Tests: OK — finds by booking ref and party name; Fail — 1-char q → 422; 403.

### GET /admin/cases/{id} — Case detail (summary, notes and activity, recommendation)
- Screens: AD-10, AD-11 · Requirements: FR-DSP-003…009, D-023
- Policy: `Staff:disputes.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a (`ETag`) · Audit: yes (`case.view`)
- Response 200: `{ "casePublicId": "…0e1f", "caseNumber": "CS-1042", "type": "Dispute", "status": "UnderReview", "category": "Work quality", "description": "Tap still leaks after repair.", "bookingNumber": "WM-10198", "bookingPublicId": "…", "raisedBy": { "role": "Customer", "name": "Sita Sharma", "atUtc": "2026-11-28T11:00:00Z" }, "assignedAgent": { "name": "Mina Support" }, "sla": { "firstResponseDueAtUtc": "…", "resolutionDueAtUtc": "…", "overdue": false }, "paymentsPaused": true, "evidenceFileIds": ["…"], "activity": [ { "kind": "InternalNote", "author": "Mina Support", "body": "Customer sent video of leak.", "atUtc": "…" }, { "kind": "InfoRequest", "to": "Provider", "body": "Please share photos of the fitting you installed.", "atUtc": "…" } ], "recommendations": [ { "agent": "Mina Support", "outcomes": [ { "outcome": "PartialRefund", "amount": 800, "faultParty": "Provider" } ], "note": "Leak confirmed by photos; provider offered no rework.", "atUtc": "…" } ], "escalatedAtUtc": null, "infoRequestDueAtUtc": null, "payment": { "moneyPaid": true, "amountPaid": 1800, "method": "Online", "refundable": 1800, "allowedMoneyOutcomes": ["PartialRefund", "FullRefund"] }, "allowedActions": ["requestInfo", "reject", "resolve", "assign"] }`
- Errors: 404. · Side effects: audit.
- Tables: trs.Cases, trs.CaseMessages, trs.CaseRecommendations, bkg.Bookings, pay.Payments, pay.Refunds.
- Tests: OK — internal notes visible to staff only (never in the user's `GET /cases/{id}`); Fail — 404; 403.

### GET /admin/cases/{id}/evidence — Booking evidence for a case
- Screens: AD-10 · Requirements: FR-DSP-004
- Policy: `Staff:disputes.view` · Resource check: case must have a booking
- Idempotency: not needed · Concurrency: n/a · Audit: yes (`case.evidence.view`)
- Response 200: `{ "timeline": [ … ], "quotes": [ { "versionNo": 1, "total": 1800, "status": "Approved", "decidedAtUtc": "…", "channel": "App" } ], "payments": [ … ], "refunds": [], "cancellation": null, "photos": [ { "fileId": "…", "kind": "WorkEvidence" } ] }`
- Errors: 404 — ContactSupport case (no booking).
- Side effects: audit. · Tables: bkg.BookingStatusHistory, bkg.QuoteVersions, bkg.QuoteItems, pay.Payments,
  pay.Refunds, bkg.BookingFiles.
- Tests: OK — evidence is read-only and complete; Fail — ContactSupport case → 404; 403.

### GET /admin/cases/{id}/chat — Read the booking chat through a dispute or complaint case
- Screens: AD-10 · Requirements: FR-ADM-011, D-018, UX-29, FR-COMM-003
- Policy: `Staff:disputes.view` · Resource check: case type `Dispute` or `Complaint` with a booking
- Idempotency: not needed · Concurrency: n/a · Audit: yes (`chat.access`, every call)
- Request: `?cursor=&limit=50`
- Response 200: `{ "items": [ { "messageId": "…", "senderRole": "Customer", "senderName": "Sita S.", "body": "The tap is leaking again.", "fileId": null, "sentAtUtc": "…", "reported": false } ], "nextCursor": null, "accessNotice": "Your access to this chat is logged." }`
- Errors: 404 `CHAT_NOT_AVAILABLE` — ContactSupport, CompletionFollowUp or NoShow cases.
- Side effects: audit row per access. · Tables: com.Conversations, com.Messages, ops.AuditLogs.
- Tests: OK — read-only, audit row written; reported messages flagged; Fail — CompletionFollowUp case → 404;
  `GET /admin/bookings/{id}` never contains chat; 403.

### POST /admin/cases/{id}/notes — Add an internal note
- Screens: AD-10 · Requirements: FR-ADM-006
- Policy: `Staff:disputes.view` · Resource check: none
- Idempotency: required · Concurrency: n/a (append) · Audit: no (note itself is the record)
- Request: `{ "body": "Called provider office; manager will reply by tomorrow." }` (1–2,000 chars)
- Response 201: `{ "notePublicId": "0193af71-…", "createdAtUtc": "…" }`
- Errors: 422. · Side effects: `CaseMessages` (`Visibility=Internal`). · Tables: trs.CaseMessages.
- Tests: OK — not visible to parties; Fail — empty → 422; 403.

### POST /admin/cases/{id}/request-info — Ask a party for information
- Screens: AD-10 · Requirements: FR-DSP-005, D-023
- Policy: `Staff:disputes.resolve` · Resource check: none
- Idempotency: required · Concurrency: state check · Audit: yes (`case.request-info`)
- Request: `{ "to": "Provider", "message": "Please share photos of the fitting you installed.", "dueDate": "2026-12-01" }`
  `to`: `Customer` | `Provider` | `Both`; message 10–1,000; `dueDate` optional, today or later.
- Response 200: `{ "status": "AwaitingInformation", "infoRequestDueAtUtc": "2026-12-01T12:15:00Z" }`
- Errors: 409 `INVALID_STATE_TRANSITION` — Resolved/Rejected; 422.
- Side effects: `CaseMessages` (`Parties`); `Cases.InfoRequestDueAtUtc` (T-05; end of support day on `dueDate`);
  party notified; `FirstRespondedAtUtc` set if first response.
- Tables: trs.Cases, trs.CaseMessages, com.Notifications, ops.AuditLogs.
- Tests: OK — party sees message in their case view; first response time recorded; Fail — resolved case → 409; 403
  with only `disputes.view`.

### POST /admin/cases/{id}/start-review — Move a case to UnderReview
- Screens: AD-10 · Requirements: FR-DSP-005
- Policy: `Staff:disputes.resolve` · Resource check: none
- Idempotency: required · Concurrency: state check · Audit: yes (`case.start-review`)
- Request: `{}` · Response 200: `{ "status": "UnderReview" }`
- Errors: 409 `INVALID_STATE_TRANSITION`. · Side effects: parties notified. · Tables: trs.Cases, ops.AuditLogs.
- Tests: OK — Open → UnderReview; Fail — Resolved → 409; 403.

### POST /admin/cases/{id}/reject — Reject a case
- Screens: AD-10 · Requirements: FR-DSP-005, FR-DSP-007, FR-DSP-013, Q-27
- Policy: `Staff:disputes.resolve` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`case.reject`)
- Request: `{ "reason": { "text": "Photos show the work matches the approved quote; the new leak is in a different pipe." } }` — shown to both parties.
- Response 200: `{ "status": "Rejected", "bookingStatus": "Completed", "completionMethod": "AdminManual", "paymentsPaused": false }`
- Errors: 409 `INVALID_STATE_TRANSITION`; 422.
- Side effects: `HasOpenDispute=0` (pause lifted). A `Disputed` booking (raised at `WorkSubmitted`) ends `Completed`
  with `CompletionMethod=AdminManual` (FR-DSP-013): `FinalAmount`, commission row, ledger L-1, payment item Pending
  (customer then pays). A dispute on an already `Completed` booking leaves it `Completed`. Both parties notified
  (FR-DSP-007).
- Tables: trs.Cases, bkg.Bookings, bkg.BookingStatusHistory, pay.Payments, pay.Commissions, pay.LedgerEntries,
  com.Notifications, ops.AuditLogs.
- Tests: OK — dispute raised at WorkSubmitted rejected → booking Completed/AdminManual, one balanced L-1, payment
  due; pause lifted, payout line no longer held; Fail — no reason → 422; already resolved → 409; 403.

### POST /admin/cases/{id}/close — Close a non-dispute case (Contact support, Completion follow-up)
- Screens: AD-10 · Requirements: FR-DSP-010, FR-DSP-011
- Policy: `Staff:disputes.resolve` · Resource check: type `ContactSupport` or `CompletionFollowUp`
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`case.close`)
- Request: `{ "outcomeNote": "Your account question has been answered by email to your registered address." }` (10–1,000, shown to the user)
- Response 200: `{ "status": "Resolved" }`
- Errors: 409 `INVALID_STATE_TRANSITION`; 422 `WRONG_CASE_TYPE` — Dispute/Complaint/NoShow (use resolve).
- Side effects: `ResolvedAtUtc`; user notified. · Tables: trs.Cases, trs.CaseMessages, ops.AuditLogs.
- Tests: OK — follow-up case closed after manual completion; Fail — Dispute → 422; 403.

### POST /admin/cases/{id}/assign — Assign or reassign a case to a support agent
- Screens: AD-09, AD-10, AD-16 · Requirements: FR-ADM-010, UX-30
- Policy: `Staff:cases.assign` · Resource check: none
- Idempotency: required · Concurrency: state check · Audit: yes (`case.assign`)
- Request: `{ "agentId": "0192ff20-…", "note": "Mina handles plumbing disputes this week." }`
- Response 200: `{ "assignedAgent": { "userPublicId": "0192ff20-…", "name": "Mina Support" }, "assignedAtUtc": "…" }`
- Errors: 422 `NOT_A_SUPPORT_AGENT` — target not an active staff user with `cases.assigned`; 409 — case closed.
- Side effects: `AssignedToUserId/ByUserId/AtUtc`; agent notified; previous agent loses access (their calls → 404).
- Tables: trs.Cases, com.Notifications, ops.AuditLogs.
- Tests: OK — new agent sees it in `GET /support/cases`; old agent gets 404; Fail — assign to a customer → 422;
  403 without `cases.assign`.

### POST /admin/cases/assign — Bulk-assign cases
- Screens: AD-09 · Requirements: FR-ADM-010
- Policy: `Staff:cases.assign` · Resource check: none
- Idempotency: required · Concurrency: per-case state check · Audit: yes (one `case.assign` row per case)
- Request: `{ "caseIds": ["…0e1f", "…0e20"], "agentId": "0192ff20-…", "note": "Morning batch." }` (1–50 ids)
- Response 200: `{ "assigned": ["…0e1f"], "failed": [ { "caseId": "…0e20", "code": "INVALID_STATE_TRANSITION" } ] }`
- Errors: 422 (empty list, > 50, bad agent).
- Side effects: as single assign. · Tables: trs.Cases, com.Notifications, ops.AuditLogs.
- Tests: OK — partial success reported per case; Fail — 51 ids → 422; 403.

### POST /admin/cases/{id}/resolve/preview — Preview a resolution's effect
- Screens: AD-11 · Requirements: FR-DSP-009, UX-22
- Policy: `Staff:disputes.resolve` · Resource check: type Dispute, Complaint or NoShow with a booking
- Idempotency: not needed (no change) · Concurrency: n/a · Audit: no
- Request: same body as `resolve`.
- Response 200: `{ "moneyPaid": true, "finalBookingStatus": "Refunded", "refunds": [ { "amount": 800, "route": "ProviderReversal", "faultParty": "Provider", "commissionReversed": 80, "providerBears": 720, "platformBears": 0 } ], "priceReduction": null, "followUpBooking": null, "ledgerEffect": "Refund entries are added; nothing is edited.", "pauseLifted": true }`
  Price-reduction example (nothing paid yet): `"priceReduction": { "amount": 800, "faultParty": "Platform", "customerPays": 1700, "providerNet": 2250, "platformBears": 720 }`, `"finalBookingStatus": "Completed"`.
- Errors: as resolve (validation only). · Side effects: none. · Tables: as resolve (read).
- Tests: OK — Refunded when any refund, else Completed; provider/platform split matches §2 L-6a/L-6c/L-1p/L-1q;
  Fail — NoAction + PartialRefund → 422; refund outcome on unpaid booking → 422 `OUTCOME_NOT_APPLICABLE`; 403.

### POST /admin/cases/{id}/resolve — Resolve with one or more outcomes
- Screens: AD-11 · Requirements: FR-DSP-005…007, FR-DSP-009, FR-DSP-012, FR-DSP-013, FR-DSP-015, FR-PAY-017,
  FR-TRS-003, UX-22, Q-23, Q-24, Q-27, Q-35, OD-06b
- Policy: `Staff:disputes.resolve` · Resource check: type Dispute, Complaint or NoShow with a booking
- Idempotency: required · Concurrency: If-Match required (case ETag) · Audit: yes (`case.resolve`, before/after)
- Request:
```json
{
  "outcomes": [
    { "outcome": "PartialRefund", "amount": 800, "faultParty": "Provider" },
    { "outcome": "ProviderPenalty", "details": "Warning recorded." }
  ],
  "rework": null,
  "reasonToParties": "The leak was caused by the new fitting. Rs. 800 is refunded.",
  "internalNote": "Provider accepted responsibility on call."
}
```
  Rules: ≥ 1 outcome; `NoAction` exclusive; at most one money outcome. Nothing paid yet → only `PriceReduction`
  (amount > 0, < amount due); money paid → only `PartialRefund` (≤ paid − already refunded) or `FullRefund`
  (FR-DSP-012). Money outcomes require `faultParty` `Provider` | `Platform` (FR-PAY-017). 2 decimals. `Rework` needs
  `rework: { "note", "targetDate" }`; penalty outcomes are free text only — Depends on OD-06b (stored in the
  resolution note). `reasonToParties` 10–1,000.
- Response 200: `{ "status": "Resolved", "finalBookingStatus": "Refunded", "completionMethod": null, "refunds": [ { "refundPublicId": "0193a9f0-4d5e-7f6a-8b9c-0d1e2f3a4b5c", "amount": 800, "faultParty": "Provider", "method": "ProviderReversal", "status": "Requested" } ], "priceReduction": null, "followUpBooking": null }`
- Errors: 422 `OUTCOMES_INVALID`; 422 `REFUND_EXCEEDS_REFUNDABLE`; 422 `OUTCOME_NOT_APPLICABLE` — refund when nothing is
  paid, or price reduction after payment; 422 `VALIDATION_FAILED` (`faultParty` missing); 409
  `INVALID_STATE_TRANSITION` — already resolved.
- Side effects: `DisputeResolutions` + `DisputeOutcomes` (`FaultParty`). Refund outcomes → `pay.Refunds` `Requested`
  with `FaultParty` and `RecoverFromProvider = (faultParty = Provider)`; online → `ProviderReversal`, cash-paid →
  `ManualTransfer`; then approved/recorded via the refund endpoints below (ledger L-6a/L-6c there). `PriceReduction`
  → booking completes now at `FinalAmount = due − reduction`, `CompletionMethod=AdminManual`, ledger L-1p (provider
  fault) or L-1q (platform fault), payment item Pending for the reduced amount. Rework → linked follow-up booking at no
  charge (`ParentBookingId`). Final booking status `Refunded` if any refund, else `Completed` (FR-DSP-009); a
  `Disputed` booking with no refund ends `Completed`/`AdminManual` (FR-DSP-013). `HasOpenDispute=0`; both parties
  notified with outcome and reason (FR-DSP-007); internal note as `CaseMessages` Internal.
- Tables: trs.Cases, trs.DisputeResolutions, trs.DisputeOutcomes, pay.Refunds, pay.Payments, pay.Commissions,
  pay.LedgerEntries, bkg.Bookings, bkg.BookingStatusHistory, trs.CaseMessages, com.Notifications, com.OutboxMessages,
  ops.AuditLogs.
- Tests: OK — partial refund (provider fault) + penalty combined; **dispute at WorkSubmitted with price reduction →
  booking Completed/AdminManual, customer owes the reduced amount, L-1p or L-1q balances**; NoShow case resolved with
  outcomes; rework creates a free follow-up booking; NoAction on a Disputed booking → Completed/AdminManual; Fail —
  NoAction with refund → 422; refund on unpaid booking → 422 `OUTCOME_NOT_APPLICABLE`; missing `faultParty` → 422;
  refund > paid → 422; second resolve → 409; stale ETag → 412; support agent → 403.

### GET /admin/refunds — Refund list
- Screens: AD-17 (Refunds tab), AD-11 · Requirements: FR-PAY-010, FR-PAY-014
- Policy: `Staff:payments.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?status=Requested|Approved|Declined|Processed|Failed&faultParty=Provider|Platform&route=Online|ManualBank|ManualWallet&recovery=Pending|Recovered&from=&to=&page=&pageSize=`
- Response 200: `{ "items": [ { "refundPublicId": "0193a9f0-4d5e-7f6a-8b9c-0d1e2f3a4b5c", "bookingNumber": "WM-10198", "caseNumber": "CS-1042", "amount": 800, "faultParty": "Provider", "commissionReversed": 80, "method": "ProviderReversal", "reference": null, "status": "Requested", "recoverFromProvider": true, "recovery": null } ], "page": 1, "pageSize": 20, "totalCount": 1 }`
- Errors: 422. · Side effects: none. · Tables: pay.Refunds, pay.LedgerEntries.
- Tests: OK — manual refunds show recovery progress; Fail — 403 without `payments.view`.

### GET /admin/refunds/{id} — Refund detail
- Screens: AD-11, AD-17 · Requirements: FR-PAY-010
- Policy: `Staff:payments.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a (`ETag`) · Audit: no
- Response 200: refund fields + payment (`amount`, `method`, `status`), provider transactions (`Kind=Refund`), ledger
  entries, `recoveredSoFar`, `remaining`.
- Errors: 404. · Side effects: none. · Tables: pay.Refunds, pay.Payments, pay.PaymentTransactions, pay.LedgerEntries.
- Tests: OK — ledger lines balance; Fail — 404; 403.

### POST /admin/refunds/{id}/approve — Approve (or retry) an online refund
- Screens: AD-11 · Requirements: FR-PAY-010, FR-PAY-017, D-010, Q-24, OD-03b
- Policy: `Staff:refunds.approve` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`refund.approve`)
- Request: `{ "reason": { "code": "dispute-outcome", "text": "Partial refund per resolution of CS-1042." } }` (list `refund`)
- Response 200: `{ "refundPublicId": "…", "status": "Approved", "faultParty": "Provider", "providerStatus": "Processing" }` → later `Processed` or `Failed`.
- Errors: 409 `DISPUTE_OPEN` — booking still has an open dispute (FR-DSP-003); 409 `INVALID_STATE_TRANSITION` — not
  Requested/Failed; 409 `WRONG_REFUND_METHOD` — ManualTransfer (use record-manual); 503 `PAYMENT_PROVIDER_UNAVAILABLE`.
- Side effects: ledger L-6a (provider fault: recovered from payouts, commission reversed in proportion) or L-6c
  (platform fault: `PlatformRefundExpense`, no commission kept on R); `Commissions` reduced accordingly; provider refund API called once per approval (provider idempotency key = refund
  publicId, so a retry never refunds twice); `PaymentTransactions` `Kind=Refund`; on success L-6b, `Payments.Status`
  `PartiallyRefunded`/`Refunded`; on failure `Failed` + reversal of L-6a/L-6c (L-11); customer notified.
- Tables: pay.Refunds, pay.Payments, pay.PaymentTransactions, pay.LedgerEntries, com.Notifications, ops.AuditLogs.
- Tests: OK — approve → processed → payment PartiallyRefunded, journals balanced; provider fault R = 800 on F = 2500 at
  10 % → ProviderPayable −720, PlatformCommission −80; platform fault → provider balance unchanged; retry after Failed sends the same
  provider key (no double refund); Fail — open dispute → 409; manual-method refund → 409; 403 with only
  `disputes.resolve`.

### POST /admin/refunds/{id}/decline — Decline a refund request
- Screens: AD-11 · Requirements: FR-PAY-010
- Policy: `Staff:refunds.approve` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`refund.decline`)
- Request: `{ "reason": { "text": "Resolution to be revised; amount exceeded agreed figure." } }`
- Response 200: `{ "status": "Declined" }` (`pay.Refunds.Status` `Declined`, T-08)
- Errors: 409 `INVALID_STATE_TRANSITION` — not Requested.
- Side effects: no ledger (nothing posted at Requested); case shows the decline. · Tables: pay.Refunds, ops.AuditLogs.
- Tests: OK — no ledger lines; Fail — Processed refund → 409; 403.

### POST /admin/refunds/{id}/record-manual — Record a manual refund transfer (cash-paid booking)
- Screens: AD-11 · Requirements: FR-PAY-014, FR-PAY-017, UX-10, Q-24, T-07
- Policy: `Staff:refunds.approve` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`refund.record-manual`)
- Request: `{ "transferType": "Bank", "transferReference": "NIBL-TRF-55120", "transferDate": "2026-11-30", "amount": 800, "reason": { "text": "Refund per CS-1042 sent to customer's bank account." } }`
  Amount = the refund's amount; date not in the future; reference ≤ 100. No account numbers.
- Response 200 (provider fault): `{ "status": "Processed", "faultParty": "Provider", "recovery": { "fromProvider": "Hari T.", "amount": 720, "commissionReversed": 80, "status": "PendingRecovery" } }`;
  platform fault → `"recovery": null`.
- Errors: 409 `WRONG_REFUND_METHOD` — online refund; 409 `INVALID_STATE_TRANSITION`; 409 `DISPUTE_OPEN`; 422.
- Side effects: `ManualTransferRef`, `ProcessedAtUtc`; ledger L-6a (provider fault — recovered from the provider's
  next payouts, commission reversed in proportion) or L-6c (platform fault), then L-7 (paid from `PlatformBank`, T-07);
  `Payments.Status` updated; customer notified with reference.
- Tables: pay.Refunds, pay.Payments, pay.Commissions, pay.LedgerEntries, com.Notifications, ops.AuditLogs.
- Tests: OK — provider fault: next payout run deducts 720 as refund recovery; platform fault: no recovery, expense
  720 + commission 80 debited; both journals balance; Fail — future date → 422; online refund → 409; 403.

**As built (step 10.3, D-117):** resolve and reject answer 409 `BOOKING_STILL_ACTIVE` unless the booking is
Disputed, Completed, Refunded or Cancelled; close is only for support contacts and completion follow-ups (422
`WRONG_CASE_TYPE`); assigning to someone without `cases.assigned` is 422 `NOT_A_SUPPORT_AGENT`; chat answers 409
`CHAT_NOT_AVAILABLE` for case types other than dispute and complaint. Refunds made by resolve are created Requested
and approved on the refund screen as before. Price reduction posts L-11 then L-1p / L-1q. Rework is a free follow-up
booking request. Notes write the audit action `case.note`.

---

## 10. Admin — trust and safety (fraud flags, review moderation)

Flags never penalise automatically and are never shown to users or used in ranking (FR-TRS-004, D-022). Account
actions from a flag use §7 endpoints. Review text is never edited; hidden reviews don't count toward the rating
(FR-REV-005, UX-28).

### GET /admin/fraud-flags — Fraud flag list
- Screens: AD-12, AD-01 · Requirements: FR-TRS-002, FR-TRS-004
- Policy: `Staff:fraud.manage` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?status=Open|Dismissed|Actioned&source=Rule|Admin&flagType=cash-mismatch&targetType=User|Provider|Booking&severity=&from=&to=&page=&pageSize=`
- Response 200: `{ "items": [ { "flagPublicId": "0193ac20-8d9e-7f0a-9b1c-2d3e4f5a6b7c", "target": { "type": "User", "id": "0193a7d1-…", "label": "Hari T." }, "source": "Rule", "flagType": "cash-mismatch", "severity": "Medium", "status": "Open", "createdAtUtc": "…" } ], "page": 1, "pageSize": 20, "totalCount": 2 }`
  `{id}` in flag URLs = `FraudFlags.PublicId` (T-01).
- Errors: 422. · Side effects: none. · Tables: trs.FraudFlags.
- Tests: OK — Open total equals AD-01 card; Fail — 403.

### GET /admin/fraud-flags/{id} — Flag detail with evidence
- Screens: AD-12 · Requirements: FR-TRS-004
- Policy: `Staff:fraud.manage` · Resource check: none
- Idempotency: not needed · Concurrency: n/a (`ETag`) · Audit: no
- Response 200: flag fields + `evidence` (linked bookings/mismatches/cancellations), `notes` (from audit), `targetAccountStatus`, `history`.
- Errors: 404. · Side effects: none. · Tables: trs.FraudFlags, bkg.Bookings, pay.ReconciliationExceptions, ops.AuditLogs.
- Tests: OK — rule flag lists the linked mismatches; Fail — 404; 403.

### POST /admin/fraud-flags — Add a manual flag
- Screens: AD-12, AD-07, AD-08 · Requirements: FR-TRS-002
- Policy: `Staff:fraud.manage` · Resource check: target must exist
- Idempotency: required · Concurrency: n/a · Audit: yes (`fraud-flag.create`)
- Request: `{ "subjectUserId": "0193a7d1-…", "providerId": null, "bookingId": null, "flagType": "off-platform-payment", "severity": "Medium", "reason": { "text": "Customer reports provider asked for payment outside the app." } }` — at least one target (publicIds).
- Response 201: `{ "flagPublicId": "0193ac21-…", "status": "Open", "source": "Admin" }`
- Errors: 422 — no target / unknown target / no reason.
- Side effects: target not told. · Tables: trs.FraudFlags, ops.AuditLogs.
- Tests: OK — flag created, user receives no notification; Fail — no target → 422; 403.

### POST /admin/fraud-flags/{id}/notes — Add a note to a flag
- Screens: AD-12 · Requirements: FR-TRS-002
- Policy: `Staff:fraud.manage` · Resource check: none
- Idempotency: required · Concurrency: n/a · Audit: yes (`fraud-flag.note` — the note is stored in the audit row; no notes table in schema v1.1, see §20)
- Request: `{ "body": "Two more customers reported the same request." }` (1–1,000)
- Response 201: `{ "createdAtUtc": "…" }` · Errors: 404; 409 — flag closed; 422.
- Side effects: none other. · Tables: ops.AuditLogs.
- Tests: OK — note appears in detail; Fail — empty → 422; 403.

### POST /admin/fraud-flags/{id}/close — Close a flag
- Screens: AD-12 · Requirements: FR-TRS-002, FR-TRS-004
- Policy: `Staff:fraud.manage` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`fraud-flag.close`)
- Request: `{ "outcome": "Actioned", "reason": { "text": "Account restricted; see AD-07 action of 30 Nov." } }` — `Dismissed` | `Actioned`.
- Response 200: `{ "status": "Actioned", "resolvedAtUtc": "…" }`
- Errors: 409 `ALREADY_IN_STATE`; 422.
- Side effects: closing never changes the account (account actions are separate). · Tables: trs.FraudFlags, ops.AuditLogs.
- Tests: OK — closing doesn't restrict anyone; Fail — closed twice → 409; 403.

### GET /admin/reviews — Review list
- Screens: AD-18 · Requirements: FR-REV-005, FR-REV-006
- Policy: `Staff:reviews.moderate` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?status=Visible|Hidden&replyStatus=None|Visible|Hidden&rating=1&providerId=&from=&to=&page=&pageSize=`
- Response 200: `{ "items": [ { "reviewPublicId": "0193ac30-9e0f-7a1b-8c2d-3e4f5a6b7c8d", "createdAtUtc": "…", "provider": "Valley Plumbers", "member": "Ram K.", "customer": "Sita S.", "rating": 1, "comment": "Rude and…", "reply": { "status": "Visible" }, "status": "Visible", "bookingNumber": "WM-10198" } ], "page": 1, "pageSize": 20, "totalCount": 1 }`
  Customer as first name + initial. `{id}` in review URLs = `Reviews.PublicId` (T-01).
- Errors: 422. · Side effects: none. · Tables: trs.Reviews, trs.ReviewReplies.
- Tests: OK — filters by hidden; Fail — 403.

### POST /admin/reviews/search — Free-text review search
- Screens: AD-18 · Requirements: §15
- Policy: `Staff:reviews.moderate` · Resource check: none
- Idempotency: not needed (read) · Concurrency: n/a · Audit: no
- Request: `{ "q": "rude", "filters": { "status": ["Visible"] }, "page": 1, "pageSize": 20 }` — comment text, provider/customer name, booking ref.
- Response 200: as list. · Errors: 422. · Side effects: none. · Tables: as list.
- Tests: OK — text match in comment; Fail — 1-char q → 422; 403.

### GET /admin/reviews/{id} — Review detail with moderation history
- Screens: AD-18 · Requirements: FR-REV-005
- Policy: `Staff:reviews.moderate` · Resource check: none
- Idempotency: not needed · Concurrency: n/a (`ETag`) · Audit: no
- Response 200: full review, reply (with status), booking link, `moderationHistory` (from audit).
- Errors: 404. · Side effects: none. · Tables: trs.Reviews, trs.ReviewReplies, ops.AuditLogs.
- Tests: OK — history lists hide/unhide; Fail — 404; 403.

### POST /admin/reviews/{id}/hide — Hide a review
- Screens: AD-18 · Requirements: FR-REV-005, UX-28
- Policy: `Staff:reviews.moderate` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`review.hide`)
- Request: `{ "reason": { "code": "personal-information", "text": "Comment contains the provider's home address." } }` — list `review-hide`.
- Response 200: `{ "status": "Hidden", "providerRating": { "average": 4.7, "count": 20 } }`
- Errors: 409 `ALREADY_IN_STATE`; 422.
- Side effects: `HiddenAtUtc/ByUserId/ReasonCodeId`; text unchanged; provider rating recalculated without it; reviewer
  sees "Not shown publicly" (F-10).
- Tables: trs.Reviews, prv.Providers, ops.AuditLogs.
- Tests: OK — rating recalculated excluding the review; text unchanged; Fail — already hidden → 409; 403.

### POST /admin/reviews/{id}/unhide — Show a hidden review again
- Screens: AD-18 · Requirements: FR-REV-005, UX-28
- Policy: `Staff:reviews.moderate` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`review.unhide`)
- Request: `{ "reason": { "text": "Address was a public shop address; hiding was a mistake." } }`
- Response 200: `{ "status": "Visible", "providerRating": { "average": 4.6, "count": 21 } }`
- Errors: 409 `ALREADY_IN_STATE`; 422. · Side effects: hidden fields cleared; rating recalculated.
- Tables: trs.Reviews, prv.Providers, ops.AuditLogs.
- Tests: OK — counts toward rating again; Fail — visible → 409; 403.

### POST /admin/reviews/{id}/reply/hide — Hide a provider reply
- Screens: AD-18 · Requirements: FR-REV-004, UX-28
- Policy: `Staff:reviews.moderate` · Resource check: reply must exist
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`review-reply.hide`)
- Request: `{ "reason": { "code": "abusive-language", "text": "Reply insults the customer." } }`
- Response 200: `{ "replyStatus": "Hidden" }`
- Errors: 404 — no reply; 409 `ALREADY_IN_STATE`; 422.
- Side effects: reply hidden; text unchanged. · Tables: trs.ReviewReplies, ops.AuditLogs.
- Tests: OK — reply removed from public profile; Fail — no reply → 404; 403.

### POST /admin/reviews/{id}/reply/unhide — Show a provider reply again
- Screens: AD-18 · Requirements: FR-REV-004, UX-28
- Policy: `Staff:reviews.moderate` · Resource check: reply must exist
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`review-reply.unhide`)
- Request: `{ "reason": { "text": "Provider edited nothing; context shows the reply is fair." } }`
- Response 200: `{ "replyStatus": "Visible" }` · Errors: 404; 409; 422.
- Side effects: reply visible. · Tables: trs.ReviewReplies, ops.AuditLogs.
- Tests: OK — visible again; Fail — already visible → 409; 403.

**As built (step 10.4, D-118):** the flag list also returns `openCount`; flag detail returns `targets` (all of the
flag's person / provider / booking), `evidence`, `notes`, `history`. A note on a closed flag is 409 `FLAG_CLOSED`.
Hiding a review or reply needs a `review-hide` code (6 reasons, migration 024); a review with no reply answers 404
`REPLY_NOT_FOUND` to reply actions. The review ETag comes from the hidden state (reviews have no row version).
Automatic rules: many-cancellations, cash-mismatch, otp-failures (limits in D-118).

---

## 11. Admin — payments, reconciliation and ledger

Daily reconciliation compares platform records with the provider's report (FR-PAY-012; report format Depends on
OD-03b) and writes `pay.ReconciliationExceptions`. Cash mismatches also land here (§1). Corrections are reversal +
new entries, never edits (FR-PAY-007). Admins don't record payments in the MVP; they resolve cash mismatches here
instead (FR-PAY-023, Q-31). Opening a dispute case from an exception is not offered: staff-raised cases (F-01) are not
in the MVP.

### GET /admin/payments — Payment list
- Screens: AD-17, AD-07, AD-08 · Requirements: FR-PAY-002…004, FR-CAN-007
- Policy: `Staff:payments.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?status=Pending,Paid,Failed,CashMismatch,Refunded,PartiallyRefunded&method=Cash|Online&purpose=BookingPayment|CancellationFee|InspectionFee&from=&to=&page=&pageSize=`
- Response 200: `{ "items": [ { "paymentPublicId": "…4a61", "bookingNumber": "WM-10234", "purpose": "BookingPayment", "method": "Online", "onlineProvider": "Khalti", "amount": 2500, "status": "Paid", "attemptCount": 2, "verifiedAtUtc": "2026-11-30T09:02:41Z" } ], "page": 1, "pageSize": 20, "totalCount": 1 }`
- Errors: 422. · Side effects: none. · Tables: pay.Payments, pay.PaymentTransactions.
- Tests: OK — filters combine; Fail — 403.

### POST /admin/payments/search — Free-text payment search
- Screens: AD-17 · Requirements: §15
- Policy: `Staff:payments.view` · Resource check: none
- Idempotency: not needed (read) · Concurrency: n/a · Audit: no
- Request: `{ "q": "7Q2K9", "filters": { "status": ["Paid"] }, "page": 1, "pageSize": 20 }` — booking ref, provider transaction ref, customer name/phone.
- Response 200: as list. · Errors: 422. · Side effects: none. · Tables: as list + idn.Users.
- Tests: OK — finds by provider reference; Fail — 403.

### GET /admin/payments/{id} — Payment detail with transactions and ledger
- Screens: AD-17 · Requirements: FR-PAY-003, FR-PAY-004, FR-PAY-007
- Policy: `Staff:payments.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Response 200: payment fields, `transactions` (kind, provider ref, status, amount, receivedAtUtc — payloads without
  secrets), `ledger` (journal lines), `refunds`.
- Errors: 404. · Side effects: none. · Tables: pay.Payments, pay.PaymentTransactions, pay.LedgerEntries, pay.Refunds.
- Tests: OK — duplicate webhook shows one Callback row; Fail — 404; 403.

### GET /admin/payments/reconciliation — Reconciliation runs and exceptions
- Screens: AD-17, AD-01 · Requirements: FR-PAY-012, FR-PAY-002
- Policy: `Staff:payments.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?date=2026-11-29&status=Open|Resolved|Ignored&type=MissingOnPlatform|MissingAtProvider|AmountMismatch|StatusMismatch|CashMismatch&page=&pageSize=`
- Response 200: `{ "run": { "date": "2026-11-29", "onlineProvider": "Khalti", "reportReceived": true, "matched": null, "exceptions": 3 }, "items": [ { "exceptionPublicId": "0193ad40-0f1a-7b2c-9d3e-4f5a6b7c8d9e", "type": "AmountMismatch", "bookingNumber": "WM-10201", "providerTxnRef": "8K1P2", "platformAmount": 1500, "providerAmount": 1450, "difference": -50, "ageMinutes": 1500, "status": "Open" } ], "page": 1, "pageSize": 20, "totalCount": 3 }`
  `matched` stays `null`: schema v1.1 has no reconciliation-run table (still open, §20). `reportReceived: false` →
  "Provider report not received yet".
- Errors: 422. · Side effects: none. · Tables: pay.ReconciliationExceptions, pay.Payments.
- Tests: OK — **reconciliation: seeded provider report with one missing, one amount-mismatch and one matching
  transaction yields exactly two exceptions**; Open total equals AD-01 card; Fail — 403.

### POST /admin/payments/reconciliation/{exceptionId}/resolve — Resolve a reconciliation exception or cash mismatch
- Screens: AD-17 · Requirements: FR-PAY-002, FR-PAY-007, FR-PAY-012, FR-PAY-019, FR-PAY-023, FR-TRS-004, Q-26, Q-31
- Policy: `Staff:payments.reconcile` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`reconciliation.resolve`)
- Request: `{ "resolution": "CorrectWithReversal", "reversal": { "journalId": "0193aa01-…", "correctAmount": 1450 }, "acceptedCashAmount": null, "reason": { "text": "Provider settled Rs. 1,450; Rs. 50 provider fee was not passed to customer." } }`
  `resolution`: `MatchedNoChange` | `CorrectWithReversal` | `AcceptCashAmount` (CashMismatch only; needs
  `acceptedCashAmount` > 0). Amounts > 0, 2 decimals. (`OpenDisputeCase` removed — F-01 not in MVP.)
- Response 200: `{ "exceptionPublicId": "…8d9e", "status": "Resolved", "commissionBase": null, "journalsPosted": ["0193ad41-…", "0193ad42-…"] }`
  (`commissionBase` = accepted amount for `AcceptCashAmount`.)
- Errors: 409 `ALREADY_IN_STATE`; 422 `RESOLUTION_NOT_ALLOWED` (e.g. AcceptCashAmount on an online exception); 422.
- Side effects: `CorrectWithReversal` → L-11 reversal + corrected journal. `AcceptCashAmount` → payment `Paid`
  (+ `ReceiptNumber`), commission recalculated on the accepted amount (FR-PAY-019, Q-26): if it differs from the
  booking amount, L-11 reverses the booking's L-1 and L-1 is re-posted on the accepted amount; then L-3 with it;
  `Commissions` row updated. `MatchedNoChange` → no ledger. No automatic penalty.
- Tables: pay.ReconciliationExceptions, pay.Payments, pay.Commissions, pay.LedgerEntries, ops.AuditLogs.
- Tests: OK — reversal + correction leaves balances at the corrected value, original entries untouched; **cash mismatch
  accepted at 2,300 on a 2,500 booking at 10 % → commission 230, journals L-11 + L-1 + L-3 all balance**; Fail —
  resolved twice → 409; `OpenDisputeCase` → 422; 403 with only `payments.view`.

### GET /admin/ledger — Ledger entries (read-only)
- Screens: AD-17 · Requirements: FR-PAY-007
- Policy: `Staff:payments.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?bookingId=&providerId=&journalId=&accountType=&from=&to=&page=&pageSize=` (at least one of booking,
  provider, journal or a date range).
- Response 200: `{ "items": [ { "entryPublicId": "0193aa02-1a2b-7c3d-8e4f-5a6b7c8d9e0f", "journalId": "0193aa01-…", "accountType": "ProviderPayable", "provider": "Hari T.", "debit": 0, "credit": 2250, "bookingNumber": "WM-10234", "paymentId": "…4a61", "reversesEntryId": null, "description": "Booking WM-10234 completed", "postedAtUtc": "…" } ], "page": 1, "pageSize": 20, "totalCount": 3 }`
  `entryPublicId` = `LedgerEntries.PublicId`; `reversesEntryId` is also a publicId (T-01). Account types include
  `PlatformBank` and `PlatformRefundExpense` (T-07, Q-24).
- Errors: 422 — no filter. · Side effects: none. · Tables: pay.LedgerEntries, pay.LedgerAccounts.
- Tests: OK — per journal debits = credits; Fail — no filter → 422; 403.

---

## 12. Admin — payouts and cash commission settlements

Weekly payouts every **Friday, covering Friday–Thursday** (FR-PAY-022, Q-30; setting `payout.weekday`); transfers
are made outside the platform in the MVP and recorded here (AD-19). Lines are `Held` when a booking has an open
dispute (FR-DSP-003), when the provider's payout account is awaiting review (FR-PAY-020, Q-28), or when there is no
payout account. Run statuses: `Draft → Approved → Paid | PartlyFailed`, or `Cancelled` (T-08). All IDs are publicIds
(T-01).

### GET /admin/payouts/runs — Payout runs
- Screens: AD-19 · Requirements: FR-PAY-015
- Policy: `Staff:payments.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?status=Draft|Approved|Paid|PartlyFailed|Cancelled&page=&pageSize=`
- Response 200: `{ "items": [ { "runPublicId": "0193ae50-2b3c-7d4e-8f5a-6b7c8d9e0f1a", "periodStart": "2026-11-27", "periodEnd": "2026-12-03", "payoutDate": "2026-12-04", "status": "Draft", "providers": 18, "totalAmount": 84320, "heldLines": 1, "createdBy": "Anita Admin", "paidAtUtc": null } ], "page": 1, "pageSize": 20, "totalCount": 1 }`
- Errors: none specific. · Side effects: none. · Tables: pay.PayoutRuns, pay.Payouts.
- Tests: OK — totals equal the sum of lines; Fail — 403.

### POST /admin/payouts/runs — Prepare a week's payout run (Draft)
- Screens: AD-19 · Requirements: FR-PAY-009, FR-PAY-015, FR-PAY-020, FR-PAY-022, FR-DSP-003, D-014, Q-28, Q-30
- Policy: `Staff:payouts.manage` · Resource check: none
- Idempotency: required · Concurrency: unique period · Audit: yes (`payout-run.create`)
- Request: `{ "periodStart": "2026-11-27", "periodEnd": "2026-12-03" }` — Kathmandu dates; `periodStart` a Friday,
  `periodEnd` the following Thursday, period already ended.
- Response 201: `{ "runPublicId": "0193ae50-…", "status": "Draft", "payoutDate": "2026-12-04", "lines": 19, "heldLines": 2, "totalAmount": 84320 }`
- Errors: 409 `PAYOUT_RUN_EXISTS`; 422 `PAYOUT_PERIOD_INVALID` — not Friday–Thursday or not yet ended.
- Side effects: builds `Payouts` lines from ledger balances: `GrossPayable`, `CashCommissionDeducted` (≤ payable),
  `RefundRecoveryDeducted`, `Amount`; `Held` with `holdReason` `OpenDispute`, `AccountUnderReview` (payout account
  `PendingReview`) or `NoPayoutAccount`; earlier failed/held lines carried over. No money moves, no ledger.
- Tables: pay.PayoutRuns, pay.Payouts, pay.LedgerEntries, prv.PayoutAccounts, bkg.Bookings, ops.AuditLogs.
- Tests: OK — line amount = gross − cash commission − refund recovery; **payout blocked while dispute open**: booking
  with `HasOpenDispute=1` is excluded/Held and included in the next run after resolution; **provider whose new payout
  account is PendingReview → line Held `AccountUnderReview`**, paid in the next run after acceptance; Fail — second run
  same week → 409; period Monday–Sunday → 422; 403 with only `payments.view`.

### GET /admin/payouts/runs/{id} — Run detail with lines
- Screens: AD-19 · Requirements: FR-PAY-015
- Policy: `Staff:payments.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a (`ETag`) · Audit: no
- Response 200: `{ "runPublicId": "0193ae50-…", "status": "Approved", "periodStart": "2026-11-27", "periodEnd": "2026-12-03", "lines": [ { "payoutPublicId": "0193ae51-3c4d-7e5f-9a6b-7c8d9e0f1a2b", "provider": { "providerPublicId": "…", "displayName": "Hari T.", "type": "Individual" }, "grossPayable": 5400, "cashCommissionDeducted": 400, "refundRecoveryDeducted": 720, "amount": 4280, "account": { "payoutAccountPublicId": "0193a2c4-…", "accountNumberMasked": "•••• 4821", "status": "Active", "holderNameMismatch": false }, "status": "Pending", "transferReference": null, "holdReason": null } ] }`
- Errors: 404. · Side effects: none. · Tables: pay.PayoutRuns, pay.Payouts, prv.PayoutAccounts.
- Tests: OK — numbers masked; held lines show their `holdReason`; Fail — 404; 403.

### POST /admin/payouts/runs/{id}/approve — Approve a Draft run
- Screens: AD-19 · Requirements: FR-PAY-015
- Policy: `Staff:payouts.manage` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`payout-run.approve`)
- Request: `{ "confirmTotal": 84320, "reason": { "text": "Week 48 payouts checked against balances." } }` — total must match.
- Response 200: `{ "status": "Approved", "approvedAtUtc": "…" }`
- Errors: 409 `INVALID_STATE_TRANSITION`; 409 `TOTAL_CHANGED` — balances changed since Draft (re-prepare); 412.
- Side effects: `ApprovedByUserId/AtUtc`. · Tables: pay.PayoutRuns, ops.AuditLogs.
- Tests: OK — Draft → Approved; Fail — mismatched total → 409; 403.

### POST /admin/payouts/runs/{id}/lines/{lineId}/record-transfer — Record a payout line as paid
- Screens: AD-19 · Requirements: FR-PAY-007, FR-PAY-015, FR-PAY-020, D-014
- Policy: `Staff:payouts.manage` · Resource check: line belongs to run (`{lineId}` = payout publicId)
- Idempotency: required · Concurrency: If-Match required (line ETag) · Audit: yes (`payout.record-transfer`)
- Request: `{ "transferReference": "NIBL-88213", "transferDate": "2026-12-04" }`
- Response 200: `{ "payoutPublicId": "0193ae51-…", "status": "Paid", "paidAtUtc": "…" }`
- Errors: 409 `INVALID_STATE_TRANSITION` — run not Approved / line not Pending; 409 `PAYOUT_ACCOUNT_MISSING`;
  409 `PAYOUT_ACCOUNT_UNDER_REVIEW` — the account was changed after Draft and is `PendingReview` (line set Held);
  409 `DISPUTE_OPEN` — a booking in the line got an open dispute after Draft (line set Held); 422.
- Side effects: ledger L-9 (amount) and L-8 + settlement row `DeductedFromPayout` (cash commission); commissions
  marked Settled; provider notified "Payout sent".
- Tables: pay.Payouts, pay.CashCommissionSettlements, pay.Commissions, pay.LedgerEntries, com.Notifications, ops.AuditLogs.
- Tests: OK — balanced L-8 and L-9; provider's `GET /provider/payouts` shows Paid; Fail — no account → 409; dispute
  opened after draft → 409 and Held; account changed after draft → 409 `PAYOUT_ACCOUNT_UNDER_REVIEW`; double submit
  with same key → one journal; 403.

### POST /admin/payouts/runs/{id}/lines/{lineId}/mark-failed — Record a failed transfer
- Screens: AD-19 · Requirements: FR-PAY-015
- Policy: `Staff:payouts.manage` · Resource check: line belongs to run
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`payout.mark-failed`)
- Request: `{ "reason": { "text": "Bank returned transfer: account closed." } }`
- Response 200: `{ "payoutPublicId": "0193ae51-…", "status": "Failed", "carriesOver": true }`
- Errors: 409 `INVALID_STATE_TRANSITION`; 422.
- Side effects: no ledger (if already Paid by mistake, the correction is a reversal L-11 via the same call on a Paid
  line); provider notified to check account; line carried to next run.
- Tables: pay.Payouts, pay.LedgerEntries, com.Notifications, ops.AuditLogs.
- Tests: OK — next run includes the amount again; Paid line marked failed → reversal journal balances; Fail — 403.

### POST /admin/payouts/runs/{id}/mark-paid — Close a run
- Screens: AD-19 · Requirements: FR-PAY-015, T-08
- Policy: `Staff:payouts.manage` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`payout-run.mark-paid`)
- Request: `{}` · Response 200: `{ "status": "PartlyFailed", "paidLines": 17, "failedLines": 1, "heldLines": 1 }`
- Errors: 409 `LINES_PENDING` — a line is still Pending; 409 `INVALID_STATE_TRANSITION`.
- Side effects: run closed: `Paid` when no line failed, `PartlyFailed` when any line failed (T-08); failed and held
  lines carry over to the next run. · Tables: pay.PayoutRuns, ops.AuditLogs.
- Tests: OK — all paid → `Paid`; one failed → `PartlyFailed`; Fail — pending line → 409; 403.

### GET /admin/payouts/balances — Provider balances
- Screens: AD-19, AD-01 · Requirements: FR-PAY-009, FR-PAY-011, FR-PAY-014
- Policy: `Staff:payments.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?providerId=&payable=true&commissionOwed=true&page=&pageSize=`
- Response 200: `{ "items": [ { "providerPublicId": "…", "displayName": "Hari T.", "onlineEarningsUnpaid": 3870, "cashCommissionOwed": 250, "refundRecoveryPending": 0, "heldForDispute": 1620, "heldForAccountReview": 0, "payoutAccountStatus": "Active", "netPosition": 2000, "lastPayoutAtUtc": "2026-11-27T05:30:00Z" } ], "page": 1, "pageSize": 20, "totalCount": 18 }`
- Errors: none specific. · Side effects: none. · Tables: pay.LedgerEntries, pay.LedgerAccounts, pay.Payouts.
- Tests: OK — values equal ledger account balances; Fail — 403.

### GET /admin/payouts/balances/{providerId} — Provider statement per booking
- Screens: AD-19 · Requirements: FR-PAY-011
- Policy: `Staff:payments.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?from=&to=&page=&pageSize=`
- Response 200: same rows and figures as `GET /provider/earnings` for that provider.
- Errors: 404; 422. · Side effects: none. · Tables: as provider earnings.
- Tests: OK — **identical to what the provider sees for the same range**; Fail — 403.

### GET /admin/payouts/settlements — Cash commission owed and settlements
- Screens: AD-19 · Requirements: FR-PAY-009, FR-PAY-015, F-02
- Policy: `Staff:payments.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?providerId=&owedOnly=true&from=&to=&page=&pageSize=`
- Response 200: `{ "owed": [ { "providerPublicId": "…", "displayName": "Hari T.", "cashCommissionOwed": 650, "onlineEarningsThisWeek": 0 } ], "settlements": [ { "settlementPublicId": "0193ae60-4d5e-7f6a-8b7c-9d0e1f2a3b4c", "provider": "Hari T.", "amount": 400, "method": "DeductedFromPayout", "reference": "PO-2026-W47", "recordedAtUtc": "…", "recordedBy": "Anita Admin" } ] }`
- Errors: 422. · Side effects: none. · Tables: pay.CashCommissionSettlements, pay.LedgerEntries.
- Tests: OK — owed = ledger balance; Fail — 403.

### POST /admin/payouts/settlements — Record a cash commission settlement received
- Screens: AD-19 · Requirements: FR-PAY-009, FR-PAY-015, F-02
- Policy: `Staff:payouts.manage` · Resource check: none
- Idempotency: required · Concurrency: amount re-checked in transaction · Audit: yes (`settlement.record`)
- Request: `{ "providerId": "0193a0c1-…", "amount": 650, "method": "BankTransfer", "reference": "NIBL-DEP-7781", "receivedOn": "2026-11-30" }`
  `method`: `BankTransfer` | `Wallet` | `CashAtOffice` (F-02 placeholders; `Wallet` Depends on OD-03b); amount > 0,
  ≤ owed; date not in future; reference required.
- Response 201: `{ "settlementPublicId": "0193ae61-…", "remainingOwed": 0 }`
- Errors: 422 `AMOUNT_EXCEEDS_OWED`; 409 `DISPUTE_OPEN` — the owed amount comes only from disputed bookings; 422.
- Side effects: ledger L-10 (into `PlatformBank`, T-07); related commissions Settled; provider notified.
- Tables: pay.CashCommissionSettlements, pay.Commissions, pay.LedgerEntries, com.Notifications, ops.AuditLogs.
- Tests: OK — owed drops to 0, provider's P-21 shows the settlement; Fail — 700 when 650 owed → 422; 403.

### GET /admin/payouts/recoveries — Provider-fault refund recoveries
- Screens: AD-19, AD-17 · Requirements: FR-PAY-014, FR-PAY-017
- Policy: `Staff:payments.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?status=PendingRecovery|Recovered&providerId=&page=&pageSize=` — refunds with `FaultParty = Provider`
  (online or manual); platform-fault refunds are never recovered.
- Response 200: `{ "items": [ { "refundPublicId": "…", "bookingNumber": "WM-10077", "provider": "Hari T.", "refundAmount": 800, "commissionReversed": 80, "toRecover": 720, "recoveredSoFar": 720, "remaining": 0, "status": "Recovered" } ], "page": 1, "pageSize": 20, "totalCount": 1 }`
- Errors: none specific. · Side effects: none. · Tables: pay.Refunds, pay.Payouts, pay.LedgerEntries.
- Tests: OK — recovered amount equals deductions on payouts; Fail — 403.

### GET /admin/payout-accounts — Payout accounts awaiting review
- Screens: AD-19 (account review list) · Requirements: FR-PAY-020, F-05, Q-28
- Policy: `Staff:payouts.manage` · Resource check: none
- Idempotency: not needed · Concurrency: n/a (`etag` per row) · Audit: no
- Request: `?status=PendingReview|Active|Rejected|Replaced&holderNameMismatch=true&providerId=&page=&pageSize=` (default `PendingReview`, oldest first)
- Response 200: `{ "items": [ { "payoutAccountPublicId": "0193a2c5-…", "provider": { "providerPublicId": "0193a0c1-…", "displayName": "Hari T.", "type": "Individual" }, "verifiedLegalName": "Hari Thapa", "method": "BankTransfer", "accountHolderName": "Hari B. Thapa", "bankOrWalletName": "Nabil Bank", "branchName": "Kupondole", "accountNumberMasked": "•••• 9035", "holderNameMismatch": true, "status": "PendingReview", "submittedAtUtc": "2026-11-30T04:10:00Z", "heldPayoutAmount": 3870, "etag": "AAAAAAAACQE=" } ], "page": 1, "pageSize": 20, "totalCount": 1 }`
  Number always masked (last 4 only).
- Errors: 422. · Side effects: none. · Tables: prv.PayoutAccounts, prv.Providers, prv.WorkerProfiles, prv.CompanyProfiles.
- Tests: OK — newly saved account appears with held amount; full number never in the response; Fail — 403 with only
  `payments.view`.

### POST /admin/payout-accounts/{id}/accept — Accept a payout account after review
- Screens: AD-19 · Requirements: FR-PAY-020, F-05, Q-28
- Policy: `Staff:payouts.manage` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`payout-account.accept`)
- Request: `{ "reason": { "text": "Holder name matches company legal name in English transliteration." } }`
- Response 200: `{ "payoutAccountPublicId": "0193a2c5-…", "status": "Active", "releasedHeldLines": 1 }`
- Errors: 409 `INVALID_STATE_TRANSITION` — not PendingReview; 422.
- Side effects: account `Active`; previous Active → `Replaced`; lines held `AccountUnderReview` become payable in the
  next run (or the current Draft); provider notified "Payout account confirmed".
- Tables: prv.PayoutAccounts, pay.Payouts, com.Notifications, ops.AuditLogs.
- Tests: OK — PendingReview → Active, old account Replaced, held line released; Fail — Active → 409; stale ETag → 412;
  403.

### POST /admin/payout-accounts/{id}/reject — Reject a payout account after review
- Screens: AD-19 · Requirements: FR-PAY-020, F-05, Q-28
- Policy: `Staff:payouts.manage` · Resource check: none
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`payout-account.reject`)
- Request: `{ "reason": { "text": "Account holder name does not match the provider's verified name. Please add an account in your own name." } }` — text shown to the provider.
- Response 200: `{ "payoutAccountPublicId": "0193a2c5-…", "status": "Rejected", "activeAccountKept": true }`
- Errors: 409 `INVALID_STATE_TRANSITION` — not PendingReview; 422.
- Side effects: account `Rejected`; any previous `Active` account stays active and held lines are paid to it in the
  next run; with no Active account, payouts stay held until a new account is accepted; provider notified with the
  reason (P-21 shows it).
- Tables: prv.PayoutAccounts, pay.Payouts, com.Notifications, ops.AuditLogs.
- Tests: OK — rejected → provider sees reason; previous account still used; no account → lines stay Held
  `NoPayoutAccount`; Fail — no reason → 422; already Active → 409; 403.

---

## 13. Admin — reports and audit log

### GET /admin/reports/{report} — Run or export a report
- Screens: AD-13 · Requirements: FR-ADM-008, FR-ADM-013, FR-PAY-012, FR-PAY-014, FR-PAY-015, SRS §10
- Policy: `Staff:reports.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: yes for `format=csv` (`report.export`); no for JSON
- Request: `{report}` ∈ `bookings, revenue-commission, cash-vs-online, refunds, payouts-settlements,
  provider-performance, pilot-metrics`; `?from=2026-11-01&to=2026-11-30&categoryId=&wardId=&municipalityId=&providerType=&format=json|csv`
  Date range required, ≤ 366 days.
- Response 200 (json): `{ "report": "cash-vs-online", "from": "2026-11-01", "to": "2026-11-30", "summary": { "cashBookings": 140, "cashAmount": 301200, "onlineBookings": 72, "onlineAmount": 197550 }, "rows": [ { "date": "2026-11-01", "cashBookings": 4, "cashAmount": 8800, "onlineBookings": 2, "onlineAmount": 5100 } ], "notes": ["Counts start from the date product events were enabled."] }`
  CSV: `text/csv; charset=utf-8`, `Content-Disposition: attachment; filename="cash-vs-online_2026-11-01_2026-11-30.csv"`;
  aggregates only, no phones or addresses; product events counted, never listed per user.
- Errors: 404 — unknown report; 422 `DATE_RANGE_INVALID`.
- Side effects: audit on export. · Tables: bkg.*, pay.*, trs.Cases, trs.Reviews, ops.ProductEvents.
- Tests: OK — revenue-commission totals equal ledger PlatformCommission credits for the range; bookings report total
  equals `GET /admin/bookings` with the same filters; CSV has no phone columns; Fail — no dates → 422; 403.

### GET /admin/audit-logs — Audit log (non-personal filters)
- Screens: AD-14 · Requirements: FR-ADM-007, NFR-SEC-004, NFR-SEC-006
- Policy: `Staff:audit.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: yes (`audit.view` — viewing the log is logged, AD-14)
- Request: `?actorId=&action=kyc.approve&targetType=Booking&targetId=WM-10234&from=2026-11-24&to=2026-11-30&page=&pageSize=` (date range required)
- Response 200: `{ "items": [ { "auditId": "553201", "occurredAtUtc": "…", "actor": { "name": "Anita Admin", "role": "Admin" }, "action": "booking.cancel", "target": { "type": "Booking", "id": "WM-10234" }, "ipAddress": "103.10.x.x", "reasonPreview": "Customer unreachable for 2 hours…" } ], "page": 1, "pageSize": 20, "totalCount": 1 }`
  IPs partly masked in lists; full in detail.
- Errors: 422 `DATE_RANGE_INVALID`. · Side effects: audit row. · Tables: ops.AuditLogs.
- Tests: OK — every sensitive action in this file produces a matching row (action name, actor, IP); no OTPs, tokens,
  document contents or full account numbers in any row; Fail — no dates → 422; 403.

### POST /admin/audit-logs/search — Audit search by IP or free text
- Screens: AD-14 · Requirements: FR-ADM-007, §6
- Policy: `Staff:audit.view` · Resource check: none
- Idempotency: not needed (read) · Concurrency: n/a · Audit: yes (`audit.view`)
- Request: `{ "ipAddress": "103.10.45.12", "q": null, "filters": { "from": "2026-11-24", "to": "2026-11-30" }, "page": 1, "pageSize": 20 }`
- Response 200: as GET list. · Errors: 422. · Side effects: audit. · Tables: ops.AuditLogs.
- Tests: OK — IP never appears in a URL; Fail — 403.

### GET /admin/audit-logs/{id} — Audit entry detail
- Screens: AD-14 · Requirements: FR-ADM-007
- Policy: `Staff:audit.view` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: yes (`audit.view`)
- Request: `{id}` = the audit row's numeric `Id` as a string (`ops.AuditLogs` has no PublicId and isn't in T-01;
  staff-only, append-only — see §20).
- Response 200: full entry: reason code + text, before/after summary (phones/ID numbers masked), correlation ID, IP.
- Errors: 404. · Side effects: audit. · Tables: ops.AuditLogs.
- Tests: OK — before/after shown; Fail — 404; no edit/delete endpoints exist (append-only); 403.

**As built (step 10.5, D-119) — reports:** every report answers `{ report, from, to, summary, columns, rows, notes }`
(`columns` gives the CSV column order). Rows are one per Nepal day, except provider-performance (one per provider
with bookings in the range, name and type only). Reports: bookings (created / completed / cancelled / completed
amount), revenue-commission (platform commission account in the ledger, job value, provider share),
cash-vs-online (completed bookings by payment method), refunds (asked for, approved or done, fault), payouts-settlements
(payouts paid with deductions, cash commission settled), provider-performance, pilot-metrics (product event counts
per day, completed bookings and search-to-booking percent). `format=csv` returns UTF-8 with a byte-order mark;
text starting with = + - @ is prefixed with ' so spreadsheets don't run it. A wrong `format` answers 422.

---

## 14. Admin — settings, areas and reason codes

All timers are settings (UX-37, FR-ADM-012). Changes apply to new items only — items copy the value they used.

### GET /admin/settings — System settings
- Screens: AD-15 · Requirements: FR-ADM-005, FR-ADM-012
- Policy: `Staff:settings.manage` · Resource check: none
- Idempotency: not needed · Concurrency: n/a (`ETag` per group) · Audit: no
- Response 200: `{ "groups": [ { "group": "booking", "etag": "\"g-booking-12\"", "items": [ { "key": "booking.response-window.same-day-minutes", "value": "30", "valueType": "int", "min": 5, "max": 240, "unit": "minutes", "lastChanged": { "by": "Anita Admin", "atUtc": "…" } }, { "key": "completion.followup-hours", "value": "48", "valueType": "int", "min": 12, "max": 168, "unit": "hours" } ] }, { "group": "payouts", "etag": "\"g-payouts-3\"", "items": [ { "key": "payout.weekday", "value": "Friday", "valueType": "string", "unit": "weekday (period Friday–Thursday)" } ] }, { "group": "staff", "etag": "\"g-staff-2\"", "items": [ { "key": "staff.lockout-failures", "value": "5", "valueType": "int" }, { "key": "staff.lockout-minutes", "value": "15", "valueType": "int" }, { "key": "staff.password-link-hours", "value": "24", "valueType": "int" }, { "key": "staff.password-min-length", "value": "12", "valueType": "int" } ] } ], "readOnly": [ { "key": "support.hours", "value": "09:00–18:00 daily" }, { "key": "retention.*", "value": "Depends on OD-09" }, { "key": "sms.gateway", "value": "Depends on OD-15" }, { "key": "payments.online-provider", "value": "Depends on OD-03b" } ] }`
  Keys from `ops.SystemSettings` (SCHEMA_TABLES §11). Allowed ranges are server-defined.
- Errors: none specific. · Side effects: none. · Tables: ops.SystemSettings.
- Tests: OK — every timer listed in UX-37 present; Fail — 403.

### PUT /admin/settings — Save one settings group
- Screens: AD-15 · Requirements: FR-ADM-005, FR-ADM-012, UX-37
- Policy: `Staff:settings.manage` · Resource check: none
- Idempotency: required · Concurrency: If-Match required (group ETag) · Audit: yes (`settings.change`, old → new)
- Request: `{ "group": "booking", "changes": [ { "key": "booking.response-window.same-day-minutes", "value": "45" } ], "reason": { "text": "Pilot feedback: providers need more time to respond." } }`
- Response 200: group with new values and `ETag`; `appliesTo: "new items only"`.
- Errors: 422 `SETTING_OUT_OF_RANGE`; 422 — unknown or read-only key; 422 — `quote.validity-default-days` >
  `quote.validity-max-days`; 412.
- Side effects: temporal history; caches refreshed; existing items keep their copied values.
- Tables: ops.SystemSettings, ops.AuditLogs.
- Tests: OK — **booking created before the change keeps `ResponseDueAtUtc` from 30 min; new booking uses 45 min**;
  Fail — value outside range → 422; read-only key → 422; stale ETag → 412; 403.

### GET /admin/areas — Area tree with counts
- Screens: AD-15 · Requirements: FR-GEO-003, D-021
- Policy: `Staff:settings.manage` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?parentType=District|Municipality&parentId=&q=` (place names, not personal data).
- Response 200: `{ "items": [ { "type": "Ward", "id": 3012, "name": "Lalitpur Metropolitan City, Ward 3", "isEnabled": true, "approvedProvidersCovering": 14, "openBookings": 5 } ] }`
- Errors: 404 — unknown parent. · Side effects: none. · Tables: geo.*, prv.ProviderServiceAreas, bkg.Bookings.
- Tests: OK — municipality children listed; Fail — 403.

### POST /admin/areas/disable — Disable wards (single or whole municipality)
- Screens: AD-15 · Requirements: FR-GEO-003, FR-CUS-003, FR-TRS-007, UX-23
- Policy: `Staff:settings.manage` · Resource check: none
- Idempotency: required · Concurrency: n/a (state per ward) · Audit: yes (`area.disable`)
- Request: `{ "wardIds": [3012], "municipalityId": null, "reason": { "text": "Road closure; pausing new bookings for two weeks." } }` — one of `wardIds` or `municipalityId`.
- Response 200: `{ "disabled": 1, "activeBookingsContinuing": 5, "bookingsDrillDown": { "resource": "bookings", "query": "wardId=3012&active=true" } }`
- Errors: 422 — neither/both selectors; 404 — unknown ward.
- Side effects: `Wards.IsEnabled=0` (temporal); no new addresses/bookings there; existing bookings continue; customers
  with active bookings notified.
- Tables: geo.Wards, bkg.Bookings, com.Notifications, ops.AuditLogs.
- Tests: OK — new booking address in that ward rejected; existing bookings unaffected; Fail — no reason → 422; 403.

### POST /admin/areas/enable — Enable wards
- Screens: AD-15 · Requirements: FR-GEO-003
- Policy: `Staff:settings.manage` · Resource check: none
- Idempotency: required · Concurrency: n/a · Audit: yes (`area.enable`)
- Request: `{ "wardIds": [3012], "municipalityId": null, "reason": { "text": "Road reopened." } }`
- Response 200: `{ "enabled": 1 }` · Errors: 422; 404.
- Side effects: `IsEnabled=1`. · Tables: geo.Wards, ops.AuditLogs.
- Tests: OK — ward selectable again; Fail — 403.

### GET /admin/reason-codes — Reason lists
- Screens: AD-15 Reason lists (not yet in the screen spec — §20) · Requirements: D-029 (admin-editable lists), DESIGN_SYSTEM §5.7, T-16
- Policy: `Staff:settings.manage` · Resource check: none
- Idempotency: not needed · Concurrency: n/a (`etag` per item) · Audit: no
- Request: `?listCode=admin-cancel&includeInactive=true`
- Response 200: `{ "items": [ { "listCode": "admin-cancel", "code": "customer-not-reachable", "labelEn": "Customer not reachable", "labelNe": "ग्राहक सम्पर्कमा आउनुभएन", "requiresText": true, "isCustomerCaused": true, "isActive": true, "sortOrder": 3, "etag": "…" } ] }`
- Errors: 422 — unknown list. · Side effects: none. · Tables: ops.ReasonCodes.
- Tests: OK — all fourteen lists available (incl. v1.1 `quote-reject`, `message-report`, `company-member-unavailable`,
  `support-escalation`, T-16); Fail — 403.

### POST /admin/reason-codes — Add a reason
- Screens: AD-15 Reason lists (not yet in the screen spec — §20) · Requirements: D-029, T-16
- Policy: `Staff:settings.manage` · Resource check: none
- Idempotency: required · Concurrency: n/a · Audit: yes (`reason-code.create`)
- Request: `{ "listCode": "customer-cancel", "code": "found-another-provider", "labelEn": "Found another provider", "labelNe": "अर्को सेवा प्रदायक भेटियो", "requiresText": false, "isCustomerCaused": null, "sortOrder": 6 }`
  Both labels required (≤ 150); `isCustomerCaused` only for `admin-cancel`.
- Response 201: the reason. · Errors: 409 `DUPLICATE_CODE`; 422.
- Side effects: shown in the apps' pickers. · Tables: ops.ReasonCodes, ops.AuditLogs.
- Tests: OK — appears in the public list; Fail — duplicate → 409; missing Nepali label → 422; 403.

### PUT /admin/reason-codes/{listCode}/{code} — Edit or deactivate a reason
- Screens: AD-15 Reason lists (not yet in the screen spec — §20) · Requirements: D-029, T-10, T-16
- Policy: `Staff:settings.manage` · Resource check: none
- Idempotency: required · Concurrency: If-Match required (ETag from `UpdatedAtUtc`; table has no RowVersion, T-10) · Audit: yes (`reason-code.update`)
- Request: `{ "labelEn": "…", "labelNe": "…", "requiresText": true, "isCustomerCaused": true, "isActive": false, "sortOrder": 3 }` — `code` is never changed (history refers to it).
- Response 200: the reason. · Errors: 412; 422; 404.
- Side effects: inactive codes hidden from pickers; past records keep the code.
- Tables: ops.ReasonCodes, ops.AuditLogs.
- Tests: OK — deactivated reason not offered but still shown on old bookings; Fail — stale ETag → 412; 403.

**As built (step 10.5, D-119):** settings items also return `description` and `defaultValue`; the group ETag is a
hash of the group's saved values and their change times. Groups: booking, quotes, sign-in, staff, providers
(including upload links) and trust (the fraud rule limits). Values are whole numbers; a key from another group answers
422 `WRONG_GROUP`, a read-only one `READ_ONLY`, an unknown one `UNKNOWN_KEY`. Saved values take effect at once
on this server and within a minute on others; anything already made keeps the value it copied. Read-only list: review,
dispute, chat and no-show windows, payout weekday, support hours, retention (OD-09), SMS gateway (OD-15), online
payment provider (OD-03b). Areas: without a parent the list gives districts; a district gives its municipalities
(enabled if any ward is, with ward counts); a municipality gives its wards. Area changes answer 404 when any ward is
unknown; customers with active bookings in a disabled ward get an in-app notice that their booking carries on.
Reason codes: the item ETag is a hash of the reason's fields and change time; `code` must be lower-case words with
hyphens (≤ 50); a new reason goes last unless `sortOrder` is given; `isCustomerCaused` on another list answers 422
`NOT_ALLOWED`.

---

## 15. Admin — staff and permissions

UX-32 / FR-AUTH-014 safeguards: no one changes their own permissions, deactivates or resets themselves (DB CHECK
`GrantedByUserId <> UserId` + app checks), and the last active holder of `staff.manage` can't lose it. Support
agents get the fixed set `cases.assigned`, `bookings.view-limited`, `chat.read-for-assigned-case`. Staff login,
`GET /auth/staff/password-links/{token}` and `POST /auth/staff/password` are in `API_AUTH_CATALOG_PROVIDERS.md`.
Links issued here (T-02, F-03): one `idn.StaffPasswordLinks` row (`Purpose` `SetUp` | `Reset`, token hash only,
expires after `staff.password-link-hours` = 24 h, single use); issuing a new link invalidates the staff member's
earlier unused links. The password itself must meet `staff.password-min-length` (12). Login lockout after
`staff.lockout-failures` (5) wrong passwords for `staff.lockout-minutes` (15) is shown read-only here
(`lockedUntilUtc`); it ends on its own.

### GET /admin/permissions — Permission catalogue
- Screens: AD-16 · Requirements: FR-ADM-009
- Policy: `Staff:staff.manage` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Response 200: `{ "items": [ { "code": "kyc.review", "description": "Review and decide verification applications", "group": "Verification", "role": "Admin" }, { "code": "cases.assigned", "description": "Work on cases assigned to me", "group": "Cases", "role": "SupportAgent" } ] }`
- Errors: none. · Side effects: none. · Tables: idn.Permissions.
- Tests: OK — 25 codes from SCHEMA_TABLES; Fail — 403.

### GET /admin/staff — Staff list
- Screens: AD-16 · Requirements: FR-ADM-009
- Policy: `Staff:staff.manage` · Resource check: none
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?role=Admin|SupportAgent&status=Active|Deactivated&page=&pageSize=`
- Response 200: `{ "items": [ { "userPublicId": "0192ff10-3a4b-7c5d-8e9f-0a1b2c3d4e5f", "name": "Anita Admin", "email": "anita@company.example", "role": "Admin", "permissions": ["dashboard.view", "kyc.review", "staff.manage"], "status": "Active", "lastLoginAtUtc": "…", "lockedUntilUtc": null, "passwordSetupPending": false, "isMe": true } ], "page": 1, "pageSize": 20, "totalCount": 4 }`
- Errors: none specific. · Side effects: none. · Tables: idn.Users, idn.UserRoles, idn.StaffPermissions.
- Tests: OK — caller always listed with `isMe`; Fail — 403.

### POST /admin/staff — Create a staff account
- Screens: AD-16 · Requirements: FR-ADM-009, FR-AUTH-008, FR-AUTH-014, UX-33
- Policy: `Staff:staff.manage` · Resource check: none
- Idempotency: required · Concurrency: n/a · Audit: yes (`staff.create`)
- Request: `{ "fullName": "Mina Gurung", "email": "mina@company.example", "phoneNumber": "9812345678", "role": "SupportAgent", "permissions": ["cases.assigned", "bookings.view-limited", "chat.read-for-assigned-case"], "reason": { "text": "New support agent starting 1 Dec." } }`
  Admins: ≥ 1 admin permission; support agents: exactly the fixed set.
- Response 201: staff member (no password) + `"setupLinkSentTo": "mina@company.example", "setupLinkExpiresAtUtc": "2026-12-01T10:00:00Z"`.
- Errors: 409 `DUPLICATE_EMAIL` / `DUPLICATE_PHONE`; 422 `ROLE_PERMISSION_MISMATCH`; 422.
- Side effects: `Users` (`IsStaff=1`, `MustChangePassword=1`), role, permissions (`GrantedByUserId` = caller);
  `StaffPasswordLinks` row (`SetUp`, 24 h, T-02); link emailed via outbox (token never logged or returned).
- Tables: idn.Users, idn.UserRoles, idn.StaffPermissions, idn.StaffPasswordLinks, com.OutboxMessages, ops.AuditLogs.
- Tests: OK — support agent with fixed set; set-up link works once within 24 h; Fail — support agent with
  `refunds.approve` → 422; duplicate email → 409; token absent from response and logs; 403.

### GET /admin/staff/{id} — Staff detail with permission history
- Screens: AD-16 · Requirements: FR-ADM-009
- Policy: `Staff:staff.manage` · Resource check: none
- Idempotency: not needed · Concurrency: n/a (`ETag`) · Audit: no
- Response 200: staff fields + `lockedUntilUtc`, `failedLoginCount`, `passwordSetupPending` (unused link and
  `MustChangePassword`) + `permissionHistory` (granted/revoked by, when) + `openAssignedCases`.
- Errors: 404. · Side effects: none. · Tables: idn.Users, idn.StaffPermissions, trs.Cases.
- Tests: OK — history from StaffPermissions; Fail — non-staff user id → 404; 403.

### PUT /admin/staff/{id} — Edit name, phone and permissions
- Screens: AD-16 · Requirements: FR-ADM-009, FR-AUTH-014, UX-32
- Policy: `Staff:staff.manage` · Resource check: not the caller
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`staff.update`, added/removed permissions)
- Request: `{ "fullName": "Mina Gurung", "phoneNumber": "9812345678", "permissions": ["cases.assigned", "bookings.view-limited", "chat.read-for-assigned-case"], "reason": { "text": "Phone number changed." } }`
- Response 200: staff member + `{ "added": [], "removed": [] }`; applies on the member's next request.
- Errors: 422 `SELF_PERMISSION_CHANGE`; 422 `LAST_STAFF_MANAGER`; 422 `ROLE_PERMISSION_MISMATCH`; 412.
- Side effects: revoked permissions get `RevokedAtUtc/ByUserId`; new rows for grants.
- Tables: idn.Users, idn.StaffPermissions, ops.AuditLogs.
- Tests: OK — removed permission → member's next call 403; Fail — **editing own permissions → 422
  `SELF_PERMISSION_CHANGE`**; **removing `staff.manage` from the last holder → 422 `LAST_STAFF_MANAGER`**; stale ETag
  → 412; 403.

### POST /admin/staff/{id}/deactivate — Deactivate a staff account
- Screens: AD-16 · Requirements: FR-ADM-009, UX-32
- Policy: `Staff:staff.manage` · Resource check: not the caller
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`staff.deactivate`)
- Request: `{ "reason": { "text": "Contract ended 30 Nov." } }`
- Response 200: `{ "status": "Deactivated", "openCasesNeedingReassignment": 3 }`
- Errors: 422 `SELF_ACTION_NOT_ALLOWED`; 422 `LAST_STAFF_MANAGER`; 409 `ALREADY_IN_STATE`.
- Side effects: `Users.Status=Deactivated`; sessions and refresh tokens revoked; cases stay assigned until reassigned
  (shown on AD-09).
- Tables: idn.Users, idn.UserSessions, idn.RefreshTokens, ops.AuditLogs.
- Tests: OK — sessions end immediately; Fail — self → 422; last `staff.manage` holder → 422; 403.

### POST /admin/staff/{id}/reactivate — Reactivate a staff account
- Screens: AD-16 · Requirements: FR-ADM-009
- Policy: `Staff:staff.manage` · Resource check: not the caller
- Idempotency: required · Concurrency: If-Match required · Audit: yes (`staff.reactivate`)
- Request: `{ "reason": { "text": "Rehired for December." } }`
- Response 200: `{ "status": "Active", "setupLinkSentTo": "mina@company.example" }`
- Errors: 409 `ALREADY_IN_STATE`; 422.
- Side effects: active; new `SetUp` link (24 h, T-02); old unused links invalidated. · Tables: idn.Users,
  idn.StaffPasswordLinks, com.OutboxMessages, ops.AuditLogs.
- Tests: OK — can sign in after set-up; Fail — active → 409; 403.

### POST /admin/staff/{id}/reset-password — Send a password reset link
- Screens: AD-16 · Requirements: FR-AUTH-014, UX-33, F-03, T-02
- Policy: `Staff:staff.manage` · Resource check: not the caller
- Idempotency: required · Concurrency: n/a · Audit: yes (`staff.reset-password`)
- Request: `{ "reason": { "text": "Staff member forgot password after phone change." } }`
- Response 200: `{ "resetLinkSentTo": "mina@company.example", "resetLinkExpiresAtUtc": "2026-12-01T10:30:00Z", "sessionsEnded": 2 }`
- Errors: 422 `SELF_ACTION_NOT_ALLOWED`; 409 `INVALID_STATE_TRANSITION` — deactivated account.
- Side effects: `MustChangePassword=1`; sessions and refresh tokens revoked; `StaffPasswordLinks` row (`Reset`, 24 h),
  earlier unused links invalidated; link emailed. Lockout (`LockedUntilUtc`) is not changed by a reset. Admin never
  sees a password or token.
- Tables: idn.Users, idn.StaffPasswordLinks, idn.UserSessions, idn.RefreshTokens, com.OutboxMessages, ops.AuditLogs.
- Tests: OK — sessions end, link sent, earlier link no longer works; Fail — own account → 422; 403.

---

**As built (step 10.1, D-115):** create and edit answers nest the staff member under `staff`; links go by email
through the outbox (wiped after sending), and without an email service these calls answer 503 (KI-046); the whole
edit of your own account is refused. Audit list: date range at most 92 days; `audit.view` rows never store the IP
or words searched for.

---

## 16. Support agent

Policy `Support` (= `Staff:cases.assigned`) + case-scoped: an agent only ever sees cases assigned to them; anything
else → 404 (D-018). Agents gather information and recommend; they never resolve, refund, cancel, complete or restrict
(FR-DSP-006). Completion follow-up cases (UX-31) arrive here 48 h after `WorkSubmitted`; the agent contacts the
customer through `request-info` (no phone numbers in the limited view) and escalates with "Needs manual completion".
`NoShow` cases are worked like disputes (FR-DSP-015, Q-35) and appear in every filter.

### GET /support/cases — My assigned cases
- Screens: SP-01 · Requirements: FR-ADM-006, FR-DSP-008, FR-DSP-011, FR-DSP-015, D-023
- Policy: `Support` · Resource check: case-scoped (assigned to caller)
- Idempotency: not needed · Concurrency: n/a · Audit: no
- Request: `?tab=needs-response|awaiting-information|recommended|closed&type=Complaint|Dispute|ContactSupport|CompletionFollowUp|NoShow&sla=OnTime|AtRisk|Overdue&from=&to=&page=&pageSize=&sort=firstResponseDueAtUtc:asc`
  (`assigned=me` from the spec is implicit.)
- Response 200: `{ "items": [ { "casePublicId": "0193a8e2-…", "caseNumber": "CS-1050", "type": "CompletionFollowUp", "bookingNumber": "WM-10234", "raisedBy": { "role": "System", "firstName": null }, "status": "Open", "firstResponseDueAtUtc": "…", "resolutionDueAtUtc": "…", "slaStatus": "AtRisk", "lastUpdateAtUtc": "…" } ], "page": 1, "pageSize": 20, "totalCount": 3 }`
- Errors: 422. · Side effects: none. · Tables: trs.Cases.
- Tests: OK — only own cases; system follow-up case appears after 48 h; Fail — admin without `cases.assigned` → 403;
  another agent's case never listed.

### GET /support/cases/{id} — Case detail with limited booking view
- Screens: SP-02 · Requirements: FR-ADM-006, FR-DSP-003, NFR-SEC-003, D-018, UX Part 2 (SP-02 field list)
- Policy: `Support` (+ `Staff:bookings.view-limited` for the `booking` block) · Resource check: case-scoped
- Idempotency: not needed · Concurrency: n/a · Audit: yes (`case.view`)
- Response 200:
```json
{
  "casePublicId": "0193a8e1-2a3b-7c4d-8e5f-6a7b8c9d0e1f", "caseNumber": "CS-1042", "type": "Dispute", "status": "UnderReview",
  "category": "Work quality", "description": "Tap still leaks after repair.", "evidenceFileIds": ["0193a8e5-…"],
  "sla": { "firstResponseDueAtUtc": "2026-11-29T08:00:00Z", "resolutionDueAtUtc": "2026-12-02T12:15:00Z", "slaStatus": "OnTime" },
  "paymentsPaused": true,
  "booking": {
    "service": "Kitchen tap replacement", "status": "Disputed", "slotStartUtc": "2026-11-27T05:00:00Z",
    "area": "Lalitpur Metropolitan City, Ward 3", "customer": "Sita S.", "provider": { "displayName": "Hari T.", "type": "Individual" }, "memberFirstName": null,
    "timeline": [ { "status": "WorkSubmitted", "atUtc": "2026-11-27T07:30:00Z", "actorRole": "IndividualWorker" } ],
    "quotes": [ { "versionNo": 1, "total": 1800, "approved": true, "atUtc": "2026-11-26T10:00:00Z" } ],
    "payment": { "method": "Online", "status": "Paid", "amount": 1800 },
    "workSubmittedAtUtc": "2026-11-27T07:30:00Z"
  },
  "activity": [ { "kind": "PartyReply", "fromRole": "Customer", "body": "Video attached.", "atUtc": "…" } ],
  "chatAvailable": true,
  "allowedActions": ["addNote", "requestInfo", "recommend", "escalate"]
}
```
  Never sent: phone numbers, full address, KYC data, documents, other bookings of the parties. `booking` is null for
  ContactSupport cases.
- Errors: 404 — not assigned to caller (or doesn't exist).
- Side effects: audit. · Tables: trs.Cases, trs.CaseMessages, bkg.Bookings (projection), bkg.BookingStatusHistory,
  bkg.QuoteVersions, pay.Payments.
- Tests: OK — response contains only the SP-02 fields (schema snapshot test: no `phone`, `addressText`, `documents`
  keys); Fail — **case assigned to another agent → 404 (not 403)**; case reassigned away mid-session → 404; 403 for
  non-support staff.

### GET /support/cases/{id}/chat — Read booking chat for an assigned dispute/complaint case
- Screens: SP-02 · Requirements: D-018, FR-ADM-011, NFR-PRV-003
- Policy: `Support` + `Staff:chat.read-for-assigned-case` · Resource check: case-scoped; type Dispute or Complaint with a booking
- Idempotency: not needed · Concurrency: n/a · Audit: yes (`chat.access`, every call)
- Request: `?cursor=&limit=50`
- Response 200: as `GET /admin/cases/{id}/chat` (read-only, reported messages flagged, access notice).
- Errors: 404 — not assigned, or `CHAT_NOT_AVAILABLE` for ContactSupport/CompletionFollowUp/NoShow.
- Side effects: audit per access. · Tables: com.Messages, com.Conversations, ops.AuditLogs.
- Tests: OK — assigned dispute → messages + audit row; Fail — **unassigned case → 404**; follow-up case → 404;
  missing `chat.read-for-assigned-case` → 403.

### POST /support/cases/{id}/notes — Add an internal note
- Screens: SP-02 · Requirements: FR-ADM-006
- Policy: `Support` · Resource check: case-scoped
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "body": "Customer says leak started the same evening." }` (1–2,000)
- Response 201: `{ "notePublicId": "0193af70-…", "createdAtUtc": "…" }` (`CaseMessages.PublicId`, T-01)
- Errors: 409 `CASE_CLOSED`; 422. · Side effects: `CaseMessages` Internal. · Tables: trs.CaseMessages.
- Tests: OK — visible to admins on AD-10, not to parties; Fail — closed case → 409; not assigned → 404.

### POST /support/cases/{id}/request-info — Ask a party for information
- Screens: SP-02 · Requirements: FR-DSP-005, D-023, UX-31
- Policy: `Support` · Resource check: case-scoped
- Idempotency: required · Concurrency: state check · Audit: yes (`case.request-info`)
- Request: `{ "to": "Customer", "message": "Is the work on WM-10234 finished? If yes, please confirm completion in the app.", "dueDate": "2026-12-01" }`
  `to`: `Customer` | `Provider` | `Both` (ContactSupport: the requester only); message 10–1,000; `dueDate` optional,
  today or later.
- Response 200: `{ "status": "AwaitingInformation", "infoRequestDueAtUtc": "2026-12-01T12:15:00Z", "firstResponseRecorded": true }`
- Errors: 409 `CASE_CLOSED`; 422.
- Side effects: `CaseMessages` (`Parties`); `Cases.InfoRequestDueAtUtc` (T-05); party notified; first reply sets `FirstRespondedAtUtc` (D-023). Parties
  reply via `POST /cases/{id}/messages` (bookings file).
- Tables: trs.Cases, trs.CaseMessages, com.Notifications, ops.AuditLogs.
- Tests: OK — first response SLA met; Fail — ContactSupport with `to: Provider` → 422; not assigned → 404.

### POST /support/cases/{id}/recommend — Recommend an outcome to admins
- Screens: SP-02 · Requirements: FR-DSP-006, FR-DSP-012, FR-DSP-015, FR-PAY-017, UX-22, Q-23, Q-24
- Policy: `Support` · Resource check: case-scoped; type Dispute, Complaint or NoShow
- Idempotency: required · Concurrency: n/a (append-only) · Audit: yes (`case.recommend`)
- Request: `{ "outcomes": [ { "outcome": "PartialRefund", "amount": 800, "faultParty": "Provider" }, { "outcome": "ProviderPenalty" } ], "reasoning": "Photos confirm the new fitting leaks; provider declined rework." }`
  Same rules as resolve: `PriceReduction` before payment, refunds only after payment, `faultParty` on money
  outcomes; amount ≤ amount paid (refund) or < amount due (reduction); reasoning required.
- Response 201: `{ "createdAtUtc": "…" }` (recommendations are listed on the case; `CaseRecommendations` has no PublicId)
- Errors: 422 `OUTCOMES_INVALID`; 422 `OUTCOME_NOT_APPLICABLE`; 422 `REFUND_EXCEEDS_REFUNDABLE`; 409 `CASE_CLOSED`.
- Side effects: `CaseRecommendations` row shown on AD-10/AD-11; no booking or money change.
- Tables: trs.CaseRecommendations, ops.AuditLogs.
- Tests: OK — stored, booking/payments unchanged; price reduction recommended on an unpaid Disputed booking; Fail —
  NoAction + refund → 422; refund on unpaid booking → 422; refund > paid → 422; not assigned → 404; agent calling
  `/admin/cases/{id}/resolve` → 403.

### POST /support/cases/{id}/escalate — Escalate a case to an admin
- Screens: SP-02 · Requirements: FR-ADM-006, D-015, UX-31
- Policy: `Support` · Resource check: case-scoped
- Idempotency: required · Concurrency: n/a · Audit: yes (`case.escalate`)
- Request: `{ "reason": { "code": "needs-manual-completion", "text": "Customer confirmed by message that work is complete but can't open the app." } }`
  Reason list `support-escalation` (T-16): `needs-refund-decision`, `needs-manual-completion`, `safety-concern`,
  `needs-account-action`, `other`.
- Response 200: `{ "escalated": true, "escalatedAtUtc": "…" }`
- Errors: 409 `CASE_CLOSED`; 409 `ALREADY_IN_STATE` — already escalated; 422.
- Side effects: `Cases.EscalatedAtUtc` (T-05) → AD-09 "Escalated by support"; reason + note as an internal
  `CaseMessages` row; admins with `disputes.view` notified; case stays assigned.
- Tables: trs.Cases, trs.CaseMessages, ops.AuditLogs, com.Notifications.
- Tests: OK — shows in admin escalated tab; Fail — code outside `support-escalation` → 422; no reason → 422; not
  assigned → 404.

**As built (step 10.3, D-117):** escalation notifies no admin yet (staff have no notification list, KI-048); the
escalated tab shows it. Recommendations use the same outcome rules as resolve (a refund on an unpaid booking is 422
`OUTCOME_NOT_APPLICABLE`).

---

## 17. Endpoint index

140 endpoints (v0.1: 138; v0.2 adds `GET /admin/payout-accounts` and `POST /admin/payout-accounts/{id}/reject`, and
makes `…/accept` final). Idempotency "required" = `Idempotency-Key` header (§7); "natural" = duplicates absorbed by a
unique provider reference. Audit "yes" = `ops.AuditLogs` row (§0). `{id}` is always a publicId except where §0 says
otherwise.

| Method | Path | Policy / permission | Idempotency | Audit | Screens |
|---|---|---|---|---|---|
| GET | `/bookings/{id}/payment` | `Customer` (also allowed while Restricted/Suspended) | — | no | C-19, C-15 |
| PUT | `/bookings/{id}/payment-method` | `Customer` (also Restricted/Suspended for outstanding amounts) | — | no | C-19, C-08, C-15 |
| POST | `/payments/initiate` | `Customer` (also Restricted/Suspended) | required | no | C-19 |
| POST | `/payments/{id}/verify` | `Customer` (also Restricted/Suspended) | required | no | C-19 (return from provider, "Check again") |
| POST | `/payments/webhook/{provider}` | `Anonymous` + provider signature/secret check | natural (unique ref) | no | none (server-to-server) |
| POST | `/bookings/{id}/cash/record` | `ProviderWorker` | required | no | P-16, P-13 |
| POST | `/bookings/{id}/cash/confirm` | `Customer` (also Restricted/Suspended) | required | no | C-19 (also C-18 via `confirm-completion` in the bookings file) |
| GET | `/bookings/{id}/receipt` | `Customer` | — | no | C-20, C-19 |
| GET | `/provider/earnings` | `Provider` | — | no | P-17 |
| GET | `/provider/earnings/summary` | `Provider` | — | no | P-17, P-21, P-10 banner |
| GET | `/provider/payouts` | `Provider` | — | no | P-21 |
| GET | `/provider/payouts/{id}` | `Provider` | — | no | P-21 (detail sheet), CO-07 |
| GET | `/provider/payout-account` | `Provider` | — | no | P-21, CO-07 |
| PUT | `/provider/payout-account` | `Provider` | required | no | P-21 |
| GET | `/company/earnings` | `CompanyAdmin` | — | no | CO-07 |
| GET | `/company/reports` | `CompanyAdmin` | — | no | CO-07 (Reports tab) |
| GET | `/admin/dashboard` | `Staff:dashboard.view` | — | no | AD-01 |
| GET | `/admin/kyc-applications` | `Staff:kyc.review` | — | no | AD-02 |
| POST | `/admin/kyc-applications/search` | `Staff:kyc.review` | — | no | AD-02 |
| GET | `/admin/kyc-applications/{id}` | `Staff:kyc.review` | — | yes | AD-03 |
| POST | `/admin/kyc-applications/{id}/start-review` | `Staff:kyc.review` | required | yes | AD-03 |
| POST | `/admin/kyc-applications/{id}/checks` | `Staff:kyc.review` | required | yes | AD-03 (checklist aids) |
| POST | `/admin/kyc-applications/{id}/approve` | `Staff:kyc.review` | required | yes | AD-03 |
| POST | `/admin/kyc-applications/{id}/reject` | `Staff:kyc.review` | required | yes | AD-03 |
| POST | `/admin/kyc-applications/{id}/request-changes` | `Staff:kyc.review` | required | yes | AD-03 |
| POST | `/admin/providers/{id}/badges` | `Staff:kyc.review` | required | yes | AD-03 ("Record skill check", per category) |
| POST | `/admin/providers/{id}/badges/{badgeId}/revoke` | `Staff:kyc.review` | required | yes | AD-03, AD-07 |
| GET | `/admin/catalog/categories` | `Staff:catalog.manage` | — | no | AD-04 |
| POST | `/admin/catalog/categories` | `Staff:catalog.manage` | required | yes | AD-04 |
| PUT | `/admin/catalog/categories/{id}` | `Staff:catalog.manage` | required | yes | AD-04 |
| PUT | `/admin/catalog/categories/order` | `Staff:catalog.manage` | required | yes | AD-04 |
| POST | `/admin/catalog/categories/{id}/activate` | `Staff:catalog.manage` | required | yes | AD-04 |
| POST | `/admin/catalog/categories/{id}/deactivate` | `Staff:catalog.manage` | required | yes | AD-04 |
| GET | `/admin/catalog/services` | `Staff:catalog.manage` | — | no | AD-05 |
| GET | `/admin/catalog/services/{id}` | `Staff:catalog.manage` | — | no | AD-05 |
| POST | `/admin/catalog/services` | `Staff:catalog.manage` | required | yes | AD-05 |
| PUT | `/admin/catalog/services/{id}` | `Staff:catalog.manage` | required | yes | AD-05 |
| PUT | `/admin/catalog/services/order` | `Staff:catalog.manage` | required | yes | AD-05 |
| POST | `/admin/catalog/services/{id}/activate` | `Staff:catalog.manage` | required | yes | AD-05 |
| POST | `/admin/catalog/services/{id}/deactivate` | `Staff:catalog.manage` | required | yes | AD-05 |
| GET | `/admin/pricing-rules` | `Staff:pricing.manage` | — | no | AD-06 |
| POST | `/admin/pricing-rules/{serviceId}/preview` | `Staff:pricing.manage` | — | no | AD-06 |
| PUT | `/admin/pricing-rules/{serviceId}` | `Staff:pricing.manage` | required | yes | AD-06 |
| GET | `/admin/commission-rules` | `Staff:pricing.manage` | — | no | AD-06 |
| POST | `/admin/commission-rules` | `Staff:pricing.manage` | required | no | AD-06 |
| GET | `/admin/commission-rules/{categoryId}/history` | `Staff:pricing.manage` | — | no | AD-06 |
| POST | `/admin/users/search` | `Staff:users.view` | — | no | AD-07, AD-12 (flag target) |
| GET | `/admin/users/{id}` | `Staff:users.view` | — | yes | AD-07 |
| POST | `/admin/users/{id}/reveal-phone` | `Staff:users.view` | — | yes | AD-07 |
| POST | `/admin/users/{id}/restrict` | `Staff:users.restrict` | required | yes | AD-07, AD-12 |
| POST | `/admin/users/{id}/suspend` | `Staff:users.restrict` (+ `Staff:bookings.cancel` when `cancelActiveBookings` is true) | required | yes | AD-07, AD-12 |
| POST | `/admin/users/{id}/reactivate` | `Staff:users.restrict` | required | yes | AD-07 |
| POST | `/admin/providers/search` | `Staff:users.view` | — | no | AD-07 |
| GET | `/admin/providers/{id}` | `Staff:users.view` | — | yes | AD-07 |
| POST | `/admin/providers/{id}/suspend` | `Staff:users.restrict` (+ `Staff:bookings.cancel` with `cancelActiveBookings`) | required | yes | AD-07 (provider/company detail) |
| POST | `/admin/providers/{id}/reactivate` | `Staff:users.restrict` | required | yes | AD-07 |
| GET | `/admin/bookings` | `Staff:bookings.view` | — | no | AD-08, AD-01 drill-downs |
| POST | `/admin/bookings/search` | `Staff:bookings.view` | — | no | AD-08 |
| GET | `/admin/bookings/{id}` | `Staff:bookings.view` | — | yes | AD-08 |
| POST | `/admin/bookings/{id}/cancel` | `Staff:bookings.cancel` | required | yes | AD-08 |
| POST | `/admin/bookings/{id}/complete-manual` | `Staff:bookings.complete-manual` | required | yes | AD-08, AD-10 (link) |
| GET | `/admin/cases` | `Staff:disputes.view` | — | no | AD-09, AD-01 |
| POST | `/admin/cases/search` | `Staff:disputes.view` | — | no | AD-09 |
| GET | `/admin/cases/{id}` | `Staff:disputes.view` | — | yes | AD-10, AD-11 |
| GET | `/admin/cases/{id}/evidence` | `Staff:disputes.view` | — | yes | AD-10 |
| GET | `/admin/cases/{id}/chat` | `Staff:disputes.view` | — | yes | AD-10 |
| POST | `/admin/cases/{id}/notes` | `Staff:disputes.view` | required | no | AD-10 |
| POST | `/admin/cases/{id}/request-info` | `Staff:disputes.resolve` | required | yes | AD-10 |
| POST | `/admin/cases/{id}/start-review` | `Staff:disputes.resolve` | required | yes | AD-10 |
| POST | `/admin/cases/{id}/reject` | `Staff:disputes.resolve` | required | yes | AD-10 |
| POST | `/admin/cases/{id}/close` | `Staff:disputes.resolve` | required | yes | AD-10 |
| POST | `/admin/cases/{id}/assign` | `Staff:cases.assign` | required | yes | AD-09, AD-10, AD-16 |
| POST | `/admin/cases/assign` | `Staff:cases.assign` | required | yes | AD-09 |
| POST | `/admin/cases/{id}/resolve/preview` | `Staff:disputes.resolve` | — | no | AD-11 |
| POST | `/admin/cases/{id}/resolve` | `Staff:disputes.resolve` | required | yes | AD-11 |
| GET | `/admin/refunds` | `Staff:payments.view` | — | no | AD-17 (Refunds tab), AD-11 |
| GET | `/admin/refunds/{id}` | `Staff:payments.view` | — | no | AD-11, AD-17 |
| POST | `/admin/refunds/{id}/approve` | `Staff:refunds.approve` | required | yes | AD-11 |
| POST | `/admin/refunds/{id}/decline` | `Staff:refunds.approve` | required | yes | AD-11 |
| POST | `/admin/refunds/{id}/record-manual` | `Staff:refunds.approve` | required | yes | AD-11 |
| GET | `/admin/fraud-flags` | `Staff:fraud.manage` | — | no | AD-12, AD-01 |
| GET | `/admin/fraud-flags/{id}` | `Staff:fraud.manage` | — | no | AD-12 |
| POST | `/admin/fraud-flags` | `Staff:fraud.manage` | required | yes | AD-12, AD-07, AD-08 |
| POST | `/admin/fraud-flags/{id}/notes` | `Staff:fraud.manage` | required | yes | AD-12 |
| POST | `/admin/fraud-flags/{id}/close` | `Staff:fraud.manage` | required | yes | AD-12 |
| GET | `/admin/reviews` | `Staff:reviews.moderate` | — | no | AD-18 |
| POST | `/admin/reviews/search` | `Staff:reviews.moderate` | — | no | AD-18 |
| GET | `/admin/reviews/{id}` | `Staff:reviews.moderate` | — | no | AD-18 |
| POST | `/admin/reviews/{id}/hide` | `Staff:reviews.moderate` | required | yes | AD-18 |
| POST | `/admin/reviews/{id}/unhide` | `Staff:reviews.moderate` | required | yes | AD-18 |
| POST | `/admin/reviews/{id}/reply/hide` | `Staff:reviews.moderate` | required | yes | AD-18 |
| POST | `/admin/reviews/{id}/reply/unhide` | `Staff:reviews.moderate` | required | yes | AD-18 |
| GET | `/admin/payments` | `Staff:payments.view` | — | no | AD-17, AD-07, AD-08 |
| POST | `/admin/payments/search` | `Staff:payments.view` | — | no | AD-17 |
| GET | `/admin/payments/{id}` | `Staff:payments.view` | — | no | AD-17 |
| GET | `/admin/payments/reconciliation` | `Staff:payments.view` | — | no | AD-17, AD-01 |
| POST | `/admin/payments/reconciliation/{exceptionId}/resolve` | `Staff:payments.reconcile` | required | yes | AD-17 |
| GET | `/admin/ledger` | `Staff:payments.view` | — | no | AD-17 |
| GET | `/admin/payouts/runs` | `Staff:payments.view` | — | no | AD-19 |
| POST | `/admin/payouts/runs` | `Staff:payouts.manage` | required | yes | AD-19 |
| GET | `/admin/payouts/runs/{id}` | `Staff:payments.view` | — | no | AD-19 |
| POST | `/admin/payouts/runs/{id}/approve` | `Staff:payouts.manage` | required | yes | AD-19 |
| POST | `/admin/payouts/runs/{id}/lines/{lineId}/record-transfer` | `Staff:payouts.manage` | required | yes | AD-19 |
| POST | `/admin/payouts/runs/{id}/lines/{lineId}/mark-failed` | `Staff:payouts.manage` | required | yes | AD-19 |
| POST | `/admin/payouts/runs/{id}/mark-paid` | `Staff:payouts.manage` | required | yes | AD-19 |
| GET | `/admin/payouts/balances` | `Staff:payments.view` | — | no | AD-19, AD-01 |
| GET | `/admin/payouts/balances/{providerId}` | `Staff:payments.view` | — | no | AD-19 |
| GET | `/admin/payouts/settlements` | `Staff:payments.view` | — | no | AD-19 |
| POST | `/admin/payouts/settlements` | `Staff:payouts.manage` | required | yes | AD-19 |
| GET | `/admin/payouts/recoveries` | `Staff:payments.view` | — | no | AD-19, AD-17 |
| GET | `/admin/payout-accounts` | `Staff:payouts.manage` | — | no | AD-19 (account review list) |
| POST | `/admin/payout-accounts/{id}/accept` | `Staff:payouts.manage` | required | yes | AD-19 |
| POST | `/admin/payout-accounts/{id}/reject` | `Staff:payouts.manage` | required | yes | AD-19 |
| GET | `/admin/reports/{report}` | `Staff:reports.view` | — | yes | AD-13 |
| GET | `/admin/audit-logs` | `Staff:audit.view` | — | yes | AD-14 |
| POST | `/admin/audit-logs/search` | `Staff:audit.view` | — | yes | AD-14 |
| GET | `/admin/audit-logs/{id}` | `Staff:audit.view` | — | yes | AD-14 |
| GET | `/admin/settings` | `Staff:settings.manage` | — | no | AD-15 |
| PUT | `/admin/settings` | `Staff:settings.manage` | required | yes | AD-15 |
| GET | `/admin/areas` | `Staff:settings.manage` | — | no | AD-15 |
| POST | `/admin/areas/disable` | `Staff:settings.manage` | required | yes | AD-15 |
| POST | `/admin/areas/enable` | `Staff:settings.manage` | required | yes | AD-15 |
| GET | `/admin/reason-codes` | `Staff:settings.manage` | — | no | AD-15 Reason lists (not yet in the screen spec — §20) |
| POST | `/admin/reason-codes` | `Staff:settings.manage` | required | yes | AD-15 Reason lists (not yet in the screen spec — §20) |
| PUT | `/admin/reason-codes/{listCode}/{code}` | `Staff:settings.manage` | required | yes | AD-15 Reason lists (not yet in the screen spec — §20) |
| GET | `/admin/permissions` | `Staff:staff.manage` | — | no | AD-16 |
| GET | `/admin/staff` | `Staff:staff.manage` | — | no | AD-16 |
| POST | `/admin/staff` | `Staff:staff.manage` | required | yes | AD-16 |
| GET | `/admin/staff/{id}` | `Staff:staff.manage` | — | no | AD-16 |
| PUT | `/admin/staff/{id}` | `Staff:staff.manage` | required | yes | AD-16 |
| POST | `/admin/staff/{id}/deactivate` | `Staff:staff.manage` | required | yes | AD-16 |
| POST | `/admin/staff/{id}/reactivate` | `Staff:staff.manage` | required | yes | AD-16 |
| POST | `/admin/staff/{id}/reset-password` | `Staff:staff.manage` | required | yes | AD-16 |
| GET | `/support/cases` | `Support` | — | no | SP-01 |
| GET | `/support/cases/{id}` | `Support` (+ `Staff:bookings.view-limited` for the `booking` block) | — | yes | SP-02 |
| GET | `/support/cases/{id}/chat` | `Support` + `Staff:chat.read-for-assigned-case` | — | yes | SP-02 |
| POST | `/support/cases/{id}/notes` | `Support` | required | no | SP-02 |
| POST | `/support/cases/{id}/request-info` | `Support` | required | yes | SP-02 |
| POST | `/support/cases/{id}/recommend` | `Support` | required | yes | SP-02 |
| POST | `/support/cases/{id}/escalate` | `Support` | required | yes | SP-02 |

---

## 18. Error codes used

Codes from `API_CONTRACT.md` §4 used here: `BAD_REQUEST`, `UNAUTHENTICATED`, `TOKEN_EXPIRED`, `FORBIDDEN`,
`ACCOUNT_RESTRICTED`, `PROVIDER_NOT_APPROVED`, `NOT_FOUND`, `INVALID_STATE_TRANSITION`, `UNPAID_FEE_BLOCKS_BOOKING`,
`PRECONDITION_FAILED`, `VALIDATION_FAILED`, `IDEMPOTENCY_KEY_REUSED`, `PRECONDITION_REQUIRED`,
`IDEMPOTENCY_KEY_REQUIRED`, `RATE_LIMITED`, `FILE_TOO_LARGE`, `UNSUPPORTED_FILE_TYPE`, `SERVICE_UNAVAILABLE`.

Codes defined in this file:

| HTTP | Code | When |
|---|---|---|
| 401 | `WEBHOOK_SIGNATURE_INVALID` | Webhook signature/secret check failed |
| 404 | `RECEIPT_NOT_ISSUED` | Item not Paid yet |
| 404 | `PAYOUT_ACCOUNT_MISSING` | Provider has no payout account (also 409 on record-transfer) |
| 404 | `CHAT_NOT_AVAILABLE` | Case type has no chat access (ContactSupport, CompletionFollowUp, NoShow) |
| 409 | `PAYMENT_NOT_DUE` | Online payment before completion (D-010) and no payable fee |
| 409 | `PAYMENT_ALREADY_PAID` | Item already Paid |
| 409 | `PAYMENT_VERIFICATION_PENDING` | An online attempt is still unconfirmed |
| 409 | `PAYMENT_METHOD_IS_CASH` / `PAYMENT_METHOD_IS_ONLINE` | Action doesn't match the item's method |
| 409 | `DISPUTE_OPEN` | Payment, refund, payout or settlement paused by an open dispute (FR-DSP-003) |
| 409 | `CASH_ALREADY_RECORDED` | Cash already recorded for this item |
| 409 | `CASH_NOT_RECORDED` | Customer confirms before the provider recorded |
| 409 | `ALREADY_IN_STATE` | Activate/hide/close/revoke/escalate on a record already in that state |
| 409 | `DUPLICATE_NAME` / `DUPLICATE_CODE` / `DUPLICATE_EMAIL` / `DUPLICATE_PHONE` | Uniqueness conflict |
| 409 | `CATEGORY_INACTIVE` | Activating a service under an inactive category (FR-CAT-011) |
| 409 | `PREVIEW_OUTDATED` | Affected-provider count changed since the preview |
| 409 | `MANUAL_COMPLETE_NOT_ALLOWED` | Not WorkSubmitted, follow-up time not reached, or Disputed |
| 409 | `WRONG_REFUND_METHOD` | Approve on a manual refund or record-manual on an online refund |
| 409 | `PAYOUT_RUN_EXISTS` | Run for that week already exists |
| 409 | `PAYOUT_ACCOUNT_UNDER_REVIEW` | Paying a line whose account is `PendingReview` (FR-PAY-020) |
| 409 | `TOTAL_CHANGED` | Run total differs from the confirmed total |
| 409 | `LINES_PENDING` | Closing a run with Pending lines |
| 409 | `CASE_CLOSED` | Support action on a Resolved/Rejected case |
| 422 | `DATE_RANGE_INVALID` | from > to, range too long, or future dates |
| 422 | `PAYOUT_PERIOD_INVALID` | Run period not Friday–Thursday or not yet ended (FR-PAY-022) |
| 422 | `ACTIVATION_BLOCKED` | `NEPALI_NAME_REQUIRED` and/or `PRICE_RANGE_REQUIRED` (in `errors`) |
| 422 | `NEPALI_NAME_REQUIRED` | Clearing the Nepali name of an active item |
| 422 | `KYC_DOCUMENTS_MISSING` | Required D-013 document slots missing |
| 422 | `APPLICANT_UNDER_18` | Applicant under 18 (D-025) |
| 422 | `SELF_ACTION_NOT_ALLOWED` | Restricting/suspending/deactivating/resetting yourself |
| 422 | `SELF_PERMISSION_CHANGE` | Changing your own permissions (UX-32) |
| 422 | `LAST_STAFF_MANAGER` | Removing/deactivating the last `staff.manage` holder (UX-32) |
| 422 | `ROLE_PERMISSION_MISMATCH` | Admin permission on a support agent, or wrong support set |
| 422 | `SAFETY_CANCEL_REQUIRED` | Safety suspension without cancelling active bookings (UX-23) |
| 422 | `FOLLOW_UP_CASE_REQUIRED` | Manual completion without the booking's follow-up case |
| 422 | `OUTCOMES_INVALID` | NoAction combined, Full + Partial refund, or more than one money outcome |
| 422 | `OUTCOME_NOT_APPLICABLE` | Refund when nothing is paid, or price reduction after payment (FR-DSP-012) — replaces v0.1 `NOTHING_TO_REFUND` |
| 422 | `REFUND_EXCEEDS_REFUNDABLE` | Refund > paid − already refunded (or reduction ≥ amount due) |
| 422 | `NOT_A_SUPPORT_AGENT` | Assigning a case to someone without `cases.assigned` |
| 422 | `WRONG_CASE_TYPE` | Close on a dispute/complaint/no-show (use resolve) |
| 422 | `RESOLUTION_NOT_ALLOWED` | Resolution type doesn't fit the exception type |
| 422 | `AMOUNT_EXCEEDS_OWED` | Settlement > cash commission owed |
| 422 | `SETTING_OUT_OF_RANGE` | Setting value outside allowed range |
| 503 | `PAYMENT_PROVIDER_UNAVAILABLE` | Payment provider not reachable |

---

## 19. Coverage per screen

Renames from the screen specs are listed so app teams can update their drafts.

| Screen | Endpoints here | Renames / notes |
|---|---|---|
| C-19 Payment | `GET /bookings/{id}/payment`, `PUT /bookings/{id}/payment-method` (owned here; bookings file points here), `POST /payments/initiate`, `POST /payments/{id}/verify`, `POST /bookings/{id}/cash/confirm` | cash confirm body gains `purpose` (also covers visit fee, F-09); `Failed` only on confirmed failure + abandon (Q-32) |
| C-20 Receipt | `GET /bookings/{id}/receipt?paymentId=` | `RC-` receipt numbers; cancellation-fee receipts issued (Q-29, T-17) |
| P-16 Record cash (related) | `POST /bookings/{id}/cash/record` | `POST /bookings/{id}/cancellation-fee/cash/record` → same endpoint with `purpose: CancellationFee` |
| P-17 Earnings | `GET /provider/earnings`, `GET /provider/earnings/summary` | next payout = next Friday (Q-30); no commission on fee rows (Q-25) |
| P-21 Payout details | `GET/PUT /provider/payout-account`, `GET /provider/payouts`, `GET /provider/payouts/{id}`, `GET /provider/earnings/summary` | account gains `branchName` (T-05); new/changed accounts `PendingReview`, payouts held (Q-28); `GET /provider/payouts/{id}` added for the detail sheet |
| CO-07 Company earnings | `GET /company/earnings`, `GET /company/reports` | no CSV export (Q-40) |
| AD-01 | `GET /admin/dashboard` | — |
| AD-02 | `GET /admin/kyc-applications`, `POST /admin/kyc-applications/search` | `size` → `pageSize` (§6) |
| AD-03 | `GET /admin/kyc-applications/{id}`, `start-review`, `checks`, `approve`, `reject`, `request-changes`, `POST /admin/providers/{id}/badges`, `…/badges/{badgeId}/revoke` | `GET /admin/documents/{id}/view-link` → `GET /files/{publicId}/view-link` (§10); `POST /admin/providers/{id}/skill-checks` → `POST /admin/providers/{id}/badges`; skill check recorded per **category** (Q-36); any badge revocable |
| AD-04 | categories list/create/edit/order/activate/deactivate | `…/activate\|deactivate` split into two endpoints |
| AD-05 | services list/detail/create/edit/order/activate/deactivate | as AD-04; `whatsIncludedEn/Ne` (T-05); inactive category blocks activation (Q-37) |
| AD-06 | `GET /admin/pricing-rules`, `…/preview`, `PUT /admin/pricing-rules/{serviceId}`, commission list/new/history | `PUT /admin/commission-rules/{categoryId}` → `POST /admin/commission-rules` (new row) |
| AD-07 | users search/detail/reveal-phone/restrict/suspend/reactivate; providers search/detail/suspend/reactivate | `GET /admin/companies/{id}` → `GET /admin/providers/{id}`; provider-level suspend confirmed (Q-38) |
| AD-08 | bookings list/search/detail/cancel/complete-manual | `POST /admin/bookings/{id}/complete` → `…/complete-manual`; photos via `/files/{publicId}/view-link` |
| AD-09 | `GET /admin/cases`, `POST /admin/cases/search`, `…/assign`, `POST /admin/cases/assign` | `/admin/disputes*` → `/admin/cases*` (§15); NoShow in filters (Q-35); escalated tab from `EscalatedAtUtc` |
| AD-10 | case detail, evidence, chat, notes, request-info, start-review, reject, close, assign | as AD-09; reject of a Disputed booking → Completed/AdminManual (Q-27) |
| AD-11 | `…/resolve/preview`, `…/resolve`, refunds list/detail/approve/decline/record-manual | new outcome `PriceReduction` and `faultParty` (Q-23, Q-24); refund status `Declined` (T-08) |
| AD-12 | fraud flags list/detail/create/notes/close | spec statuses "Under review/Closed" → schema `Open/Dismissed/Actioned` |
| AD-13 | `GET /admin/reports/{report}` | report names fixed (§13) |
| AD-14 | audit list/detail, `POST /admin/audit-logs/search` | IP filter moved to POST search body |
| AD-15 | settings get/put, areas list/enable/disable, reason codes | `PUT /admin/areas` → `POST /admin/areas/enable` and `/disable`; reason-list tab to be added to the spec |
| AD-16 | permissions, staff list/create/detail/edit/deactivate/reactivate/reset-password | `…/deactivate\|reactivate` split; password links + lockout shown (T-02) |
| AD-17 | payments list/search/detail, reconciliation list/resolve, ledger, refunds list | "Open a dispute case" resolution removed (F-01 not in MVP); cash mismatch commission on accepted amount (Q-26) |
| AD-18 | reviews list/search/detail, hide, unhide, reply hide/unhide | `hide\|unhide` split |
| AD-19 | payout runs list/create/detail/approve/mark-paid, line record-transfer/mark-failed, balances (+ statement), settlements list/record, recoveries, payout accounts list/accept/reject | Friday–Thursday runs (Q-30); `PartlyFailed` (T-08); account review list + accept/reject added (Q-28) |
| SP-01 | `GET /support/cases` | `assigned=me` parameter dropped (always the caller); NoShow included |
| SP-02 | support case detail, chat, notes, request-info, recommend, escalate | `GET /support/cases/{id}/attachments/{attachmentId}/view-link` → `GET /files/{publicId}/view-link` (case-scoped); escalation list `support-escalation` (T-16) |

Not covered here (other files): staff login A-05, password links and set-password, uploads and view links, public
reason lists, booking actions incl. `confirm-completion`, customer/provider cases and replies.

---

## 20. Resolved questions

All v0.1 questions were answered by the owner (D-035, `API_OPEN_QUESTIONS.md`). Where they apply here:

| v0.1 | Answer | Applied in |
|---|---|---|
| C-1 Staff raising a case for a user (F-01) | Not in the MVP | §9 intro; AD-17 `OpenDisputeCase` removed (§11) |
| C-2 Dispute before payment | Q-23 — price reduction before payment; refunds only for money paid (FR-DSP-012) | §2 L-1p/L-1q; resolve, preview, recommend (`OUTCOME_NOT_APPLICABLE` replaces `NOTHING_TO_REFUND`) |
| C-3 Who bears refunds; commission | Q-24 — fault-based; provider fault: recovered, commission reversed in proportion; platform fault: platform pays, no commission (FR-PAY-017) | §0 Money; §2 L-6a/L-6c; resolve `faultParty`; refunds approve/record-manual; recoveries |
| C-4 Commission on fees | Q-25 — none on cancellation/visit fees; normal on inspection fees (FR-PAY-018) | §0; §2 L-1/L-1v/L-5; earnings; admin cancel |
| C-5 Cash mismatch commission | Q-26 — on the amount the admin accepts (FR-PAY-019) | §2 notes; reconciliation resolve `AcceptCashAmount` |
| C-6 Status after dispute without refund | Q-27 — `Completed`, completion method admin (FR-DSP-013) | §9 intro; case reject; resolve |
| C-7 Payout account review | Q-28 — every new/changed account reviewed before first payout; payouts held (FR-PAY-020) | `PUT /provider/payout-account`; payout runs (`AccountUnderReview`); `GET /admin/payout-accounts`, accept, reject |
| C-8 Receipts | Q-29 + T-17 — cancellation fees get receipts; `RC-10001…` | §1 lifecycle; verify/confirm side effects; `GET /bookings/{id}/receipt` |
| C-9 Provider-level suspend | Q-38 — yes (FR-ADM-014) | `POST /admin/providers/{id}/suspend`, `…/reactivate` |
| C-10 Badges | Q-36 — any badge revocable with reason; skill check per category; failed checks as application checks (FR-TRS-009) | badges grant/revoke |
| C-11 Service under inactive category | Q-37 — blocked (FR-CAT-011) | service activate (`CATEGORY_INACTIVE`) |
| C-12 NoShow cases | Q-35 — resolved like disputes; in all filters (FR-DSP-015) | §9, §16 intros; cases list; resolve; recommend |
| C-13 `Failed` payment status | Q-32 — only on provider-confirmed failure + customer abandons (FR-PAY-024) | §1 lifecycle; verify; payment-method |
| C-14 Refund decline status | T-08 — `Declined` | refunds decline, list |
| C-15 Payout day; run status | Q-30 + T-08 — every Friday for Friday–Thursday; `PartlyFailed` | §12; runs create/list/mark-paid; earnings summary; settings |
| C-16 Reason codes; escalation list | T-16 — `support-escalation` list added (and three others) | escalate; reason-codes (screen still to add — see below) |
| C-17 Admin payment recording | Q-31 — not in the MVP (FR-PAY-023) | §1, §11 intros |
| C-18 Company CSV export | Q-40 — hidden in MVP (FR-ADM-015) | `GET /company/reports` |
| C-19 Missing PublicIds | T-01 | §0 IDs; payouts, runs, accounts, badges, flags, reviews, exceptions, settlements, ledger entries, case messages |
| C-20 Missing columns | T-05 — `WhatsIncludedEn/Ne`, `PayoutAccounts.BranchName`, `Cases.EscalatedAtUtc`, `InfoRequestDueAtUtc` | services; payout account; request-info; escalate; cases list |
| C-21 Missing settings | T-04 — `otp.resend-cooldown-seconds`, `provider.reapply-days` | KYC reject; settings |
| C-22 Platform bank account | T-07 — `PlatformBank` (+ `PlatformRefundExpense` for Q-24) | §2 L-7, L-10, L-1q, L-6c |
| C-23 ETag without RowVersion | T-10 — `UpdatedAtUtc` | §0 Concurrency; reason-codes |
| C-24 Owner of `PUT /bookings/{id}/payment-method` | This file; `API_BOOKINGS_COMMUNICATION.md` only points here | §1 |
| — Staff password links and lockout | T-02 — `idn.StaffPasswordLinks`, 24 h links, 5 failures → 15 min | §0; §15 create/detail/reactivate/reset-password |

Still open after D-035 (not covered by any T/Q answer):
- AD-04 per-category booking type — no column in schema v1.1 (C-20 asked; T-05 didn't add it).
- Fraud-flag notes history (stored in the audit log), penalty details (stored in the resolution note, OD-06b) and a
  reconciliation-run summary/matched count — no tables in v1.1.
- `ops.AuditLogs` has no PublicId and is not in T-01; `GET /admin/audit-logs/{id}` uses the numeric id.
- No screen for editing reason codes (AD-15 tab to be added to the screen spec).
- How "customer abandons" is detected for Q-32 depends on the payment provider's signals (OD-03b).
- A cancelled **inspection** booking charges the inspection fee (FR-CAN-010): treated here as a cancellation fee with
  no commission (FR-PAY-018); Q-25 could also be read as "inspection fee → commission". Owner to confirm.
- "Money already paid" (FR-DSP-012) for cash recorded by the provider but not yet confirmed by the customer is treated
  as paid (refund, not price reduction). Owner to confirm.
- Still Depends on OD-xx: OD-03b (payment provider fields, wallet payouts), OD-04b (fee amounts, tax invoice),
  OD-06b (penalties), OD-09 (retention), OD-15 (SMS).

# API_CONTRACT — Worker Marketplace

| Item | Value |
|---|---|
| Version | 0.1 DRAFT — 2026-11-30 |
| Milestone | Phase 1 / M03 — API contracts |
| Status | IN REVIEW — all questions answered (D-035, D-036); awaiting owner approval. Controllers are not implemented until approved. |
| Based on | SRS v1.3, DATABASE_SCHEMA v1.1 (approved), screen specs v0.2, DECISIONS up to D-035; questions resolved in `API_OPEN_QUESTIONS.md` |
| Detailed endpoints | `API_AUTH_CATALOG_PROVIDERS.md` · `API_BOOKINGS_COMMUNICATION.md` · `API_PAYMENTS_ADMIN_SUPPORT.md` |

This file holds the **rules every endpoint follows**. The three detail files list every endpoint using the template
in §14. Where a detail file and this file disagree, this file wins.

---

## 1. Basics
- **Base URL:** `https://<host>/api/v1/…`. Version in the path; a breaking change creates `/api/v2/`.
- **Format:** JSON, UTF-8, property names in `camelCase`. Enums are strings matching the database values
  (e.g. `"status": "WorkerEnRoute"`).
- **IDs:** resources are identified by `publicId` (GUID string) in URLs and bodies — never the internal numeric `Id`.
  Human references are returned alongside: `bookingNumber` (`WM-10001`), `caseNumber` (`CS-1001`).
- **Dates/times:** ISO 8601 in UTC with `Z` (`2026-11-30T08:45:00Z`). Local dates (days off) as `YYYY-MM-DD`;
  local times (availability) as `HH:mm` in Asia/Kathmandu. Apps convert for display (BS + AD in Nepali mode).
- **Money:** JSON number in NPR with at most 2 decimals (`1500`, `1499.5`). Totals are always calculated by the
  server; request bodies have no total fields, so sending one is rejected as an unknown field (§5, T-13).
- **Phone numbers:** E.164 `+97798XXXXXXXX`. The API accepts `98XXXXXXXX` and normalises it.
- **Anonymous visitors:** optional `X-Anonymous-Id: <uuid>` (made by the app) links logged-out product events (T-11).
- **Language:** `Accept-Language: en` or `ne`. Signed-in users get their saved preference unless the header says
  otherwise. Catalog names come back in the requested language with English fallback (FR-LOC-002).
- **Health checks** (outside `/api`): `GET /health/live`, `GET /health/ready`.
- **OpenAPI:** generated from the code (Swagger UI in Development only) and checked against these documents in CI.

## 2. Authentication
| Client | Access token | Refresh token |
|---|---|---|
| Mobile apps | `Authorization: Bearer <jwt>` | Returned in the body; stored in the device's secure storage (Expo SecureStore) |
| Web apps (customer, provider, admin) | `Authorization: Bearer <jwt>` kept in memory only | `HttpOnly; Secure; SameSite=Strict` cookie on `/api/v1/auth` paths; never readable by JavaScript |

- Access token: JWT, 15 minutes. Claims: `sub` (user publicId), `sid` (session), `role` (active role),
  `perm` (staff permissions), `lang`.
- Refresh token: 30 days (customers/providers), 12 hours (staff). Rotated on every use; reusing an old one revokes
  the whole session family (FR-AUTH-004).
- **Active role:** a user with several roles switches with `PUT /auth/me/active-role`; this issues new tokens.
  Endpoints check the active role, not just "has the role" (FR-AUTH-006).
- **Account status** is checked on every authenticated request (cached ≤ 60 s): `Suspended` blocks everything except
  `GET /auth/me`, viewing the restriction notice, paying outstanding amounts and contacting support; `Restricted`
  blocks creating bookings, accepting jobs and quoting (FR-AUTH-012). Error code `ACCOUNT_RESTRICTED` / `ACCOUNT_SUSPENDED`.
- **Anonymous endpoints** (UX-34): catalog, categories/services, service slots, provider search, provider profile,
  provider reviews, `geo/areas`, `auth/send-otp`, `auth/verify-otp`, `auth/refresh`, `company/invitations/{token}`
  (read-only preview), payment provider webhooks (verified separately, §11).

## 3. Authorization policies
Every endpoint names one policy. Policies are enforced in the API; hiding a button is never the protection (NFR-SEC-002).

| Policy | Who passes |
|---|---|
| `Anonymous` | Anyone |
| `Authenticated` | Any signed-in, non-suspended user |
| `Customer` | Active role Customer |
| `Provider` | Active role IndividualWorker or CompanyAdmin, provider Approved and not suspended (onboarding endpoints use `ProviderApplicant`) |
| `ProviderApplicant` | Signed-in user working on their own provider application |
| `ProviderWorker` | IndividualWorker, CompanyAdmin (if assignable) or CompanyMember — the person doing a job |
| `CompanyAdmin` | Active role CompanyAdmin of an Approved company |
| `CompanyMember` | Active role CompanyMember with an active membership |
| `Staff:<permission>` | Staff user holding that permission (`Staff:kyc.review`, `Staff:refunds.approve`, …; list in SCHEMA_TABLES `idn.Permissions`) |
| `Support` | Staff with `cases.assigned` |

**Resource checks** run after the policy and are part of every endpoint (NFR-SEC-003):
- *Own* — the record belongs to the caller (customer bookings, addresses).
- *Provider-scoped* — the record belongs to the caller's provider (individual) or company; company members only
  see bookings assigned to them (D-016, FR-COM-009).
- *Case-scoped* — support agents only see cases assigned to them (D-018).
- A failed resource check returns **404 `NOT_FOUND`**, not 403, so callers can't learn that a record exists.

## 4. Errors
All errors use RFC 7807 Problem Details with extra fields:
```json
{
  "type": "https://errors.workermarketplace.example/SLOT_TAKEN",
  "title": "This time slot is no longer available.",
  "status": 409,
  "code": "SLOT_TAKEN",
  "detail": "Hari T. was booked for 2:30 PM by someone else. Choose another time or provider.",
  "errors": { "slotStartUtc": ["SLOT_TAKEN"] },
  "traceId": "00-4bf92f…-01"
}
```
- `title`/`detail` are in the request language and safe to show to users. `code` is stable for apps to branch on.
- `errors` (field → codes) only for validation problems.
- `traceId` is shown on error screens as the "reference" so support can find the log entry.
- Never include stack traces, SQL, OTPs, tokens or document contents.

| HTTP | When | Common codes |
|---|---|---|
| 400 | Malformed JSON, wrong types | `BAD_REQUEST` |
| 401 | No/expired token | `UNAUTHENTICATED`, `TOKEN_EXPIRED` |
| 403 | Policy fails (wrong role/permission, restricted account) | `FORBIDDEN`, `ACCOUNT_RESTRICTED`, `ACCOUNT_SUSPENDED`, `PROVIDER_NOT_APPROVED` |
| 404 | Not found or not yours | `NOT_FOUND` |
| 409 | Business conflict / state machine / concurrency | `INVALID_STATE_TRANSITION`, `SLOT_TAKEN`, `ALREADY_ACCEPTED`, `QUOTE_EXPIRED`, `DUPLICATE_REVIEW`, `CONCURRENCY_CONFLICT`, `UNPAID_FEE_BLOCKS_BOOKING` |
| 412 | `If-Match` doesn't match the current version | `PRECONDITION_FAILED` |
| 413 | Upload too large | `FILE_TOO_LARGE` |
| 415 | Upload type not allowed | `UNSUPPORTED_FILE_TYPE` |
| 422 | Valid JSON but breaks a rule | `VALIDATION_FAILED`, `RATE_OUT_OF_RANGE`, `OTP_INVALID`, `OTP_EXPIRED`, `OTP_ATTEMPTS_EXCEEDED`, `IDEMPOTENCY_KEY_REUSED` |
| 428 | `If-Match` or `Idempotency-Key` required but missing | `PRECONDITION_REQUIRED`, `IDEMPOTENCY_KEY_REQUIRED` |
| 429 | Rate limit | `RATE_LIMITED` (+ `Retry-After` header) |
| 500 / 503 | Server problem | `INTERNAL_ERROR`, `SERVICE_UNAVAILABLE` |

The full error-code list is collected at the end of each detail file.

## 5. Validation
- Server-side validation on every input (FluentValidation); clients validate too, for speed only.
- Strings are trimmed; empty strings become null for optional fields.
- Limits match the database column sizes in `SCHEMA_TABLES.md`.
- Unknown JSON properties are rejected (`BAD_REQUEST`) on write endpoints.

## 6. Lists: paging, sorting, filtering
- **Admin/support tables:** `?page=1&pageSize=20` (max 100) → 
  `{ "items": [...], "page": 1, "pageSize": 20, "totalCount": 134 }`.
- **Feeds** (messages, notifications, timelines, provider inbox): cursor paging
  `?cursor=<opaque>&limit=30` (max 100) → `{ "items": [...], "nextCursor": "…" | null }`.
- **Sorting:** `?sort=createdAtUtc:desc` — only fields listed per endpoint.
- **Filtering:** plain query parameters listed per endpoint (`?status=Requested&from=2026-11-01`).
- **Free-text search with personal data** (names, phone numbers) is sent in a POST body, never in the URL:
  `POST /admin/{resource}/search` (keeps personal data out of logs and browser history).

## 7. Idempotency (NFR-REL-001)
- Exempt (no signed-in user yet): send-otp, verify-otp, refresh, logout, staff login and password links (T-10).
- Header `Idempotency-Key: <uuid>` is **required** on every POST that creates something or moves money/status:
  creating bookings, job requests, quotes, cases, reviews, payments, refunds, payouts, and every booking action
  (`accept`, `cancel`, `verify-arrival`, `confirm-completion`, …). Endpoints mark it `Idempotency: required`.
- Same key + same body within 24 h → the original response is returned again (no repeat action).
  Same key + different body → 422 `IDEMPOTENCY_KEY_REUSED`. Missing → 428.
- Stored in `ops.IdempotencyRecords`.

## 8. Concurrency
- Editable resources return an `ETag` header (the row's `rowversion`, base64). Updates (`PUT`/`PATCH`) of profiles,
  catalog, settings, rates and company data **require** `If-Match: <etag>`; mismatch → 412.
- Booking actions don't need `If-Match`: the server checks the state machine inside a transaction; losing a race
  returns 409 (`ALREADY_ACCEPTED`, `INVALID_STATE_TRANSITION`) with the current status in the body.

## 9. Booking actions (state machine)
- Status is never sent by a client (FR-BKS-001). Each transition is its own endpoint:
  `POST /bookings/{id}/<action>` (e.g. `accept`, `reject`, `start-travel`, `verify-arrival`, `start-inspection`,
  `start-work`, `submit-work`, `verify-completion`, `confirm-completion`, `report-problem`, `cancel`, `assign`,
  `reassign`).
- Every action response returns the updated booking summary: `{ publicId, bookingNumber, status, allowedActions[] }`.
  `allowedActions` lists what the **caller** may do next, so apps show only valid buttons.
- Every action writes `bkg.BookingStatusHistory`, an outbox event and (for staff) an audit log.

## 10. Files and uploads
1. `POST /uploads` (multipart/form-data: `file`, `purpose`) → `201 { uploadId, expiresAtUtc }`. Allowed: JPEG/PNG/WebP
   (photos, ≤ 8 MB before compression), PDF (company documents, ≤ 10 MB). Files are virus-scanned; unattached uploads
   expire after 24 h.
2. Attach by sending `uploadId` in the related request (KYC step, booking photos, chat message, case evidence).
3. View with `GET /files/{publicId}/view-link` → `{ url, expiresAtUtc }` (5 minutes, signed; public images such as
   category icons and provider photos: 24 hours and cacheable, T-12). Photo location data is removed on upload (T-15). Access checked per file
   purpose; KYC files only for the owner and `Staff:kyc.review` (audited). Photo limits per UX-36.

## 11. Payments and webhooks
- `POST /payments/initiate` returns what the app needs to open the payment provider; the result is **never** taken
  from the redirect. `POST /payments/{id}/verify` asks the server to confirm with the provider.
- `POST /payments/webhook/{provider}`: anonymous, but verified by the provider's signature/secret and then re-checked
  with the provider's verify API before anything is marked paid (FR-PAY-003/004). Duplicate callbacks → 200 with no
  new ledger entries. Exact fields depend on OD-03b (eSewa or Khalti).

## 12. Real-time (SignalR)
- Hub: `/hubs/realtime`, same JWT (sent as `access_token` query parameter only for the WebSocket handshake).
- Groups: `user:{userPublicId}` (joined automatically), `booking:{bookingPublicId}` (joined via `JoinBooking`,
  allowed only for the booking's customer, assigned provider/member and company admin).
- Events carry IDs and a status, never personal details; the app then calls the REST endpoint for the full record.
  Event list: `API_BOOKINGS_COMMUNICATION.md` §SignalR.
- Every event is also stored as a notification/outbox row, so offline users catch up (FR-NOT-003).

## 13. Rate limits (defaults, configurable)
| Scope | Limit |
|---|---|
| `send-otp` | 1 per 60 s and 5 per hour per phone; 20 per hour per IP |
| `verify-otp` / booking code checks | attempt limits per code (5) + 30 per hour per user |
| Provider search (anonymous) | 60 per minute per IP |
| Create booking / job request | 10 per hour per customer |
| Chat messages | 60 per minute per user |
| Everything else (signed in) | 300 per minute per user |

## 14. Endpoint template (used in the detail files)
```
### <METHOD> <path> — <plain-English purpose>
- Screens: <screen IDs> · Requirements: <FR/NFR/D/UX IDs>
- Policy: <policy> · Resource check: <own / provider-scoped / case-scoped / none>
- Idempotency: required | not needed · Concurrency: If-Match required | n/a · Audit: yes | no
- Request: <JSON example with field rules>
- Response <code>: <JSON example>
- Errors: <status CODE — when>
- Side effects: <status history, notifications/SignalR events, ledger, outbox>
- Tables: <schema.Table, …>
- Tests: <normal + failure scenarios, including a "not yours" check>
```

## 15. Naming decisions (resolves UX follow-up F-11)
| Topic | Final name |
|---|---|
| Provider enters the customer's completion code | `POST /bookings/{id}/verify-completion` |
| Customer confirms in the app | `POST /bookings/{id}/confirm-completion` |
| Provider starts the inspection visit | `POST /bookings/{id}/start-inspection` (was `request-inspection`) |
| Inspection offer on a job request | `POST /job-requests/{id}/inspection-offers`; customer picks it with `POST /job-requests/{id}/inspection-offers/{offerId}/select` |
| Withdraw a quote | `POST /quotes/{quoteId}/versions/{versionNo}/withdraw` |
| Support / complaint / dispute | one resource: `POST /cases` with `type` (`Complaint`, `Dispute`, `ContactSupport`, `NoShow`) — no `/support-cases` |
| Provider declines a job request | `POST /job-requests/{id}/decline` |
| Invitation preview | `GET /company/invitations/{token}` (anonymous, minimal fields) |
| Remove a day off | `DELETE /provider/days-off/{id}` |
| Change payment method | `PUT /bookings/{id}/payment-method` |
| Free slots for a service | `GET /catalog/services/{id}/slots?wardId=&date=` |
| Price preview before booking | `POST /bookings/price-preview` |
| My job requests / my reviews | `GET /job-requests` · `GET /me/reviews` |
| Admin searches | `POST /admin/{resource}/search` (users, providers, bookings, kyc-applications, cases, payments, reviews) |

## 16. Approval checklist (owner)
- [ ] §1–§13 rules (formats, authentication, roles, errors, paging, idempotency, files, real-time, rate limits)
- [ ] §15 naming decisions
- [ ] The three detail files (endpoints, errors, test scenarios)
- [ ] Approve → status APPROVED; Phase 2 implements against these contracts

## 17. Change log
| Version | Date | Change |
|---|---|---|
| 0.0 | 2026-11-30 | Endpoint inventory from baseline PDF |
| 0.1 | 2026-11-30 | Full conventions; detail files per module |
| 0.2 | 2026-11-30 | Applied D-035 answers (idempotency exemptions, anonymous ID header, public image links, EXIF removal, no totals in requests); detail files v0.2 — 274 endpoints, 20 SignalR events |

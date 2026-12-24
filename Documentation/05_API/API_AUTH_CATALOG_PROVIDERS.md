# API Contracts — Authentication, Catalog and Providers

Version 1.0 · 2026-11-30 · **APPROVED by owner (D-037)** — content as v0.2 (updated for D-035)
Rules for every endpoint: `API_CONTRACT.md` (§1–§15). Where this file and `API_CONTRACT.md` disagree, `API_CONTRACT.md` wins.
Based on: SRS v1.3 (incl. §15 and §16 amendments), `SCHEMA_TABLES.md` v1.1 (D-034, D-035), DECISIONS up to D-035,
`API_OPEN_QUESTIONS.md` (all answers accepted, D-035),
`SCREEN_SPECS_CUSTOMER.md` / `SCREEN_SPECS_PROVIDER_COMPANY.md` v0.2.
Other detail files: `API_BOOKINGS_COMMUNICATION.md` (bookings, job requests, quotes, chat, reviews, cases, provider/company
job lists, assign/reassign) · `API_PAYMENTS_ADMIN_SUPPORT.md` (payments, payouts, payout account, earnings, admin, support,
staff management, KYC review).

---

## 0. Conventions for this file

### 0.1 Common errors (not repeated per endpoint)
- Every endpoint can return `400 BAD_REQUEST`, `429 RATE_LIMITED` (+ `Retry-After`), `500 INTERNAL_ERROR`, `503 SERVICE_UNAVAILABLE`.
- Every non-anonymous endpoint can return `401 UNAUTHENTICATED` / `TOKEN_EXPIRED`, and `403 FORBIDDEN` /
  `ACCOUNT_SUSPENDED` / `ACCOUNT_RESTRICTED` / `PROVIDER_NOT_APPROVED` when its policy fails (API_CONTRACT §2–§3).
- Endpoints with `If-Match required` can return `428 PRECONDITION_REQUIRED` and `412 PRECONDITION_FAILED`.
- Endpoints with `Idempotency: required` can return `428 IDEMPOTENCY_KEY_REQUIRED` and `422 IDEMPOTENCY_KEY_REUSED`.
- Validation problems return `422 VALIDATION_FAILED` with `errors` (field → field codes, §0.6).
- Tests: every endpoint additionally gets the generic tests "no token → 401" (non-anonymous), "wrong active role → 403"
  (role policies), "missing If-Match → 428" and "missing Idempotency-Key → 428" where flagged. They are not repeated below.

### 0.2 IDs in this file
| JSON field | Source | Note |
|---|---|---|
| `userId`, `providerId`, `companyId`, `applicationId`, `addressId`, `sessionId`, `categoryId`, `serviceId`, `fileId` / `uploadId`, `bookingId` | `PublicId` GUID of the row | `companyId` = `PublicId` of the company's `prv.Providers` row |
| `dayOffId`, `invitationId`, `memberId`, `badgeId` | `PublicId` of `prv.DaysOff`, `prv.CompanyInvitations`, `prv.CompanyMembers`, `prv.ProviderBadges` | Added in schema v1.1 (T-01) |
| `wardId`, `municipalityId`, `districtId`, `provinceId` | `geo.*.Id` (int/smallint) | Reference data, not user records; public by design |
| `challengeId` | Opaque, server-signed reference to an `idn.OtpRequests` row (5 min) | Staff login only |

### 0.3 Idempotency in this file (API_CONTRACT §7)
- **Required** on every authenticated POST that creates something or changes a status: terms acceptances, account
  deletion, session revoke, device-token disable, addresses, uploads, provider applications and submit, days off,
  invitations (create, revoke, accept, in-app accept), member deactivation.
- **Exempt** (API_CONTRACT §7, T-10 — no signed-in user yet): `send-otp`, `verify-otp`, `refresh`, `logout`,
  `staff/login`, staff password links. Replays stay harmless: OTPs and links are single-use, refresh tokens rotate.
- PUT and DELETE are idempotent by nature and do not take a key.

### 0.4 Concurrency (API_CONTRACT §8)
| Resource | ETag source |
|---|---|
| `/me/profile` | `idn.Users.RowVersion` |
| `/me/addresses/{id}` | `cus.Addresses.RowVersion` |
| `/provider-applications/{id}` and its steps | `prv.ProviderApplications.RowVersion` |
| `/provider/profile`, `/provider/services`, `/provider/rates`, `/provider/areas`, `/provider/availability` | `prv.Providers.RowVersion` — the server updates the provider row whenever services, rates (incl. the system marking a rate `OutOfRange`), areas or availability change, so concurrent edits from two devices conflict (P-07) |
| `/company/profile` | `prv.CompanyProfiles.RowVersion` |
| `/me/notification-settings` | `idn.NotificationPreferences.UpdatedAtUtc` (no RowVersion column — T-10) |
| `/provider/duty-status` | `prv.Providers.RowVersion` (individual) or `prv.CompanyMembers.RowVersion` (member) |
| `/provider/availability?scope=Self` (member hours) | `prv.CompanyMembers.RowVersion` (touched on every change of the member's hours) |
- `/me/device-tokens` is a device registration (upsert by token), not a setting: no `If-Match`.

### 0.5 Shared shapes
```json
// FileLink — signed, read-only link (API_CONTRACT §10); null when no file
{ "fileId": "0193a6f2-9b8a-7c6d-8e5f-4a3b2c1d0e9f", "url": "https://files.example/…sig=…", "expiresAtUtc": "2026-11-30T08:50:00Z" }

// WardRef
{ "wardId": 1203, "wardNo": 3, "municipality": { "municipalityId": 120, "name": "Lalitpur Metropolitan City" },
  "district": { "districtId": 25, "name": "Lalitpur" }, "isEnabled": true }

// TokenBundle — returned by verify-otp, refresh, active-role
{ "accessToken": "eyJhbGciOi…", "accessTokenExpiresAtUtc": "2026-11-30T09:00:00Z",
  "refreshToken": "rt_7Qm…",                       // mobile apps only; web gets an HttpOnly cookie instead (§2)
  "refreshTokenExpiresAtUtc": "2026-12-30T08:45:00Z", "sessionId": "0193a5c1-5a10-7c22-9f01-aa12bc34de56" }
```
- Public images (category icons, provider photos, company logos) are embedded `FileLink`s valid 24 hours and cacheable
  (`upload.public-link-hours`, T-12); private and restricted files keep 5-minute links (API_CONTRACT §10).
- Catalog and geo `name`/`description` fields are in the request language with English fallback (FR-LOC-002).

### 0.6 Field codes (inside `errors`)
`REQUIRED`, `MAX_LENGTH`, `MIN_LENGTH`, `INVALID_FORMAT`, `PHONE_INVALID`, `EMAIL_INVALID`, `OUT_OF_RANGE`,
`AREA_NOT_ENABLED`, `AREA_UNKNOWN`, `PIN_INCOMPLETE`, `AGE_UNDER_18`, `OWN_PHONE`, `SERVICE_INACTIVE`,
`SERVICE_NOT_FIXED_PRICE`, `SERVICE_NOT_OFFERED`, `RATE_OUT_OF_RANGE`, `TIME_STEP`, `END_BEFORE_START`, `RANGE_OVERLAP`,
`DATE_IN_PAST`, `DATE_OUT_OF_WINDOW`, `RANGE_TOO_LONG`, `QUANTITY_TOO_LARGE` (above `MaxQuantity` — use "Get quotes"),
`SLOT_NOT_ON_GRID`, `UPLOAD_INVALID` (unknown, expired, not yours or wrong purpose), `FILE_REJECTED`
(virus scan failed), `PASSWORD_POLICY`, `CANNOT_DEACTIVATE_SELF`, `CANNOT_DEACTIVATE_OWNER`, `STEP_NOT_APPLICABLE`, `MISSING` (submit check).

### 0.7 Security rules for this file
- OTP codes, passwords, refresh tokens, invitation tokens and password-link tokens are never returned (except a new
  refresh token to its own mobile client), never logged, and never stored in clear (`CodeHash`, `TokenHash`, `PasswordHash`).
  Request logging redacts the body fields `code`, `password`, `newPassword`, `refreshToken`, `token` and the `{token}`
  path segment of `/company/invitations/{token}` and `/auth/staff/password-links/{token}`.
- Phone numbers and search text with personal data never go in URLs (§6). Responses never reveal whether a phone number
  has an account (send-otp, invitations use generic answers).
- KYC files: every view-link issued is written to `ops.AuditLogs` (owner and staff alike).
- Logged-out product events (search, provider viewed) use the optional `X-Anonymous-Id: <uuid>` header (API_CONTRACT §1,
  T-11); it is never linked to personal data.
- Photo location data (EXIF/GPS) is removed on upload (T-15).
- Company isolation (FR-COM-009): every `/company/*` and company-mode `/provider/*` query is filtered by the caller's
  company; another company's record returns 404 and the attempt is logged (US-09).

---

## 1. Authentication and sessions
Phone OTP for customers and providers (FR-AUTH-001…004), work email + password + OTP for staff (FR-AUTH-014), role
switching (FR-AUTH-006), session list (FR-AUTH-005), account deletion (FR-AUTH-013) and terms/18+ (FR-AUTH-015).
SMS sending depends on OD-15 (development uses a fake SMS sender; the code is still never returned or logged).

### POST /auth/send-otp — Send a one-time code by SMS
- Screens: A-01, A-02, A-05, C-14 · Requirements: FR-AUTH-001/002/003, FR-AUTH-013, NFR-SEC-006/007, OD-15
- Policy: `Anonymous` for `Login` and `StaffLogin`; `Authenticated` for `AccountDeletion` · Resource check: none (deletion: own account)
- Idempotency: not needed (§0.3) · Concurrency: n/a · Audit: no
- Request:
  ```json
  { "purpose": "Login", "phone": "9841234567", "deviceId": "a3f1c9e2-install-01" }
  ```
  - `purpose`: `Login` | `AccountDeletion` | `StaffLogin` (`idn.OtpRequests.Purpose`; `PhoneChange*` is later scope → `VALIDATION_FAILED`).
  - `Login`: `phone` required — 10 digits starting 97/98, or E.164 `+97798…`; Devanagari digits accepted; normalised to E.164.
  - `AccountDeletion`: no `phone` (the account's verified phone is used). `StaffLogin`: `{ "purpose": "StaffLogin", "challengeId": "…" }` (resend only).
  - `deviceId` optional, ≤ 64 chars (`OtpRequests.DeviceId`, per-device rate limit).
- Response 202:
  ```json
  { "expiresAtUtc": "2026-11-30T08:50:00Z", "resendAvailableAtUtc": "2026-11-30T08:46:00Z", "codeLength": 6 }
  ```
  Same response whether or not the number has an account. `Login` only ever reaches customer/provider accounts; staff accounts are found by work email only (`/auth/staff/login`, FR-AUTH-016).
- Errors: 422 `VALIDATION_FAILED` (`phone: PHONE_INVALID`, `purpose`); 429 `RATE_LIMITED` (resend cooldown `otp.resend-cooldown-seconds` = 60 s, 5/h per phone, 20/h per IP, per device — §13); 404 `NOT_FOUND` (unknown/expired `challengeId`); 503 `SERVICE_UNAVAILABLE` (SMS gateway failure, OD-15).
- Side effects: earlier unconsumed code for the same phone + purpose gets `InvalidatedAtUtc`; new row with `CodeHash` (HMAC), `ExpiresAtUtc` (= now + `otp.expiry-seconds`, 300), `MaxAttempts` (`otp.max-attempts`, 5), `RequestIp`, `DeviceId`; SMS via outbox (`Channel = Sms`).
- Tables: idn.OtpRequests, idn.Users (lookup), com.OutboxMessages, ops.SystemSettings
- Tests: success (new and existing number get identical 202); `phone = 12345` → 422 `PHONE_INVALID`; second request within 60 s → 429 with `Retry-After`; 6th request in an hour → 429; resend invalidates the previous code (old code then fails with `OTP_EXPIRED`); `AccountDeletion` without token → 401; `Login` never signs in to a staff account; response and logs never contain the code.

### POST /auth/verify-otp — Verify the code and sign in
- Screens: A-02, A-05 (step 2) · Requirements: FR-AUTH-001/002/004/006/007/012, FR-AUTH-014, NFR-SEC-006, D-019
- Policy: `Anonymous` · Resource check: the code must belong to the given phone/challenge and purpose
- Idempotency: not needed (§0.3) · Concurrency: n/a · Audit: yes for `StaffLogin` (success and failure), no otherwise
- Request:
  ```json
  { "purpose": "Login", "phone": "+9779841234567", "code": "482913",
    "app": "CustomerApp", "deviceName": "Samsung Galaxy A14", "platform": "android", "deviceId": "a3f1c9e2-install-01" }
  ```
  - `code`: exactly 6 digits (either digit set). `app` (`UserSessions.App`): `CustomerApp|ProviderApp|CustomerWeb|ProviderWeb|AdminWeb`.
  - `deviceName` ≤ 100, `platform` ≤ 20 (`android|ios|web`), optional.
  - Staff: `{ "purpose": "StaffLogin", "challengeId": "…", "code": "…", "app": "AdminWeb" }`. `AdminWeb` is allowed only with `StaffLogin`; `StaffLogin` only with `AdminWeb`.
  - `AccountDeletion` codes are not accepted here (they are consumed by `POST /me/delete-request`).
- Response 200 (body = TokenBundle + user summary; web apps get the refresh token as `Set-Cookie: rt=…; HttpOnly; Secure; SameSite=Strict; Path=/api/v1/auth` and no `refreshToken` field):
  ```json
  { "accessToken": "eyJhbGciOi…", "accessTokenExpiresAtUtc": "2026-11-30T09:00:00Z",
    "refreshToken": "rt_7Qm…", "refreshTokenExpiresAtUtc": "2026-12-30T08:45:00Z",
    "sessionId": "0193a5c1-5a10-7c22-9f01-aa12bc34de56", "isNewUser": true, "roleChoiceSuggested": false,
    "user": { "userId": "0193a5c1-4e2f-7a10-8b3c-1d2e3f405a61", "status": "PendingProfile", "profileComplete": false,
              "roles": [ { "role": "Customer" } ], "activeRole": "Customer" } }
  ```
  - New phone → user created (`Status = PendingProfile`, role `Customer` — every new phone account, FR-AUTH-016). `Login` matches non-staff accounts only.
  - Initial active role (`UserSessions.ActiveRoleId` is required): customer apps → `Customer`; provider apps → the user's provider role (`IndividualWorker`, `CompanyAdmin` or `CompanyMember`; one at most, D-016) else `Customer`; `AdminWeb` → `Admin` or `SupportAgent`. `roleChoiceSuggested = true` on web when the user holds a customer and a provider role (A-04).
  - Suspended and Restricted users get a session (they need `GET /auth/me`, paying and support — FR-AUTH-012).
  - Refresh lifetime 30 days (customers/providers), 12 h (staff).
- Errors: 422 `OTP_INVALID` (body extension `attemptsRemaining`); 422 `OTP_ATTEMPTS_EXCEEDED` (5th wrong attempt; code invalidated); 422 `OTP_EXPIRED` (expired, consumed or invalidated); 403 `ACCOUNT_DEACTIVATED` (account closed after deletion — no session issued, A-06 "This account is closed"; the phone can't sign up again until the account is anonymised, FR-AUTH-017); 403 `FORBIDDEN` (`app`/`purpose` combination not allowed, e.g. a non-staff user with `AdminWeb`); 422 `VALIDATION_FAILED`.
- Side effects: `AttemptCount` +1 on failure; `ConsumedAtUtc` on success; `PhoneVerifiedAtUtc`, `LastLoginAtUtc`; new user: `Users`, `UserRoles` (Customer), `CustomerProfiles`, `NotificationPreferences` (`MarketingOptIn = 0`); `UserSessions` + first `RefreshTokens` row (new `FamilyId`, only `TokenHash` stored); staff: audit `auth.staff-login` (success/failure); repeated OTP failures feed fraud rule `otp-failures` (FR-TRS-004, review only).
- Tables: idn.OtpRequests, idn.Users, idn.UserRoles, idn.UserSessions, idn.RefreshTokens, cus.CustomerProfiles, idn.NotificationPreferences, idn.StaffPermissions (claims), ops.AuditLogs, trs.FraudFlags
- Tests: success new user (`isNewUser`, PendingProfile, Customer role); success existing provider in ProviderApp → active role IndividualWorker; wrong code → 422 with `attemptsRemaining = 4`; 5th wrong → `OTP_ATTEMPTS_EXCEEDED`, then the correct code → `OTP_EXPIRED`; code older than 5 min → `OTP_EXPIRED`; code reused after success → `OTP_EXPIRED`; code issued for `AccountDeletion` used with `Login` → `OTP_INVALID` (purpose-bound, FR-AUTH-002); another phone's code → `OTP_INVALID`; non-staff user with `app = AdminWeb` → 403; Deactivated account → 403 `ACCOUNT_DEACTIVATED`; mobile gets `refreshToken` in body, web gets only the cookie; code never appears in logs.

### POST /auth/refresh — Rotate the refresh token and get a new access token
- Screens: all (silent refresh) · Requirements: FR-AUTH-004, NFR-SEC-006
- Policy: `Anonymous` (the refresh token is the credential) · Resource check: token must be current, unexpired and its session not revoked
- Idempotency: not needed (§0.3) · Concurrency: n/a · Audit: no (reuse is security-logged without the token)
- Request: mobile `{ "refreshToken": "rt_7Qm…" }`; web: empty body, cookie `rt` sent automatically (`SameSite=Strict`, NFR-SEC-008).
- Response 200: TokenBundle (new access + new refresh token; web: new cookie). Active role and claims are re-read (`perm` reflects permission changes).
- Errors: 401 `UNAUTHENTICATED` — unknown, expired, revoked or **already used** token, or session revoked; same code for all so the client simply goes to A-01/A-05.
- Side effects: old token `UsedAtUtc`, `ReplacedByTokenId`; new token in the same `FamilyId`; `UserSessions.LastSeenAtUtc`. **Reuse of a used token** → every token in the family revoked and the session revoked (`RevokedReason = TokenReuse`), security log entry (FR-AUTH-004).
- Tables: idn.RefreshTokens, idn.UserSessions, idn.Users, idn.UserRoles, idn.StaffPermissions
- Tests: success rotates (old token now unusable); expired token → 401; reuse of a rotated token → 401 **and** the newest token of that family also fails afterwards (family revoked); token of a revoked session → 401; staff token older than 12 h → 401; web call without cookie → 401; refresh after a permission change returns the new `perm` claim.

### POST /auth/logout — Sign out of this device
- Screens: A-06, C-28, P-18 (Account), admin top bar · Requirements: FR-AUTH-005
- Policy: `Authenticated` (also Suspended) · Resource check: own current session (`sid` claim)
- Idempotency: not needed (no-op when repeated) · Concurrency: n/a · Audit: no
- Request: no body.
- Response 204 (web: cookie cleared).
- Errors: none beyond §0.1.
- Side effects: session `RevokedAtUtc`, `RevokedReason = Logout`; all refresh tokens of the session revoked; `DeviceTokens` linked to the session disabled (no more push to this device).
- Tables: idn.UserSessions, idn.RefreshTokens, idn.DeviceTokens
- Tests: success then refresh with the old token → 401; device token of that session no longer receives push; second logout with the same (still unexpired) access token → 204, no error; another session of the same user keeps working.

### GET /auth/sessions — List my active sessions
- Screens: C-28 (Account → sessions, later), P-18 · Requirements: FR-AUTH-005 (list is priority L — contract defined now, may ship after the pilot)
- Policy: `Authenticated` · Resource check: own sessions only
- Idempotency: n/a · Concurrency: n/a · Audit: no
- Request: none.
- Response 200:
  ```json
  { "items": [ { "sessionId": "0193a5c1-5a10-7c22-9f01-aa12bc34de56", "app": "CustomerApp", "deviceName": "Samsung Galaxy A14",
                 "platform": "android", "activeRole": "Customer", "createdAtUtc": "2026-11-30T08:45:00Z",
                 "lastSeenAtUtc": "2026-11-30T10:02:00Z", "isCurrent": true } ] }
  ```
- Errors: none beyond §0.1.
- Side effects: none.
- Tables: idn.UserSessions
- Tests: lists only non-revoked sessions of the caller; another user's sessions never appear; `isCurrent` matches the `sid` claim.

### POST /auth/sessions/{sessionId}/revoke — Sign out another device
- Screens: C-28, P-18 · Requirements: FR-AUTH-005 (L)
- Policy: `Authenticated` · Resource check: own session, else 404
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: no body.
- Response 204.
- Errors: 404 `NOT_FOUND` (unknown or another user's session).
- Side effects: as logout for that session (`RevokedReason = UserRevoked`); revoking the current session equals logout.
- Tables: idn.UserSessions, idn.RefreshTokens, idn.DeviceTokens
- Tests: success then that device's refresh → 401; another user's sessionId → 404; already revoked → 204 (no change).

### GET /auth/me — Who am I, what can I do, what is outstanding
- Screens: A-02, A-03, A-04, A-06, C-01, C-02, C-05, C-08, C-09, C-14, C-28, P-02 · Requirements: FR-AUTH-006/007/012/013/015, FR-CAN-007, FR-TRS-002
- Policy: `Authenticated` **including Suspended** (API_CONTRACT §2) · Resource check: own account
- Idempotency: n/a · Concurrency: n/a · Audit: no
- Request: none.
- Response 200:
  ```json
  { "userId": "0193a5c1-4e2f-7a10-8b3c-1d2e3f405a61", "phone": "+9779841234567", "fullName": "Sita Shrestha",
    "preferredLanguage": "ne", "status": "Restricted", "isStaff": false,
    "profileComplete": true,
    "terms": { "requiredVersions": { "Terms": "2026.1", "Privacy": "2026.1" }, "acceptanceRequired": false, "ageConfirmed18": true },
    "restriction": { "level": "Restricted", "reason": "Repeated late cancellations", "sinceUtc": "2026-11-20T05:00:00Z", "endsAtUtc": null },
    "roles": [
      { "role": "Customer" },
      { "role": "IndividualWorker", "providerId": "0193a2b0-11aa-7e3c-8d45-6f7081920a3b", "providerStatus": "Approved",
        "applicationStatus": "Approved", "isBookable": true } ],
    "activeRole": "Customer",
    "outstanding": [ { "bookingId": "0193b001-1111-7aaa-8bbb-cccccccccccc", "bookingNumber": "WM-10042",
                       "kind": "CancellationFee", "amount": 300, "serviceName": "Tap repair", "slotStartUtc": "2026-11-28T04:15:00Z" } ],
    "deletionBlockers": [
      { "kind": "UnpaidAmount", "bookingId": "0193b001-1111-7aaa-8bbb-cccccccccccc", "bookingNumber": "WM-10042", "amount": 300 },
      { "kind": "OpenCase", "caseId": "0193b0aa-2222-7bbb-8ccc-dddddddddddd", "caseNumber": "CS-1007" } ],
    "canRequestDeletion": false,
    "permissions": [], "mustChangePassword": false }
  ```
  - `roles[]` entries: `Customer`; `IndividualWorker` {providerId, providerStatus, applicationStatus, isBookable}; `CompanyAdmin` {companyId, companyTradeName, providerStatus, canBeAssigned, personalIdStatus}; `CompanyMember` {companyId, companyTradeName, memberStatus, applicationStatus, canBeAssigned}; `Admin` / `SupportAgent`. Revoked roles and deactivated memberships are omitted.
  - `restriction.reason` = the reason code's user-facing label only (`ops.ReasonCodes.LabelEn/LabelNe`); internal notes and fraud flags are never returned (FR-TRS-002).
  - `outstanding[]` (A-06, C-02 fee Banner): customer's `pay.Payments` in `Pending` with `kind` = `Payments.Purpose` (`BookingPayment`, `CancellationFee`, `InspectionFee`).
  - `deletionBlockers[]` (FR-AUTH-013, FR-AUTH-017): `ActiveBooking` (any non-final booking as customer, or for the caller's provider/assigned member jobs), `OpenCase` (case not `Resolved`/`Rejected` raised by or against the caller), `UnpaidAmount` (outstanding payments; for individual workers also cash commission due), `CompanyOwner` (caller is `Providers.OwnerUserId` of a company that is not closed — transfer ownership or close the company first; `companyId` given).
  - Staff: `permissions[]` (permission codes), `mustChangePassword`.
- Errors: none beyond §0.1 (Suspended allowed).
- Side effects: none.
- Tables: idn.Users, idn.UserRoles, idn.TermsAcceptances, trs.AccountRestrictions, ops.ReasonCodes, prv.Providers, prv.ProviderApplications, prv.CompanyMembers, prv.CompanyProfiles, prv.WorkerProfiles, bkg.Bookings, bkg.BookingAssignments, pay.Payments, pay.LedgerAccounts/LedgerEntries (commission due), trs.Cases, idn.StaffPermissions
- Tests: success for a plain customer; Suspended user → 200 with `status = Suspended` and outstanding amounts; Restricted reason shows the label, never the internal note; unpaid cancellation fee appears in both `outstanding` and `deletionBlockers`; deactivated membership not listed in `roles`; staff gets `permissions`; never shows another user's data (token of user A only ever returns A).

### PUT /auth/me/active-role — Switch active role
- Screens: A-04, C-28 · Requirements: FR-AUTH-006, FR-COM-008, FR-COM-010, D-016, D-019
- Policy: `Authenticated` · Resource check: role must be held by the caller and still usable
- Idempotency: n/a (PUT) · Concurrency: n/a · Audit: no
- Request:
  ```json
  { "role": "CompanyAdmin" }
  ```
  - `role`: `Customer|IndividualWorker|CompanyAdmin|CompanyMember`. Staff roles cannot be switched to from non-staff apps.
  - Customer apps (`CustomerApp`) can't activate provider roles and the provider app can't activate `Customer` — the mobile switch is a hand-off to the other app (D-019, A-04).
- Response 200: TokenBundle + `{ "activeRole": "CompanyAdmin" }` (same session, refresh token rotated in the same family; web cookie replaced).
- Errors: 403 `FORBIDDEN` — role not held, revoked, membership deactivated, or not allowed in this app ("This role is no longer available."); 422 `VALIDATION_FAILED` (unknown role).
- Side effects: `UserSessions.ActiveRoleId`; new refresh token.
- Tables: idn.UserSessions, idn.UserRoles, idn.RefreshTokens, prv.CompanyMembers, prv.Providers
- Tests: customer + worker switches on web → new token with `role = IndividualWorker`; old access token still valid until expiry but next refresh returns the new role; deactivated member asks for `CompanyMember` → 403; `CompanyMember` requested from `CustomerApp` → 403; role the user never held → 403.

### POST /auth/staff/login — Staff step 1: work email + password
- Screens: A-05 · Requirements: FR-AUTH-008, FR-AUTH-014, NFR-SEC-004/006/007, D-026
- Policy: `Anonymous` · Resource check: none
- Idempotency: not needed (§0.3) · Concurrency: n/a · Audit: yes (every attempt; actor user id when the email matches a staff account)
- Request:
  ```json
  { "email": "anita.k@ops.example.com", "password": "••••••••••••" }
  ```
  - `email` required, valid format, ≤ 256; `password` required, ≤ 256 chars.
- Response 200:
  ```json
  { "challengeId": "ch_9fK2…", "maskedPhone": "+977 98XX-XXX-X12",
    "expiresAtUtc": "2026-11-30T08:50:00Z", "resendAvailableAtUtc": "2026-11-30T08:46:00Z" }
  ```
  Sends an OTP with purpose `StaffLogin` to the staff member's phone. Step 2 is `POST /auth/verify-otp`.
- Errors: 422 `INVALID_CREDENTIALS` — one generic answer for unknown email, wrong password, password not yet set, deactivated or non-staff account ("Email or password is incorrect."); 429 `RATE_LIMITED` with `Retry-After` while the account is locked (`staff.lockout-failures` = 5 wrong passwords → locked `staff.lockout-minutes` = 15, T-02); 503 `SERVICE_UNAVAILABLE` (SMS).
- Side effects: wrong password → `Users.FailedLoginCount` +1; 5th → `LockedUntilUtc` = now + 15 min, counter reset; success → counter reset; `idn.OtpRequests` (`StaffLogin`, `UserId`); audit `auth.staff-password-check` (success/failure/lockout, IP).
- Tables: idn.Users, idn.OtpRequests, ops.AuditLogs, ops.SystemSettings, com.OutboxMessages
- Tests: success returns `challengeId` and masked phone only; wrong password and unknown email return the identical 422 body; customer account's email → same 422; deactivated staff → same 422; 5 wrong passwords → 6th attempt (even with the right password) → 429 with `Retry-After`; after 15 min login works; password never logged; staff with `MustChangePassword = 1` and no password → 422 (must use the set-up link).

### GET /auth/staff/password-links/{token} — Check a staff set-up / reset link
- Screens: A-05 (set password step, reached from the email link) · Requirements: FR-AUTH-014, UX-33, F-03
- Policy: `Anonymous` · Resource check: token valid, unused, unexpired
- Idempotency: n/a · Concurrency: n/a · Audit: no
- Request: none (token in path; redacted from logs).
- Response 200:
  ```json
  { "purpose": "SetUp", "maskedEmail": "an•••@ops.example.com", "expiresAtUtc": "2026-12-01T08:45:00Z",
    "passwordMinLength": 12 }
  ```
  Links live `staff.password-link-hours` = 24 h (T-02); only the SHA-256 `TokenHash` is stored.
- Errors: 404 `NOT_FOUND` — unknown, used or expired ("This link is invalid or has expired. Ask an administrator to send a new one.").
- Side effects: none.
- Tables: idn.StaffPasswordLinks, idn.Users
- Tests: valid link → 200; used link → 404; expired → 404; link issued before a later reset → 404.

### POST /auth/staff/password — Set a staff password from a link
- Screens: A-05 · Requirements: FR-AUTH-014, UX-33, F-03, NFR-SEC-006
- Policy: `Anonymous` · Resource check: as above
- Idempotency: not needed (link is single-use) · Concurrency: n/a · Audit: yes (`staff.password-set`)
- Request:
  ```json
  { "token": "pl_X8d…", "newPassword": "••••••••••••••" }
  ```
  - `newPassword`: at least `staff.password-min-length` = 12 characters, ≤ 256 (T-02) → `PASSWORD_POLICY`.
- Response 204. The staff member then signs in with `/auth/staff/login` + OTP (the link never signs anyone in).
- Errors: 404 `NOT_FOUND` (link invalid/used/expired); 422 `VALIDATION_FAILED` (`newPassword: PASSWORD_POLICY`).
- Side effects: `PasswordHash` (Identity v3 hash), `MustChangePassword = 0`, `FailedLoginCount = 0`, `LockedUntilUtc = NULL`; `StaffPasswordLinks.UsedAtUtc` set (older unused links of the user also closed); all the staff member's sessions revoked (`RevokedReason = PasswordReset`). Links are issued only by `POST /admin/staff` and `POST /admin/staff/{id}/reset-password` (`Staff:staff.manage`, in `API_PAYMENTS_ADMIN_SUPPORT.md`); staff cannot request their own reset (FR-AUTH-014).
- Tables: idn.StaffPasswordLinks, idn.Users, idn.UserSessions, idn.RefreshTokens, ops.AuditLogs
- Tests: success then login with the new password works; the same link a second time → 404; link older than 24 h → 404; 11-character password → 422 `PASSWORD_POLICY`; a locked account is unlocked; active sessions before reset are revoked; password not in logs or audit `AfterJson`.

### POST /me/terms-acceptances — Accept terms and confirm 18+
- Screens: A-03, P-01 (18+ only if missing) · Requirements: FR-AUTH-011, FR-AUTH-015, D-025, NFR-LEG-001
- Policy: `Authenticated` · Resource check: own account
- Idempotency: required · Concurrency: n/a · Audit: no (the table itself is the record)
- Request:
  ```json
  { "acceptances": [ { "documentType": "Terms", "documentVersion": "2026.1" },
                     { "documentType": "Privacy", "documentVersion": "2026.1" } ],
    "ageConfirmed18": true }
  ```
  - `documentType`: `Terms|Privacy` here (`ProviderAgreement` is accepted at application submit); `documentVersion` ≤ 20, must equal the current version in settings `terms.version.terms` / `terms.version.privacy` (T-03; returned by `GET /auth/me` → `terms.requiredVersions`).
  - `ageConfirmed18` must be `true` (`REQUIRED`).
- Response 201:
  ```json
  { "acceptedAtUtc": "2026-11-30T08:47:10Z", "profileComplete": true, "status": "Active" }
  ```
- Errors: 409 `TERMS_VERSION_OUTDATED` (version is not the current one — app reloads the text); 422 `VALIDATION_FAILED`.
- Side effects: one append-only row per document with `AgeConfirmed18`, `AcceptedAtUtc`, `IpAddress`; when the name is set and current Terms + Privacy + age are on record, `Users.Status` `PendingProfile` → `Active`.
- Tables: idn.TermsAcceptances, idn.Users, ops.SystemSettings
- Tests: success moves PendingProfile → Active (when name present); `ageConfirmed18 = false` → 422; old version → 409; second acceptance of a newer version adds rows, never updates old ones.

### GET /legal/{document} — Legal text of the current version (added in step 11.7, D-130)
- Screens: help pages `/help/terms`, `/help/privacy`, `/help/provider-agreement` (the apps open the website) · Requirements: NFR-LEG-001, KI-013
- Policy: anonymous · Idempotency: n/a · Audit: no
- `document`: `terms`, `privacy` or `provider-agreement`; language from `Accept-Language` (`ne` falls back to English).
- Response 200:
  ```json
  { "document": "terms", "version": "2027.1", "language": "en", "text": "# Terms of service\n\n…" }
  ```
  `version` is the version people accept (`Terms:*Version`); `text` is plain text (`# ` headings, `- ` lists, blank-line
  paragraphs) from the server's `Legal/{document}-{version}.{language}.md`, or `null` until the owner's text is in.
- Errors: 404 `NOT_FOUND` (unknown document).
- Tests: current version served in English and Nepali; Nepali falls back to English; missing text → `null`; unknown → 404; a version with path characters never reads a file.

### POST /me/delete-request — Request account deletion
- Screens: C-14 · Requirements: FR-AUTH-010, FR-AUTH-013, FR-AUTH-017, FR-AUTH-002, NFR-PRV-002, OD-09
- Policy: `Authenticated` (Restricted allowed; Suspended blocked by policy) · Resource check: own account
- Idempotency: required · Concurrency: n/a · Audit: yes (`user.deletion-requested`)
- Request (after `POST /auth/send-otp` with `AccountDeletion`):
  ```json
  { "code": "771204", "confirmIrreversible": true }
  ```
- Response 202:
  ```json
  { "status": "Deactivated", "deletionRequestedAtUtc": "2026-11-30T11:20:00Z" }
  ```
- Errors: 409 `DELETION_BLOCKED` (body extension `blockers[]`, same shape as `GET /auth/me`); 422 `OTP_INVALID` / `OTP_EXPIRED` / `OTP_ATTEMPTS_EXCEEDED` (purpose must be `AccountDeletion`); 422 `VALIDATION_FAILED` (`confirmIrreversible`).
- Side effects: blockers re-checked in the transaction; `Users.Status = Deactivated`, `DeletionRequestedAtUtc`; all sessions revoked (`AccountDeleted`) and device tokens disabled; marketing opt-in off; an Approved provider of this user leaves search (owner not Active). Anonymisation and retention later per OD-09 (`AnonymisedAtUtc`). Outbox `user.deletion-requested`.
- Tables: idn.Users, idn.OtpRequests, idn.UserSessions, idn.RefreshTokens, idn.DeviceTokens, idn.NotificationPreferences, bkg.Bookings, trs.Cases, pay.Payments, ops.AuditLogs, com.OutboxMessages
- Tests: success with no blockers → 202 and the old refresh token → 401; active booking → 409 with the booking in `blockers`; open case → 409; unpaid visit fee → 409; owner of an active company → 409 with `CompanyOwner`; `Login`-purpose code → `OTP_INVALID`; expired code → `OTP_EXPIRED`; then `verify-otp` for that phone → 403 `ACCOUNT_DEACTIVATED` (no new account created until anonymisation).

---

## 2. Me — customer profile, addresses and settings
User-level data every role shares (profile, language, notifications, push devices) and customer addresses
(FR-CUS-001…003, FR-NOT-005, FR-LOC-001).

### GET /me/profile — My profile
- Screens: A-03, C-12, C-13, C-28 · Requirements: FR-CUS-001, FR-LOC-001
- Policy: `Authenticated` · Resource check: own
- Idempotency: n/a · Concurrency: returns `ETag` · Audit: no
- Request: none.
- Response 200 (`ETag: "AAAAAAAAB9E="`):
  ```json
  { "userId": "0193a5c1-4e2f-7a10-8b3c-1d2e3f405a61", "fullName": "Sita Shrestha", "email": "sita.s@example.com",
    "phone": "+9779841234567", "preferredLanguage": "ne", "photo": null, "status": "Active" }
  ```
- Errors: none beyond §0.1.
- Side effects: none.
- Tables: idn.Users, cus.CustomerProfiles, fil.Files
- Tests: success returns own data with ETag; user A's token never returns user B; photo returned as a signed FileLink.

### PUT /me/profile — Update name, email, language, photo
- Screens: A-03, C-12, C-13 · Requirements: FR-CUS-001, FR-LOC-001, FR-NOT-004, NFR-PRV-001
- Policy: `Authenticated` · Resource check: own
- Idempotency: n/a (PUT) · Concurrency: If-Match required · Audit: no
- Request:
  ```json
  { "fullName": "Sita Shrestha", "email": "sita.s@example.com", "preferredLanguage": "ne",
    "photoUploadId": "0193a6f2-9b8a-7c6d-8e5f-4a3b2c1d0e9f", "removePhoto": false }
  ```
  - `fullName` required, 2–150 (Latin or Devanagari). `email` optional, ≤ 256, valid format. `preferredLanguage` `en|ne`.
  - `photoUploadId` optional: own upload, purpose `ProfilePhoto`; `removePhoto: true` clears it. Phone is not editable (FR-AUTH-009 is later scope).
- Response 200: profile as GET + new `ETag`.
- Errors: 409 `EMAIL_ALREADY_USED`; 422 `VALIDATION_FAILED` (`EMAIL_INVALID`, `MAX_LENGTH`, `UPLOAD_INVALID`, `FILE_REJECTED`); 412.
- Side effects: `Users` updated; photo → `CustomerProfiles.ProfilePhotoFileId`; if terms are already accepted, `PendingProfile` → `Active`; new language used for future notifications (FR-NOT-004) and as default `Accept-Language`.
- Tables: idn.Users, cus.CustomerProfiles, fil.Files, idn.TermsAcceptances
- Tests: success; empty name → 422 `REQUIRED`; 151-char name → `MAX_LENGTH`; email taken by another user → 409; stale ETag → 412; another user's upload as photo → 422 `UPLOAD_INVALID`; `preferredLanguage = "fr"` → 422.

### GET /me/addresses — My saved addresses
- Screens: C-02, C-05, C-08, C-09, C-11 · Requirements: FR-CUS-002, FR-CUS-003
- Policy: `Customer` · Resource check: own (not deleted)
- Idempotency: n/a · Concurrency: each item carries `etag` · Audit: no
- Request: none.
- Response 200:
  ```json
  { "items": [ { "addressId": "0193a5d0-77aa-7b11-8c22-3d4e5f607182", "label": "Home",
                 "ward": { "wardId": 1203, "wardNo": 3, "municipality": { "municipalityId": 120, "name": "Lalitpur Metropolitan City" },
                           "district": { "districtId": 25, "name": "Lalitpur" }, "isEnabled": true },
                 "streetLandmark": "Jhamsikhel, behind St. Mary's School, blue gate", "latitude": 27.678912, "longitude": 85.307341,
                 "hasPin": true, "isDefault": true, "etag": "AAAAAAAACQ8=" } ] }
  ```
  `ward.isEnabled = false` → shown "Not served now" and not selectable for bookings (FR-CUS-003).
- Errors: none beyond §0.1.
- Side effects: none.
- Tables: cus.Addresses, geo.Wards, geo.Municipalities, geo.Districts
- Tests: returns only own non-deleted addresses; deleted ones excluded; disabled ward flagged `isEnabled = false`; provider active role → 403.

### POST /me/addresses — Add an address
- Screens: C-11 (from A-03, C-05, C-08, C-09) · Requirements: FR-CUS-002, FR-CUS-003, FR-GEO-001/002, D-020, D-021
- Policy: `Customer` · Resource check: own
- Idempotency: required · Concurrency: n/a · Audit: no
- Request:
  ```json
  { "label": "Home", "wardId": 1203, "streetLandmark": "Jhamsikhel, behind St. Mary's School, blue gate",
    "latitude": 27.678912, "longitude": 85.307341, "isDefault": true }
  ```
  - `label` 1–50; `wardId` required, existing and `IsEnabled` (`AREA_NOT_ENABLED` / `AREA_UNKNOWN`); `streetLandmark` 1–300.
  - Pin optional: `latitude` −90…90, `longitude` −180…180, ≤ 6 decimals, both or neither (`PIN_INCOMPLETE`). The pin is never used for matching (D-020).
  - As built (step 8.7, D-102): the pin must be in Nepal (latitude 26.3–30.5, longitude 80.0–88.3) → `PIN_OUTSIDE_NEPAL`.
  - `isDefault` optional (default false); true clears the previous default in the same transaction.
- Response 201 (`Location: /api/v1/me/addresses/{addressId}`, `ETag`): address object.
- Errors: 422 `VALIDATION_FAILED`.
- Side effects: `cus.Addresses` row.
- Tables: cus.Addresses, geo.Wards
- Tests: success; disabled ward → 422 `AREA_NOT_ENABLED`; latitude without longitude → `PIN_INCOMPLETE`; 301-char landmark → `MAX_LENGTH`; second default → previous default cleared; same Idempotency-Key retried → one row.

### GET /me/addresses/{addressId} — One address
- Screens: C-11 (edit) · Requirements: FR-CUS-002
- Policy: `Customer` · Resource check: own, else 404
- Idempotency: n/a · Concurrency: returns `ETag` · Audit: no
- Request: none. Response 200: address object.
- Errors: 404 `NOT_FOUND` (unknown, deleted or another user's).
- Side effects: none. Tables: cus.Addresses, geo.*
- Tests: own → 200 with ETag; another customer's address → 404; deleted → 404.

### PUT /me/addresses/{addressId} — Edit an address
- Screens: C-11 · Requirements: FR-CUS-002, FR-CUS-003
- Policy: `Customer` · Resource check: own, else 404
- Idempotency: n/a (PUT) · Concurrency: If-Match required · Audit: no
- Request: same body and rules as POST.
- Response 200: address object + new `ETag`. Existing bookings keep their address snapshot.
- Errors: 404; 412; 422 `VALIDATION_FAILED`.
- Side effects: row updated; default switching as POST.
- Tables: cus.Addresses, geo.Wards
- Tests: success; another user's address → 404; stale ETag → 412; move to a disabled ward → 422; booking made earlier still shows the old address text.

### DELETE /me/addresses/{addressId} — Delete an address
- Screens: C-11 · Requirements: FR-CUS-002, FR-CUS-005
- Policy: `Customer` · Resource check: own, else 404
- Idempotency: n/a (DELETE) · Concurrency: n/a · Audit: no
- Request: none.
- Response 204. Soft delete (`IsDeleted = 1`), allowed even when an active booking or job request uses the address — they keep their own copy (FR-CUS-005).
- Errors: 404 `NOT_FOUND`.
- Side effects: `IsDeleted = 1`, `IsDefault = 0`.
- Tables: cus.Addresses
- Tests: success then GET → 404; address used by an active booking → 204 and the booking still shows its address; another user's → 404; deleting the default leaves no default; repeated DELETE → 404.

### GET /me/notification-settings — Marketing opt-in and push status
- Screens: C-13, P-18 · Requirements: FR-NOT-002, FR-NOT-005, OD-15
- Policy: `Authenticated` · Resource check: own
- Idempotency: n/a · Concurrency: returns `ETag` (`UpdatedAtUtc`, §0.4) · Audit: no
- Request: none.
- Response 200:
  ```json
  { "marketingOptIn": false, "pushRegisteredForThisSession": true,
    "transactional": { "inApp": true, "push": true, "sms": "Depends on OD-15" } }
  ```
- Errors: none beyond §0.1.
- Side effects: none.
- Tables: idn.NotificationPreferences, idn.DeviceTokens
- Tests: success; default for a new user is `marketingOptIn = false`; push flag reflects an active token for the current session only.

### PUT /me/notification-settings — Turn marketing messages on/off
- Screens: C-13, P-18 · Requirements: FR-NOT-005
- Policy: `Authenticated` · Resource check: own
- Idempotency: n/a (PUT) · Concurrency: If-Match required (ETag from `UpdatedAtUtc`, T-10) · Audit: no
- Request: `{ "marketingOptIn": true }` (boolean, required). Transactional notifications cannot be turned off (no field exists).
- Response 200: as GET + new `ETag`.
- Errors: 422 `VALIDATION_FAILED` (missing/non-boolean; unknown property such as `bookingUpdates` → 400); 412.
- Side effects: `NotificationPreferences.MarketingOptIn`.
- Tables: idn.NotificationPreferences
- Tests: on then off; `{ "bookingUpdates": false }` → 400 (unknown property); change from a second device with the old ETag → 412; user A can't change user B (token-scoped).

### PUT /me/device-tokens — Register this device for push
- Screens: C-13, P-10 (on app start/permission grant) · Requirements: FR-NOT-002
- Policy: `Authenticated` · Resource check: own session
- Idempotency: n/a (PUT, upsert by token) · Concurrency: n/a · Audit: no
- Request:
  ```json
  { "token": "ExponentPushToken[xXxXxXxXxXxXxXxXxXxXxX]", "platform": "android", "app": "CustomerApp" }
  ```
  - `token` required ≤ 512; `platform` `android|ios|web`; `app` as `UserSessions.App`.
- Response 200: `{ "registered": true, "lastSeenAtUtc": "2026-11-30T08:48:00Z" }`.
- Errors: 422 `VALIDATION_FAILED`.
- Side effects: upsert on `Token` (UNIQUE): sets `UserId`, `SessionId` (current), `LastSeenAtUtc`, clears `DisabledAtUtc`. A token previously linked to another user moves to the caller (device changed hands) so the old user gets no more push there.
- Tables: idn.DeviceTokens
- Tests: first registration; repeat → same row, `LastSeenAtUtc` updated; token previously owned by user B → now user A's only; 513-char token → 422.

### POST /me/device-tokens/disable — Stop push on this device
- Screens: C-13 (OS permission off) · Requirements: FR-NOT-002
- Policy: `Authenticated` · Resource check: token must belong to the caller, else 404
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "token": "ExponentPushToken[xXxXxXxXxXxXxXxXxXxXxX]" }` (token in body, not URL).
- Response 204.
- Errors: 404 `NOT_FOUND`.
- Side effects: `DisabledAtUtc` set.
- Tables: idn.DeviceTokens
- Tests: success then no push sent to it; another user's token → 404; already disabled → 204.

---

## 3. Catalog and geo (anonymous)
Public, rate-limited, read-only (FR-SRC-001, FR-SRC-007, UX-34). Only active categories/services and enabled wards are
offered for new work (FR-CAT-007, FR-GEO-003). Admin catalog editing is in `API_PAYMENTS_ADMIN_SUPPORT.md`.

### GET /catalog/categories — Active categories in admin order
- Screens: C-02, P-04 · Requirements: FR-SRC-001, FR-CAT-002, FR-LOC-002, FR-CAT-010
- Policy: `Anonymous` · Resource check: none (active only)
- Idempotency: n/a · Concurrency: n/a · Audit: no
- Request: none (`Accept-Language: ne`).
- Response 200:
  ```json
  { "items": [ { "categoryId": "01938f00-0a01-7b00-8000-000000000001", "name": "प्लम्बिङ", "nameEn": "Plumbing",
                 "description": "Leaks, taps, pipes and water tanks", "icon": { "fileId": "…", "url": "https://…", "expiresAtUtc": "…" },
                 "sortOrder": 1 } ] }
  ```
  Description falls back to English when `DescriptionNe` is empty.
- Errors: none beyond §0.1.
- Side effects: none.
- Tables: cat.ServiceCategories, fil.Files
- Tests: returns active only, ordered by `SortOrder`; Nepali request gets `NameNe`, English fallback for a missing description; inactive category absent; no token needed.

### GET /catalog/categories/{categoryId}/services — Services in a category
- Screens: C-03, C-09, P-04 · Requirements: FR-SRC-001, FR-CAT-002/003/007, D-011
- Policy: `Anonymous` · Resource check: category must be active, else 404
- Idempotency: n/a · Concurrency: n/a · Audit: no
- Request: optional `?bookingMode=Quotation` (filters to services allowing that mode: `Quotation` returns `Quotation` + `Both`; `FixedPrice` returns `FixedPrice` + `Both`).
- Response 200:
  ```json
  { "category": { "categoryId": "01938f00-0a01-7b00-8000-000000000001", "name": "Plumbing", "description": "…" },
    "items": [ { "serviceId": "01938f00-0a01-7b00-8000-000000000101", "name": "Tap repair", "description": "Fix a leaking or stuck tap",
                 "bookingMode": "Both", "priceBasis": "Fixed", "minPrice": 400, "maxPrice": 900,
                 "unitName": null, "minHours": null } ] }
  ```
- Errors: 404 `NOT_FOUND` (unknown or inactive category); 422 `VALIDATION_FAILED` (`bookingMode`).
- Side effects: none.
- Tables: cat.ServiceCategories, cat.Services
- Tests: active services only; inactive category → 404; `bookingMode=Quotation` excludes fixed-only services; `PerHour` service returns `minHours`.

### GET /catalog/services/{serviceId} — Service detail
- Screens: C-04, C-05, C-08, P-05 · Requirements: FR-CAT-002/003/005/007, FR-BKF-012, FR-BKF-014, FR-BKF-015, D-010, D-011, OD-04b
- Policy: `Anonymous` · Resource check: none
- Idempotency: n/a · Concurrency: n/a · Audit: no
- Request: none.
- Response 200:
  ```json
  { "serviceId": "01938f00-0a01-7b00-8000-000000000105", "name": "Deep cleaning (per hour)",
    "category": { "categoryId": "01938f00-0a01-7b00-8000-000000000005", "name": "Cleaning" },
    "description": "Kitchen, bathroom and floors", "whatsIncluded": "Cleaning products and equipment; up to 2 rooms per hour.",
    "bookingMode": "FixedPrice", "priceBasis": "PerHour",
    "minPrice": 350, "maxPrice": 600, "unitName": null, "minHours": 2,
    "defaultDurationMinutes": 120, "maxQuantity": 12,
    "visitFee": 300, "inspectionFee": null, "feeDisclosure": "A visit fee applies if you cancel after the provider starts travelling.",
    "isActive": true }
  ```
  - `whatsIncluded` = `WhatsIncludedEn/Ne` (C-04 "What's included", English fallback). `defaultDurationMinutes` = slot length (FR-BKF-014); `maxQuantity` = `Services.MaxQuantity` (default 20 units / 12 hours, FR-BKF-015; larger jobs use "Get quotes").
  - Fee amounts and whether they are refunded/credited depend on OD-04b; the API returns only what admins entered.
  - Inactive service → 200 with `isActive: false` (C-04 shows "no longer available"); it can't be searched or booked.
- Errors: 404 `NOT_FOUND` (unknown).
- Side effects: none.
- Tables: cat.Services, cat.ServiceCategories
- Tests: active detail; inactive → `isActive = false`; unknown id → 404; Nepali fee disclosure falls back to English.

### GET /catalog/search — Keyword search over categories and services
- Screens: C-02, C-09 · Requirements: FR-SRC-001, FR-LOC-002
- Policy: `Anonymous` · Resource check: none (active only)
- Idempotency: n/a · Concurrency: n/a · Audit: no
- Request: `?q=धारा&limit=20` — `q` trimmed, 2–100 chars, English or Nepali; `limit` 1–50 (default 20) per list.
- Response 200:
  ```json
  { "categories": [ { "categoryId": "01938f00-0a01-7b00-8000-000000000001", "name": "Plumbing" } ],
    "services": [ { "serviceId": "01938f00-0a01-7b00-8000-000000000101", "name": "Tap repair", "categoryName": "Plumbing",
                    "bookingMode": "Both", "priceBasis": "Fixed", "minPrice": 400, "maxPrice": 900 } ] }
  ```
  Matches `NameEn` and `NameNe` (case-insensitive, Devanagari and Latin).
- Errors: 422 `VALIDATION_FAILED` (`q: MIN_LENGTH|MAX_LENGTH`).
- Side effects: none.
- Tables: cat.ServiceCategories, cat.Services
- Tests: English keyword; Devanagari keyword; 1-char query → 422; inactive service never returned; no matches → empty arrays (200).

### GET /catalog/services/{serviceId}/slots — Free slots for a service in a ward on a date
- Screens: C-05 · Requirements: FR-SRC-002, FR-BKF-001, FR-BKF-003, FR-BKF-014, FR-BKF-015, D-012, D-024 · Naming: API_CONTRACT §15
- Policy: `Anonymous` (rate-limited as provider search) · Resource check: none
- Idempotency: n/a · Concurrency: n/a · Audit: no
- Request: `?wardId=1203&date=2026-12-02&quantity=3`
  - `wardId` required, enabled; `date` local `YYYY-MM-DD`, today … today + 13 days in Asia/Kathmandu (C-05 picker) (`DATE_OUT_OF_WINDOW`); `quantity` required for `PerUnit`/`PerHour` (same rule as provider search).
- Response 200:
  ```json
  { "serviceId": "01938f00-0a01-7b00-8000-000000000101", "wardId": 1203, "date": "2026-12-02", "timeZone": "Asia/Kathmandu",
    "responseWindows": { "sameDayMinutes": 30, "scheduledMinutes": 240 },
    "slotMinutes": 180,
    "slots": [ { "slotStartUtc": "2026-12-02T03:15:00Z", "slotEndUtc": "2026-12-02T06:15:00Z", "localStart": "09:00",
                 "hasAvailableProvider": true },
               { "slotStartUtc": "2026-12-02T03:45:00Z", "slotEndUtc": "2026-12-02T06:45:00Z", "localStart": "09:30",
                 "hasAvailableProvider": false } ] }
  ```
  - `hasAvailableProvider` = at least one provider passes the §4 eligibility rules for that slot. Past slots are omitted.
  - Slots start on the hour or half hour, Kathmandu time (FR-BKF-014). Length = `Services.DefaultDurationMinutes` (default 120); for `PerHour` services the requested hours lengthen it (length = quantity × 60 min when that is longer than the default). The example is a 3-hour per-hour job. The app never computes slots itself.
- Errors: 404 `NOT_FOUND` (unknown or inactive service); 422 `VALIDATION_FAILED` (`wardId: AREA_NOT_ENABLED`, `date: DATE_OUT_OF_WINDOW`, `serviceId: SERVICE_NOT_FIXED_PRICE`, `quantity: REQUIRED|QUANTITY_TOO_LARGE`).
- Side effects: none.
- Tables: cat.Services, geo.Wards, prv.* (eligibility, §4), bkg.BookingAssignments, bkg.Bookings, ops.SystemSettings
- Tests: slots start only at :00 / :30 local; 120-minute default service gives 2-hour slots; per-hour service with quantity 3 gives 3-hour slots; quantity 13 hours → 422 `QUANTITY_TOO_LARGE`; slot with one eligible provider → true; provider off duty → false; provider with a day off → false; slot already assigned → false; date 15 days ahead → 422; disabled ward → 422; quotation-only service → 422.

### GET /geo/areas — Area cascade (province → district → municipality → ward)
- Screens: C-02, C-05, C-11, P-02, P-06, CO-01 · Requirements: FR-GEO-001/002/003, FR-CUS-003, D-021
- Policy: `Anonymous` · Resource check: none
- Idempotency: n/a · Concurrency: n/a · Audit: no
- Request: `?level=Ward&parentId=120&enabledOnly=true`
  - `level` required: `Province|District|Municipality|Ward`; `parentId` required except for `Province` (needed because the four tables have separate id ranges).
  - `enabledOnly` default `true` (only wards with `IsEnabled = 1`, and upper levels that contain at least one enabled ward). P-02 home address uses `enabledOnly=false` (a home outside service areas is allowed).
- Response 200:
  ```json
  { "level": "Ward", "parentId": 120,
    "items": [ { "id": 1203, "name": "वडा ३", "nameEn": "Ward 3", "wardNo": 3, "isEnabled": true } ] }
  ```
  Municipality items add `type` (`Metropolitan|SubMetropolitan|Municipality|RuralMunicipality`); upper levels add `hasEnabledWards`.
- Errors: 422 `VALIDATION_FAILED` (`level`, missing `parentId`); 404 `NOT_FOUND` (unknown parent).
- Side effects: none.
- Tables: geo.Provinces, geo.Districts, geo.Municipalities, geo.Wards
- Tests: provinces list; wards of Lalitpur Metropolitan City; disabled ward hidden by default and shown with `enabledOnly=false`; `level=Ward` without `parentId` → 422; Nepali names returned with `Accept-Language: ne`.

---

## 4. Provider discovery (anonymous)
**Eligibility rules (FR-SRC-002, FR-WRK-007, FR-WRK-009, FR-CAT-009, FR-TRS-007, FR-TRS-008, FR-COM-019, FR-COM-020, FR-WRK-012, FR-WRK-013, FR-AUTH-012).**
A provider is returned for (service, ward, slot) only when **all** hold:
1. `Providers.Status = Approved` and the owner's `Users.Status = Active` — Suspended, Restricted and Deactivated owners
   are hidden from search (FR-TRS-008, FR-AUTH-012).
2. Service and its category are active; `ProviderServices.IsActive = 1`, `RateStatus = Active`, `Rate` set; the service
   allows fixed-price booking (`FixedPrice` or `Both`).
3. The ward is enabled and in `ProviderServiceAreas`.
4. **Individual:** `IsOnDuty = 1`; `WorkerProfiles.IdDocumentChangedPendingReview = 0` (UX-27); the slot lies inside a
   weekly `AvailabilityRules` range (`MemberUserId IS NULL`); no `DaysOff` row for that local date; no active
   `BookingAssignments` overlapping the slot; no other `Requested` booking holding an overlapping slot (FR-BKF-003).
5. **Company:** the slot lies inside company hours and is not a company-wide closed day (`DaysOff` with
   `MemberUserId IS NULL`, FR-WRK-013); and the number of **free members** for the slot is greater than the number of the
   company's **accepted-but-unassigned** bookings overlapping it (FR-COM-019, FR-COM-020; `Requested` bookings don't
   count). A free member: `CompanyMembers.Status = Active`, `CanBeAssigned = 1`, `IsOnDuty = 1`, member user `Active`, no
   ID change pending, slot inside the member's own weekly hours (`AvailabilityRules.MemberUserId`; a member without own
   hours follows company hours), no member day off, no overlapping active assignment.
Search never returns phone numbers, exact locations, complaint counts or internal flags (FR-SRC-006, D-022).

### GET /providers/search — Eligible providers for a service, ward and slot
- Screens: C-06 · Requirements: FR-SRC-002…008, FR-WRK-007, FR-WRK-009, FR-CAT-009, FR-TRS-001, FR-TRS-007, FR-TRS-008, FR-COM-019, FR-COM-020, FR-BKF-012, FR-BKF-014, FR-BKF-015, D-011, D-022, UX-40
- Policy: `Anonymous` (60/min per IP, §13) · Resource check: eligibility rules above
- Idempotency: n/a · Concurrency: n/a · Audit: no
- Request:
  `?serviceId=01938f00-…0105&wardId=1203&slotStartUtc=2026-12-02T03:15:00Z&slotEndUtc=2026-12-02T05:15:00Z&quantity=3&type=Individual&minRating=4&minPrice=350&maxPrice=500&badges=IdVerified,SkillChecked&sort=recommended&limit=20&cursor=`
  - Required: `serviceId`, `wardId` (enabled), `slotStartUtc` < `slotEndUtc` (future, a slot offered by `/slots`), `quantity` for `PerUnit`/`PerHour` (whole number ≥ 1; `PerHour` ≥ `MinHours`; ≤ `Services.MaxQuantity` — default 20 units / 12 hours, FR-BKF-015 → `QUANTITY_TOO_LARGE`, app offers "Get quotes"); `slotStartUtc` on the :00/:30 grid (`SLOT_NOT_ON_GRID`).
  - Optional filters: `type` `Individual|Company`; `minRating` `3|4`; `minPrice`/`maxPrice` (min ≤ max, clamped to the service range, D-011); `badges` any of `IdVerified,BusinessVerified,SkillChecked` (SkillChecked = for this service's category).
  - `sort`: `recommended` (default) | `rating` | `price`. Cursor paging (`limit` default 20, max 100); the cursor fixes the order of this result set so rotation does not shuffle pages.
- Response 200:
  ```json
  { "totalCount": 12, "nextCursor": "eyJvIjoyMH0",
    "items": [ { "providerId": "0193a2b0-11aa-7e3c-8d45-6f7081920a3b", "type": "Individual", "displayName": "Hari T.",
                 "photo": { "fileId": "…", "url": "https://…", "expiresAtUtc": "2026-11-30T08:55:00Z" },
                 "badges": [ "PhoneVerified", "IdVerified" ], "ratingAverage": 4.6, "ratingCount": 23, "completedJobCount": 41,
                 "memberSince": "2025-03-01", "isNew": false, "priceBasis": "PerHour", "rate": 400, "unitName": null,
                 "estimatedTotal": 1200, "freeAtSlot": true, "nextAvailableAtUtc": "2026-12-01T05:15:00Z" } ] }
  ```
  - `ratingAverage` is `null` and `isNew = true` when `ratingCount` < `search.new-provider-review-threshold` (3) — shown as "New" (D-022, FR-SRC-008); hidden reviews are already excluded.
  - `estimatedTotal` = rate × quantity (`Fixed`/`StartingFrom`: rate). Full price, visit fee and terms: `POST /bookings/price-preview` (`API_BOOKINGS_COMMUNICATION.md`).
  - **Recommended order (D-022, FR-SRC-005):** soonest `nextAvailableAtUtc` → `ratingAverage` (only with ≥ 3 reviews) → `completedJobCount`, with rotation: one of the top 5 positions (`search.new-provider-slots-in-top5` = 1) shows a randomly chosen new provider (fewer than 3 reviews) from the eligible list, when one exists (FR-SRC-008). `rating`: rating desc, providers with < 3 reviews last, then completed jobs. `price`: rate asc. Unverified complaint counts are never an input.
- Errors: 404 `NOT_FOUND` (unknown/inactive service); 422 `VALIDATION_FAILED` (`wardId: AREA_NOT_ENABLED`, `serviceId: SERVICE_NOT_FIXED_PRICE`, `quantity: REQUIRED|OUT_OF_RANGE|QUANTITY_TOO_LARGE`, `slotStartUtc: DATE_IN_PAST|SLOT_NOT_ON_GRID`, `minPrice: OUT_OF_RANGE`).
- Side effects: `ops.ProductEvents` `search` (service, ward, result count — no personal data; `X-Anonymous-Id` for logged-out visitors, T-11).
- Tables: prv.Providers, prv.ProviderServices, prv.ProviderServiceAreas, prv.AvailabilityRules, prv.DaysOff, prv.WorkerProfiles, prv.CompanyMembers, prv.ProviderBadges, bkg.BookingAssignments, bkg.Bookings, cat.Services, cat.ServiceCategories, geo.Wards, idn.Users, fil.Files, ops.ProductEvents
- Tests: approved on-duty provider covering the ward and free → listed; each exclusion produces absence: Submitted/Suspended provider, owner Restricted, off duty, `RateStatus = OutOfRange`, ward not covered, ward disabled, day off, overlapping assignment, held Requested booking, ID change pending, company with no free assignable member (only member off duty), company whose only free member has KYC pending, company-wide closed day, member outside own weekly hours, company with 2 free members and 2 accepted-but-unassigned overlapping bookings (absent) vs. 2 Requested bookings (listed); with a new provider ranked 9th, one of the top 5 is a new provider; quantity 21 units → 422 `QUANTITY_TOO_LARGE`; slot at 09:15 → `SLOT_NOT_ON_GRID`; `minRating=4` hides a 3.9 provider; `type=Company` filter; provider with 2 reviews has `ratingAverage = null` and sorts after rated ones under `sort=rating`; `sort=price` ascending; per-hour without quantity → 422; response contains no phone/address fields; 61st request in a minute from one IP → 429.

### GET /providers/{providerId} — Public provider profile
- Screens: C-07, C-15/C-16/C-10/C-30 (name links) · Requirements: FR-WRK-011, FR-TRS-001, FR-SRC-004/006, FR-REV-005/006, D-013, D-022, D-026, UX-40
- Policy: `Anonymous` · Resource check: provider `Approved` (Suspended/Rejected/Draft → 404)
- Idempotency: n/a · Concurrency: n/a · Audit: no
- Request: none.
- Response 200:
  ```json
  { "providerId": "0193a2b0-11aa-7e3c-8d45-6f7081920a3b", "type": "Individual", "displayName": "Hari T.",
    "photo": { "fileId": "…", "url": "https://…", "expiresAtUtc": "…" }, "bio": "8 years fixing taps and pipes in Lalitpur.",
    "memberSince": "2025-03-01", "isBookable": true,
    "badges": [ { "badgeId": "0193a3c0-…01", "badge": "PhoneVerified" }, { "badgeId": "0193a3c0-…02", "badge": "IdVerified" },
                { "badgeId": "0193a3c0-…03", "badge": "SkillChecked", "categoryId": "01938f00-…0001", "categoryName": "Plumbing" } ],
    "ratingAverage": 4.6, "ratingCount": 23, "isNew": false, "completedJobCount": 41,
    "services": [ { "serviceId": "01938f00-0a01-7b00-8000-000000000101", "name": "Tap repair", "categoryName": "Plumbing",
                    "bookingMode": "Both", "priceBasis": "Fixed", "rate": 650, "unitName": null, "minHours": null } ],
    "areas": [ { "municipalityId": 120, "municipalityName": "Lalitpur Metropolitan City", "wardNos": [ 2, 3, 4 ] } ] }
  ```
  - Never: phone, legal/full name, DOB, documents, address, registration/PAN numbers, complaint counts, flags (FR-WRK-011).
  - Services with `RateStatus = OutOfRange` or inactive, and disabled wards, are omitted. `isBookable = false` when Approved but currently not bookable (off duty, ID change pending — UX-27, owner Restricted — hidden from search by FR-TRS-008).
  - Company: `displayName` = trade name, `type = Company`, logo as `photo`.
- Errors: 404 `NOT_FOUND`.
- Side effects: `ops.ProductEvents` `provider-viewed` (`X-Anonymous-Id` when logged out).
- Tables: prv.Providers, prv.ProviderBadges, prv.ProviderServices, prv.ProviderServiceAreas, prv.WorkerProfiles, cat.Services, geo.*, fil.Files, ops.ProductEvents
- Tests: approved provider → 200 with no private fields (assert absence of `phone`, `legalFullName`, `dateOfBirth`); suspended → 404; draft → 404; `OutOfRange` service omitted; revoked badge not shown; SkillChecked shows its category; off-duty → `isBookable = false`.

### GET /providers/{providerId}/reviews — Public reviews
- Screens: C-07 · Requirements: FR-REV-004/005/006, UX-28
- Policy: `Anonymous` · Resource check: provider `Approved`, else 404
- Idempotency: n/a · Concurrency: n/a · Audit: no
- Request: `?cursor=&limit=20` (max 100).
- Response 200:
  ```json
  { "summary": { "ratingAverage": 4.6, "ratingCount": 23 },
    "items": [ { "rating": 5, "comment": "Came on time and fixed the leak quickly.", "reviewerFirstName": "Sita",
                 "serviceName": "Tap repair", "createdAtUtc": "2026-11-21T09:12:00Z",
                 "reply": { "body": "Thank you, didi!", "createdAtUtc": "2026-11-21T12:00:00Z" } } ],
    "nextCursor": null }
  ```
  Hidden reviews and hidden replies are never returned (FR-REV-005). Company reviews count for the company; the member is not named (FR-REV-006).
- Errors: 404 `NOT_FOUND`.
- Side effects: none.
- Tables: trs.Reviews, trs.ReviewReplies, bkg.Bookings, cat.Services, idn.Users
- Tests: newest first; hidden review absent and not counted in `summary`; hidden reply → `reply: null`; reviewer shown by first name only; suspended provider → 404.

### GET /providers/{providerId}/availability — Upcoming free slots of one provider
- Screens: C-07 · Requirements: FR-SRC-002, FR-SRC-004
- Policy: `Anonymous` · Resource check: provider `Approved`, else 404
- Idempotency: n/a · Concurrency: n/a · Audit: no
- Request: `?serviceId=…&wardId=1203&from=2026-12-01&to=2026-12-14&limit=5` — local dates, range ≤ 14 days, `limit` 1–20 (default 5); `quantity` as search when the service needs it (slot grid and length as `/slots`).
- Response 200:
  ```json
  { "items": [ { "slotStartUtc": "2026-12-01T05:15:00Z", "slotEndUtc": "2026-12-01T07:15:00Z" } ] }
  ```
  Same eligibility rules as search for that provider; empty when it doesn't offer the service or cover the ward.
- Errors: 404 `NOT_FOUND`; 422 `VALIDATION_FAILED` (`to` before `from`, range > 14 days, ward disabled).
- Side effects: none.
- Tables: as provider search
- Tests: returns ≤ `limit` future slots; day off excluded; assigned slot excluded; ward not covered → empty list; 20-day range → 422.

---

## 5. Uploads and files
Two-step upload and signed viewing (API_CONTRACT §10, NFR-SEC-005, UX-36). Attachment limits per kind are enforced by the
endpoint that attaches the upload.

### POST /uploads — Upload a file
- Screens: A-03 (none), C-05, C-08, C-09, C-12, C-23, C-24, C-26, P-02, P-03, P-04, P-13, P-15, P-20, CO-01, CO-02 · Requirements: NFR-SEC-005, NFR-PERF-003, UX-36
- Policy: `Authenticated`; purpose `CategoryIcon` needs `Staff:catalog.manage` · Resource check: none
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `multipart/form-data` — `file`, `purpose`.
  - `purpose` (`fil.Files.Purpose`): `KycDocument|BookingPhoto|WorkEvidence|ChatPhoto|CaseEvidence|ProfilePhoto|CategoryIcon`.
  - Types (checked by content, not only the header): JPEG/PNG/WebP ≤ 8 MB for all purposes; PDF ≤ 10 MB only for `KycDocument` (company documents and skill certificates, T-15).
  - Photo location data (EXIF/GPS) is removed before storage (T-15).
- Response 201:
  ```json
  { "uploadId": "0193a6f2-9b8a-7c6d-8e5f-4a3b2c1d0e9f", "purpose": "KycDocument", "contentType": "image/jpeg",
    "sizeBytes": 734002, "scanStatus": "Pending", "expiresAtUtc": "2026-12-01T08:45:00Z" }
  ```
  `uploadId` is the file's `PublicId`. Unattached uploads are deleted after 24 h.
- Errors: 413 `FILE_TOO_LARGE`; 415 `UNSUPPORTED_FILE_TYPE`; 422 `VALIDATION_FAILED` (`purpose`); 403 `FORBIDDEN` (`CategoryIcon` without permission).
- Side effects: object stored under a private `StorageKey`; `Files` row with `Sha256`, `Sensitivity` (`KycDocument` → Restricted; `ProfilePhoto`, `CategoryIcon` → Public; others → Private), `ScanStatus = Pending`; virus scan queued. Attaching a `Rejected` file fails with `FILE_REJECTED`.
- Tables: fil.Files, com.OutboxMessages (scan job)
- Tests: JPEG photo → 201; 9 MB JPEG → 413; PDF with `BookingPhoto` → 415; `.exe` renamed to `.jpg` → 415 (content check); customer uploading `CategoryIcon` → 403; same key retried → same `uploadId`; EICAR test file → `ScanStatus = Rejected`, later attach → 422 `FILE_REJECTED`.

### GET /files/{fileId}/view-link — Short-lived signed link to view a file
- Screens: P-02, P-03, CO-02 (own thumbnails), C-15, C-24, C-26, P-13 (booking/case/chat photos), AD-03 (KYC review) · Requirements: NFR-SEC-005, FR-COM-018, D-018
- Policy: `Anonymous` for `Sensitivity = Public`; otherwise `Authenticated` / `Staff:<permission>` per purpose · Resource check: per purpose (below), failure → 404
- Idempotency: n/a · Concurrency: n/a · Audit: **yes for every `KycDocument` link** (owner, company admin or staff)
- Request: none.
- Response 200:
  ```json
  { "url": "https://files.example/kyc/…?sig=…", "expiresAtUtc": "2026-11-30T08:50:00Z" }
  ```
  Link valid 5 minutes for `Private`/`Restricted` files; 24 hours and cacheable for `Public` files (`upload.public-link-hours`, T-12); read-only, `Content-Disposition: inline`.
- Access per purpose:
  - `KycDocument` (Restricted): the uploader/`KycDocuments.OwnerUserId`; the company's admins for company documents only (`CompanyRegistration`, `PanVatCertificate`, `AuthorityLetter`) — never members' ID or selfie (FR-COM-018); `Staff:kyc.review`.
  - `BookingPhoto`, `WorkEvidence`, `ChatPhoto`: parties of the booking/job request as defined in `API_BOOKINGS_COMMUNICATION.md`; support/admin only through an assigned case (D-018).
  - `CaseEvidence`: case parties, assigned support agent, `Staff:disputes.view`.
  - `ProfilePhoto`, `CategoryIcon`: anyone.
- Errors: 404 `NOT_FOUND` (unknown, deleted, not allowed, or scan `Rejected`); 409 `FILE_NOT_READY` (scan still `Pending`).
- Side effects: audit `file.view-link` for KYC files (actor, file id, purpose — no content).
- Tables: fil.Files, prv.KycDocuments, prv.CompanyMembers, bkg.BookingFiles, com.Messages, trs.CaseMessages, ops.AuditLogs
- Tests: owner gets own selfie link (audited); company admin requests member's selfie → 404; company admin gets company registration certificate → 200 (audited); `Staff:kyc.review` → 200 (audited); support agent without permission → 404; customer of another booking requests a booking photo → 404; pending scan → 409; KYC link expires after 5 min; provider photo link valid 24 h; anonymous user gets a provider photo link but 404 for a KYC file; uploaded photo served without EXIF/GPS data.

---

## 6. Provider onboarding (KYC applications)
One row per submission round in `prv.ProviderApplications` (FR-WRK-006, FR-COM-003). Types: `Individual` (6 steps:
personal, documents, services, rates, areas, availability), `Company` (6: company, company-documents, services, rates,
areas, availability), `Member` (2: personal, documents — company members, and company admins who want to be assignable,
UX-19), `IdChange` (2: personal, documents — re-review of verified identity data after approval, UX-27).
Steps can be saved in any order while the application is `Draft` or `ChangesRequested`; submit re-validates all steps.
KYC decisions (start review, approve, reject, request changes) are admin endpoints in `API_PAYMENTS_ADMIN_SUPPORT.md`;
their effects: Approved → provider/badges/`IdVerifiedAtUtc`/`CanBeAssigned`, and a re-review round's `DraftJson` copied to the live profile; Rejected → `ReapplyAllowedAfterUtc` = review time + `provider.reapply-days` (30).

**Where step data is saved (T-06).** First-time rounds (provider/person never approved) write the live rows
(`WorkerProfiles`, `CompanyProfiles`, `ProviderServices`, …), which are not public until approval. **Re-review rounds**
(`IdChange`, a `Company` round on an Approved company, a `Member` round of an already verified person) save step values in
`ProviderApplications.DraftJson`; the live, verified data stays unchanged and in use until an admin approves, then it is
copied over. New KYC documents are always new `KycDocuments` rows on the round. Rejected → the draft is discarded.

**Application object** (returned by create, GET and every step):
```json
{ "applicationId": "0193a6e1-3c4d-7e5f-8a6b-7c8d9e0f1a2b", "type": "Individual", "status": "Draft", "currentStep": "rates",
  "providerId": "0193a2b0-11aa-7e3c-8d45-6f7081920a3b", "companyId": null, "previousApplicationId": null,
  "steps": [ { "step": "personal", "state": "Complete" }, { "step": "documents", "state": "Complete" },
             { "step": "services", "state": "Complete" }, { "step": "rates", "state": "Missing" },
             { "step": "areas", "state": "Missing" }, { "step": "availability", "state": "Missing" } ],
  "submittedAtUtc": null,
  "decision": null,
  "reapplyAllowedFromUtc": null,
  "data": { "personal": { "legalFullName": "Hari Prasad Thapa", "dateOfBirth": "1996-04-12", "gender": "Male",
                          "photo": { "fileId": "…", "url": "…", "expiresAtUtc": "…" }, "addressText": "Kupondole, near the bridge",
                          "homeWardId": 1203, "emergencyContactName": "Sita Thapa", "emergencyContactPhone": "+9779851098765",
                          "emergencyContactRelation": "Wife" },
            "documents": [ { "documentType": "CitizenshipFront", "fileId": "…", "reviewStatus": "Pending",
                             "documentNumber": "27-01-76-04512", "issueDistrictId": 25 } ],
            "services": [ { "serviceId": "01938f00-…0101", "name": "Tap repair" } ], "experienceYears": 8,
            "rates": [], "wardIds": [], "weekly": [] },
  "isReReview": false,
  "history": [] }
```
- `isReReview = true` → `data` shows the draft from `DraftJson`; the live profile is unchanged until approval.
- `decision` (after review): `{ "status": "ChangesRequested", "reason": { "code": "doc-unclear", "label": "ID photo is not clear" }, "note": "Back side is blurred.", "reviewedAtUtc": "…" }` — reviewer identity is never returned ("Verification team").
- `history[]`: earlier rounds `{ applicationId, status, submittedAtUtc, reviewedAtUtc, reason }` via `PreviousApplicationId`.
- Document entries never include file contents; thumbnails via `GET /files/{fileId}/view-link`.
- Step `state`: `Complete | Missing | ChangesRequested` (a step with a `Rejected` document is `ChangesRequested`; the admin's reason and note are per round — there is no per-step reason column).

### POST /provider-applications — Start an application
- Screens: P-01, CO-01, CO-03 ("Verify my ID"), P-02/P-03 (ID change) · Requirements: FR-WRK-001, FR-WRK-010, FR-WRK-012, FR-COM-001, FR-COM-010, FR-COM-016, D-013, D-016, UX-19, UX-27
- Policy: `Authenticated` · Resource check: own (applicant = caller)
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "type": "Individual" }` — `Individual|Company|Member|IdChange`.
- Rules by type:
  - `Individual`: caller has no active company membership and no Individual provider other than a `Rejected` one (D-016); if the previous round was rejected, now ≥ `ReapplyAllowedAfterUtc` (`provider.reapply-days` = 30, FR-WRK-012). Creates or reuses the caller's `Providers` row (`Type = Individual`, `Status = Draft`, `DisplayName` = first name + last initial once personal details exist, D-026) and grants role `IndividualWorker`.
  - `Company`: caller has no Individual provider (non-rejected) and no active membership. Creates `Providers` (`Type = Company`, `Draft`), a `CompanyMembers` row (`CompanyAdmin`, `Active`, `CanBeAssigned = 0`) and grants `CompanyAdmin`. On an **Approved** company this starts a re-review round (legal data change, CO-01): step data goes to `DraftJson` and the company stays bookable on its approved data (FR-WRK-012, T-06).
  - `Member`: caller has an active membership (`Member` or `CompanyAdmin`) and no approved personal ID. Usually created automatically by invitation accept; company admins create it from CO-03 (FR-COM-016).
  - `IdChange`: caller's personal ID is approved (`IdVerifiedAtUtc` set). Step data goes to `DraftJson`; the provider stays bookable while drafting.
  - Any type: no other open application (`Draft|Submitted|UnderReview|ChangesRequested`) of the same track.
- Response 201 (`Location`, `ETag`): application object.
- Errors: 409 `PROVIDER_IDENTITY_CONFLICT` (D-016: already an individual worker / member of a company); 409 `APPLICATION_ALREADY_OPEN` (body extension `applicationId`); 409 `REAPPLY_NOT_YET_ALLOWED` (extension `reapplyAllowedFromUtc`); 422 `VALIDATION_FAILED` (`type`).
- Side effects: `ProviderApplications` (`Draft`, `PreviousApplicationId` = last round of that track if any); provider/member rows and role as above.
- Tables: prv.ProviderApplications, prv.Providers, prv.CompanyMembers, prv.WorkerProfiles, idn.UserRoles
- Tests: customer starts Individual → 201, role granted, provider Draft; second Individual while one is Draft → 409 `APPLICATION_ALREADY_OPEN`; active company member starts Individual → 409 `PROVIDER_IDENTITY_CONFLICT`; rejected 10 days ago → 409 with date; rejected 31 days ago → 201 with `previousApplicationId`; `Member` without membership → 409 `PROVIDER_IDENTITY_CONFLICT`; `IdChange` without approved ID → 409 `PROVIDER_IDENTITY_CONFLICT`; same key retried → one application.

### GET /provider-applications/me — My applications (one per track)
- Screens: P-01, P-02…P-09, CO-01, CO-02 · Requirements: FR-WRK-006, FR-WRK-008, FR-WRK-012
- Policy: `ProviderApplicant` · Resource check: own
- Idempotency: n/a · Concurrency: n/a · Audit: no
- Request: none.
- Response 200:
  ```json
  { "items": [ { "applicationId": "0193a6e1-3c4d-7e5f-8a6b-7c8d9e0f1a2b", "type": "Company", "status": "Approved",
                 "currentStep": null, "submittedAtUtc": "2026-11-10T06:00:00Z", "reapplyAllowedFromUtc": null },
               { "applicationId": "0193a7aa-0000-7111-8222-333344445555", "type": "Member", "status": "Draft",
                 "currentStep": "documents", "submittedAtUtc": null, "reapplyAllowedFromUtc": null } ],
    "pendingInvitation": { "invitationId": "0193a8b1-4d5e-7f60-8a1b-2c3d4e5f6071", "companyTradeName": "Sparkle Cleaners",
                           "expiresAtUtc": "2026-12-05T06:00:00Z" } }
  ```
  Latest round per track. `pendingInvitation` = a `Pending`, unexpired invitation for the caller's verified phone (P-01 banner → P-22, accepted in-app with `POST /me/company-invitations/{invitationId}/accept`, FR-COM-024).
- Errors: none beyond §0.1 (no applications → `items: []`).
- Side effects: none.
- Tables: prv.ProviderApplications, prv.CompanyInvitations, prv.Providers
- Tests: no applications → empty list; company admin with company + member tracks sees both; other users' applications never listed; invitation for another phone not shown.

### GET /provider-applications/{applicationId} — Application detail, status and history
- Screens: P-02…P-09, CO-01, CO-02 · Requirements: FR-WRK-006, FR-WRK-008, FR-WRK-012, FR-COM-003
- Policy: `ProviderApplicant` · Resource check: own, else 404
- Idempotency: n/a · Concurrency: returns `ETag` · Audit: no
- Request: none. Response 200: application object (incl. `decision`, `history`).
- Errors: 404 `NOT_FOUND`.
- Side effects: none.
- Tables: prv.ProviderApplications, prv.WorkerProfiles, prv.CompanyProfiles, prv.KycDocuments, prv.ProviderServices, prv.ProviderServiceAreas, prv.AvailabilityRules, ops.ReasonCodes, fil.Files
- Tests: own → 200; another user's application → 404; company member's application requested by their company admin → 404 (FR-COM-018); ChangesRequested shows reason label and note; rejected shows `reapplyAllowedFromUtc`.

### PUT /provider-applications/{applicationId}/personal — Step: personal details
- Screens: P-02 · Requirements: FR-WRK-001, FR-WRK-010, FR-WRK-012, FR-AUTH-011, FR-GEO-001, FR-COM-005, FR-COM-018, NFR-PRV-001, D-024, D-025
- Policy: `ProviderApplicant` · Resource check: own, else 404; type `Individual|Member|IdChange`
- Idempotency: n/a (PUT) · Concurrency: If-Match required · Audit: yes for `IdChange` (verified identity data)
- Request:
  ```json
  { "legalFullName": "Hari Prasad Thapa", "dateOfBirth": "1996-04-12", "gender": "Male",
    "photoUploadId": "0193a6f2-9b8a-7c6d-8e5f-4a3b2c1d0e9f", "addressText": "Kupondole, near the bridge", "homeWardId": 1203,
    "emergencyContactName": "Sita Thapa", "emergencyContactPhone": "9851098765", "emergencyContactRelation": "Wife" }
  ```
  - `legalFullName` 2–150 (Latin or Devanagari; schema size wins, T-14); `dateOfBirth` AD date (apps convert from BS), age ≥ 18 today (`AGE_UNDER_18`, D-025).
  - `gender` optional: `Female|Male|Other|PreferNotToSay`. `photoUploadId` required for `Individual` (FR-WRK-001), optional otherwise, purpose `ProfilePhoto`.
  - `addressText` 1–300; `homeWardId` must exist (any ward, `enabledOnly=false`).
  - `emergencyContactName` 1–150; `emergencyContactPhone` valid Nepal mobile, not the caller's phone (`OWN_PHONE`); `emergencyContactRelation` optional, ≤ 50.
- Response 200: application object + new `ETag`.
- Errors: 404; 409 `INVALID_STATE_TRANSITION` (not `Draft`/`ChangesRequested`); 422 `VALIDATION_FAILED` (`STEP_NOT_APPLICABLE` for `Company` type); 412.
- Side effects: first-time round → `WorkerProfiles` upsert, individual photo → `Providers.ProfilePhotoFileId`, `Providers.DisplayName` = first name + last initial; re-review round → `DraftJson` only (live data unchanged until approval, T-06); `CurrentStep`. A member's photo is stored as the user photo (`CustomerProfiles.ProfilePhotoFileId`; no member photo column). Never visible to company admins (FR-COM-018).
- Tables: prv.ProviderApplications, prv.WorkerProfiles, prv.Providers, fil.Files, geo.Wards
- Tests: success; DOB giving age 17 → 422 `AGE_UNDER_18`; emergency phone = own phone → `OWN_PHONE`; another user's application → 404; Submitted application → 409; stale ETag → 412; step on a `Company` application → 422 `STEP_NOT_APPLICABLE`; display name becomes "Hari T."; `IdChange` round with a new name → live `LegalFullName` and public name unchanged until approval.

### PUT /provider-applications/{applicationId}/documents — Step: ID front/back + selfie
- Screens: P-03 · Requirements: FR-WRK-002, FR-WRK-010, FR-WRK-012, FR-COM-005, FR-COM-018, NFR-SEC-005/006, NFR-PRV-001, D-013, OD-09
- Policy: `ProviderApplicant` · Resource check: own, else 404; type `Individual|Member|IdChange`
- Idempotency: n/a (PUT) · Concurrency: If-Match required · Audit: yes (document set replaced)
- Request:
  ```json
  { "idDocumentKind": "Citizenship", "frontUploadId": "0193a6f2-…a1", "backUploadId": "0193a6f2-…a2",
    "selfieUploadId": "0193a6f2-…a3", "documentNumber": "27-01-76-04512", "issueDistrictId": 25, "consentGiven": true }
  ```
  - `idDocumentKind` `Citizenship|NationalId`; three uploads required, own, purpose `KycDocument`, not `Rejected`.
  - `documentNumber` required, 3–50 (`KycDocuments.DocumentNumber`, stored on the front-side row; never logged, NFR-SEC-006); `issueDistrictId` required, an existing `geo.Districts` id (T-05).
  - `consentGiven` must be true (NFR-PRV-001); the consent is recorded in the audit entry of this step (no separate column).
- Response 200: application object + `ETag`.
- Errors: 404; 409 `INVALID_STATE_TRANSITION`; 422 `VALIDATION_FAILED` (`UPLOAD_INVALID`, `FILE_REJECTED`, `REQUIRED`); 412.
- Side effects: `KycDocuments` rows (`CitizenshipFront/Back` or `NationalIdFront/Back`, `Selfie`, `ReviewStatus = Pending`, `OwnerUserId` = caller) replacing this round's previous ID rows; files keep `Sensitivity = Restricted`. For `IdChange` the bookability pause starts at submit, not here.
- Tables: prv.KycDocuments, prv.ProviderApplications, geo.Districts, fil.Files, ops.AuditLogs
- Tests: success stores number and district; unknown `issueDistrictId` → 422; 2-char document number → `MIN_LENGTH`; missing back → 422 `REQUIRED`; upload with purpose `BookingPhoto` → `UPLOAD_INVALID`; another user's upload → `UPLOAD_INVALID`; consent false → 422; another user's application → 404; document numbers never appear in logs.

### PUT /provider-applications/{applicationId}/services — Step: services, experience, evidence
- Screens: P-04 · Requirements: FR-WRK-003, FR-COM-006, FR-CAT-007, FR-TRS-001, D-013
- Policy: `ProviderApplicant` · Resource check: own, else 404; type `Individual|Company`
- Idempotency: n/a (PUT) · Concurrency: If-Match required · Audit: no
- Request:
  ```json
  { "services": [ { "serviceId": "01938f00-0a01-7b00-8000-000000000101" }, { "serviceId": "01938f00-0a01-7b00-8000-000000000102" } ],
    "experienceYears": 8,
    "evidence": [ { "kind": "SkillCertificate", "uploadId": "0193a6f2-…b1" }, { "kind": "PastWorkPhoto", "uploadId": "0193a6f2-…b2" } ] }
  ```
  - ≥ 1 active service (`SERVICE_INACTIVE`); `experienceYears` 0–60, required for `Individual` (one value per provider — the schema has no per-category column); evidence optional, purpose `KycDocument` (PDF allowed for certificates, T-15).
- Response 200: application object + `ETag`.
- Errors: 404; 409 `INVALID_STATE_TRANSITION`; 422 `VALIDATION_FAILED` (`STEP_NOT_APPLICABLE` for Member/IdChange); 412.
- Side effects: first-time round → `ProviderServices` set (`IsActive`, rate kept if present), `WorkerProfiles.ExperienceYears`; re-review round → `DraftJson`; evidence → `KycDocuments` (`SkillCertificate`, `PastWorkPhoto`). Evidence never adds "Skill checked" (FR-TRS-001).
- Tables: prv.ProviderServices, prv.WorkerProfiles, prv.KycDocuments, cat.Services
- Tests: success; empty list → 422; inactive service → `SERVICE_INACTIVE`; Member application → `STEP_NOT_APPLICABLE`; removing a service drops its rate from the rates step state.

### PUT /provider-applications/{applicationId}/rates — Step: rates within the admin range
- Screens: P-05 · Requirements: FR-WRK-004, FR-CAT-003/004, FR-COM-006, D-011, D-014
- Policy: `ProviderApplicant` · Resource check: own, else 404; type `Individual|Company`
- Idempotency: n/a (PUT) · Concurrency: If-Match required · Audit: no
- Request:
  ```json
  { "rates": [ { "serviceId": "01938f00-0a01-7b00-8000-000000000101", "rate": 650 } ] }
  ```
  - One entry per selected service that allows fixed price (`FixedPrice`/`Both`); `rate` > 0, ≤ 2 decimals, `MinPrice ≤ rate ≤ MaxPrice` (current range, re-read on save).
- Response 200: application object + `ETag`.
- Errors: 422 `RATE_OUT_OF_RANGE` (`errors: { "rates[0].rate": ["RATE_OUT_OF_RANGE"] }`, extension `allowedRanges: [{ serviceId, minPrice, maxPrice }]`); 422 `VALIDATION_FAILED` (`SERVICE_NOT_OFFERED`, `SERVICE_NOT_FIXED_PRICE`); 404; 409; 412.
- Side effects: first-time round → `ProviderServices.Rate`, `RateStatus = Active`; re-review round → `DraftJson`.
- Tables: prv.ProviderServices, prv.ProviderApplications, cat.Services
- Tests: rate inside range → 200; rate 950 with max 900 → 422 `RATE_OUT_OF_RANGE` with the range; rate for a service not selected → `SERVICE_NOT_OFFERED`; rate for a quotation-only service → `SERVICE_NOT_FIXED_PRICE`; admin narrowed the range after page load → 422 with the new range.

### PUT /provider-applications/{applicationId}/areas — Step: service areas
- Screens: P-06 · Requirements: FR-WRK-005, FR-GEO-002/003, FR-COM-006, D-020, D-021
- Policy: `ProviderApplicant` · Resource check: own, else 404; type `Individual|Company`
- Idempotency: n/a (PUT) · Concurrency: If-Match required · Audit: no
- Request: `{ "wardIds": [ 1201, 1202, 1203 ] }` — ≥ 1, unique, existing and enabled.
- Response 200: application object + `ETag`.
- Errors: 422 `VALIDATION_FAILED` (`wardIds[2]: AREA_NOT_ENABLED|AREA_UNKNOWN`, `REQUIRED`); 404; 409; 412.
- Side effects: first-time round → `ProviderServiceAreas` replaced; re-review round → `DraftJson`.
- Tables: prv.ProviderServiceAreas, prv.ProviderApplications, geo.Wards
- Tests: success; empty list → 422; disabled ward → `AREA_NOT_ENABLED`; duplicates collapsed; another user's application → 404.

### PUT /provider-applications/{applicationId}/availability — Step: weekly hours
- Screens: P-07 · Requirements: FR-WRK-005, FR-COM-006, D-024
- Policy: `ProviderApplicant` · Resource check: own, else 404; type `Individual|Company`
- Idempotency: n/a (PUT) · Concurrency: If-Match required · Audit: no
- Request:
  ```json
  { "weekly": [ { "dayOfWeek": 0, "ranges": [ { "start": "09:00", "end": "13:00" }, { "start": "14:00", "end": "18:00" } ] },
                { "dayOfWeek": 6, "ranges": [] } ] }
  ```
  - `dayOfWeek` 0–6 (0 = Sunday); local `HH:mm` Asia/Kathmandu; 30-minute steps (`TIME_STEP`, P-07); `start < end` (`END_BEFORE_START`); no overlaps in a day (`RANGE_OVERLAP`); ≥ 1 range in the week (onboarding).
- Response 200: application object + `ETag`.
- Errors: 422 `VALIDATION_FAILED`; 404; 409; 412.
- Side effects: first-time round → provider-level `AvailabilityRules` (`MemberUserId IS NULL`) replaced; re-review round → `DraftJson`.
- Tables: prv.AvailabilityRules, prv.ProviderApplications
- Tests: success; 09:15 → `TIME_STEP`; 13:00–09:00 → `END_BEFORE_START`; overlapping ranges → `RANGE_OVERLAP`; all days empty → 422; `dayOfWeek = 7` → 422.

### PUT /provider-applications/{applicationId}/company — Step: company details
- Screens: CO-01 · Requirements: FR-COM-001, FR-COM-003, FR-COM-015, FR-GEO-001, D-013
- Policy: `ProviderApplicant` · Resource check: own, else 404; type `Company`
- Idempotency: n/a (PUT) · Concurrency: If-Match required · Audit: yes (legal company data)
- Request:
  ```json
  { "legalName": "Sparkle Cleaning Services Pvt. Ltd.", "tradeName": "Sparkle Cleaners", "registrationNo": "214587/076/077",
    "panVatNo": "609876543", "officeAddressText": "Pulchowk, opposite the fire station", "officeWardId": 1205,
    "contactPhone": "9801234567", "email": "office@sparklecleaners.com.np", "representativeTitle": "Managing Director",
    "logoUploadId": null }
  ```
  - `legalName` 1–200; `tradeName` 1–150 (public); `registrationNo` 1–50; `panVatNo` 1–20, 9 digits (Nepal PAN); `officeAddressText` 1–300; `officeWardId` existing ward; `contactPhone` Nepal mobile (shown to customers on active company bookings, FR-COM-015); `email` optional, ≤ 256, valid format (`CompanyProfiles.Email`, not public); `representativeTitle` 1–100; `logoUploadId` optional, purpose `ProfilePhoto`.
  - Representative = the caller (`RepresentativeUserId`); the representative's name and phone are the caller's account name and verified phone (CO-01 shows them read-only).
- Response 200: application object + `ETag`.
- Errors: 409 `COMPANY_ALREADY_REGISTERED` (registration or PAN number used by another company — "Already registered. Contact support."); 422 `VALIDATION_FAILED`; 404; 409 `INVALID_STATE_TRANSITION`; 412.
- Side effects: first-time round → `CompanyProfiles` upsert, `Providers.DisplayName` = trade name, logo → `Providers.ProfilePhotoFileId`; re-review round of an Approved company → `DraftJson` only (live company data unchanged until approval, T-06).
- Tables: prv.CompanyProfiles, prv.Providers, prv.ProviderApplications, fil.Files, ops.AuditLogs
- Tests: success; re-review round with a new legal name → live `LegalName` unchanged until approval; duplicate PAN → 409 (no other company named); PAN "12AB" → 422; Individual application → `STEP_NOT_APPLICABLE`; another user's application → 404.

### PUT /provider-applications/{applicationId}/company-documents — Step: business documents
- Screens: CO-02 · Requirements: FR-COM-002, FR-COM-018, FR-TRS-001, NFR-SEC-005, NFR-PRV-001, D-013, OD-09
- Policy: `ProviderApplicant` · Resource check: own, else 404; type `Company`
- Idempotency: n/a (PUT) · Concurrency: If-Match required · Audit: yes
- Request:
  ```json
  { "registrationCertificateUploadId": "0193a6f2-…c1", "panVatCertificateUploadId": "0193a6f2-…c2",
    "authorityLetterUploadId": "0193a6f2-…c3", "consentGiven": true }
  ```
  All three required, own, purpose `KycDocument` (PDF/JPEG/PNG).
- Response 200: application object + `ETag`.
- Errors: 422 `VALIDATION_FAILED` (`REQUIRED`, `UPLOAD_INVALID`, `FILE_REJECTED`); 404; 409; 412.
- Side effects: `KycDocuments` (`CompanyRegistration`, `PanVatCertificate`, `AuthorityLetter`, `Pending`). "Business verified" only after admin approval (FR-TRS-001).
- Tables: prv.KycDocuments, fil.Files, ops.AuditLogs
- Tests: success; missing authority letter → 422; PDF accepted; another user's upload → `UPLOAD_INVALID`; Member application → `STEP_NOT_APPLICABLE`.

### POST /provider-applications/{applicationId}/submit — Submit for KYC review
- Screens: P-08, P-09 (resubmit) · Requirements: FR-WRK-006, FR-WRK-012, FR-COM-003, FR-COM-005, FR-COM-016, FR-AUTH-015, NFR-LEG-001, D-025, UX-27
- Policy: `ProviderApplicant` · Resource check: own, else 404
- Idempotency: required · Concurrency: n/a (state checked in the transaction) · Audit: yes (`kyc.submit`)
- Request:
  ```json
  { "providerAgreementVersion": "2026.1", "confirmInformationTrue": true }
  ```
- Response 200: application object with `status = Submitted`. Resubmitting a `ChangesRequested` round creates a new round: response has a new `applicationId` and `previousApplicationId` = old round (old round stays `ChangesRequested` as history).
- Errors: 422 `APPLICATION_INCOMPLETE` (`errors` keyed by step, e.g. `{ "rates": ["MISSING"], "personal": ["AGE_UNDER_18"] }`, incl. `RATE_OUT_OF_RANGE` and disabled areas found on re-check); 409 `INVALID_STATE_TRANSITION` (not `Draft`/`ChangesRequested`, e.g. already submitted on another device); 409 `TERMS_VERSION_OUTDATED`; 422 `VALIDATION_FAILED` (`confirmInformationTrue`).
- Side effects: `SubmittedAtUtc`; `TermsAcceptances` (`ProviderAgreement`, version must equal `terms.version.provider-agreement`, T-03); first-time Individual/Company: `Providers.Status` → `Submitted`; re-review of an Approved provider/company keeps it `Approved` and bookable on its live data, `DraftJson` waits for the decision (FR-WRK-012, T-06); `IdChange` (or Member re-check) with a new ID document → `WorkerProfiles.IdDocumentChangedPendingReview = 1` (not bookable/assignable until approved, UX-27); outbox `kyc.application-submitted` (AD-02 queue, applicant notification).
- Tables: prv.ProviderApplications, prv.Providers, prv.WorkerProfiles, prv.KycDocuments, idn.TermsAcceptances, com.OutboxMessages, ops.AuditLogs
- Tests: complete Individual → Submitted, provider Submitted; missing rates → 422 with `rates: MISSING`; DOB now under 18 → 422; second submit → 409; same Idempotency-Key retried → same response, one submission; resubmit after ChangesRequested → new round linked to the old; IdChange with new documents → provider disappears from search until approval; ID change with only name corrected and same documents → provider stays in search; another user's application → 404.

---

## 7. Provider profile and settings (after approval)
For approved individual workers and company admins (company settings = the company provider). Members manage only duty
and days off (FR-COM-014). Commission, earnings, payouts and payout account are in `API_PAYMENTS_ADMIN_SUPPORT.md`; job
lists in `API_BOOKINGS_COMMUNICATION.md`. Changes to services, rates, areas or hours never change existing bookings.

### GET /provider/profile — My provider profile and bookability
- Screens: P-10, P-18, P-23 · Requirements: FR-WRK-009/010/011/012, FR-CAT-009, FR-TRS-001
- Policy: `Provider` · Resource check: provider-scoped (caller's provider or company)
- Idempotency: n/a · Concurrency: returns `ETag` · Audit: no
- Request: none.
- Response 200:
  ```json
  { "providerId": "0193a2b0-11aa-7e3c-8d45-6f7081920a3b", "type": "Individual", "displayName": "Hari T.", "status": "Approved",
    "photo": { "fileId": "…", "url": "…", "expiresAtUtc": "…" }, "bioEn": "8 years fixing taps and pipes.", "bioNe": null,
    "memberSince": "2025-03-01", "ratingAverage": 4.6, "ratingCount": 23, "completedJobCount": 41,
    "badges": [ { "badgeId": "0193a3c0-…01", "badge": "PhoneVerified" }, { "badgeId": "0193a3c0-…02", "badge": "IdVerified" } ], "isOnDuty": true,
    "bookability": { "isBookable": true, "reasons": [], "outOfRangeServiceCount": 1 },
    "openApplication": null }
  ```
  `bookability.reasons`: `OffDuty`, `IdChangePending`, `NoActiveRates`, `NoAreas`, `NoHours`, `AccountRestricted`. Company: `isOnDuty` is null (member-level duty).
- Errors: 403 `PROVIDER_NOT_APPROVED` (policy).
- Side effects: none.
- Tables: prv.Providers, prv.ProviderBadges, prv.ProviderServices, prv.WorkerProfiles, prv.ProviderApplications, fil.Files
- Tests: approved worker → 200; Submitted applicant → 403 `PROVIDER_NOT_APPROVED`; company member → 403 (policy); one OutOfRange rate counted; ID change pending → `IdChangePending`.

### PUT /provider/profile — Edit photo and bio
- Screens: P-18, P-23 · Requirements: FR-WRK-011
- Policy: `Provider` · Resource check: provider-scoped
- Idempotency: n/a (PUT) · Concurrency: If-Match required · Audit: no
- Request: `{ "photoUploadId": "0193a6f2-…d1", "removePhoto": false, "bioEn": "8 years fixing taps and pipes.", "bioNe": "…" }`
  - Photo purpose `ProfilePhoto` (company: logo); `bioEn`/`bioNe` ≤ 500 each, optional. Display name is derived (D-026) and not editable here; identity data changes need an `IdChange` application (FR-WRK-010).
- Response 200: profile + new `ETag`.
- Errors: 422 `VALIDATION_FAILED`; 412.
- Side effects: `Providers.ProfilePhotoFileId`, `BioEn`, `BioNe`.
- Tables: prv.Providers, fil.Files
- Tests: success; 501-char bio → 422; `displayName` in body → 400 (unknown property); stale ETag → 412; CA edits own company only.

### GET /provider/services — My services with rates and ranges
- Screens: P-04, P-05, P-18, P-23 · Requirements: FR-WRK-003/004, FR-CAT-004/005/006/009, D-011, D-014, OD-04b
- Policy: `Provider` · Resource check: provider-scoped
- Idempotency: n/a · Concurrency: returns `ETag` (Providers) · Audit: no
- Request: none.
- Response 200:
  ```json
  { "experienceYears": 8,
    "items": [ { "serviceId": "01938f00-0a01-7b00-8000-000000000101", "name": "Tap repair",
                 "category": { "categoryId": "01938f00-…0001", "name": "Plumbing", "commissionPercent": 12.5 },
                 "bookingMode": "Both", "priceBasis": "Fixed", "unitName": null, "minHours": null,
                 "minPrice": 400, "maxPrice": 900, "visitFee": 300, "feeDisclosure": "…",
                 "rate": 650, "rateStatus": "Active", "isActive": true },
               { "serviceId": "01938f00-0a01-7b00-8000-000000000103", "name": "Pipe leak fix", "category": { "…": "…" },
                 "bookingMode": "FixedPrice", "priceBasis": "Fixed", "minPrice": 700, "maxPrice": 1200,
                 "rate": 600, "rateStatus": "OutOfRange", "isActive": true } ] }
  ```
  `commissionPercent` = current `CommissionRules` row of the category (D-014; bookings keep their own snapshot).
- Errors: none beyond §0.1.
- Side effects: none.
- Tables: prv.ProviderServices, cat.Services, cat.ServiceCategories, cat.CommissionRules, prv.WorkerProfiles
- Tests: lists active offered services; OutOfRange rate flagged; another company's services never returned (company isolation); member → 403.

### PUT /provider/services — Change which services I offer
- Screens: P-04 (after approval) · Requirements: FR-WRK-003, FR-COM-006, FR-CAT-004, FR-CAT-007, D-011
- Policy: `Provider` · Resource check: provider-scoped
- Idempotency: n/a (PUT) · Concurrency: If-Match required · Audit: no
- Request:
  ```json
  { "services": [ { "serviceId": "01938f00-0a01-7b00-8000-000000000101" },
                  { "serviceId": "01938f00-0a01-7b00-8000-000000000104", "rate": 500 } ],
    "experienceYears": 8 }
  ```
  - Full list of offered services (≥ 1, active). A newly added service that allows fixed price needs `rate` in range.
- Response 200: as GET + new `ETag`.
- Errors: 422 `RATE_OUT_OF_RANGE`; 422 `VALIDATION_FAILED` (`SERVICE_INACTIVE`, `REQUIRED` rate); 412.
- Side effects: removed services `IsActive = 0` (existing bookings unaffected); added rows `IsActive = 1`, `RateStatus = Active`.
- Tables: prv.ProviderServices, cat.Services, prv.WorkerProfiles, prv.Providers
- Tests: add a service with a valid rate; add fixed-price without rate → 422; remove a service with an upcoming booking → 200 and the booking unchanged; stale ETag → 412; member → 403.

### PUT /provider/rates — Update rates (fixes OutOfRange)
- Screens: P-05 · Requirements: FR-WRK-004, FR-CAT-004, FR-CAT-009, FR-COM-006, D-011, UX-14
- Policy: `Provider` · Resource check: provider-scoped
- Idempotency: n/a (PUT) · Concurrency: If-Match required · Audit: no
- Request: `{ "rates": [ { "serviceId": "01938f00-0a01-7b00-8000-000000000103", "rate": 750 } ] }` — only listed services change; each must be offered and allow fixed price; `MinPrice ≤ rate ≤ MaxPrice`, > 0, ≤ 2 decimals.
- Response 200: as `GET /provider/services` + new `ETag`.
- Errors: 422 `RATE_OUT_OF_RANGE` (field errors + `allowedRanges`); 422 `VALIDATION_FAILED` (`SERVICE_NOT_OFFERED`, `SERVICE_NOT_FIXED_PRICE`); 412.
- Side effects: `Rate`, `RateStatus = Active` (bookable again for that service, FR-CAT-009); new rates apply to new bookings only.
- Tables: prv.ProviderServices, cat.Services, prv.Providers
- Tests: OutOfRange service updated into range → `RateStatus = Active` and it reappears in search; rate below min → 422 `RATE_OUT_OF_RANGE`; service not offered → 422; existing Requested booking keeps its old price; stale ETag (admin changed range meanwhile) → 412.

### GET /provider/areas — My service areas
- Screens: P-06, P-18, P-23 · Requirements: FR-WRK-005, FR-GEO-002, FR-TRS-007
- Policy: `Provider` · Resource check: provider-scoped
- Idempotency: n/a · Concurrency: returns `ETag` · Audit: no
- Request: none.
- Response 200:
  ```json
  { "items": [ { "municipalityId": 120, "municipalityName": "Lalitpur Metropolitan City",
                 "wards": [ { "wardId": 1203, "wardNo": 3, "isEnabled": true }, { "wardId": 1204, "wardNo": 4, "isEnabled": false } ] } ] }
  ```
  `isEnabled = false` → "Not active now" (no new bookings there, FR-TRS-007).
- Errors: none beyond §0.1.
- Side effects: none. Tables: prv.ProviderServiceAreas, geo.*
- Tests: grouped by municipality; disabled ward flagged; member → 403.

### PUT /provider/areas — Replace my service areas
- Screens: P-06 · Requirements: FR-WRK-005, FR-GEO-002/003, FR-COM-006
- Policy: `Provider` · Resource check: provider-scoped
- Idempotency: n/a (PUT) · Concurrency: If-Match required · Audit: no
- Request: `{ "wardIds": [ 1201, 1202, 1203 ] }` — ≥ 1; newly added wards must be enabled (already-held disabled wards may stay).
- Response 200: as GET + new `ETag`.
- Errors: 422 `VALIDATION_FAILED` (`AREA_NOT_ENABLED`, `AREA_UNKNOWN`, `REQUIRED`); 412.
- Side effects: `ProviderServiceAreas` replaced; existing bookings unaffected.
- Tables: prv.ProviderServiceAreas, geo.Wards, prv.Providers
- Tests: success; adding a disabled ward → 422; keeping an already-held disabled ward → 200; empty → 422; stale ETag → 412.

### GET /provider/availability — Weekly hours (provider/company, or my own as a member)
- Screens: P-07 · Requirements: FR-WRK-005, FR-COM-006, FR-COM-014, FR-COM-020, UX-17
- Policy: `scope=Provider` (default for IW/CA) → `Provider`; `scope=Self` → `ProviderWorker` (member, or assignable company admin) · Resource check: provider-scoped / own membership
- Idempotency: n/a · Concurrency: returns `ETag` (§0.4) · Audit: no
- Request: `?scope=Provider|Self` (members always get `Self`).
- Response 200: `{ "scope": "Self", "followsCompanyHours": false, "weekly": [ { "dayOfWeek": 0, "ranges": [ { "start": "09:00", "end": "13:00" } ] } ] }` — `Provider`: rows with `MemberUserId IS NULL`; `Self`: the member's rows (`MemberUserId` = caller). A member without own rows gets the company hours with `followsCompanyHours = true`.
- Errors: none beyond §0.1. Side effects: none. Tables: prv.AvailabilityRules, prv.CompanyMembers
- Tests: IW gets own hours; company admin gets company hours; member gets own hours; member with no own hours → company hours and `followsCompanyHours = true`; member asking `scope=Provider` → 403.

### PUT /provider/availability — Replace weekly hours (provider/company, or my own as a member)
- Screens: P-07 · Requirements: FR-WRK-005, FR-COM-006, FR-COM-014, FR-COM-020, NFR-REL-002, UX-17
- Policy: as GET (`?scope=Provider|Self`) · Resource check: provider-scoped / own membership
- Idempotency: n/a (PUT) · Concurrency: If-Match required · Audit: no
- Request: same shape and rules as the onboarding step, except an empty week is allowed (provider then has no bookable slots). `scope=Self` with `"followCompanyHours": true` removes the member's own rows. Member hours count for company capacity (FR-COM-020).
- Response 200: as GET + new `ETag`. Accepted jobs outside the new hours stay (FR-COM-014).
- Errors: 422 `VALIDATION_FAILED` (`TIME_STEP`, `END_BEFORE_START`, `RANGE_OVERLAP`); 412 (changed on another device — P-07 "Refresh").
- Side effects: `AvailabilityRules` replaced (`MemberUserId` set for `Self`).
- Tables: prv.AvailabilityRules, prv.Providers, prv.CompanyMembers
- Tests: success; member sets own hours → company no longer listed for slots outside them when no other member is free; overlap → 422; edit from two devices → second gets 412; accepted booking at 10:00 unaffected when 10:00 is removed.

### GET /provider/days-off — My days off / company closed days
- Screens: P-07 · Requirements: FR-WRK-005, FR-WRK-013, FR-COM-014
- Policy: `scope=Self` (default) → `ProviderWorker`; `scope=Company` → `CompanyAdmin` · Resource check: own (IW: provider-level; CM/CA: own membership `MemberUserId`; `Company`: company-wide rows, `MemberUserId IS NULL`)
- Idempotency: n/a · Concurrency: n/a · Audit: no
- Request: `?scope=Self|Company&from=2026-12-01&to=2027-01-31` (local dates; default today … +90 days).
- Response 200: `{ "items": [ { "dayOffId": "0193a9c2-5e6f-7a80-9b1c-2d3e4f506172", "localDate": "2026-12-10", "note": "Family wedding" } ] }`
- Errors: 422 `VALIDATION_FAILED` (`to` before `from`).
- Side effects: none. Tables: prv.DaysOff
- Tests: IW sees own; member sees only own (not other members'); company admin `scope=Company` sees closed days; member `scope=Company` → 403; company admin not assignable with `scope=Self` → 403 (policy).

### POST /provider/days-off — Add a day off, a range, or company closed days
- Screens: P-07 · Requirements: FR-WRK-005, FR-WRK-013, FR-COM-014, UX-17
- Policy: `scope=Self` → `ProviderWorker`; `scope=Company` → `CompanyAdmin` · Resource check: own / own company
- Idempotency: required · Concurrency: n/a · Audit: no
- Request: `{ "scope": "Self", "fromDate": "2026-12-10", "toDate": "2026-12-11", "note": "Family wedding" }` — `scope` `Self` (default) | `Company` (company-wide closed days, apply to all members, FR-WRK-013); `toDate` optional (= `fromDate`), ≥ `fromDate`, at most `daysoff.max-range-days` = 30 days per entry (`RANGE_TOO_LONG`); not in the past (`DATE_IN_PAST`); `note` ≤ 200.
- Response 201:
  ```json
  { "items": [ { "dayOffId": "0193a9c2-5e6f-7a80-9b1c-2d3e4f506172", "localDate": "2026-12-10", "note": "Family wedding" },
               { "dayOffId": "0193a9c2-5e6f-7a80-9b1c-2d3e4f506173", "localDate": "2026-12-11", "note": "Family wedding" } ],
    "overlappingBookingCount": 2 }
  ```
  Dates already off are left unchanged. `overlappingBookingCount` > 0 → P-07 Banner: accepted jobs are **not** cancelled (FR-COM-014).
- Errors: 422 `VALIDATION_FAILED`.
- Side effects: one `DaysOff` row per date (`MemberUserId` set for members/CA with `Self`; NULL for individuals and for company closed days); search and assignment eligibility exclude those dates (a company closed day removes the company from search for that date).
- Tables: prv.DaysOff, bkg.BookingAssignments
- Tests: single day; range of 2; 31-day range → 422 `RANGE_TOO_LONG`; company closed day → company absent from search that day and no member assignable; member `scope=Company` → 403; past date → 422; overlapping accepted job → count 2 and booking unchanged; member's day off makes them ineligible in CO-06 for that date.

### DELETE /provider/days-off/{id} — Remove a day off or company closed day
- Screens: P-07 · Requirements: FR-WRK-005, FR-WRK-013, FR-COM-014 · Naming: API_CONTRACT §15
- Policy: `ProviderWorker` (own day off) or `CompanyAdmin` (company closed day) · Resource check: own / own company, else 404
- Idempotency: n/a (DELETE) · Concurrency: n/a · Audit: no
- Request: none. `{id}` = `dayOffId` (`prv.DaysOff.PublicId`).
- Response 204.
- Errors: 404 `NOT_FOUND` (unknown, another member's, or another company's).
- Side effects: row deleted.
- Tables: prv.DaysOff
- Tests: success; another member's day off → 404 (own scope only); company admin removes a company closed day → 204; member tries to remove a company closed day → 404; repeated delete → 404; past day off removable (history not needed).

### GET /provider/duty-status — Am I on duty?
- Screens: P-10 · Requirements: FR-WRK-009, FR-COM-014, UX-17
- Policy: `ProviderWorker` · Resource check: own
- Idempotency: n/a · Concurrency: returns `ETag` (§0.4) · Audit: no
- Request: none. Response 200: `{ "scope": "Member", "isOnDuty": false }` (`Individual` → `Providers.IsOnDuty`; `Member` → `CompanyMembers.IsOnDuty`).
- Errors: none beyond §0.1. Side effects: none. Tables: prv.Providers, prv.CompanyMembers
- Tests: IW → scope Individual; member → scope Member; company admin not assignable → 403.

### PUT /provider/duty-status — Go on/off duty
- Screens: P-10 · Requirements: FR-WRK-009, FR-COM-014, UX-17
- Policy: `ProviderWorker` (Suspended blocked by policy) · Resource check: own
- Idempotency: n/a (PUT) · Concurrency: If-Match required (§0.4) · Audit: no
- Request: `{ "isOnDuty": false }`
- Response 200: `{ "scope": "Individual", "isOnDuty": false }` + new `ETag`.
- Errors: 422 `VALIDATION_FAILED`; 412.
- Side effects: duty flag; off duty removes the worker from search/assignment for new work only — accepted and assigned jobs stay (FR-COM-014).
- Tables: prv.Providers, prv.CompanyMembers
- Tests: off duty → provider absent from search; accepted booking unchanged; member off duty → company still listed only if another member is free; suspended worker → 403; stale ETag → 412.

### GET /provider/public-preview — What customers see about me / my company
- Screens: P-18 (Public view), P-23 · Requirements: FR-WRK-011, FR-SRC-006, FR-COM-015, FR-REV-005, D-022
- Policy: `Provider` · Resource check: provider-scoped
- Idempotency: n/a · Concurrency: n/a · Audit: no
- Request: none.
- Response 200: exactly the `GET /providers/{providerId}` projection for the caller's provider (individual or company), plus `"isListed": true|false` and `bookability.reasons` — works even while not bookable, so the preview matches what customers would see.
- Errors: none beyond §0.1.
- Side effects: none (no `provider-viewed` event).
- Tables: as `GET /providers/{providerId}`
- Tests: preview equals the public endpoint for the same provider; no private fields; company admin gets the company projection; member → 403.

---

## 8. Company
Company profile, members and invitations (FR-COM-001…024, UX-17…21). Every endpoint is filtered by the caller's company
(FR-COM-009): another company's member, invitation or booking → 404 and a logged attempt. Assign/reassign and
company job lists are in `API_BOOKINGS_COMMUNICATION.md`; company earnings in `API_PAYMENTS_ADMIN_SUPPORT.md`.

**Company admin assignability (UX-19, FR-COM-016):** a company admin becomes assignable only through their own personal ID
check: `POST /provider-applications` `{ "type": "Member" }` → personal + documents steps → submit → admin approval sets
`CompanyMembers.CanBeAssigned = 1` and `WorkerProfiles.IdVerifiedAtUtc`. Members follow the same path after accepting an
invitation (FR-COM-005). Until then they are listed with `canBeAssigned = false` and excluded from assignment and from the
company's search capacity (FR-COM-019).

### GET /company/profile — Company details
- Screens: CO-01, P-23 · Requirements: FR-COM-001, FR-COM-009, FR-COM-015
- Policy: `CompanyAdmin` · Resource check: provider-scoped (own company)
- Idempotency: n/a · Concurrency: returns `ETag` (CompanyProfiles) · Audit: no
- Request: none.
- Response 200:
  ```json
  { "companyId": "0193a2b0-22bb-7f4d-9e56-708192a3b4c5", "status": "Approved",
    "legalName": "Sparkle Cleaning Services Pvt. Ltd.", "tradeName": "Sparkle Cleaners",
    "registrationNo": "214587/076/077", "panVatNo": "609876543",
    "officeAddressText": "Pulchowk, opposite the fire station",
    "officeWard": { "wardId": 1205, "wardNo": 5, "municipality": { "municipalityId": 120, "name": "Lalitpur Metropolitan City" },
                    "district": { "districtId": 25, "name": "Lalitpur" }, "isEnabled": true },
    "contactPhone": "+9779801234567", "email": "office@sparklecleaners.com.np",
    "representative": { "userId": "0193a5c1-6b7c-7d8e-9f00-112233445566", "fullName": "Gita Maharjan", "title": "Managing Director" },
    "logo": null, "badges": [ { "badgeId": "0193a3c0-…11", "badge": "PhoneVerified" }, { "badgeId": "0193a3c0-…12", "badge": "BusinessVerified" } ],
    "ownerUserId": "0193a5c1-6b7c-7d8e-9f00-112233445566", "openReReview": null }
  ```
- Errors: none beyond §0.1.
- Side effects: none.
- Tables: prv.CompanyProfiles, prv.Providers, prv.ProviderBadges, prv.ProviderApplications, idn.Users, geo.*
- Tests: own company → 200; company member → 403 (policy); admin of a suspended company → 403; isolation: data of company B never returned to admin of company A.

### PUT /company/profile — Edit company details (non-legal fields)
- Screens: CO-01 · Requirements: FR-COM-001, FR-COM-003, FR-COM-009, FR-COM-015, FR-WRK-010, FR-WRK-012
- Policy: `CompanyAdmin` · Resource check: own company
- Idempotency: n/a (PUT) · Concurrency: If-Match required · Audit: yes (`company.profile-update`, before/after)
- Request: full editable object — `tradeName`, `officeAddressText`, `officeWardId`, `contactPhone`, `email`, `representativeTitle`, `logoUploadId`, `removeLogo`, plus `legalName`, `registrationNo`, `panVatNo` (rules as the onboarding company step).
- Response 200: as GET + new `ETag`.
- Errors: 409 `REVIEW_REQUIRED` — `legalName`, `registrationNo` or `panVatNo` differ from the approved values; nothing is saved; the admin starts a re-review with `POST /provider-applications { "type": "Company" }` (step data goes to `DraftJson`; the company stays bookable on its approved data, FR-WRK-012, T-06); 422 `VALIDATION_FAILED`; 412.
- Side effects: `CompanyProfiles`; trade name → `Providers.DisplayName`; logo → `Providers.ProfilePhotoFileId`.
- Tables: prv.CompanyProfiles, prv.Providers, fil.Files, ops.AuditLogs
- Tests: change contact phone → 200 and audit row; change PAN → 409 `REVIEW_REQUIRED` and no change; trade name change shows in public profile; stale ETag → 412; member → 403.

### GET /company/members — Members and invitations (with assignment eligibility)
- Screens: CO-03, CO-06, P-09 (CA prompts) · Requirements: FR-COM-004/005/008/009/014/016/017/018/019, UX-17, UX-19, UX-21
- Policy: `CompanyAdmin` · Resource check: own company; `forBookingId` must be a booking of the company, else 404
- Idempotency: n/a · Concurrency: n/a · Audit: no
- Request: `?status=Active|PendingKyc|Invited|Deactivated&forBookingId=0193b001-…` (both optional).
- Response 200:
  ```json
  { "members": [ { "memberId": "0193a8a0-1b2c-7d3e-8f40-5a6b7c8d9e0f", "userId": "0193a5c1-7c8d-7e9f-8a0b-1c2d3e4f5a6b",
                   "fullName": "Bikash Lama", "phone": "+9779812345678", "memberRole": "Member", "isOwner": false, "status": "Active", "kycStatus": "Approved", "canBeAssigned": true,
                   "isOnDuty": true, "dayOffToday": false, "upcomingJobCount": 2, "completedJobCount": 37,
                   "ratingAverageOnJobs": 4.7, "joinedAtUtc": "2026-08-01T06:00:00Z", "deactivatedAtUtc": null, "isYou": false,
                   "eligibility": { "eligible": false, "reasons": [ "SlotClash" ] } } ],
    "invitations": [ { "invitationId": "0193a8b1-4d5e-7f60-8a1b-2c3d4e5f6071", "displayName": "Ram (cleaner)",
                       "maskedPhone": "+977 98XX-XXX-567", "status": "Pending",
                       "invitedAtUtc": "2026-11-28T06:00:00Z", "expiresAtUtc": "2026-12-05T06:00:00Z" } ] }
  ```
  - `kycStatus` = latest `Member` application status (`NotStarted` if none) — never documents, ID numbers or selfies (FR-COM-018).
  - `eligibility` only with `forBookingId` (computed server-side for that booking's slot): reasons `IdNotApproved`, `OffDuty`, `DayOff`, `CompanyClosed`, `OutsideHours` (member weekly hours, FR-COM-020), `SlotClash`, `Deactivated`, `AccountRestricted`, `IdChangePending`. The admin's own row (`isYou`) appears when they are assignable.
- Errors: 404 `NOT_FOUND` (`forBookingId` of another company); 422 `VALIDATION_FAILED` (`status`).
- Side effects: none.
- Tables: prv.CompanyMembers, prv.CompanyInvitations, prv.ProviderApplications, prv.WorkerProfiles, prv.DaysOff, prv.AvailabilityRules, prv.Providers, bkg.BookingAssignments, bkg.Bookings, trs.Reviews, idn.Users
- Tests: lists only own company's members; member with KYC pending → `canBeAssigned = false`; `forBookingId` of company B → 404 and logged; off-duty member → reason `OffDuty`; response has no KYC file ids; expired invitation shows `status = Expired`.

### POST /company/invitations — Invite a member by phone
- Screens: CO-04 · Requirements: FR-COM-004, FR-COM-009, FR-COM-010, FR-COM-017, NFR-SEC-007, D-016, OD-15
- Policy: `CompanyAdmin` · Resource check: own company
- Idempotency: required · Concurrency: n/a · Audit: yes (`company.invite`)
- Request: `{ "phoneNumber": "9812345678", "displayName": "Ram (cleaner)", "resend": false }`
  - Valid Nepal mobile; not the caller's own (`OWN_PHONE`). `displayName` optional, ≤ 150 — a label for the admin's list only (`CompanyInvitations.DisplayName`), never shown to the invitee. `resend: true` revokes the existing pending invitation for that phone and issues a new one (CO-03 "Resend").
- Response 201:
  ```json
  { "invitationId": "0193a8b1-4d5e-7f60-8a1b-2c3d4e5f6071", "displayName": "Ram (cleaner)", "maskedPhone": "+977 98XX-XXX-678",
    "status": "Pending", "expiresAtUtc": "2026-12-07T06:00:00Z" }
  ```
- Errors: 409 `INVITATION_ALREADY_PENDING` (same phone, `resend = false`); 409 `INVITEE_NOT_ELIGIBLE` (generic — the number belongs to an active member of any company or to an individual worker; no company is named, FR-COM-009); 422 `VALIDATION_FAILED`.
- Side effects: `CompanyInvitations` (`Pending`, `TokenHash` of a 256-bit random token, `ExpiresAtUtc` = now + `invitation.expiry-days`, 7); SMS with link `/invite/{token}` via outbox (OD-15). The token itself is never stored or returned. If the invitee already has an account, the P-01 banner also offers in-app acceptance (FR-COM-024).
- Tables: prv.CompanyInvitations, prv.CompanyMembers, prv.Providers, idn.Users, com.OutboxMessages, ops.AuditLogs
- Tests: success with 7-day expiry; same phone again → 409; `resend: true` → old invitation `Revoked`, new one Pending; own phone → 422; phone of an individual worker → 409 `INVITEE_NOT_ELIGIBLE` with no extra detail; response never contains the token; member role → 403.

### POST /company/invitations/{invitationId}/revoke — Cancel an invitation
- Screens: CO-03 · Requirements: FR-COM-004, FR-COM-009
- Policy: `CompanyAdmin` · Resource check: own company, else 404
- Idempotency: required · Concurrency: n/a · Audit: yes (`company.invite-revoke`)
- Request: no body.
- Response 204.
- Errors: 404 `NOT_FOUND` (unknown or another company's); 409 `INVITATION_NOT_PENDING` (already accepted/expired/revoked).
- Side effects: `Status = Revoked`; the link stops working.
- Tables: prv.CompanyInvitations, ops.AuditLogs
- Tests: success then preview of the token shows `Revoked`; company B's invitationId → 404; accepted invitation → 409.

### GET /company/invitations/{token} — Invitation preview
- Screens: P-22, A-01 (invitation entry) · Requirements: FR-COM-004, FR-COM-017, FR-COM-018 · Naming: API_CONTRACT §15
- Policy: `Anonymous` (rate-limited per IP) · Resource check: token hash match; if a token is sent with a signed-in user, the user's phone must equal the invited phone
- Idempotency: n/a · Concurrency: n/a · Audit: no
- Request: none (token in path; redacted from logs).
- Response 200 (Pending):
  ```json
  { "status": "Pending", "companyTradeName": "Sparkle Cleaners", "logo": null, "badges": [ "BusinessVerified" ],
    "invitedAtUtc": "2026-11-30T06:00:00Z", "expiresAtUtc": "2026-12-07T06:00:00Z" }
  ```
  Not pending: `{ "status": "Expired" }` (or `Accepted` / `Revoked`) with no company details.
- Errors: 404 `NOT_FOUND` (unknown token); 403 `INVITATION_PHONE_MISMATCH` (signed-in user with a different phone — "This invitation was sent to a different number.", no company details).
- Side effects: a `Pending` row past `ExpiresAtUtc` is reported (and stored) as `Expired`.
- Tables: prv.CompanyInvitations, prv.Providers, prv.ProviderBadges
- Tests: anonymous pending → trade name only (no members, no phone); expired → status only; signed-in different phone → 403 with no company name; unknown token → 404; token not in server logs.

### POST /company/invitations/{token}/accept — Accept an invitation
- Screens: P-22 · Requirements: FR-COM-004, FR-COM-005, FR-COM-010, FR-COM-017, D-016
- Policy: `Authenticated` · Resource check: caller's phone = invited phone (in-app variant without the token: next endpoint)
- Idempotency: required · Concurrency: n/a (single-use checked in the transaction) · Audit: yes (`company.member-joined`)
- Request: no body.
- Response 200:
  ```json
  { "membership": { "companyId": "0193a2b0-22bb-7f4d-9e56-708192a3b4c5", "companyTradeName": "Sparkle Cleaners",
                    "memberRole": "Member", "status": "Active", "canBeAssigned": false },
    "applicationId": "0193a7aa-0000-7111-8222-333344445555", "roleGranted": "CompanyMember" }
  ```
  The member then activates the role with `PUT /auth/me/active-role` and completes P-02/P-03 (application type `Member`).
- Errors: 403 `INVITATION_PHONE_MISMATCH`; 404 `NOT_FOUND` (unknown token); 409 `INVITATION_NOT_PENDING` (expired, revoked or already used); 409 `PROVIDER_IDENTITY_CONFLICT` (caller has a non-rejected Individual provider or an active membership — D-016).
- Side effects: invitation `Accepted`, `AcceptedByUserId`, `AcceptedAtUtc`; `CompanyMembers` (`Member`, `Active`, `CanBeAssigned = 0`, starts off duty); `UserRoles` `CompanyMember`; `ProviderApplications` (`Member`, `Draft`, `CompanyProviderId`); notification to company admins.
- Tables: prv.CompanyInvitations, prv.CompanyMembers, prv.ProviderApplications, idn.UserRoles, com.Notifications, com.OutboxMessages, ops.AuditLogs
- Tests: success creates membership + Draft Member application; accept twice → second 409 `INVITATION_NOT_PENDING` (or the replayed response with the same key); other phone → 403; expired → 409; individual worker → 409 `PROVIDER_IDENTITY_CONFLICT`; member of company B → 409; new member is not assignable until KYC approval.

### POST /me/company-invitations/{invitationId}/accept — Accept a pending invitation in the app (no SMS link)
- Screens: P-01 (invitation banner), P-22 · Requirements: FR-COM-024, FR-COM-004, FR-COM-005, FR-COM-010, D-016
- Policy: `Authenticated` · Resource check: invitation `Pending`, unexpired and its `PhoneNumber` = the caller's verified phone, else 404 (never reveals invitations for other numbers)
- Idempotency: required · Concurrency: n/a (single-use checked in the transaction) · Audit: yes (`company.member-joined`, channel `InApp`)
- Request: no body. `invitationId` comes from `GET /provider-applications/me` → `pendingInvitation`.
- Response 200: same as `POST /company/invitations/{token}/accept`.
- Errors: 404 `NOT_FOUND` (unknown, other phone); 409 `INVITATION_NOT_PENDING` (expired, revoked or used meanwhile); 409 `PROVIDER_IDENTITY_CONFLICT` (D-016).
- Side effects: same as the token accept (membership, role, `Member` application, invitation `Accepted`).
- Tables: prv.CompanyInvitations, prv.CompanyMembers, prv.ProviderApplications, idn.Users, idn.UserRoles, com.Notifications, com.OutboxMessages, ops.AuditLogs
- Tests: matching phone → 200 and membership created; invitation for another number → 404; expired → 409; individual worker → 409 `PROVIDER_IDENTITY_CONFLICT`; the SMS link for the same invitation afterwards → preview `Accepted`.

### POST /company/members/{memberId}/deactivate — Deactivate a member or another company admin
- Screens: CO-03 · Requirements: FR-COM-008, FR-COM-009, FR-COM-017, FR-COM-022, UX-20, US-09
- Policy: `CompanyAdmin` · Resource check: active member of the caller's company, else 404
- Idempotency: required · Concurrency: n/a (checked in the transaction) · Audit: yes (`company.member-deactivate`, reason in `Note`)
- Request: `{ "reason": "Left the company" }` — required, 1–1000 (kept in the audit note; `CompanyMembers` has no reason column).
- Target: any active member, including another company admin; never the company owner (`Providers.OwnerUserId` → `CANNOT_DEACTIVATE_OWNER`) or the caller (`CANNOT_DEACTIVATE_SELF`) (FR-COM-022).
- Response 200: member object with `status = Deactivated`.
- **Upcoming jobs (UX-20):** if the member holds any active assignment on a non-final booking, nothing changes and the
  server returns 409 `MEMBER_HAS_ACTIVE_JOBS` with `jobs[] { bookingId, bookingNumber, status, slotStartUtc, allowedActions }`.
  Jobs not yet started (before `WorkerEnRoute`): the admin reassigns (`POST /bookings/{id}/reassign`) or cancels them
  (`POST /bookings/{id}/cancel` — no provider penalty for this cause, customer notified, FR-COM-017), both in
  `API_BOOKINGS_COMMUNICATION.md`. Jobs in progress (`WorkerEnRoute` … `WorkSubmitted`) are listed with
  `allowedActions: []` — deactivation waits until they finish (FR-COM-022). Then the admin calls deactivate again.
- Errors: 409 `MEMBER_HAS_ACTIVE_JOBS`; 409 `INVALID_STATE_TRANSITION` (already deactivated); 422 `VALIDATION_FAILED` (`CANNOT_DEACTIVATE_SELF`, `CANNOT_DEACTIVATE_OWNER`, `reason`); 404.
- Side effects: `CompanyMembers.Status = Deactivated`, `DeactivatedAtUtc`, `DeactivatedByUserId`, `IsOnDuty = 0`, `CanBeAssigned = 0`; `UserRoles` `CompanyMember` (or `CompanyAdmin`) revoked; sessions with that active role revoked (`MemberDeactivated`) — access ends immediately (FR-COM-008); past jobs and reviews stay; member notified.
- Tables: prv.CompanyMembers, prv.Providers, idn.UserRoles, idn.UserSessions, idn.RefreshTokens, bkg.BookingAssignments, bkg.Bookings, com.Notifications, ops.AuditLogs
- Tests: member without jobs → 200 and their refresh token → 401; member with an Accepted job → 409 listing it with `reassign`/`cancel`; after reassigning it → 200; member with an `InProgress` job → 409 with `allowedActions: []`, succeeds after the job is completed; another company admin → 200; the owner → 422 `CANNOT_DEACTIVATE_OWNER`; self → 422 `CANNOT_DEACTIVATE_SELF`; member of company B → 404 and logged; already deactivated → 409; past completed booking still shows the member's name.

---

## 9. Endpoint index
| # | Method | Path | Policy | Idempotency | Screens |
|---|---|---|---|---|---|
| 1 | POST | /auth/send-otp | Anonymous / Authenticated (AccountDeletion) | not needed | A-01, A-02, A-05, C-14 |
| 2 | POST | /auth/verify-otp | Anonymous | not needed | A-02, A-05 |
| 3 | POST | /auth/refresh | Anonymous (refresh token) | not needed | all |
| 4 | POST | /auth/logout | Authenticated (incl. Suspended) | not needed | A-06, C-28, P-18 |
| 5 | GET | /auth/sessions | Authenticated | n/a | C-28, P-18 |
| 6 | POST | /auth/sessions/{sessionId}/revoke | Authenticated | required | C-28, P-18 |
| 7 | GET | /auth/me | Authenticated (incl. Suspended) | n/a | A-02…A-06, C-01, C-02, C-05, C-08, C-09, C-14, C-28, P-02 |
| 8 | PUT | /auth/me/active-role | Authenticated | n/a | A-04, C-28 |
| 9 | POST | /auth/staff/login | Anonymous | not needed | A-05 |
| 10 | GET | /auth/staff/password-links/{token} | Anonymous | n/a | A-05 |
| 11 | POST | /auth/staff/password | Anonymous | not needed | A-05 |
| 12 | POST | /me/terms-acceptances | Authenticated | required | A-03, P-01 |
| 13 | POST | /me/delete-request | Authenticated | required | C-14 |
| 14 | GET | /me/profile | Authenticated | n/a | A-03, C-12, C-13, C-28 |
| 15 | PUT | /me/profile | Authenticated | n/a | A-03, C-12, C-13 |
| 16 | GET | /me/addresses | Customer | n/a | C-02, C-05, C-08, C-09, C-11 |
| 17 | POST | /me/addresses | Customer | required | C-11 |
| 18 | GET | /me/addresses/{addressId} | Customer | n/a | C-11 |
| 19 | PUT | /me/addresses/{addressId} | Customer | n/a | C-11 |
| 20 | DELETE | /me/addresses/{addressId} | Customer | n/a | C-11 |
| 21 | GET | /me/notification-settings | Authenticated | n/a | C-13, P-18 |
| 22 | PUT | /me/notification-settings | Authenticated | n/a | C-13, P-18 |
| 23 | PUT | /me/device-tokens | Authenticated | n/a | C-13, P-10 |
| 24 | POST | /me/device-tokens/disable | Authenticated | required | C-13 |
| 25 | GET | /catalog/categories | Anonymous | n/a | C-02, P-04 |
| 26 | GET | /catalog/categories/{categoryId}/services | Anonymous | n/a | C-03, C-09, P-04 |
| 27 | GET | /catalog/services/{serviceId} | Anonymous | n/a | C-04, C-05, C-08, P-05 |
| 28 | GET | /catalog/search | Anonymous | n/a | C-02, C-09 |
| 29 | GET | /catalog/services/{serviceId}/slots | Anonymous | n/a | C-05 |
| 30 | GET | /geo/areas | Anonymous | n/a | C-02, C-05, C-11, P-02, P-06, CO-01 |
| 31 | GET | /providers/search | Anonymous | n/a | C-06 |
| 32 | GET | /providers/{providerId} | Anonymous | n/a | C-07 (+ name links) |
| 33 | GET | /providers/{providerId}/reviews | Anonymous | n/a | C-07 |
| 34 | GET | /providers/{providerId}/availability | Anonymous | n/a | C-07 |
| 35 | POST | /uploads | Authenticated (CategoryIcon: Staff:catalog.manage) | required | C-05, C-08, C-09, C-12, P-02, P-03, P-04, CO-01, CO-02 (+ booking/case/chat screens) |
| 36 | GET | /files/{fileId}/view-link | Anonymous (Public) / Authenticated per purpose | n/a | P-02, P-03, CO-02, AD-03 (+ booking/case/chat screens) |
| 37 | POST | /provider-applications | Authenticated | required | P-01, CO-01, CO-03 |
| 38 | GET | /provider-applications/me | ProviderApplicant | n/a | P-01…P-09, CO-01, CO-02 |
| 39 | GET | /provider-applications/{applicationId} | ProviderApplicant | n/a | P-02…P-09, CO-01, CO-02 |
| 40 | PUT | /provider-applications/{applicationId}/personal | ProviderApplicant | n/a | P-02 |
| 41 | PUT | /provider-applications/{applicationId}/documents | ProviderApplicant | n/a | P-03 |
| 42 | PUT | /provider-applications/{applicationId}/services | ProviderApplicant | n/a | P-04 |
| 43 | PUT | /provider-applications/{applicationId}/rates | ProviderApplicant | n/a | P-05 |
| 44 | PUT | /provider-applications/{applicationId}/areas | ProviderApplicant | n/a | P-06 |
| 45 | PUT | /provider-applications/{applicationId}/availability | ProviderApplicant | n/a | P-07 |
| 46 | PUT | /provider-applications/{applicationId}/company | ProviderApplicant | n/a | CO-01 |
| 47 | PUT | /provider-applications/{applicationId}/company-documents | ProviderApplicant | n/a | CO-02 |
| 48 | POST | /provider-applications/{applicationId}/submit | ProviderApplicant | required | P-08, P-09 |
| 49 | GET | /provider/profile | Provider | n/a | P-10, P-18, P-23 |
| 50 | PUT | /provider/profile | Provider | n/a | P-18, P-23 |
| 51 | GET | /provider/services | Provider | n/a | P-04, P-05, P-18, P-23 |
| 52 | PUT | /provider/services | Provider | n/a | P-04 |
| 53 | PUT | /provider/rates | Provider | n/a | P-05 |
| 54 | GET | /provider/areas | Provider | n/a | P-06, P-18, P-23 |
| 55 | PUT | /provider/areas | Provider | n/a | P-06 |
| 56 | GET | /provider/availability | Provider (`scope=Self`: ProviderWorker) | n/a | P-07 |
| 57 | PUT | /provider/availability | Provider (`scope=Self`: ProviderWorker) | n/a | P-07 |
| 58 | GET | /provider/days-off | ProviderWorker (`scope=Company`: CompanyAdmin) | n/a | P-07 |
| 59 | POST | /provider/days-off | ProviderWorker (`scope=Company`: CompanyAdmin) | required | P-07 |
| 60 | DELETE | /provider/days-off/{id} | ProviderWorker / CompanyAdmin (closed day) | n/a | P-07 |
| 61 | GET | /provider/duty-status | ProviderWorker | n/a | P-10 |
| 62 | PUT | /provider/duty-status | ProviderWorker | n/a | P-10 |
| 63 | GET | /provider/public-preview | Provider | n/a | P-18, P-23 |
| 64 | GET | /company/profile | CompanyAdmin | n/a | CO-01, P-23 |
| 65 | PUT | /company/profile | CompanyAdmin | n/a | CO-01 |
| 66 | GET | /company/members | CompanyAdmin | n/a | CO-03, CO-06, P-09 |
| 67 | POST | /company/invitations | CompanyAdmin | required | CO-04 |
| 68 | POST | /company/invitations/{invitationId}/revoke | CompanyAdmin | required | CO-03 |
| 69 | GET | /company/invitations/{token} | Anonymous | n/a | P-22, A-01 |
| 70 | POST | /company/invitations/{token}/accept | Authenticated | required | P-22 |
| 71 | POST | /me/company-invitations/{invitationId}/accept | Authenticated | required | P-01, P-22 |
| 72 | POST | /company/members/{memberId}/deactivate | CompanyAdmin | required | CO-03 |

## 10. Error codes used in this file
| HTTP | Code | Meaning | New? |
|---|---|---|---|
| 400 | `BAD_REQUEST` | Malformed JSON, wrong type, unknown property | — |
| 401 | `UNAUTHENTICATED`, `TOKEN_EXPIRED` | No/expired/invalid token; refresh token unknown, used, revoked or reused | — |
| 403 | `FORBIDDEN` | Policy fails; role not available; app/purpose not allowed | — |
| 403 | `ACCOUNT_SUSPENDED`, `ACCOUNT_RESTRICTED`, `PROVIDER_NOT_APPROVED` | Account/provider status blocks the action | — |
| 403 | `ACCOUNT_DEACTIVATED` | Login to a closed (deletion-requested) account | **new** |
| 403 | `INVITATION_PHONE_MISMATCH` | Invitation was sent to another phone | **new** |
| 404 | `NOT_FOUND` | Unknown, not yours, other company, invalid/expired password link, file not viewable | — |
| 409 | `INVALID_STATE_TRANSITION` | Application not editable/submittable; member already deactivated | — |
| 409 | `TERMS_VERSION_OUTDATED` | Accepted document version is not the current one | **new** |
| 409 | `DELETION_BLOCKED` | Active bookings, open cases or unpaid amounts (FR-AUTH-013) | **new** |
| 409 | `EMAIL_ALREADY_USED` | Email belongs to another user | **new** |
| 409 | `PROVIDER_IDENTITY_CONFLICT` | Individual worker vs company member rule (D-016) | **new** |
| 409 | `APPLICATION_ALREADY_OPEN` | An open application of the same track exists | **new** |
| 409 | `REAPPLY_NOT_YET_ALLOWED` | Rejected less than 30 days ago (FR-WRK-012) | **new** |
| 409 | `COMPANY_ALREADY_REGISTERED` | Registration or PAN/VAT number already used | **new** |
| 409 | `REVIEW_REQUIRED` | Legal company data change needs a re-review application | **new** |
| 409 | `INVITATION_ALREADY_PENDING` | Pending invitation for that phone exists | **new** |
| 409 | `INVITEE_NOT_ELIGIBLE` | Number can't be invited (generic) | **new** |
| 409 | `INVITATION_NOT_PENDING` | Invitation expired, revoked or already accepted | **new** |
| 409 | `MEMBER_HAS_ACTIVE_JOBS` | Reassign or cancel the member's jobs first (UX-20) | **new** |
| 409 | `FILE_NOT_READY` | Virus scan still pending | **new** |
| 412 | `PRECONDITION_FAILED` | `If-Match` mismatch | — |
| 413 | `FILE_TOO_LARGE` | Upload too large | — |
| 415 | `UNSUPPORTED_FILE_TYPE` | Type not allowed for the purpose | — |
| 422 | `VALIDATION_FAILED` | Field errors (field codes in §0.6) | — |
| 422 | `RATE_OUT_OF_RANGE` | Rate outside the admin min/max (D-011) | — |
| 422 | `OTP_INVALID`, `OTP_EXPIRED`, `OTP_ATTEMPTS_EXCEEDED` | OTP checks (FR-AUTH-002) | — |
| 422 | `INVALID_CREDENTIALS` | Staff email/password wrong (one generic answer) | **new** |
| 422 | `APPLICATION_INCOMPLETE` | Submit re-validation failed (errors keyed by step) | **new** |
| 422 | `IDEMPOTENCY_KEY_REUSED` | Same key, different body | — |
| 428 | `PRECONDITION_REQUIRED`, `IDEMPOTENCY_KEY_REQUIRED` | Missing header | — |
| 429 | `RATE_LIMITED` | Rate limit / staff lockout | — |
| 500/503 | `INTERNAL_ERROR`, `SERVICE_UNAVAILABLE` | Server or SMS gateway problem | — |

## 11. Coverage

### 11.1 Screens → endpoints (this file; other files in brackets)
| Screen | Endpoints used |
|---|---|
| A-01 | `POST /auth/send-otp`, `GET /company/invitations/{token}` (invitation entry) |
| A-02 | `POST /auth/verify-otp`, `POST /auth/send-otp`, `GET /auth/me` |
| A-03 | `GET /auth/me`, `PUT /me/profile`, `POST /me/terms-acceptances` |
| A-04 | `GET /auth/me`, `PUT /auth/me/active-role` |
| A-05 | `POST /auth/staff/login`, `POST /auth/verify-otp`, `POST /auth/send-otp`, `GET /auth/staff/password-links/{token}`, `POST /auth/staff/password`, `GET /auth/me` |
| A-06 | `GET /auth/me`, `POST /auth/logout` [`GET /cases`] |
| C-01 | `GET /auth/me` |
| C-02 | `GET /catalog/categories`, `GET /catalog/search`, `GET /me/addresses`, `GET /auth/me`, `GET /geo/areas` [`GET /bookings`, `GET /job-requests`, `GET /notifications`] |
| C-03 | `GET /catalog/categories/{categoryId}/services` |
| C-04 | `GET /catalog/services/{serviceId}` |
| C-05 | `GET /me/addresses`, `GET /geo/areas`, `GET /catalog/services/{serviceId}`, `GET /catalog/services/{serviceId}/slots`, `POST /uploads`, `GET /auth/me` |
| C-06 | `GET /providers/search` |
| C-07 | `GET /providers/{providerId}`, `/reviews`, `/availability` |
| C-08 | `GET /me/addresses`, `GET /auth/me`, `POST /uploads` [`POST /bookings/price-preview`, `POST /bookings`] |
| C-09 | `GET /catalog/categories/{categoryId}/services?bookingMode=Quotation`, `GET /catalog/search`, `GET /me/addresses`, `POST /uploads`, `GET /auth/me` [`POST /job-requests`] |
| C-11 | `GET/POST /me/addresses`, `GET/PUT/DELETE /me/addresses/{addressId}`, `GET /geo/areas` |
| C-12 | `GET/PUT /me/profile`, `POST /uploads` |
| C-13 | `GET/PUT /me/notification-settings`, `GET/PUT /me/profile`, `PUT /me/device-tokens`, `POST /me/device-tokens/disable` |
| C-14 | `GET /auth/me`, `POST /auth/send-otp` (`AccountDeletion`), `POST /me/delete-request` |
| C-28 | `GET /me/profile`, `GET /auth/me`, `POST /auth/logout`, `GET /auth/sessions`, `POST /auth/sessions/{id}/revoke` |
| C-15…C-27, C-29, C-30 | Only `POST /uploads` / `GET /files/{fileId}/view-link` / `GET /providers/{providerId}` here; rest in [`API_BOOKINGS_COMMUNICATION.md`, `API_PAYMENTS_ADMIN_SUPPORT.md`] |
| P-01 | `GET /provider-applications/me`, `POST /provider-applications`, `POST /me/terms-acceptances` (18+ if missing), `POST /me/company-invitations/{invitationId}/accept` (banner) |
| P-02 | `GET /provider-applications/{id}`, `PUT …/personal`, `GET /geo/areas` (`enabledOnly=false`), `POST /uploads`, `GET /files/{fileId}/view-link`, `GET /auth/me` |
| P-03 | `POST /uploads`, `PUT …/documents`, `GET /provider-applications/{id}`, `GET /files/{fileId}/view-link` |
| P-04 | `GET /catalog/categories`, `GET /catalog/categories/{id}/services`, `PUT …/services`, `GET/PUT /provider/services`, `POST /uploads` |
| P-05 | `GET /catalog/services/{id}`, `PUT …/rates`, `GET /provider/services`, `PUT /provider/rates` |
| P-06 | `GET /geo/areas`, `PUT …/areas`, `GET/PUT /provider/areas` |
| P-07 | `GET/PUT /provider/availability` (`scope=Provider|Self`), `GET/POST /provider/days-off` (`scope=Self|Company`), `DELETE /provider/days-off/{id}`, `PUT …/availability` |
| P-08 | `GET /provider-applications/{id}`, `POST …/submit` |
| P-09 | `GET /provider-applications/me`, `GET /provider-applications/{id}` [`POST /cases`] |
| P-10 | `GET/PUT /provider/duty-status`, `GET /provider/profile`, `PUT /me/device-tokens` [`GET /provider/jobs`] |
| P-18 | `GET/PUT /provider/profile`, `GET /provider/services`, `GET /provider/areas`, `GET /provider/public-preview`, `GET/PUT /me/notification-settings`, `GET /auth/sessions`, `POST /auth/logout` |
| P-22 | `GET /company/invitations/{token}`, `POST /company/invitations/{token}/accept`, `POST /me/company-invitations/{invitationId}/accept` (opened from the P-01 banner) |
| P-23 | `GET /company/profile`, `GET /provider/public-preview`, `GET /provider/services`, `GET /provider/areas` |
| CO-01 | `POST /provider-applications` (`Company`), `PUT …/company`, `GET/PUT /company/profile`, `GET /geo/areas`, `POST /uploads` |
| CO-02 | `POST /uploads`, `PUT …/company-documents`, `GET /provider-applications/{id}`, `GET /files/{fileId}/view-link` |
| CO-03 | `GET /company/members`, `POST /company/members/{memberId}/deactivate`, `POST /company/invitations/{invitationId}/revoke`, `GET/POST /provider/days-off?scope=Company` (closed days), `POST /provider-applications` (`Member`, "Verify my ID") [`POST /bookings/{id}/reassign`, `POST /bookings/{id}/cancel`] |
| CO-04 | `POST /company/invitations` |
| CO-06 | `GET /company/members?forBookingId=` [`POST /bookings/{id}/assign`, `/reassign`] |
| P-11…P-17, P-19…P-21, P-24, CO-05, CO-07 | Out of scope here (bookings, quotes, earnings, payouts, reviews) |

### 11.2 Renamed, merged or dropped (vs. screen specs)
| Screen spec | This contract | Reason |
|---|---|---|
| `POST /auth/admin/login` (A-05) | `POST /auth/staff/login` | Covers admins and support agents; matches `IsStaff` and OTP purpose `StaffLogin` |
| OTP `purpose: "login"`, `"account-deletion"` (A-01, A-02, A-05, C-14) | `Login`, `AccountDeletion`, `StaffLogin` | §1: enum strings equal database values (`OtpRequests.Purpose`) |
| `send-otp` field `invitationToken` (A-01) | dropped | Not needed for OTP; invitation handled by P-22 endpoints after login |
| `PUT /auth/me/active-role` field `companyId` (A-04) | dropped | A person belongs to one company at a time (FR-COM-010) |
| `PUT /me/profile` with `ageConfirmed`, `termsVersion` (A-03) | `POST /me/terms-acceptances` | Append-only `idn.TermsAcceptances`, one row per document; reused by P-01 |
| `deletionBlockers[]` "field name per M03" (C-14) | `GET /auth/me` → `deletionBlockers[]`, `canRequestDeletion` | Named here |
| `POST /me/delete-request {otpCode}` (C-14) | body `{ code, confirmIrreversible }` | Same field name as verify-otp |
| `GET /geo/areas?parentId=` | `GET /geo/areas?level=&parentId=` | Four geo tables have separate id ranges |
| `GET /catalog/services/{id}/slots?areaId=&from=&to=` (C-05) | `?wardId=&date=` | API_CONTRACT §15; ward is the "area" (SCHEMA §2) |
| Catalog fields `bookingTypes`, `priceMin/Max`, `visitFeeDisclosure`, `shortDescription`, service `icon` (C-03, C-04) | `bookingMode`, `minPrice/maxPrice`, `feeDisclosure`, `description`; no service icon | Schema column names; `cat.Services` has no icon or short description |
| `GET /providers/search` params `areaId`, `slotStart/End`, `labels`, `page` (C-06) | `wardId`, `slotStartUtc/EndUtc`, `badges`, cursor paging | Ward naming; UTC suffix; badge enum; stable rotation across pages |
| Upload purposes `booking-photo`, `job-request-photo`, `profile-photo` | `BookingPhoto` (job-request photos too), `ProfilePhoto`, … | `fil.Files.Purpose` values |
| `/provider-applications/me/{step}`, `/me/submit` (P-02…P-08, CO-01, CO-02) | `/provider-applications/{applicationId}/{step}`, `/{applicationId}/submit` | A company admin can hold a Company and a Member application at once; `me` would be ambiguous. `GET /provider-applications/me` kept as the list |
| Application `type: individual|company|member` | `Individual|Company|Member|IdChange` | Database values; `IdChange` covers UX-27 |
| `GET /provider/rates` (P-05, P-18, P-23) | merged into `GET /provider/services` | One list with rate, range and status; `PUT /provider/rates` kept |
| Duty status read from `GET /provider/profile` (P-10, CM) | `GET /provider/duty-status` | Members have no provider profile; one endpoint for both scopes |
| `GET /company/profile` as P-23 public view | `GET /provider/public-preview` | Same projection as the public profile, for individuals and companies |
| `DELETE /company/invitations/{id}` (CO-03) | `POST /company/invitations/{invitationId}/revoke` | Row is kept as `Revoked` (status change, not delete) |
| `/company/members/{id}` (CO-03), `memberId` (CO-06) | `/company/members/{memberId}` (`CompanyMembers.PublicId`) | Name aligned with CO-06 |
| P-01 banner → P-22 needs the SMS link | added `POST /me/company-invitations/{invitationId}/accept` | FR-COM-024 (in-app accept when the phone matches) |
| P-07 member hours / company closed days (not in v0.2 specs) | `scope` parameter on `/provider/availability` and `/provider/days-off` | FR-COM-020, FR-WRK-013 |
| P-03 consent checkbox, CO-03 deactivation reason | kept in the audit note | No dedicated column in schema v1.1 |
| `POST /support-cases` (P-09) | `POST /cases` (other file) | API_CONTRACT §15 |
| `GET /admin/documents/{id}/view-link` (AD-03) | `GET /files/{fileId}/view-link` | API_CONTRACT §10 (admin file to align) |
| `DELETE /provider/days-off/{id}` | kept; `{id}` = `dayOffId` (`DaysOff.PublicId`) | API_CONTRACT §15 |

## 12. Resolved questions
All questions raised in v0.1 were answered by the owner (D-035, `API_OPEN_QUESTIONS.md`); this file applies them.
- A-1 → Q-01: slots on the hour/half hour, `Services.DefaultDurationMinutes` (120), per-hour quantity lengthens the slot (§3 slots, §4).
- A-2 → Q-02: max quantity 20 units / 12 hours (`Services.MaxQuantity`), `QUANTITY_TOO_LARGE` (§3, §4).
- A-3 → Q-03: "new" = fewer than 3 reviews; one of the top 5 search positions is a random new provider (§4 search).
- A-4 → Q-06: member weekly hours apply; accepted-but-unassigned company bookings count, Requested don't (§4 eligibility, §7 availability `scope=Self`).
- A-5 → T-03: terms versions from settings `terms.version.*` (§1 terms acceptances, submit).
- A-6 → T-02: `idn.StaffPasswordLinks` (24 h, single use), min password length 12, lockout 5 failures → 15 min (§1 staff endpoints).
- A-7 → T-01: `PublicId` used for days off, invitations, members, badges (§0.2, §7, §8).
- A-8 → T-05: document number + issue district, emergency-contact relation, company email, invitation display name added; items without a new column are handled as stated in place (consent and deactivation reason in the audit note, member photo as user photo, one experience value, no per-step reasons, no service icon, representative = applicant).
- A-9 → T-06: re-review drafts in `ProviderApplications.DraftJson`, copied on approval (§6).
- A-10 → T-14: name fields 2–150.
- A-11 → Q-22: address delete allowed while used by an active booking (§2).
- A-12 → Q-21: closed phone can't sign up again until anonymised; company owner must transfer ownership or close the company first (`CompanyOwner` blocker, §1).
- A-13 → Q-08: deactivation waits for in-progress jobs; admins can deactivate other admins, not the owner (§8).
- A-13b → Q-10: in-app invitation accept when the signed-in phone matches (`POST /me/company-invitations/{invitationId}/accept`, §8).
- A-14 → T-10: anonymous auth endpoints exempt from `Idempotency-Key` (§0.3).
- A-15 → T-10: ETags from `UpdatedAtUtc` where no RowVersion; If-Match now required on notification settings and duty status (§0.4).
- A-16 → T-12: public images 24-hour cacheable links (§0.5, §5).
- A-17 → Q-20: every new phone account gets Customer; staff sign in by work email (§1).
- A-18 → T-11: optional `X-Anonymous-Id` header for product events (§0.7, §4).
- A-19 → T-15: PDF allowed for skill certificates; EXIF/GPS removed on upload (§5, §6).
- A-20 → Q-05: day-off entries up to 30 days; company-wide closed days by company admins (§7).
- A-21 → Q-19: restricted providers hidden from search (§4).

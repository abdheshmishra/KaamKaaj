# Screen Specifications — Customer & Shared Auth

Version 0.2 · 2026-11-30 · **APPROVED by owner (D-038)** · updated for SRS v1.1 / D-029
Components, tokens, status labels and patterns: see `DESIGN_SYSTEM.md` (§3 components, §4 status labels, §5 patterns,
§9 template). Screen IDs: `SCREEN_INVENTORY.md`. Journeys: `USER_JOURNEYS.md`. Rules: `SRS.md` v1.1 (incl. §15
amendments and the corrected §6.3), `DECISIONS.md`, `UX_OPEN_ISSUES.md` (UX-01…UX-42 accepted, D-029).

Scope: shared authentication A-01…A-06 and customer screens C-01…C-30 (36 screens). C-28…C-30 were added by
UX_OPEN_ISSUES Part 2 (Account hub, Messages list, My reviews). Provider/company and admin/support screens are in their
own `SCREEN_SPECS_*.md` files.

---

## 0. Conventions used in every screen below
- **Channel:** W = customer web (responsive from 360 px), M = customer app (Expo, D-019). Provider-role users reach A-01…A-04
  from the provider app as well.
- **Navigation:** C-screens use the customer Bottom navigation (Home · Bookings · Messages · Account) at `sm`, top nav at `lg`.
  Stack screens (booking flow, quote flow) use a Top app bar with back and hide the bottom navigation.
- **Browsing without login (FR-SRC-007, UX-34):** C-02, C-03, C-04, C-06 and C-07 work for logged-out visitors on web and
  app. A **login gate** is shown when a visitor tries to book (Select a provider / Send booking request), request quotes,
  chat, or open Bookings, Messages or a personal Account item: Bottom sheet "Sign in to continue" + Primary "Sign in" → A-01
  → after login the user returns to the same step with entered data kept. Public endpoints are rate-limited (NFR-SEC-007).
- **Status labels:** booking status chips use the *customer label* column of DESIGN_SYSTEM §4 (e.g. `WorkSubmitted` →
  "Check and confirm"). Job-request labels: Open, Quotes received, Booked, Expired, Cancelled. Quote-version labels:
  Submitted, Selected, Not selected, Approved, Rejected, Expired, Superseded, Withdrawn (UX_OPEN_ISSUES Part 2, to be added
  to DESIGN_SYSTEM §4). Payment and dispute chips use the §4 payment/dispute mappings.
- **Money / dates:** Money component (`Rs. 1,500` / `रु. १,५००`); Date/time component in Asia/Kathmandu time; Nepali mode
  shows BS date with AD in small text, English shows AD (FR-LOC-003/004, D-024). Inputs accept both digit sets.
- **Catalog text** shows the user's language, falling back to English for descriptions (FR-LOC-002, FR-CAT-010).
- **Photo limits (UX-36):** booking 5, job request 5, case 5, chat 1 per message. Size and type limits per M03, shown up front.
- **Account restrictions (FR-AUTH-012, UX-24):** *Restricted* — can log in, view, chat and pay on active bookings and raise
  complaints/cases; cannot create bookings or quote requests. *Suspended* — can only see the notice (A-06), pay outstanding
  amounts (C-19) and contact support (C-23). Blocked actions stay visible but disabled with the reason; the server enforces it.
- **Unpaid visit fee block (FR-CAN-007, UX-08):** while a cancellation visit fee is unpaid, the customer can't create
  bookings or quote requests. C-02, C-05, C-08 and C-09 show a warning Banner "You have an unpaid visit fee of Rs. {fee}
  ({service}, {date}). Pay it to make new bookings." + Primary "Pay now" → C-19 for that booking; the submit action is
  disabled with the same reason. Server error code `unpaid-fees` on `POST /bookings` / `POST /job-requests` shows the same Banner.
- **Standard states** (DESIGN_SYSTEM §5.2): "Skeleton" = Skeleton loader of the final layout; "Standard error" = Error state
  with Retry, support link and correlation ID; 403 → "You don't have access to this" (never reveals whether the record
  exists); 404 → "We couldn't find this" + back; "Offline banner" = Offline indicator, cached read-only data where
  available, network actions disabled with a reason; money and status changes are never queued offline.
- **Writes:** every booking-, quote-, payment- or case-changing request sends an idempotency key created when the screen
  opens and reused on retry (NFR-REL-001), plus the record's row version where the API requires it; 409 → Conflict pattern
  (NFR-REL-002). Buttons show the in-place spinner and block repeat taps.
- **Session:** silent token refresh; if refresh fails → A-01, then return to the same screen (FR-AUTH-004).
- **Authorization:** all visibility rules below are also enforced by the server (NFR-SEC-002/003); hiding UI is convenience only.
- **Timers** (response windows, chat window, review window, request expiry, dispute window, no-show grace) are
  admin-configurable (FR-ADM-012); UI shows the values the server returns. Defaults are quoted in copy below.
- **Open decisions:** "Depends on OD-xx" marks a neutral placeholder; copy and behaviour must be revisited when the
  decision is recorded in `DECISIONS.md`.
- **API:** base `/api/v1`; names are drafts, final contract in M03 (`05_API/API_CONTRACT.md`). Endpoints not in the shared list
  are marked **(new)**.

---

## Shared — authentication

### A-01 Enter phone number
- **Purpose:** Start login or registration with a Nepal mobile number verified by SMS OTP.
- **Roles / channel:** All non-staff users (customer, individual worker, company admin, company member); W/M. Staff use A-05.
- **Entry points:** C-01 "Continue"; login gate (conventions) from C-04 "Book now", C-05/C-06/C-07 "Select", C-02/C-03/C-04
  "Get quotes", "Message", and the Bookings / Messages / Account tabs when logged out (return target remembered); failed
  session refresh; provider app first launch; company member invitation link (FR-COM-004 — invitation context passed through).
- **Layout & components:**
  1. Top app bar (back to the previous screen) with Language switcher in the action slot.
  2. `h1` "Enter your mobile number"; helper "We'll send a 6-digit code by SMS." When opened from a login gate, a line
     explaining why, e.g. "Sign in to send your booking request."
  3. Phone input (fixed `+977`, formatted `98XX-XXX-XXX`).
  4. Primary Button "Send code" (full width on mobile).
  5. Small text with links to Terms of service and Privacy policy (texts per NFR-LEG-001).
- **Data shown:** none from the server. Entered number kept in memory if the user returns from A-02 ("Change number").
- **Actions:**
  - Send code → `POST /auth/send-otp` `{phone, purpose: "login", invitationToken?}` → A-02 with resend/expiry timers.
- **Validation:** 10 digits, starts with 97 or 98 (Phone input rule); spaces/dashes stripped; Devanagari digits accepted and
  normalised. Server: invalid number (field error); rate limit per number/device/IP (429 with retry-after → form Banner
  "Too many code requests. Try again in {m:ss}." with remaining time in text); SMS sending failure → form Banner with Retry
  (gateway Depends on OD-15). Response is the same for new and existing numbers (no account enumeration).
- **States:** Loading: none for first render (static); action loading on the button. Empty: n/a — single input form.
  Error: field error or form-level Banner, number kept. Offline: Offline banner; "Send code" disabled with helper
  "Connect to the internet to receive a code."
- **Permissions & privacy:** Phone number never placed in URL or query string (passed in navigation state). OTP sending is
  rate-limited on the server (FR-AUTH-003, NFR-SEC-007).
- **API (draft):** `POST /auth/send-otp`.
- **Requirements:** FR-AUTH-001, FR-AUTH-003, FR-SRC-007, FR-COM-004 (entry only), FR-LOC-001, NFR-SEC-007, D-019.

### A-02 Enter OTP
- **Purpose:** Verify the 6-digit SMS code and sign the user in.
- **Roles / channel:** Same as A-01; W/M.
- **Entry points:** A-01 after a code is sent.
- **Layout & components:**
  1. Top app bar (back → A-01).
  2. `h1` "Enter the code"; text "Sent to +977 98XX-XXX-XXX" + Tertiary button "Change number" → A-01.
  3. OTP input (6 boxes, `autocomplete="one-time-code"`, SMS autofill on Android where available). Auto-submits on the 6th digit.
  4. Expiry text "Code expires in 4:12" (text, not only animation; default 5 min from the server).
  5. Resend: text "Resend code in 0:42" → Tertiary button "Resend code" after 60 s (US-01).
  6. Primary Button "Verify".
- **Data shown:** masked phone; expiry and resend times from the `send-otp` response.
- **Actions:**
  - Verify → `POST /auth/verify-otp` `{phone, code, purpose: "login"}` → tokens + user summary (`status`, `profileComplete`,
    `roles`, `activeRole`). Routing: status Suspended/Deactivated → A-06 full screen; Restricted → remembered target with the
    A-06 Banner; profile incomplete → A-03; several roles and no active role → A-04; otherwise the remembered target (login
    gate step), else C-02 (customer app/web) or the provider home (provider app).
  - Resend → `POST /auth/send-otp` again; previous code no longer valid; timers restart.
- **Validation:** exactly 6 digits (both digit sets). Server: wrong code → "Incorrect code. {n} attempts left."; 5th wrong
  attempt → code invalidated, "Too many wrong attempts. Request a new code." (Verify disabled, Resend enabled); expired →
  "This code has expired. Request a new one."; already used → same as expired; resend rate limit → remaining time in text.
- **States:** Loading: none (static); verify spinner. Empty: n/a. Error: inline error under the OTP input, announced via
  `aria-live`; network failure → Standard error Banner with Retry, code kept. Offline: Offline banner; Verify/Resend
  disabled with reason; timers keep running. Expired: inline message + Resend.
- **Permissions & privacy:** OTP is single-use and purpose-bound (`login`) (FR-AUTH-002); never logged or kept on the
  client after submit. Tokens kept in secure storage on mobile and per the M03 auth contract on web (FR-AUTH-004).
- **API (draft):** `POST /auth/verify-otp`, `POST /auth/send-otp`, `GET /auth/me`.
- **Requirements:** FR-AUTH-001, FR-AUTH-002, FR-AUTH-003, FR-AUTH-004, FR-AUTH-007, FR-AUTH-012, NFR-SEC-006, NFR-ACC-001.

### A-03 Complete basic profile (name, language)
- **Purpose:** Collect the minimum profile for a new account: name, preferred language, terms acceptance and the 18+ declaration.
- **Roles / channel:** New users of any non-staff role, once after the first OTP login; W/M.
- **Entry points:** A-02 when `profileComplete = false`.
- **Layout & components:**
  1. Top app bar (no back; Tertiary "Log out" in the overflow menu).
  2. `h1` "Tell us about you".
  3. Text input "Full name (required)".
  4. Radio group "Language" — English / नेपाली (prefilled from C-01 or device choice).
  5. Checkbox "I am 18 years or older (required)" (D-025).
  6. Checkbox "I agree to the Terms of service and Privacy policy (required)" with links; the terms version is shown in the
     linked page (NFR-LEG-001).
  7. Primary Button "Continue".
- **Data shown:** language prefilled; phone shown read-only as "+977 98XX-XXX-XXX"; current terms version from
  `GET /auth/me` (`currentTermsVersion`).
- **Actions:**
  - Continue → `PUT /me/profile` `{fullName, preferredLanguage, ageConfirmed: true, termsVersion}` — the server stores the
    18+ declaration and the accepted terms version, each with a timestamp (FR-AUTH-015). Then: customer → the remembered
    login-gate target if any, else C-11 "Add your first address" (Tertiary "Skip for now" → C-02) per J-C1; provider app →
    provider onboarding start (P-01).
  - Changing the language radio switches the UI language immediately.
- **Validation:** name required, max length per M03; both checkboxes required — when unchecked, "Continue" is disabled with
  helper "You must be 18 or older and accept the terms to use this service." Server field errors mapped to the field.
- **States:** Loading: Skeleton only while the terms version loads. Empty: n/a. Error: field errors / form Banner, inputs
  kept. Offline: Offline banner; Continue disabled with reason; entered values kept.
- **Permissions & privacy:** Only data needed now is collected (NFR-PRV-001); email and photo are optional later in C-12.
- **API (draft):** `PUT /me/profile`, `GET /auth/me`.
- **Requirements:** FR-CUS-001, FR-AUTH-011, FR-AUTH-015, FR-LOC-001, NFR-PRV-001, NFR-LEG-001, D-025.

### A-04 Role switcher (customer ↔ provider mode)
- **Purpose:** Let a user who holds several roles choose the one active role context.
- **Roles / channel:** Multi-role users (e.g. customer + individual worker, customer + company admin, customer + company
  member); W/M. On mobile the switch is a hand-off to the other store app (D-019, UX_OPEN_ISSUES Part 2).
- **Entry points:** A-02 (several roles, no active role); C-28 Account hub "Switch to provider mode"; app bar menu (web).
  Shown as a full screen after login and as a Bottom sheet (mobile) / Dialog (web) from menus.
- **Layout & components:**
  1. `h1` "Continue as".
  2. Radio card list, one per role held: "Customer"; "Provider — individual"; "Company admin — {trade name}";
     "Team member — {company trade name}". Provider cards show a KYC Status chip (§4 KYC mapping) when not Approved.
  3. Current role marked "Current".
  4. Primary Button "Continue".
  5. If the user holds only the customer role: Tertiary link "Work with us" → P-01 (web) / provider app (mobile).
- **Data shown:** `GET /auth/me` → `roles[]` (role type, company trade name, KYC/application status), `activeRole`.
- **Actions:**
  - Web: Continue → `PUT /auth/me/active-role` `{role, companyId?}` → refreshed tokens → role home: customer C-02; provider
    with application not Approved → P-09; approved worker/member → P-10; company admin → CO-05.
  - Mobile: choosing a provider role in the customer app opens the provider app by deep link (or its store page if not
    installed); the provider app calls `PUT /auth/me/active-role` after its own sign-in. Choosing Customer in the provider app
    does the reverse.
- **Validation:** role must still be held and allowed; deactivated member (FR-COM-008) or suspended role → 409/403 → list
  refreshed with message "This role is no longer available."
- **States:** Loading: Skeleton of the card list. Empty: n/a — shown only when ≥ 2 roles (single role → skipped). Error:
  Standard error. Offline: Offline banner; list from cache; Continue disabled with reason.
- **Permissions & privacy:** Server issues role-scoped tokens; every endpoint checks the active role (FR-AUTH-006,
  NFR-SEC-002). A person cannot be both individual worker and company member (D-016) — the list never offers both.
- **API (draft):** `GET /auth/me`, `PUT /auth/me/active-role`.
- **Requirements:** FR-AUTH-006, FR-COM-008, FR-COM-010, D-016, D-019, D-026.

### A-05 Admin/support login (work email + password + OTP)
- **Purpose:** Strong sign-in for provisioned admin and support staff.
- **Roles / channel:** Admin, Support agent; W (admin portal), English only (D-026), designed for `lg` but usable at `md`/`sm`.
- **Entry points:** Admin portal URL; session expiry in the admin portal; logout.
- **Layout & components:** two steps on one route.
  1. Step 1 — `h1` "Staff sign in"; Text input "Work email"; Text input "Password" (show/hide Icon button); Primary Button
     "Continue". Text "Accounts are created by an administrator." Tertiary "Forgot your password?" → inline text
     "Ask an administrator with staff management access to reset it." (no self-service reset, FR-AUTH-014).
  2. Step 2 — `h1` "Enter the code"; text "Sent to +977 98XX-XXX-X12"; OTP input; expiry and resend timers as A-02;
     Primary "Sign in"; Tertiary "Back".
- **Data shown:** masked phone from the step-1 response.
- **Actions:**
  - Continue → `POST /auth/admin/login` `{email, password}` → `{challengeId, maskedPhone, expiresAt}` → step 2.
  - Sign in → `POST /auth/verify-otp` `{challengeId, code, purpose: "login"}` → tokens → admin: AD-01; support agent: SP-01.
  - Resend → `POST /auth/send-otp` `{challengeId, purpose: "login"}`.
  - A password set or reset by an admin may require a new password at first sign-in — flow in the admin spec (AD-16).
- **Validation:** email format; both fields required. Server: one generic message for wrong email or password ("Email or
  password is incorrect.") — never says which; rate limit/lockout → remaining time in text (thresholds are admin settings,
  FR-ADM-005); OTP rules as A-02.
- **States:** Loading: none (static); button spinners. Empty: n/a. Error: form Banner with correlation ID. Offline:
  Offline banner; buttons disabled with reason.
- **Permissions & privacy:** Password never prefilled from URL; OTP and password never logged (NFR-SEC-006); sign-in
  attempts and successes are audited (NFR-SEC-004). Customer/provider phone OTP login cannot reach staff roles.
- **API (draft):** `POST /auth/admin/login`, `POST /auth/verify-otp`, `POST /auth/send-otp`, `GET /auth/me`.
- **Requirements:** FR-AUTH-002, FR-AUTH-008, FR-AUTH-014, NFR-SEC-004, NFR-SEC-006, NFR-SEC-007, D-026.

### A-06 Account restricted / suspended notice
- **Purpose:** Tell the user that their account is limited, why (where safe) and what they can still do.
- **Roles / channel:** All non-staff users; W/M.
- **Entry points:** A-02 routing; any API 403 with an account-status code; notification about a restriction; app start when
  `GET /auth/me` returns a non-Active status.
- **Layout & components:**
  - **Restricted — Banner variant** on normal screens: warning Banner "Your account is restricted. You can't make new
    bookings or quote requests." + "Details" → full screen. Allowed (FR-AUTH-012): log in, view bookings, chat and pay on
    active bookings, raise complaints and cases. Blocked actions (Book, Get quotes, Send request) stay visible but disabled
    with helper "Not available while your account is restricted."
  - **Full-screen variant** (Restricted details, Suspended, Deactivated):
    1. Status chip ("Restricted" / "Suspended" / "Closed").
    2. `h1` e.g. "Your account is suspended".
    3. Reason text from the server when provided ("where safe", FR-TRS-002); otherwise "Contact support for details."
    4. "What you can still do" list — Restricted: view bookings, chat and pay on active bookings, report problems, contact
       support. Suspended: pay outstanding amounts, contact support.
    5. Suspended with outstanding amounts: Card per amount ("Visit fee Rs. 300 · {service}" / "Payment due Rs. 1,200") →
       C-19.
    6. Primary "Contact support" → C-23 "Contact support" type (no booking needed, FR-DSP-010); Secondary "View my cases" →
       C-24; Tertiary "Log out". Restricted also: Secondary "Go to my bookings" → C-25.
    7. Support hours text "Support: 9:00–18:00 every day" (D-023).
  - Suspended users can't navigate elsewhere: tabs other than this notice, C-19 (outstanding payments), C-23 and C-24 are hidden.
- **Data shown:** `GET /auth/me` → `status`, `restriction {reason?, since}`, `outstanding[] {bookingId, kind, amount}`.
- **Actions:** Contact support / View cases / Pay / Log out (`POST /auth/logout` → C-01). Deactivated (after C-14): text
  "This account is closed" + Log out only.
- **Validation:** n/a.
- **States:** Loading: Skeleton. Empty: n/a (always has a status); no outstanding amounts → that section hidden. Error:
  Standard error with Retry and Log out. Offline: Offline banner; last known status from cache; Contact support and Pay
  disabled with reason.
- **Permissions & privacy:** Reason text comes only from the server's user-safe field; internal fraud flags and notes are
  never shown (FR-TRS-002). Blocking is enforced on the server regardless of UI (FR-AUTH-007).
- **API (draft):** `GET /auth/me`, `POST /auth/logout`, `GET /cases`.
- **Requirements:** FR-AUTH-007, FR-AUTH-012, FR-TRS-002, FR-DSP-010, FR-CAN-007, D-023, NFR-SEC-002.

---

## Customer

### C-01 Welcome / language select
- **Purpose:** First screen of the customer app: choose language, then sign in or browse.
- **Roles / channel:** Logged-out visitors; M on first launch. On web the public home (C-02) is the landing page and offers
  the same language choice in the top bar; C-01 is used on web only after logout.
- **Entry points:** App first launch; after logout or account closure.
- **Layout & components:**
  1. Brand mark placeholder (name and logo Depends on OD-01; tokens only).
  2. Three short trust lines with icons: "Verified providers", "See the price before you book",
     "Pay after the work is done" (D-010, FR-TRS-001 — wording must not claim more than checked).
  3. Language switcher as two large radio cards: "English" / "नेपाली".
  4. Primary Button "Sign in" → A-01.
  5. Secondary Button "Browse services" → C-02 (logged out) (FR-SRC-007).
  6. Footer links: Terms of service, Privacy policy.
- **Data shown:** none from the server (static, translated strings).
- **Actions:**
  - Choose language → UI switches immediately; choice stored on the device and saved to the profile at A-03 / next
    `PUT /me/profile` (FR-LOC-001).
  - Sign in → A-01; Browse services → C-02.
  - App start with a stored session → `GET /auth/me` → C-02 (skips this screen). Later launches without a session open C-02
    directly (C-01 shown once).
- **Validation:** n/a.
- **States:** Loading: splash while a stored session is checked. Empty: n/a — static. Error: session check failure →
  stay on C-01 (no blocking error). Offline: Offline banner; language choice works; Sign in disabled with "Connect to the
  internet to sign in."; Browse opens C-02 with cached catalog if any.
- **Permissions & privacy:** No data collected before sign-in except the device language preference.
- **API (draft):** `GET /auth/me` (only when a stored session exists).
- **Requirements:** FR-LOC-001, FR-SRC-007, FR-TRS-001, D-010, OD-01 (placeholder).

### C-02 Home (categories, search, recent bookings, "Get quotes")
- **Purpose:** Starting point to find a service, start a quote request, or return to active bookings.
- **Roles / channel:** Customer and logged-out visitors; W/M.
- **Entry points:** After login/A-03/C-11; Home tab; logo (web); C-01 "Browse services"; web root.
- **Layout & components:**
  1. Top app bar: logged in → greeting "Namaste, {first name}" + Icon button "Notifications" with unread count → C-27;
     logged out → Language switcher + Tertiary "Sign in" → A-01.
  2. Location chip: logged in → last used saved address "Lalitpur-3, Jhamsikhel ▾" → Bottom sheet of saved addresses + "Add
     address" (C-11); logged out → "Choose your area ▾" → Area picker (stored on the device). Used to prefill C-05/C-09.
  3. Text input (search) "Search services" — English or Nepali keywords.
  4. Banner region (stacked, max 2, logged in only): offline; A-06 restricted; unpaid visit fee (conventions);
     action-needed booking ("Quote to review", "Check and confirm", payment pending) → C-15.
  5. Category tiles grid (admin order; icon + name) → C-03.
  6. Card "Need a custom job? Get quotes" → C-09 (login gate when logged out).
  7. "Your bookings" (logged in): up to 3 booking rows (service, provider, date/time, Status chip) → C-15; "See all" → C-25.
  8. "Your quote requests" (logged in): open job requests (service, status chip, "{n} responses", expiry) → C-10 (hidden when none).
  9. Bottom navigation (logged out: Bookings/Messages/Account show the login gate).
- **Data shown:** categories (`GET /catalog/categories`: id, name, icon, order); logged in: active bookings
  (`GET /bookings?status=active&limit=3`), open job requests (`GET /job-requests?status=open` **(new)**), unread count
  (`GET /notifications?unreadOnly=true&limit=0`), addresses (`GET /me/addresses`), outstanding fees (`GET /auth/me` →
  `outstanding[]`).
- **Actions:**
  - Search (debounced 300 ms, min 2 characters) → `GET /catalog/search?q=` → inline result list of Category tiles and
    Service cards → C-03 / C-04. No result: "No services match '{q}'." + "Get quotes instead" → C-09.
  - Category tile → C-03; Get quotes → C-09 (gate); booking row → C-15; request row → C-10; fee Banner "Pay now" → C-19.
- **Validation:** search trims whitespace; accepts Devanagari input.
- **States:** Loading: Skeleton (tiles grid + 3 rows). Empty: no bookings → "Your bookings will appear here."; no
  categories returned → Empty state "Services aren't available right now. Please check back later." Error: categories
  failure → Standard error for the page; bookings failure → inline error row with Retry. Offline: Offline banner; cached
  categories and bookings read-only; search disabled with reason.
- **Permissions & privacy:** Only the user's own bookings/requests (NFR-SEC-003). Logged-out view shows only public catalog data.
- **API (draft):** `GET /catalog/categories`, `GET /catalog/search?q=`, `GET /bookings?status=`,
  `GET /job-requests?status=` **(new)**, `GET /notifications`, `GET /me/addresses`, `GET /auth/me`, `GET /geo/areas?parentId=`.
- **Requirements:** FR-SRC-001, FR-SRC-007, FR-CAT-002, FR-LOC-002, FR-CUS-004, FR-CAN-007, FR-AUTH-012, FR-NOT-001,
  NFR-PERF-002.

### C-03 Category → services list
- **Purpose:** Show the services in a category with their booking type and starting price.
- **Roles / channel:** Customer and logged-out visitors; W/M.
- **Entry points:** C-02 category tile or search result; deep link `/categories/{id}`.
- **Layout & components:**
  1. Top app bar with category name.
  2. Category description (one paragraph, collapsible if long).
  3. List of Service cards: icon, name, short description, price line, tags "Fixed price" and/or "Get quotes"
     (FR-CAT-002 booking-type flag).
  4. Footer Card "Can't find what you need? Get quotes" → C-09 with category prefilled (login gate when logged out).
- **Data shown:** `GET /catalog/categories/{id}/services`: id, name, shortDescription, icon, bookingTypes, priceBasis,
  priceMin, priceMax, unitName, minHours. Price line by basis (D-011 range): Fixed "From Rs. {min}"; Per unit
  "From Rs. {min} per {unit}"; Per hour "From Rs. {min}/hour (min {n} h)"; Starting-from "From Rs. {min} + on-site quote";
  quotation-only "Price by quote". Only active services are returned (FR-CAT-007).
- **Actions:** Service card → C-04. Get quotes card → C-09.
- **Validation:** n/a.
- **States:** Loading: Skeleton list. Empty: "No services in this category right now." + "Get quotes" → C-09.
  Error: Standard error; 404 (category deactivated) → Not found + "Back to home". Offline: Offline banner; cached list.
- **Permissions & privacy:** Public catalog data only; no login needed (FR-SRC-007).
- **API (draft):** `GET /catalog/categories/{id}/services`.
- **Requirements:** FR-SRC-001, FR-SRC-007, FR-CAT-002, FR-CAT-003, FR-CAT-007, FR-LOC-002, D-011.

### C-04 Service detail (price basis, what's included, visit fee)
- **Purpose:** Explain what the service includes and how it is priced before the customer commits.
- **Roles / channel:** Customer and logged-out visitors; W/M.
- **Entry points:** C-03; C-02 search; deep link `/services/{id}`.
- **Layout & components:**
  1. Top app bar; service icon/image and name (`h1`).
  2. "How the price works" Card (Price summary style, no total):
     - Fixed amount: "Providers charge Rs. {min} – Rs. {max} for this job." (D-011)
     - Per unit: "Rs. {min} – Rs. {max} per {unit}. You'll enter how many {unit} you need."
     - Per hour: "Rs. {min} – Rs. {max} per hour, minimum {n} hours. You'll enter the estimated hours."
     - Starting-from: "From Rs. {min}. The final price is agreed on a quote you approve."
  3. "What's included" — description (en/ne, admin content).
  4. "Visit fee" Card: amount and the admin disclosure text, shown verbatim (FR-CAT-005). Whether it is refunded or
     credited when the job goes ahead Depends on OD-04b — no extra claim beyond the admin text.
  5. "Cancellation" line: "Free to cancel until the provider starts travelling. After that, the visit fee applies and must be
     paid before you can book again." (D-012, FR-CAN-007) + link to the full cancellation policy.
  6. Note: "Pay after the work is done. No extra charge without your approval." (D-010, FR-BKF-007).
  7. Sticky action bar: Primary "Book now" (fixed-price allowed) → C-05; Secondary "Get quotes" (quotation allowed) → C-09
     with service prefilled (login gate when logged out). Quotation-only service: "Get quotes" becomes the Primary.
- **Data shown:** `GET /catalog/services/{id}`: name, description, icon, bookingTypes, priceBasis, priceMin/Max,
  unitName, minHours, visitFee, visitFeeDisclosure, active.
- **Actions:** as above. "Book now" works logged out (C-05 in area mode); login is asked at provider selection.
- **Validation:** n/a.
- **States:** Loading: Skeleton. Empty: n/a — single record; missing optional fields (no visit fee) → section hidden.
  Error: Standard error; 404 → Not found; inactive service (deep link) → Empty state "This service is no longer available."
  + "See other services" → C-03. Offline: Offline banner; cached detail; Book/Get quotes disabled with reason.
- **Permissions & privacy:** Public catalog data.
- **API (draft):** `GET /catalog/services/{id}`.
- **Requirements:** FR-CAT-002, FR-CAT-003, FR-CAT-005, FR-CAT-007, FR-BKF-007, FR-BKF-012, FR-CAN-003, FR-CAN-007,
  FR-SRC-007, D-010, D-011, D-012, OD-04b.

### C-05 Booking details form (address, slot, quantity, issue, photos)
- **Purpose:** Collect the address (or area), preferred slot, quantity and job description needed to find eligible providers.
- **Roles / channel:** Customer and logged-out visitors (area mode); W/M. Stack step "Step 1 of 3".
- **Entry points:** C-04 "Book now"; C-06 "Edit details"; C-15 "Choose another provider" (details prefilled from the
  cancelled/declined booking); return from the login gate.
- **Layout & components:**
  1. Top app bar "Book {service}" + step indicator "Step 1 of 3".
  2. Unpaid visit fee Banner (conventions) — when shown, "See available providers" is disabled; A-06 restricted Banner likewise.
  3. **Where (required):**
     - Logged in: Radio card list of saved addresses (label, municipality, ward, landmark). Addresses in a disabled area
       show "Not served now" and are not selectable (FR-CUS-003). Tertiary "Add a new address" → C-11 add form, returns with
       the new address selected.
     - Logged out (area mode): Area picker (District → Municipality → Ward) prefilled from C-02; helper "You'll add your
       exact address after you sign in."
  4. **Date & time (required):** Date & slot picker — next 14 days as day chips (BS + AD in Nepali mode), then slot grid.
     Past slots disabled. Slots with no eligible provider for this service/area are marked unavailable with text.
  5. After a slot is chosen, info text: same-day → "Providers have 30 minutes to respond to same-day requests.";
     scheduled → "Providers have up to 4 hours to respond." (server values, D-012).
  6. **Quantity (required for Per unit / Per hour services, FR-BKF-012):** number input "How many {unit}?" or "Estimated
     hours (minimum {n})"; helper "Used to estimate your total." Hidden for Fixed and Starting-from services.
  7. **Describe the problem (required):** Text input (multi-line) with character counter.
  8. **Photos (optional):** Photo uploader, up to 5, size limit shown up front; client-side compression (NFR-PERF-003).
     Logged out: replaced by "Sign in to add photos" (uploads need an account); photos can be added after the gate.
  9. Primary Button "See available providers".
- **Data shown:** `GET /me/addresses` (logged in); `GET /geo/areas?parentId=` (area mode); slot availability
  `GET /catalog/services/{id}/slots?areaId=&from=&to=` **(new)** (slots with `hasAvailableProvider`); service basis from
  `GET /catalog/services/{id}`; outstanding fees from `GET /auth/me`.
- **Actions:**
  - Photo add → `POST /uploads` `{purpose: "booking-photo"}` per file → `uploadId`; per-file progress, retry, remove.
  - See available providers → C-06 with `{serviceId, addressId | areaId, slotStart, slotEnd, quantity, description,
    uploadIds}` (kept in the flow state, also on the device so it survives the login gate; nothing is created yet).
- **Validation:** address (or ward in area mode) required and enabled; slot required and in the future; quantity integer
  ≥ 1 (≥ minimum hours for per-hour; upper limit per M03); description required, max length per M03; photos: max 5, type/size
  per M03; uploads must finish before continuing. Validate on blur and on submit (§5.1).
- **States:** Loading: Skeleton for addresses and slot grid; slot grid refreshes with an in-place spinner when the day
  changes. Empty: no saved addresses (logged in) → inline Empty state "Add an address to continue" + "Add address" → C-11;
  no slots with providers on any of the 14 days → Empty state "No providers are free in your area for the next 14 days." +
  "Get quotes instead" → C-09 (if service allows quotation). Blocked: unpaid fee / restricted Banner as above. Error:
  Standard error per section; upload failure → per-file "Upload failed · Retry". Offline: Offline banner; entered data kept;
  uploads and "See available providers" disabled with reason.
- **Permissions & privacy:** Photos go to private storage and are shown back only through short-lived signed links
  (NFR-SEC-005). Exact address is not sent to providers until acceptance (D-026).
- **API (draft):** `GET /me/addresses`, `GET /geo/areas?parentId=`, `GET /catalog/services/{id}`,
  `GET /catalog/services/{id}/slots` **(new)**, `POST /uploads`, `GET /auth/me`.
- **Requirements:** FR-BKF-001, FR-BKF-012, FR-CUS-002, FR-CUS-003, FR-GEO-002, FR-SRC-002, FR-SRC-007, FR-CAN-007,
  FR-AUTH-012, NFR-PERF-003, NFR-SEC-005, D-012, D-020, D-024, D-026.

### C-06 Provider results (filters, sort)
- **Purpose:** List eligible providers for the chosen service, area and slot so the customer can pick one.
- **Roles / channel:** Customer and logged-out visitors; W/M. Stack step "Step 2 of 3".
- **Entry points:** C-05; C-15 "Choose another provider"; C-08 "Change provider".
- **Layout & components:**
  1. Top app bar "Choose a provider" + "Step 2 of 3".
  2. Summary row: "{service} · {qty} · {area, ward} · {date, slot}" + Tertiary "Edit" → C-05.
  3. Controls: Select "Sort: Recommended / Rating / Price"; Button "Filters ({n})" → Bottom sheet (mobile) / side panel
     (`lg`): Provider type (Individual / Company); Minimum rating (Any, 3+, 4+); Price range (min/max within the service
     range); Verification labels ("ID verified", "Business verified", "Skill checked"). Sheet actions: "Show results",
     "Clear filters".
  4. Info Icon button next to "Recommended" → sheet: "Sorted by soonest availability, then rating (after 3 reviews),
     then completed jobs. New providers are sometimes shown near the top so they get a fair start." (D-022)
  5. Result count "12 providers".
  6. List of Provider cards: avatar, display name (first name + last initial, or company trade name), type tag,
     verification labels, rating "★ 4.6 · 23 reviews" or "New" (< 3 reviews), completed jobs, price for this job (provider
     rate + basis, and estimated total for the entered quantity, e.g. "Rs. 400 per hour · about Rs. 1,200"), availability
     for the chosen slot ("Free at 2:00 PM"). Card body → C-07; Primary "Select" → C-08 (login gate when logged out; after
     login → C-08 with the selection kept).
  7. "Load more" button (page size 20).
- **Data shown:** `GET /providers/search?serviceId=&areaId=&slotStart=&slotEnd=&quantity=&type=&minRating=&minPrice=&maxPrice=&labels=&sort=&page=`
  → publicId, displayName, providerType, avatarUrl, labels[], ratingAvg, reviewCount, completedJobs, rate, priceBasis,
  unitName, estimatedTotal, nextAvailableAt, memberSince.
- **Actions:** Sort/filter → re-query, list resets, focus moves to result count (announced). Select → C-08 with provider.
  Card → C-07 (booking context kept).
- **Validation:** price range min ≤ max; values clamped to the service's admin range (D-011).
- **States:** Loading: Skeleton of 3 Provider cards. Empty (no filters): Empty state "No providers are free for this slot in
  your area." + Primary "Try another time" → C-05; Secondary "Get quotes instead" → C-09 prefilled (if quotation allowed).
  Empty (filters on): "No providers match your filters." + "Clear filters". Error: Standard error. Offline: Offline banner;
  last results read-only with note "Availability may have changed"; Select disabled with reason.
- **Permissions & privacy:** Public endpoint (FR-SRC-007), rate-limited. Only approved, active, non-suspended, non-off-duty
  providers with an active rate in range, covering the area and free in the slot are returned (FR-SRC-002, FR-WRK-007,
  FR-WRK-009, FR-CAT-009, FR-TRS-007 — server rule). No phone numbers, exact locations, complaint counts or internal flags
  (FR-SRC-006, D-022).
- **API (draft):** `GET /providers/search`.
- **Requirements:** FR-SRC-002…007, FR-WRK-007, FR-WRK-009, FR-CAT-009, FR-TRS-001, FR-TRS-007, FR-BKF-012, D-011, D-022.

### C-07 Provider public profile (labels, rating, reviews, rates)
- **Purpose:** Let the customer judge a provider's trustworthiness and prices before selecting.
- **Roles / channel:** Customer and logged-out visitors; W/M.
- **Entry points:** C-06 card; C-15 / C-16 / C-10 / C-30 provider name link (read-only context).
- **Layout & components:**
  1. Top app bar.
  2. Header: avatar (initials if none), display name, type tag (Individual / Company), "Member since {month year}".
  3. Verification labels row; each opens a Bottom sheet explaining exactly what was checked (FR-TRS-001), e.g.
     "ID verified — an administrator compared the citizenship certificate or national ID with a live selfie." (D-013).
  4. Stats row: rating "★ 4.6 · 23 reviews" or "New — fewer than 3 reviews"; "{n} jobs completed". Rating excludes hidden
     reviews (FR-REV-005 as amended).
  5. "Services and rates" list: service name, rate + basis (e.g. "Rs. 650 fixed", "Rs. 400 per hour, min 2 h").
  6. "Areas served" — municipality/ward names (collapsed after 5, "Show all").
  7. "Next available" — up to 5 upcoming free slots for the selected service (booking context only).
  8. "Reviews" list: stars, comment, reviewer first name, date; provider's public reply indented (FR-REV-004).
     "See all reviews" → paged list.
  9. Sticky action (booking context only): Primary "Select {display name}" → C-08 (login gate when logged out).
- **Data shown:** `GET /providers/{publicId}` (displayName, type, avatar, labels, ratingAvg, reviewCount, completedJobs,
  memberSince, services[] with rates, areas[]); `GET /providers/{publicId}/reviews?page=`;
  `GET /providers/{publicId}/availability?serviceId=&from=&to=`. Company profiles show trade name; company reviews count
  for the company (FR-REV-006).
- **Actions:** Select → C-08. Label → explanation sheet. See all reviews → paged list.
- **Validation:** n/a.
- **States:** Loading: Skeleton. Empty: no reviews → "No reviews yet."; no upcoming slots → "No free slots in the next 14
  days." Error: Standard error; 404 (provider no longer listed) → Not found + "Back to results". Offline: Offline banner;
  cached profile; Select disabled with reason.
- **Permissions & privacy:** Public (FR-SRC-007). Never shows phone number, documents, full name, full address, complaint
  counts or internal flags (FR-WRK-011, FR-SRC-006). Hidden reviews and hidden replies are not returned (FR-REV-005).
- **API (draft):** `GET /providers/{publicId}`, `GET /providers/{publicId}/reviews`, `GET /providers/{publicId}/availability`.
- **Requirements:** FR-WRK-011, FR-TRS-001, FR-SRC-004, FR-SRC-006, FR-SRC-007, FR-REV-004, FR-REV-005, FR-REV-006, D-013, D-022.

### C-08 Review & confirm booking (price summary, terms, payment method)
- **Purpose:** Show everything the customer commits to — provider, address, time, quantity, price, visit fee, cancellation
  terms, payment method — and send the booking request.
- **Roles / channel:** Customer (logged in — reached through the login gate); W/M. Stack step "Step 3 of 3".
- **Entry points:** C-06 "Select"; C-07 "Select"; return from the login gate.
- **Layout & components:**
  1. Top app bar "Review and send" + "Step 3 of 3".
  2. Unpaid visit fee Banner / restricted Banner (conventions) when applicable; Send disabled with the reason.
  3. Provider card (compact) + Tertiary "Change" → C-06.
  4. Address: chosen saved address; if the flow came from area mode, a required Radio list of saved addresses in that ward
     + "Add a new address" (C-11, ward prefilled). An address in another ward → back to C-06 with "Providers change with
     the area. Please choose again."
  5. Job summary: service, quantity ("3 hours" / "4 {unit}"), date/time (BS + AD in Nepali mode), problem description, photo
     thumbnails (+ "Add photos", max 5). Tertiary "Edit" → C-05.
  6. Price summary: rate × quantity, estimated total (server-calculated), visit fee line with the admin disclosure text
     (refund/credit Depends on OD-04b), tax lines only if the API returns them (Depends on OD-04b), notes
     "Pay after the work is done" (D-010) and "No extra charge without your approval" (FR-BKF-007).
     Starting-from services: "Starting price. The final price will be on a quote you approve."
  7. Cancellation terms: "Free to cancel until {name} starts travelling. After that, the visit fee of Rs. {fee} applies and
     must be paid before your next booking." + link to the full policy (D-012, FR-CAN-007).
  8. Payment method Radio group: "Cash to the provider" / "Pay online after the work is done" (provider name and logo
     Depends on OD-03b). Helper: "You can change this until the job is completed, or switch to cash if online payment fails."
  9. Response info: "{name} will respond within 30 minutes (same-day) / 4 hours (scheduled)." (D-012)
  10. Primary Button "Send booking request".
- **Data shown:** `POST /bookings/price-preview` **(new)** `{serviceId, providerPublicId, quantity, addressId, slotStart}` →
  lines[], estimatedTotal, visitFee, visitFeeDisclosure; `GET /me/addresses`; outstanding fees from `GET /auth/me`.
- **Actions:**
  - Send booking request → Dialog: "Send a booking request to {name} for an estimated Rs. {total}? You pay after the work is
    done." → `POST /bookings` `{serviceId, providerPublicId, addressId, slotStart, slotEnd, quantity, description,
    uploadIds[], paymentMethod}` (idempotency key) → booking `Requested` → C-15 with toast "Request sent to {name}".
- **Validation:** address and payment method required. Server: 409 slot no longer held/provider unavailable → Dialog
  "{name} is no longer free at this time." + "Choose another provider" (C-06) / "Pick another time" (C-05); 409 price
  changed → refreshed Price summary with "The price changed. Please check and confirm again."; 422 area disabled → back to
  C-05 with address error; `unpaid-fees` → fee Banner; 403 restricted → A-06 Banner; rate limit (NFR-SEC-007) → Banner with
  remaining time.
- **States:** Loading: Skeleton of the Price summary while the preview loads. Empty: n/a — needs flow state; if missing
  (e.g. web reload with no saved draft) → redirect to C-04 with Banner "Please start your booking again." Blocked: fee /
  restricted Banner. Error: Standard error for preview (Send disabled until it loads); submit errors above, inputs kept.
  Offline: Offline banner; Send disabled with reason (never queued).
- **Permissions & privacy:** Exact address is sent but shown to the provider only after acceptance (D-026); provider sees
  the area before that.
- **API (draft):** `POST /bookings/price-preview` **(new)**, `POST /bookings`, `GET /me/addresses`, `GET /auth/me`, `POST /uploads`.
- **Requirements:** FR-BKF-002, FR-BKF-003, FR-BKF-007, FR-BKF-012, FR-PAY-001, FR-PAY-005, FR-PAY-013, FR-CAN-003,
  FR-CAN-007, FR-CAT-005, FR-QUO-010, FR-AUTH-012, FR-SRC-007, NFR-REL-001, NFR-REL-002, NFR-SEC-007, D-010, D-012, D-026,
  OD-03b, OD-04b.

### C-09 Custom job request form
- **Purpose:** Describe a custom job so that eligible providers can respond with a quote or an inspection offer.
- **Roles / channel:** Customer (logged in — login gate when logged out); W/M. Stack step 1 of the quote flow.
- **Entry points:** C-02 "Get quotes"; C-03 footer; C-04 "Get quotes"; C-06 empty state; C-10 expired → "Create a new
  request"; return from the login gate.
- **Layout & components:**
  1. Top app bar "Get quotes".
  2. Unpaid visit fee Banner / restricted Banner (conventions) when applicable; Send disabled with the reason.
  3. Select / Combobox "Service (required)" — searchable, only services allowing quotation; prefilled from entry point.
  4. Text input (multi-line) "Describe the job (required)" with counter; helper "Include sizes, materials, access details."
  5. Photo uploader (optional, up to 5).
  6. Address (required): saved-address Radio cards + "Add a new address" → C-11 (as C-05).
  7. Preferred time window (required): date range (from/to) using the Date & slot picker in range mode + optional
     time-of-day Radio (Morning / Afternoon / Evening / Any). BS + AD in Nepali mode.
  8. Text input "Budget (optional)" with Rs. prefix; helper "Providers see this as a guide."
  9. Info Card: "We'll invite up to 5 providers who serve your area. They can send a quote, or ask to inspect first for a
     fee. Your request stays open for 7 days. Providers see your area, not your exact address." (FR-QUO-002, FR-QUO-011,
     FR-QUO-012, D-026)
  10. Primary Button "Send request".
  (Inviting specific providers is later scope — UX-07; no UI in MVP.)
- **Data shown:** services (`GET /catalog/search?q=` / category services filtered to quotation), addresses
  (`GET /me/addresses`), outstanding fees (`GET /auth/me`).
- **Actions:**
  - Photos → `POST /uploads` `{purpose: "job-request-photo"}`.
  - Send request → Dialog "Send this request? Up to 5 providers will be invited." → `POST /job-requests`
    `{serviceId, description, uploadIds[], addressId, windowFrom, windowTo, timeOfDay?, budget?}` → C-10 with toast.
- **Validation:** service, description, address, window required; window start not in the past; window end ≥ start;
  budget numeric > 0 if entered (both digit sets); photos max 5; uploads finished. Server: `unpaid-fees` → fee Banner;
  restricted → A-06 Banner; field errors mapped.
- **States:** Loading: Skeleton for service and address lists. Empty: no saved addresses → inline "Add an address to
  continue". No quotation services → Empty state "Quotes aren't available right now." Blocked: fee / restricted Banner.
  Error: Standard error; submit errors keep all inputs. Offline: Offline banner; inputs kept; uploads and Send disabled.
- **Permissions & privacy:** Photos in private storage (NFR-SEC-005). Exact address hidden from providers until a booking
  is accepted (D-026).
- **API (draft):** `GET /catalog/categories/{id}/services`, `GET /catalog/search?q=`, `GET /me/addresses`, `POST /uploads`,
  `POST /job-requests`, `GET /auth/me`.
- **Requirements:** FR-QUO-001, FR-QUO-002 (system matching only), FR-QUO-011, FR-QUO-012, FR-CUS-003, FR-CAN-007,
  FR-AUTH-012, NFR-PERF-003, NFR-SEC-005, D-024, D-026.

### C-10 Job request status (responses arriving)
- **Purpose:** Track a quote request and the providers' responses — quotes and inspection offers — as they arrive.
- **Roles / channel:** Customer; W/M.
- **Entry points:** C-09 after submit; C-02 / C-25 request row; notifications "New quote", "Inspection offer received".
- **Layout & components:**
  1. Top app bar "Quote request".
  2. Header: service name, request Status chip (Open / Quotes received / Booked / Expired / Cancelled), "Open until {date}
     · {n} days left".
  3. Progress line: "{n} providers invited · {m} quotes · {k} inspection offers".
  4. Collapsible request summary: description, photos, address (area + ward), time window, budget.
  5. "Quotes" list: compact Provider card + total (bold) + "v{n}" + "Valid until {date}" + quote status chip; tap → C-17
     (quote view, read-only at this stage).
  6. "Want to inspect first" list (FR-QUO-012): compact Provider card + "Inspection fee Rs. {fee}" + short terms; tap → C-17
     (inspection-offer mode). Fee credit/refund Depends on OD-04b.
  7. Primary Button: ≥ 1 quote → "Compare and choose" → C-16 (which also lists inspection offers). Only inspection offers
     → "Review offers" → C-16.
- **Data shown:** `GET /job-requests/{id}` (status, expiresAt, invitedCount, summary, inspectionOffers[] {offerId, provider
  summary, fee, terms, status}); `GET /job-requests/{id}/quotes` (quoteId, provider summary, version, total, validUntil, status).
- **Actions:** open quote / offer → C-17; compare → C-16; after a choice, Card "You chose {name}'s {quote / inspection
  offer}" → C-15 (the booking). Pull to refresh; live updates while online.
- **Validation:** n/a.
- **States:** Loading: Skeleton. Empty: no responses yet → Empty state "We've invited providers in your area. You'll get a
  notification when they respond."; no eligible providers → "No providers are available for this service in your area
  right now." Expired: Banner "This request expired on {date} without a choice." + "Create a new request" → C-09
  prefilled (FR-QUO-011). Booked: lists read-only with the booking link. Error: Standard error; 403/404 per pattern.
  Offline: Offline banner; cached request and responses read-only; Compare disabled with reason.
- **Permissions & privacy:** Own requests only (NFR-SEC-003); provider contact details are never shown here (no booking
  accepted yet, D-017).
- **API (draft):** `GET /job-requests/{id}`, `GET /job-requests/{id}/quotes`.
- **Requirements:** FR-QUO-002, FR-QUO-003, FR-QUO-005, FR-QUO-008, FR-QUO-011, FR-QUO-012, FR-NOT-001, FR-SRC-006, D-017, D-026, OD-04b.


### C-11 Addresses list / add / edit
- **Purpose:** Manage saved addresses used for bookings and quote requests.
- **Roles / channel:** Customer; W/M.
- **Entry points:** A-03 (first address, J-C1); C-28 Account hub → "Addresses"; C-02 address chip sheet; C-05 / C-08 / C-09
  "Add a new address".
- **Layout & components:**
  - **List view:** Top app bar "My addresses" + Icon button "Add". Address Cards: label, municipality, ward, street/landmark,
    "Pin added" tag when a pin exists, warning chip "Not served now" if the area is disabled. Card overflow: Edit, Delete.
  - **Add/Edit form:**
    1. Label: chips "Home" / "Work" / "Other" (Other → Text input "Label name").
    2. Area picker (District → Municipality → Ward, searchable; only admin-enabled areas, Kathmandu Valley at launch);
       prefilled when opened from C-08 area mode.
    3. Text input "Street, house or landmark (required)" with helper "Helps the provider find you after they accept."
    4. Optional map pin: Secondary "Add a map pin (optional)" → map view with draggable pin; "Use my current location" asks
       for location permission with a consent note (NFR-PRV-001); "Remove pin". Note "The pin is not used to choose
       providers." (D-020). Map provider per D-009 (deferred) — placeholder map component.
    5. Primary "Save address"; when opened from A-03, Tertiary "Skip for now" → C-02.
- **Data shown:** `GET /me/addresses` (id, label, areaPath {district, municipality, ward}, description, hasPin,
  lat/lng, areaEnabled); `GET /geo/areas?parentId=` for each picker level (name in user language, enabled flag).
- **Actions:**
  - Save → `POST /me/addresses` or `PUT /me/addresses/{id}` → back to the caller (C-05/C-08/C-09 select the new address) or
    list with toast "Address saved".
  - Delete → Dialog "Delete '{label}'? This can't be undone." → `DELETE /me/addresses/{id}` → toast.
- **Validation:** label required; ward required (all three picker levels); description required, max length per M03;
  area must be enabled (FR-CUS-003) — server 422 → "We don't serve this area yet." Pin optional; if present, lat/lng valid.
  Deleting an address used by an active booking: server 409 → message from server.
- **States:** Loading: Skeleton list / spinner per picker level. Empty: Empty state "No saved addresses yet." + Primary
  "Add address". Error: Standard error; picker level failure → inline Retry. Offline: Offline banner; cached list
  read-only; Add/Edit/Delete disabled with reason.
- **Permissions & privacy:** Addresses are private to the customer; providers see only area/ward until acceptance and the
  full address/pin only on their accepted booking (D-026). Location used only after explicit permission (NFR-PRV-001).
- **API (draft):** `GET/POST /me/addresses`, `PUT/DELETE /me/addresses/{id}`, `GET /geo/areas?parentId=`.
- **Requirements:** FR-CUS-002, FR-CUS-003, FR-GEO-001, FR-GEO-002, FR-GEO-003, NFR-PRV-001, D-020, D-021, D-026.

### C-12 My profile
- **Purpose:** Manage name, optional email and profile photo.
- **Roles / channel:** Customer; W/M.
- **Entry points:** C-28 Account hub → profile header / "Edit profile".
- **Layout & components:**
  1. Top app bar "My profile".
  2. Avatar (Photo uploader, optional, "Remove photo").
  3. Text input "Full name (required)".
  4. Text input "Email (optional)".
  5. Phone read-only "+977 98XX-XXX-XXX" with helper "Changing your number will be available later." (FR-AUTH-009 is L).
  6. Preferred language shown read-only with link "Change" → C-13.
  7. Primary "Save changes" (enabled only when something changed).
- **Data shown:** `GET /me/profile` (fullName, email, phone masked, preferredLanguage, photoUrl).
- **Actions:**
  - Photo → `POST /uploads` `{purpose: "profile-photo"}` → included in save.
  - Save → `PUT /me/profile` `{fullName, email, photoUploadId?}` → toast "Profile saved" → back to C-28.
- **Validation:** name required, max length per M03; email format when present; photo type/size per M03.
- **States:** Loading: Skeleton. Empty: n/a — profile always exists. Error: field errors / Standard error; inputs kept.
  Offline: Offline banner; cached profile read-only; Save disabled with reason.
- **Permissions & privacy:** Own profile only. Photo optional (FR-CUS-001); email never shown to providers.
- **API (draft):** `GET/PUT /me/profile`, `POST /uploads`.
- **Requirements:** FR-CUS-001, FR-AUTH-009 (L, read-only), NFR-PRV-001.

### C-13 Notification settings & language
- **Purpose:** Choose the app language and turn marketing messages on or off.
- **Roles / channel:** Customer; W/M.
- **Entry points:** C-28 Account hub → "Notifications & language"; C-12 language "Change"; web app bar Language switcher.
- **Layout & components:**
  1. Top app bar "Notifications & language".
  2. Section "Language": Radio "English" / "नेपाली"; helper "In Nepali, dates are shown in Bikram Sambat with the AD date
     alongside." (D-024).
  3. Section "Booking updates": read-only rows with lock icon — booking status, quotes, payments, review requests, disputes —
     text "Always on — needed for your bookings." (FR-NOT-005).
  4. Section "Offers and news": Switch "Send me offers and news" (immediate on/off).
  5. Device push row (mobile; web where supported): "Push notifications: On/Off on this device"; if OS permission is denied →
     warning Banner "You won't get alerts on this device." + "Open settings".
  6. SMS note: "Important booking updates may also come by SMS." — which events Depends on OD-15.
- **Data shown:** `GET /me/notification-settings` (marketingOptIn, pushRegistered); `GET /me/profile` (preferredLanguage).
- **Actions:** Language → `PUT /me/profile` `{preferredLanguage}` → UI switches; future notifications use it (FR-NOT-004).
  Switch → `PUT /me/notification-settings` `{marketingOptIn}`; on failure the switch reverts with an inline error.
- **Validation:** n/a.
- **States:** Loading: Skeleton. Empty: n/a. Error: Standard error; failed toggle reverts with inline error. Offline:
  Offline banner; language changes locally (saved to the profile when back online); marketing switch disabled with reason.
- **Permissions & privacy:** Own settings only. Transactional notifications cannot be disabled (FR-NOT-005).
- **API (draft):** `GET/PUT /me/notification-settings`, `GET/PUT /me/profile`.
- **Requirements:** FR-NOT-002, FR-NOT-004, FR-NOT-005, FR-LOC-001, FR-LOC-003, D-024, OD-15.

### C-14 Delete account
- **Purpose:** Let a customer request account deletion, after clearing blockers and confirming with a fresh OTP.
- **Roles / channel:** Customer (any non-staff user); W/M.
- **Entry points:** C-28 Account hub → "Delete account".
- **Layout & components:**
  1. Top app bar "Delete account"; `h1` "Delete your account?"
  2. "What happens" list: you are signed out; your profile, addresses and settings are removed; records kept for legal and
     financial reasons (bookings, payments, receipts, disputes) stay in anonymised form for the required period — period
     Depends on OD-09 (placeholder "for the period required by law").
  3. Blockers Card (FR-AUTH-013) — shown when any exist: active bookings → C-15; open disputes/cases → C-24; unpaid amounts
     (payments due, cancellation visit fees) → C-19. Text "You can delete your account after these are finished, resolved or
     paid." While blockers exist, steps 4–5 are disabled with that reason.
  4. Checkbox "I understand this can't be undone."
  5. Danger Button "Send code to delete"; Secondary "Keep my account".
  6. OTP step (same screen): text "Enter the code sent to +977 98XX-XXX-XXX"; OTP input with expiry/resend timers (as A-02);
     Danger Button "Delete my account".
- **Data shown:** `GET /auth/me` → `deletionBlockers[] {kind, bookingId|caseId, amount?}` (field name per M03).
- **Actions:**
  - Send code → `POST /auth/send-otp` `{purpose: "account-deletion"}` → OTP step.
  - Delete → Dialog "Delete your account? You will be signed out and can't undo this." → `POST /me/delete-request`
    `{otpCode}` → account `Deactivated` → signed out → C-01 with Banner "Your account deletion request was received."
- **Validation:** checkbox required; OTP rules as A-02 (purpose-bound `account-deletion`, FR-AUTH-002). Server 409 with
  blockers → blockers Card refreshed; OTP errors inline.
- **States:** Loading: Skeleton while blockers load. Empty: no blockers → Card hidden. Error: Standard error. Offline:
  Offline banner; Send code and Delete disabled with reason.
- **Permissions & privacy:** Own account only. Anonymisation and retention per OD-09 (NFR-PRV-002).
- **API (draft):** `GET /auth/me`, `POST /auth/send-otp`, `POST /me/delete-request`.
- **Requirements:** FR-AUTH-010, FR-AUTH-013, FR-AUTH-002, FR-AUTH-007, NFR-PRV-002, OD-09.

### C-15 Booking detail + timeline (arrival OTP, chat entry, cancel)
- **Purpose:** Single place to follow a booking: status, next step, people, price, codes, payments and history.
- **Roles / channel:** Customer; W/M.
- **Entry points:** C-08 after submit; C-16 / C-17 after choosing a quote or inspection offer; C-25 / C-02 rows; C-27 and
  push deep links `/bookings/{id}`; C-30 review row.
- **Layout & components:**
  1. Top app bar "Booking {ref}" + overflow menu: "Report a problem" → C-23, "Help".
  2. Status header: Status chip (customer label) + booking type tag ("Fixed price" / "Quote job" / "Inspection visit") +
     one-line explanation + the single next-step action (table below).
  3. Next-step Card by status:

     | Status | Card content | Primary action |
     |---|---|---|
     | Requested (fixed price) | "Waiting for {name} to respond — by {time}" (remaining time in text) | — (Secondary "Cancel booking", free) |
     | Requested (quote job / inspection) | "Waiting for {name} to confirm the schedule — by {time}." Quote job: "Your chosen quote v{n} (Rs. {total}) counts as approved once {name} confirms." | — |
     | Cancelled by provider reject / window expired | "{name} couldn't take this booking" / "No response in time" | "Choose another provider" → C-06 with the same details (fixed price) / "Back to your request" → C-10 (quote job, if still open) |
     | Assigned | "{company} accepted. They're assigning a team member." | — |
     | Accepted | Contact block (row 4); "Your arrival code will be ready when {name} is on the way." | "Message" → C-26 |
     | QuotationApproved (before visit) | "Quote approved — {name} will come on {date, slot}." | "Message" |
     | WorkerEnRoute | OTP display "Arrival code" with expiry text, "Only share when the worker is with you", Tertiary "Get a new code" | Show code |
     | Arrived / Inspection | "Provider arrived" / "Inspecting — {name} will send a quote after inspecting." | "Message" |
     | QuotationPending | "Quote v{n} to review · Rs. {total}" | "Review quote" → C-17 |
     | InProgress | "Work in progress"; if an extra-work quote is pending: "Extra work needs your decision · Rs. {x}. {name} can't finish until you decide." (FR-QUO-015) | "Review quote" → C-17 (if pending) |
     | WorkSubmitted | "{name} says the work is done. Check it, then confirm or report a problem." + "If we don't hear from you, our support team will contact you." (D-015, FR-DSP-011) | "Check and confirm" → C-18 |
     | Completed | Payment status chip; review deadline; "You can report a problem until {completed + 7 days}." | "Pay now" / "Confirm cash amount" → C-19 when payment pending; else "Write a review" → C-21 (within 14 days, not yet reviewed); "View receipt" → C-20 |
     | Disputed | "Problem reported — case {ref}" | "View case" → C-24 |
     | Cancelled (no fee) | Who cancelled (role), reason | — |
     | Cancelled (visit fee) | "Visit fee Rs. {fee} — {Unpaid / Paid}". Unpaid: "Pay it online or in cash to {name}. You can't make new bookings until it's paid." (FR-CAN-007) | "Pay visit fee" → C-19 (while unpaid) |
     | Refunded | Refund amount and date; outcome link to the case | "View receipt" → C-20 |

     After a dispute resolved with rework, a Card "Follow-up booking {ref} (no charge)" links to the linked booking (FR-DSP-009).
  4. Contact block, only from Accepted until Completed/Cancelled (D-017): individual provider → phone + call button; company
     job → assigned member's first name + phone **and** company phone (FR-COM-015), member shown as "Not assigned yet" until
     assigned. "Message" → C-26 when chat is open. Hidden again after Completed or Cancelled.
  5. Provider section: compact Provider card → C-07.
  6. Job section: service, quantity, date/time (BS + AD in Nepali), full address (own), problem description, photos.
  7. Price section: Price summary — original price (or selected quote) + approved quotes (by version) = current total;
     pending quotes listed separately as "Awaiting your approval" (not added to the total); visit fee line per OD-04b;
     "Pay after the work is done".
  8. Payment method row (until completion, FR-PAY-001): "Cash" / "Online" + Tertiary "Change" → Bottom sheet →
     `PUT /bookings/{id}/payment-method` **(new)**. Online provider name Depends on OD-03b.
  9. Link "Quotes and approvals ({n})" → C-17 (history).
  10. Completion evidence (from WorkSubmitted): provider photos and notes.
  11. Timeline component: time (Kathmandu; BS + AD in Nepali), action label, actor role ("You", "Provider", "Support",
      "System"); current step highlighted.
  12. Footer: Secondary "Cancel booking" → C-22, shown only in Requested, Assigned, Accepted, WorkerEnRoute, Arrived,
      Inspection, QuotationPending, QuotationApproved. In InProgress/WorkSubmitted replaced by text "You can't cancel while
      work is in progress. Report a problem instead." + link → C-23 (D-026). Link "Report that the provider didn't arrive"
      appears from slot start + 30 min while Accepted/QuotationApproved/WorkerEnRoute → C-23 with that category (FR-CAN-004).
      Completed: link "Report a problem" until completion + 7 days (FR-DSP-009).
- **Data shown:** `GET /bookings/{id}` (status, type, service, quantity, slot, address, description, photos, provider summary,
  member first name, phones (only when allowed), paymentMethod, priceSummary, pendingQuotes, responseDeadline, cancellation
  {by, reason, fee, feeStatus}, chatOpenUntil, chatReadOnly, reviewDeadline, disputeDeadline, reviewed, caseId,
  followUpBookingId); `GET /bookings/{id}/timeline`; `GET /bookings/{id}/otp/arrival` (WorkerEnRoute only);
  `GET /bookings/{id}/payment` (Completed, or Cancelled with fee); `GET /bookings/{id}/quotes` (count/pending).
- **Actions:** as in the table; live updates while online with status changes announced ("Booking confirmed"); pull to refresh.
- **Validation:** payment-method change rejected by the server after completion or during a dispute → inline message.
- **States:** Loading: Skeleton (header + sections). Empty: timeline always has ≥ 1 entry; no photos → section hidden.
  Error: Standard error; 403/404 per pattern. Conflict: action on stale status → "This booking changed. We've refreshed it."
  Offline: Offline banner; cached booking incl. last arrival code with text "This code may have expired — reconnect to get a
  new one"; Cancel, payment-method change, Pay and Get a new code disabled with reason.
- **Permissions & privacy:** Own bookings only. Phones only Accepted → Completed/Cancelled (D-017, FR-COM-015). Arrival
  code shown only to the customer, purpose-bound and expiring (FR-AUTH-002). Photos via signed links (NFR-SEC-005).
- **API (draft):** `GET /bookings/{id}`, `GET /bookings/{id}/timeline`, `GET /bookings/{id}/otp/{purpose}`,
  `GET /bookings/{id}/payment`, `GET /bookings/{id}/quotes`, `PUT /bookings/{id}/payment-method` **(new)**.
- **Requirements:** FR-BKS-001, FR-BKS-002, FR-BKS-005, FR-BKF-003, FR-BKF-004, FR-BKF-006, FR-BKF-007, FR-BKF-009,
  FR-BKF-010, FR-BKF-011, FR-QUO-012, FR-QUO-013, FR-QUO-015, FR-CAN-001, FR-CAN-003, FR-CAN-004, FR-CAN-007, FR-COMM-001,
  FR-COMM-002, FR-COM-015, FR-PAY-001, FR-DSP-009, FR-DSP-011, FR-REV-001, FR-REV-006, FR-AUTH-002, NFR-PRV-003, D-012,
  D-015, D-017, D-026, OD-03b, OD-04b.

### C-16 Compare quotes
- **Purpose:** Compare received quotes side by side, see inspection offers, and choose one response.
- **Roles / channel:** Customer; W/M.
- **Entry points:** C-10 "Compare and choose" / "Review offers".
- **Layout & components:**
  1. Top app bar "Compare responses ({n})"; Select "Sort: Total (low to high) / Rating".
  2. **Quotes** — mobile: horizontally scrollable columns (one per quote, max 5) with sticky row labels; `lg`: table, one
     column per quote. Rows: Provider (avatar, name, type, verification labels, rating or "New", completed jobs → C-07);
     Total (bold); Labour / Materials / Travel / Other subtotals; Discount; Estimated duration; Valid until (expired → chip
     "Expired"); Version ("v2 · changed from v1" → C-17 history); Terms (expand); tax lines only if returned (Depends on
     OD-04b); "View full quote" → C-17. Per column Primary "Choose this quote" (disabled with reason when expired).
  3. **Want to inspect first** — Cards per inspection offer: Provider (as above), "Inspection fee Rs. {fee}", terms text,
     note "{name} will send a quote after inspecting. You approve it before work starts." Secondary "Choose inspection" per card.
  4. Note: "When you choose a quote, {name} confirms the schedule. Your choice counts as approving that quote."
     (FR-QUO-013)
- **Data shown:** `GET /job-requests/{id}/quotes` → quoteId, version, provider summary, lineItems[] (type, description,
  quantity, unitPrice, amount), discount, total, estimatedDuration, validUntil, terms, status; inspection offers from
  `GET /job-requests/{id}` → offerId, provider summary, fee, terms, status. Totals server-calculated.
- **Actions:**
  - Choose quote → Dialog "Choose {name}'s quote v{n} for Rs. {total}? This counts as your approval once {name} confirms the
    schedule. The other responses will be closed." → `POST /job-requests/{id}/quotes/{quoteId}/select` → booking created in
    `Requested` → C-15 with toast "Sent to {name} to confirm". On provider confirmation the booking becomes
    `QuotationApproved` (FR-QUO-013); other providers are notified by the server (FR-QUO-005).
  - Choose inspection → Dialog "Book an inspection visit with {name} for a fee of Rs. {fee}? {name} will quote after
    inspecting." → `POST /job-requests/{id}/inspection-offers/{offerId}/select` → booking created in `Requested`
    (inspection booking) → C-15 (FR-QUO-012).
- **Validation:** server 409 (quote expired / superseded / withdrawn, offer withdrawn, request expired or already booked) →
  message and refreshed list.
- **States:** Loading: Skeleton table. Empty: no responses → "No responses to compare yet." + back to C-10; 1 quote → single
  column; no inspection offers → that section hidden. Error: Standard error. Offline: Offline banner; cached responses
  read-only; Choose buttons disabled with reason.
- **Permissions & privacy:** Provider contact details not shown (no accepted booking yet). Own request only.
- **API (draft):** `GET /job-requests/{id}/quotes`, `GET /job-requests/{id}`, `POST /job-requests/{id}/quotes/{quoteId}/select`,
  `POST /job-requests/{id}/inspection-offers/{offerId}/select`.
- **Requirements:** FR-QUO-003, FR-QUO-004, FR-QUO-005, FR-QUO-007, FR-QUO-008, FR-QUO-010, FR-QUO-012, FR-QUO-013,
  FR-QUO-014, FR-SRC-006, OD-04b.

### C-17 Quote / inspection approval (version history)
- **Purpose:** View a quote or inspection offer, and approve or reject quote versions that need the customer's decision,
  with full version history.
- **Roles / channel:** Customer; W/M.
- **Entry points:** C-15 "Review quote" / "Quotes and approvals"; C-10 quote or inspection-offer row; C-16 "View full
  quote"; notifications "New quote", "Quote revised", "Extra work quote".
- **Layout & components:**
  - **Inspection-offer mode** (job request stage, FR-QUO-012):
    1. `h1` "{name} wants to inspect before quoting"; compact Provider card.
    2. Inspection fee (Money) and the terms text from the server; whether the fee is credited or refunded if the job goes
       ahead Depends on OD-04b (show server-provided terms only).
    3. Steps text: "1. {name} visits and inspects. 2. {name} sends a quote. 3. You approve it before any work starts."
    4. Primary "Choose inspection" (same action and Dialog as C-16); Tertiary "Compare all responses" → C-16.
  - **Quote mode:**
    1. `h1` "Quote v{n} from {name}"; quote status chip (Submitted / Selected / Not selected / Approved / Rejected /
       Expired / Superseded / Withdrawn); tag "Main quote", "Quote after inspection" or "Extra work".
    2. Quote view: line items table (type, description, qty, unit price, amount), discount, total (bold), estimated
       duration, valid until (default 7 days, max 30, FR-QUO-014), terms; "Changed from v{n-1}" highlights on revised lines.
    3. Extra work: "Current total Rs. {a} → new total Rs. {b} if approved".
    4. Version history: v1, v2… with status, total, date; approvals show "Approved by you · {date} · Rs. {x} · via
       {app/web}" — a selected quote shows "Selected by you · counts as approval once {name} confirmed" (FR-QUO-009,
       FR-QUO-013). Tap → read-only view.
    5. Sticky actions only when this version is `QuotationPending` on the booking (after-inspection quote, revision) or a
       pending extra-work quote: Primary "Approve"; Secondary "Reject". On the job request stage the quote is read-only with
       "Choose this quote" → C-16 action.
- **Data shown:** `GET /bookings/{id}/quotes` (versions with lineItems, totals, status, validUntil, approvals[], kind);
  request stage: `GET /job-requests/{id}/quotes`, `GET /job-requests/{id}` (inspection offers).
- **Actions:**
  - Approve → Dialog "Approve quote v{n} for Rs. {total}? The provider can start work." (extra work: "…The provider can do the
    extra work.") → `POST /bookings/{id}/quotes/{quoteId}/approve` → `QuotationApproved` (main) / extra approved → C-15 + toast.
  - Reject → reason picker (server list) + optional text → Dialog restating the consequence →
    `POST /bookings/{id}/quotes/{quoteId}/reject`. Consequence copy: extra-work quote → "{name} will finish only the original
    work." (S-1); quote after inspection → Depends on OD-06b (neutral copy "We'll tell you what happens next" + server
    outcome text; visit fee handling per OD-04b/OD-06b).
- **Validation:** Approve disabled with reason when expired ("This quote expired on {date}. Ask {name} for a new version." +
  "Message" link, FR-QUO-008) or not the latest version ("A newer version exists"). Server 409 → refresh with message.
- **States:** Loading: Skeleton of the Quote view. Empty: "No quotes on this booking." Error: Standard error. Conflict: new
  version or withdrawal while viewing → Banner "{name} sent a new version" / "{name} withdrew this quote" + refresh.
  Offline: Offline banner; cached versions read-only; Approve/Reject/Choose disabled with reason.
- **Permissions & privacy:** Only the booking's customer can approve (§3); versions immutable and approvals append-only
  (FR-QUO-007). Provider contact visible only per D-017.
- **API (draft):** `GET /bookings/{id}/quotes`, `POST /bookings/{id}/quotes/{quoteId}/approve`,
  `POST /bookings/{id}/quotes/{quoteId}/reject`, `GET /job-requests/{id}`, `GET /job-requests/{id}/quotes`,
  `POST /job-requests/{id}/inspection-offers/{offerId}/select`.
- **Requirements:** FR-QUO-003, FR-QUO-004, FR-QUO-006, FR-QUO-007, FR-QUO-008, FR-QUO-009, FR-QUO-010, FR-QUO-012,
  FR-QUO-013, FR-QUO-014, FR-QUO-015, FR-BKF-007, FR-BKS-001, OD-04b, OD-06b.

### C-18 Confirm completion / report problem (completion OTP)
- **Purpose:** Let the customer check submitted work and confirm completion — in the app or by reading a code to the
  provider — or report a problem; confirm the cash amount at the same time.
- **Roles / channel:** Customer; W/M.
- **Entry points:** C-15 "Check and confirm" (WorkSubmitted); notification "Work submitted" and reminders (D-015).
- **Layout & components:**
  1. Top app bar "Check the work".
  2. Completion evidence: photo gallery (signed links), provider notes, submitted time.
  3. Final amount: Price summary (original + approved quotes = total to pay); payment method.
  4. Cash bookings where the provider has recorded cash (FR-PAY-016): Card "{name} recorded Rs. {x} received in cash." with
     Radio "That's right" / "I paid a different amount" (→ Text input "Amount you paid"). Not yet recorded → text "You'll
     confirm the cash amount after {name} records it."
  5. Text: "Check the work before confirming. Once you confirm, the booking is completed."
  6. **Option 1** — Primary "Confirm work is complete".
  7. **Option 2** — "Or read this code to {name}" — OTP display "Completion code" with expiry and "Only share when you're
     happy with the work. Giving the code confirms completion." Tertiary "Get a new code" (FR-BKF-013).
  8. Danger Secondary "Report a problem" → C-23 (dispute mode).
- **Data shown:** `GET /bookings/{id}` (evidence, priceSummary, paymentMethod); `GET /bookings/{id}/payment`
  (cashRecordedAmount); `GET /bookings/{id}/otp/completion`.
- **Actions:**
  - Confirm → Dialog "Confirm the work is complete? Total Rs. {total}{; you paid Rs. {x} in cash}." →
    `POST /bookings/{id}/confirm-completion` `{cashAmountConfirmed?}` → `Completed` → C-19 (online / cash not yet recorded /
    mismatch) or C-20 (cash confirmed).
  - Code path: the provider enters the code on their device; this screen listens for the status change → on `Completed` →
    C-19 (cash amount confirmed there if not done here).
  - Report a problem → C-23 → `POST /bookings/{id}/report-problem` → `Disputed`; completion never forced (FR-DSP-002).
- **Validation:** cash amount numeric > 0 when "different amount" chosen. Server 409 when status is no longer WorkSubmitted
  (e.g. admin completed it, D-015) → refresh to C-15.
- **States:** Loading: Skeleton. Empty: no photos/notes → "{name} didn't add photos or notes." (still confirmable).
  Error: Standard error. Offline: Offline banner; cached evidence and last code (marked "may have expired"); Confirm, code
  refresh and Report disabled with reason.
- **Permissions & privacy:** Only the customer can confirm; a provider can complete only with the customer's valid code
  (FR-BKF-013). The code is purpose-bound, single-use and expiring (FR-AUTH-002).
- **API (draft):** `GET /bookings/{id}`, `GET /bookings/{id}/payment`, `GET /bookings/{id}/otp/{purpose}`,
  `POST /bookings/{id}/confirm-completion`, `POST /bookings/{id}/report-problem`.
- **Requirements:** FR-BKF-008, FR-BKF-009, FR-BKF-010, FR-BKF-013, FR-PAY-002, FR-PAY-016, FR-DSP-002, FR-AUTH-002,
  FR-PAY-005, D-010, D-015, NFR-SEC-005.

### C-19 Payment (choose method, pay online, confirm cash amount)
- **Purpose:** Settle what the customer owes on a booking — the final amount after completion, or a cancellation visit fee —
  online or in cash.
- **Roles / channel:** Customer (also Restricted and Suspended users for outstanding amounts, FR-AUTH-012); W/M.
- **Entry points:** C-18 after confirming; C-15 payment card or "Pay visit fee"; unpaid-fee Banner (C-02/C-05/C-08/C-09);
  A-06 outstanding amounts; C-14 blockers; notifications "Payment due", "Cash recorded", payment reminders.
- **Layout & components:**
  1. Top app bar "Payment" (or "Pay visit fee").
  2. Payment status chip (§4 payment mapping) and amount due (Money, large); what it is for ("Final payment" / "Visit fee
     for cancelled booking {ref}").
  3. Price summary: final payment → lines, approved quotes by version, visit fee per OD-04b, discount, total; visit fee →
     single line + cancellation reason/time.
  4. Method selector (while unpaid): Radio "Pay online" (provider name/logo Depends on OD-03b) / "Pay cash to {name}".
     Changing it calls `PUT /bookings/{id}/payment-method` **(new)** (allowed after completion only for unpaid amounts,
     FR-PAY-013).
  5. **Online:** Primary "Pay Rs. {amount} online".
  6. **Cash:** before the provider records it → "Pay Rs. {amount} in cash to {name}." + "Waiting for {name} to record the
     payment."; after → Card "{name} recorded Rs. {x} received. Is this right?" Primary "Yes, I paid Rs. {x}"; Secondary "No,
     I paid a different amount" → Text input "Amount you paid (required)" + Primary "Confirm amount".
  7. Verification panel (online return): spinner + "We're confirming your payment…"
  8. Banner when a dispute is open: "Payment actions are paused while your reported problem is reviewed." (FR-DSP-003)
- **Data shown:** `GET /bookings/{id}/payment` (purpose finalPayment|visitFee, method, status, amountDue, lines,
  cashRecordedAmount, paymentId, providerRef, attempts).
- **Actions:**
  - Pay online → `POST /payments/initiate` `{bookingId, purpose}` (idempotency key) → redirect (web) / in-app browser
    (mobile) → on return `POST /payments/{id}/verify` → Paid/Verified → C-20 with toast "Payment received". Success only after
    server verification (FR-PAY-003, US-06).
  - Failed online payment (FR-PAY-013): status stays Pending; Banner "Payment not confirmed. You can try again or pay in cash
    instead." + Primary "Try again" + Secondary "Pay in cash instead" (switches method → cash view). Reminders continue
    until paid. Text "If money left your account, contact support with reference {ref}."
  - Cash confirm → Dialog "Confirm you paid Rs. {x} in cash?" → `POST /bookings/{id}/cash/confirm` `{amount}`. A different
    amount → status "Cash mismatch" with "We'll review this. Nobody is penalised automatically." (FR-PAY-002, S-6).
  - After a visit fee is paid, the unpaid-fee block is lifted (FR-CAN-007) → toast "Visit fee paid. You can book again."
- **Validation:** cash amount numeric > 0 (both digit sets). Server: already paid (409) → Paid state; verification failed →
  Failed state above.
- **States:** Loading: Skeleton. Empty: nothing due (fully paid or refunded) → "Nothing to pay." + "View receipt". Error:
  initiate failure → Standard error with Retry; verification still pending → "Still checking. We'll notify you when it's
  confirmed." + "Check again". Offline: Offline banner; status read-only; Pay, method change and Confirm disabled with
  reason (never queued).
- **Permissions & privacy:** Own booking only. No card/wallet credentials are entered in this app; the payment provider
  handles them.
- **API (draft):** `GET /bookings/{id}/payment`, `POST /payments/initiate`, `POST /payments/{id}/verify`,
  `POST /bookings/{id}/cash/confirm`, `PUT /bookings/{id}/payment-method` **(new)**.
- **Requirements:** FR-PAY-001, FR-PAY-002, FR-PAY-003, FR-PAY-004, FR-PAY-005, FR-PAY-013, FR-PAY-016, FR-CAN-007,
  FR-AUTH-012, FR-DSP-003, NFR-REL-001, D-010, OD-03b, OD-04b.

### C-20 Receipt
- **Purpose:** Show, and let the customer download, the receipt for a paid booking.
- **Roles / channel:** Customer; W/M.
- **Entry points:** C-19 after payment; C-15 "View receipt"; C-25 past booking; notification "Receipt ready".
- **Layout & components:**
  1. Top app bar "Receipt" + Icon buttons "Download PDF", "Share" (mobile) / "Print" (web).
  2. Receipt Card: receipt number, booking reference, issue date (BS + AD in Nepali), customer name, provider details
     (display name or company trade name; company registration/PAN details Depends on OD-04b), service, area/ward, line items
     (base service or selected quote, each approved quote version, visit fee, discount), total, payment method, payment
     status, paid at, transaction reference (online), refunds if any (incl. manual refunds with reference, FR-PAY-014).
  3. For a cancellation visit fee: a receipt is shown only if the API issues one (FR-PAY-006 defines receipts for completed bookings only; to confirm in M03).
  4. Footer tax note ("receipt" vs "tax invoice" wording) Depends on OD-04b.
- **Data shown:** `GET /bookings/{id}/receipt` (JSON for display; `?format=pdf` for the file).
- **Actions:** Download / Share / Print → `GET /bookings/{id}/receipt?format=pdf`.
- **Validation:** n/a.
- **States:** Loading: Skeleton of the receipt. Empty: not issued yet → "Your receipt will be ready after the payment is
  recorded." + "Go to payment" → C-19. Error: Standard error; 404 per pattern. Offline: Offline banner; cached receipt;
  Download disabled unless the PDF was already saved.
- **Permissions & privacy:** Own receipts only; provider phone numbers not printed (hidden after completion, D-017).
- **API (draft):** `GET /bookings/{id}/receipt`.
- **Requirements:** FR-PAY-006, FR-PAY-014, FR-BKF-011, FR-CUS-004, FR-LOC-003, FR-LOC-004, D-017, D-024, OD-04b.

### C-21 Write review
- **Purpose:** Rate the provider after a completed booking.
- **Roles / channel:** Customer; W/M.
- **Entry points:** C-15 "Write a review"; notification "How did it go?"; C-20 link; C-30 "Write a review" prompt.
- **Layout & components:**
  1. Top app bar "Review {name}"; compact Provider card, service and date.
  2. Rating input (5 stars, required).
  3. Text input (multi-line) "Comment (optional)" with counter; link to review guidelines (FR-REV-005).
  4. Company booking note: "Your review counts for {company} and is linked to the team member who did the job." (FR-REV-006)
  5. Deadline text "You can review until {date}." (14 days, D-026).
  6. Note "You can't change a review after you submit it."; Primary "Submit review".
- **Data shown:** `GET /bookings/{id}` (provider summary, completedAt, reviewDeadline, reviewed, existing review).
- **Actions:** Submit → `POST /bookings/{id}/review` `{rating, comment}` → toast "Thanks for your review" → C-15.
- **Validation:** rating 1–5 required; comment max length per M03. Server: 409 already reviewed → read-only view; 422 window
  closed → "The review period ended on {date}."
- **States:** Loading: Skeleton. Empty: n/a. Error: Standard error, inputs kept. Already reviewed: read-only review + provider
  reply if any. Window closed: Empty state with the message above. Offline: Offline banner; inputs kept; Submit disabled.
- **Permissions & privacy:** Only the booking's customer, booking Completed, within 14 days, once (FR-REV-001/002).
  Reviewer shown publicly by first name only.
- **API (draft):** `GET /bookings/{id}`, `POST /bookings/{id}/review`.
- **Requirements:** FR-REV-001, FR-REV-002, FR-REV-005, FR-REV-006, D-026.

### C-22 Cancel booking (reason, fee shown)
- **Purpose:** Cancel a booking with a reason, showing any visit fee and how it is paid before confirming.
- **Roles / channel:** Customer; W/M.
- **Entry points:** C-15 "Cancel booking" (cancellable statuses only).
- **Layout & components:**
  1. Top app bar "Cancel booking"; booking summary (service, provider, date/time).
  2. Fee panel from the preview:
     - Free: success Card "Free cancellation — {name} hasn't started travelling."
     - Fee: warning Card "A visit fee of Rs. {fee} applies because {name} started travelling at {time}. You'll pay it online
       or in cash to {name}. You can't make new bookings until it's paid." (D-012, FR-CAN-007)
  3. Radio group "Reason (required)" (server list) + Text input "Anything else? (optional)".
  4. Danger Button "Cancel booking"; Secondary "Keep booking".
- **Data shown:** `GET /bookings/{id}/cancel-preview` → cancellable, fee, feeReasonText, reasons[], rowVersion.
- **Actions:** Cancel → Dialog "Cancel this booking? {Free of charge. / A visit fee of Rs. {fee} is due.}" →
  `POST /bookings/{id}/cancel` `{reasonCode, note, expectedFee}` → `Cancelled` → C-15 with toast "Booking cancelled"; with a
  fee, C-15 shows the "Pay visit fee" card → C-19. Chat becomes read-only and phones are hidden (FR-COMM-001 as amended).
- **Validation:** reason required. Server 409 fee changed since preview (provider started travel meanwhile) → refreshed fee
  panel + "The cancellation fee changed. Please check and confirm again."; 409 not cancellable (InProgress / WorkSubmitted /
  already cancelled) → "This booking can't be cancelled now." + "Report a problem" → C-23.
- **States:** Loading: Skeleton of fee panel and reasons. Empty: n/a. Error: Standard error. Offline: Offline banner; Cancel
  disabled with reason.
- **Permissions & privacy:** Own bookings only; actor, role, reason, time and rule recorded by the server (FR-CAN-002).
- **API (draft):** `GET /bookings/{id}/cancel-preview`, `POST /bookings/{id}/cancel`.
- **Requirements:** FR-CAN-001, FR-CAN-002, FR-CAN-003, FR-CAN-007, FR-COMM-001, FR-BKS-001, NFR-REL-002, D-012, D-026.

### C-23 Report a problem / complaint
- **Purpose:** Raise a dispute or complaint about a booking, or a general "Contact support" case, with category,
  description and evidence.
- **Roles / channel:** Customer (incl. Restricted and Suspended users for "Contact support", FR-DSP-010); W/M.
- **Entry points:** C-18 "Report a problem" (dispute at WorkSubmitted); C-15 overflow, "can't cancel" link, no-show link or
  "Report a problem" (Completed, within 7 days); A-06 "Contact support"; C-24 "New case"; C-28 "Contact support".
- **Layout & components:**
  1. Top app bar "Report a problem" (or "Contact support").
  2. Segmented control "About a booking" / "Something else" (FR-DSP-010). Hidden when opened from a booking.
  3. About a booking: prefilled booking summary, or Select "Which booking?" (recent bookings).
  4. Radio group "What went wrong? (required)" — server categories (e.g. work quality, price or charges, provider didn't
     arrive, behaviour or safety, payment, other). "Provider didn't arrive" only from slot start + 30 min (FR-CAN-004).
     "Something else": categories such as account, payment, other (server list).
  5. Text input (multi-line) "Describe the problem (required)" with counter.
  6. Photo uploader "Add photos (optional)", up to 5.
  7. Info: "Chat, quotes, photos and payment records are kept with your case and can't be deleted." (FR-DSP-004, booking
     cases only); "Support replies within 4 hours, 9:00–18:00 every day." (D-023).
  8. Dispute line (WorkSubmitted, or Completed within 7 days): "Payment to the provider is paused until this is resolved."
     (FR-DSP-003); WorkSubmitted adds "The booking won't be completed."
  9. Primary "Send report".
- **Data shown:** `GET /bookings?status=` (booking picker); categories from an M03 lookup; dispute deadline from
  `GET /bookings/{id}`.
- **Actions:** Send → Dialog restating the consequence →
  - WorkSubmitted, or Completed within the dispute window: `POST /bookings/{id}/report-problem` `{category, description,
    uploadIds}` → `Disputed` (FR-DSP-002, FR-DSP-009).
  - Other booking complaint (incl. no-show): `POST /cases` `{type: "complaint", bookingId, category, description, uploadIds}`.
  - Something else: `POST /cases` `{type: "contact-support", category, description, uploadIds}`.
  → C-24 case detail with toast "Report sent. Case {ref}".
- **Validation:** booking (when "About a booking"), category and description required; photos max 5, type/size; uploads
  finished. Completed booking past 7 days → dispute option replaced by "The time to report a problem with this booking
  ended on {date}. You can still contact support." (switches to complaint/contact case).
- **States:** Loading: Skeleton for picker/categories. Empty: no bookings to pick → "About a booking" disabled with "You have
  no bookings" and "Something else" preselected. Error: Standard error, inputs kept. Offline: Offline banner; inputs kept;
  Send and uploads disabled with reason.
- **Permissions & privacy:** Own bookings only. Evidence in private storage (NFR-SEC-005).
- **API (draft):** `POST /bookings/{id}/report-problem`, `POST /cases`, `POST /uploads`, `GET /bookings?status=`, `GET /bookings/{id}`.
- **Requirements:** FR-DSP-001, FR-DSP-002, FR-DSP-003, FR-DSP-004, FR-DSP-008, FR-DSP-009, FR-DSP-010, FR-CAN-004,
  FR-AUTH-012, FR-BKF-009, NFR-SEC-005, D-023.

### C-24 My cases (complaints/disputes)
- **Purpose:** Track complaints, disputes and support cases, reply to support and see outcomes.
- **Roles / channel:** Customer; W/M.
- **Entry points:** C-28 "My cases"; C-23 after submit; C-15 Disputed card; A-06; notification "Case update".
- **Layout & components:**
  - **List:** Tabs "Open" / "Closed"; Secondary "New case" → C-23. Rows: case ref, type ("Dispute", "Complaint",
    "Contact support"), booking ref + service (or "No booking"), category, Status chip (§4 dispute mapping; AwaitingInformation
    shown as "We need more information"), last update time.
  - **Detail:**
    1. Header: case ref, type, Status chip, booking link → C-15 (when linked).
    2. AwaitingInformation Banner "Support asked for more information." + Primary "Reply".
    3. Outcome Card (Resolved/Rejected): outcomes (may be combined — e.g. partial refund Rs. {x} + provider penalty shown only
       as "Action taken with the provider"; no action; full refund; rework → "Follow-up booking {ref} at no charge" → C-15)
       and reason (FR-DSP-007, FR-DSP-009); refund status → C-20.
    4. Your report: category, description, photos.
    5. Messages with support (Chat component; staff shown as "Support team"); composer with text + photo.
    6. Case timeline (opened, under review, information requested, resolved).
    7. Target text: "First reply within 4 hours (9:00–18:00). Disputes are usually resolved within 3 working days." (D-023)
- **Data shown:** `GET /cases?status=`; `GET /cases/{id}` (type, status, category, booking summary?, report, messages,
  timeline, outcomes[], followUpBookingId).
- **Actions:** Reply → `POST /cases/{id}/messages` `{text, uploadIds}` (photos via `POST /uploads`).
- **Validation:** text or photo required; length per M03; photos count toward the case limit of 5 (UX-36; exact counting per
  M03). Closed cases: composer hidden ("This case is closed.").
- **States:** Loading: Skeleton list/detail. Empty: "You have no cases." + "Contact support" → C-23. Error: Standard error;
  403/404 per pattern. Offline: Offline banner; cached list/detail; Reply disabled with reason; draft kept.
- **Permissions & privacy:** Own cases only. Internal support notes, recommendations, penalty details and the other party's
  private data are never shown (FR-ADM-006, FR-DSP-006).
- **API (draft):** `GET /cases`, `GET /cases/{id}`, `POST /cases/{id}/messages`, `POST /uploads`.
- **Requirements:** FR-DSP-004, FR-DSP-005, FR-DSP-006, FR-DSP-007, FR-DSP-008, FR-DSP-009, FR-DSP-010, FR-CUS-004,
  FR-ADM-006, D-023.

### C-25 My bookings list (upcoming / past / cancelled)
- **Purpose:** List all of the customer's bookings and quote requests, highlighting what needs attention.
- **Roles / channel:** Customer; W/M (login gate when logged out).
- **Entry points:** Bookings tab; C-02 "See all"; C-28 "My bookings & receipts".
- **Layout & components:**
  1. Top app bar "Bookings".
  2. Tabs: "Upcoming" (Requested → WorkSubmitted, plus Disputed), "Past" (Completed, Refunded), "Cancelled".
  3. Upcoming tab top section "Quote requests": open job requests with job-request Status chip (Open / Quotes received) → C-10.
  4. Booking rows: service icon + name, provider display name, date/time, Status chip (customer label), amount; badge
     "Action needed" when the customer must act (quote to review, check and confirm, payment pending, unpaid visit fee,
     review available).
  5. Infinite list (page size 20; "Load more" on web).
- **Data shown:** `GET /bookings?status=upcoming|past|cancelled&page=`; `GET /job-requests?status=open` **(new)**.
- **Actions:** row → C-15; request → C-10.
- **Validation:** n/a.
- **States:** Loading: Skeleton rows. Empty per tab: Upcoming "No upcoming bookings." + Primary "Book a service" → C-02;
  Past "No past bookings yet."; Cancelled "No cancelled bookings." Logged out: login gate. Error: Standard error. Offline:
  Offline banner; cached lists read-only with "Last updated {time}".
- **Permissions & privacy:** Own records only (NFR-SEC-003).
- **API (draft):** `GET /bookings?status=`, `GET /job-requests?status=` **(new)**.
- **Requirements:** FR-CUS-004, FR-BKS-005, FR-QUO-011, FR-CAN-007, NFR-SEC-003.

### C-26 Booking chat
- **Purpose:** Text and photo messaging between the customer and the assigned provider within one booking.
- **Roles / channel:** Customer; W/M (login required).
- **Entry points:** C-29 Messages list row; C-15 "Message"; push "New message" deep link.
- **Layout & components:**
  1. Top app bar: provider name + booking ref + Status chip; Icon button "Call" (only Accepted → Completed/Cancelled,
     D-017; company jobs offer member and company numbers, FR-COM-015); tapping the header → C-15.
  2. Info Banner: "Phone numbers are shared while this booking is active." (D-017) and "If you report a problem, our support
     team may read this chat." (D-018, FR-ADM-011).
  3. Chat component: day separators (BS + AD in Nepali), text and photo bubbles, sending/sent/failed with Retry.
  4. Message overflow: "Report message" → reason picker → confirm.
  5. Composer: Text input + photo attach (Photo uploader, 1 photo per message) + Send Icon button.
- **Data shown:** `GET /bookings/{id}/messages?before=` (paged); `chatOpenUntil`, `chatReadOnly` from `GET /bookings/{id}`.
- **Actions:** Send → `POST /bookings/{id}/messages` `{text?, uploadId?, clientMessageId}`; live incoming messages while
  online. Report → `POST /messages/{id}/report` `{reason}` → toast "Reported. We keep reported messages for review."
- **Validation:** text or one photo required; length and photo type/size per M03; a second photo in the same message is
  blocked ("One photo per message").
- **States:** Loading: Skeleton bubbles. Empty: "Say hello to {name}." Not yet open (Requested): "Chat opens when {name}
  accepts." Read-only after cancellation (immediately, FR-COMM-001 as amended): composer replaced by "This booking was
  cancelled. You can still read messages."; Call hidden. Closed (7 days after completion, D-026): "Chat closed on {date}.
  You can still read messages." Error: load → Standard error; send → bubble "Failed · Retry". Offline: Offline banner;
  cached messages; draft kept, Send disabled with reason.
- **Permissions & privacy:** Only the customer and the assigned provider/member (and their company admin) of this booking
  (§3); support and admins read only through a dispute or complaint case (D-018, FR-ADM-011, NFR-PRV-003). Photos via
  signed links (NFR-SEC-005).
- **API (draft):** `GET /bookings/{id}/messages`, `POST /bookings/{id}/messages`, `POST /messages/{id}/report`, `POST /uploads`,
  `GET /bookings/{id}`.
- **Requirements:** FR-COMM-001, FR-COMM-002, FR-COMM-003, FR-COM-015, FR-ADM-011, NFR-PRV-003, NFR-SEC-005, D-017, D-018, D-026.

### C-27 Notifications list
- **Purpose:** Show all in-app notifications and open the related screen.
- **Roles / channel:** Customer; W/M.
- **Entry points:** C-02 bell Icon button; web app bar bell.
- **Layout & components:**
  1. Top app bar "Notifications".
  2. List rows: type icon, title, short body, time (relative when recent, else date; BS + AD in Nepali), unread dot.
  3. Infinite list (page size 20).
- **Data shown:** `GET /notifications?page=` (id, type, title, body in the language chosen at send time, createdAt, read,
  deepLink {screen, id}).
- **Actions:** row → `POST /notifications/{id}/read` → deep link: booking → C-15; quote/inspection offer → C-17 or C-10;
  payment / visit fee / payment reminder → C-19; receipt → C-20; review request → C-21; case → C-24; message → C-26;
  account status → A-06.
- **Validation:** n/a.
- **States:** Loading: Skeleton rows. Empty: "No notifications yet." Error: Standard error. Target gone/forbidden → 404/403
  pattern on the target screen. Offline: Offline banner; cached list; mark-as-read sent when back online (not a money or
  status action).
- **Permissions & privacy:** Own notifications only; push copy lock-screen safe (first name + service only, §5.5).
- **API (draft):** `GET /notifications`, `POST /notifications/{id}/read`.
- **Requirements:** FR-NOT-001, FR-NOT-002, FR-NOT-003, FR-NOT-004, FR-PAY-013, FR-LOC-003.

### C-28 Account hub (Account tab)
- **Purpose:** Entry point to the customer's profile, settings, records, support and sign-out.
- **Roles / channel:** Customer; logged-out visitors (reduced menu); W/M.
- **Entry points:** Account tab (bottom navigation); web user menu.
- **Layout & components:**
  1. Top app bar "Account".
  2. Logged in: profile header (avatar, full name, masked phone) + Tertiary "Edit profile" → C-12. Status chip + A-06 link
     when Restricted.
  3. Menu list (List rows with icons):
     - "My bookings & receipts" → C-25
     - "My reviews" → C-30
     - "My cases" → C-24
     - "Addresses" → C-11
     - "Notifications & language" → C-13
     - "Contact support" → C-23 ("Something else")
     - "Switch to provider mode" (multi-role) / "Work with us" (customer only) → A-04 / P-01 (web) or provider app (mobile)
     - "Help & policies" (terms of service, privacy policy, cancellation policy)
     - "Log out"
     - "Delete account" → C-14 (danger text style, last)
  4. Logged out: Card "Sign in to see your bookings and account" + Primary "Sign in" → A-01; menu reduced to Language
     (Language switcher), Help & policies.
  5. App version in small text (mobile).
- **Data shown:** `GET /me/profile` (name, phone masked, photo); `GET /auth/me` (roles, status).
- **Actions:** rows navigate as listed. Log out → `POST /auth/logout` (current device) → C-01 (app) / C-02 logged out (web).
- **Validation:** n/a.
- **States:** Loading: Skeleton of the header (menu renders immediately). Empty: n/a — static menu. Error: header load
  failure → inline Retry; menu still usable. Offline: Offline banner; cached header; Log out clears the local session and
  sends the server logout when back online; rows needing the network open their own offline states.
- **Permissions & privacy:** Own data only. Suspended users don't reach this screen (A-06 only).
- **API (draft):** `GET /me/profile`, `GET /auth/me`, `POST /auth/logout`.
- **Requirements:** FR-CUS-001, FR-CUS-004, FR-AUTH-005, FR-AUTH-006, FR-AUTH-010, FR-DSP-010, FR-LOC-001, FR-SRC-007.

### C-29 Messages list (Messages tab)
- **Purpose:** List the customer's booking conversations so they can open a chat.
- **Roles / channel:** Customer; W/M (login gate when logged out).
- **Entry points:** Messages tab (bottom navigation, with unread count badge); web top nav "Messages".
- **Layout & components:**
  1. Top app bar "Messages".
  2. List rows, newest activity first: provider display name (company jobs: "{member first name} · {company}"), service,
     booking date, last message preview (photo → "Photo"), time (relative when recent), unread count dot; status tag
     "Read-only" for cancelled bookings and "Closed" after the 7-day window.
  3. Infinite list (page size 20).
- **Data shown:** `GET /messages/threads` **(new)** → bookingId, counterpart display name, service, bookingDate, lastMessage
  {preview, at}, unreadCount, state (open/readOnly/closed).
- **Actions:** row → C-26 for that booking. Pull to refresh; live updates while online.
- **Validation:** n/a.
- **States:** Loading: Skeleton rows. Empty: "No messages yet. Chat opens when a provider accepts your booking." + Secondary
  "Book a service" → C-02. Logged out: login gate. Error: Standard error. Offline: Offline banner; cached list read-only.
- **Permissions & privacy:** Own booking chats only (NFR-SEC-003); previews never include phone numbers beyond what the
  message itself contains.
- **API (draft):** `GET /messages/threads` **(new)**.
- **Requirements:** FR-COMM-001, FR-COMM-002, FR-NOT-001, NFR-SEC-003, D-026.

### C-30 My reviews
- **Purpose:** Show the reviews the customer has written and the bookings still waiting for a review.
- **Roles / channel:** Customer; W/M.
- **Entry points:** C-28 "My reviews".
- **Layout & components:**
  1. Top app bar "My reviews".
  2. "Waiting for your review" section: completed bookings within the 14-day window not yet reviewed — row with provider,
     service, "Review by {date}" + Secondary "Write a review" → C-21. Hidden when none.
  3. "Your reviews" list: provider name (→ C-07), service, booking date, stars, comment, review date; provider's public reply
     indented; tag "Not shown publicly" when moderators hid the review (FR-REV-005). Row → C-15 for that booking.
  4. Infinite list (page size 20).
- **Data shown:** `GET /me/reviews` **(new)** → reviewId, bookingId, provider summary, service, rating, comment, createdAt,
  reply?, hidden; pending reviews `GET /me/reviews?pending=true` **(new)** (or a field on the same response — M03).
- **Actions:** Write a review → C-21; rows navigate as above. Reviews are not editable (FR-REV-002).
- **Validation:** n/a.
- **States:** Loading: Skeleton rows. Empty: "You haven't written any reviews yet." (pending section still shown if any).
  Error: Standard error. Offline: Offline banner; cached list read-only; "Write a review" disabled with reason.
- **Permissions & privacy:** Own reviews only. Moderator reasons and internal notes are not shown.
- **API (draft):** `GET /me/reviews` **(new)**.
- **Requirements:** FR-CUS-004, FR-REV-001, FR-REV-002, FR-REV-004, FR-REV-005, D-026.

---

## Coverage

| Screen | Requirement IDs |
|---|---|
| A-01 | FR-AUTH-001, FR-AUTH-003, FR-SRC-007, FR-COM-004, FR-LOC-001, NFR-SEC-007, D-019 |
| A-02 | FR-AUTH-001…004, FR-AUTH-007, FR-AUTH-012, NFR-SEC-006 |
| A-03 | FR-CUS-001, FR-AUTH-011, FR-AUTH-015, FR-LOC-001, NFR-PRV-001, NFR-LEG-001, D-025 |
| A-04 | FR-AUTH-006, FR-COM-008, FR-COM-010, D-016, D-019 |
| A-05 | FR-AUTH-002, FR-AUTH-008, FR-AUTH-014, NFR-SEC-004, NFR-SEC-006, NFR-SEC-007, D-026 |
| A-06 | FR-AUTH-007, FR-AUTH-012, FR-TRS-002, FR-DSP-010, FR-CAN-007, D-023 |
| C-01 | FR-LOC-001, FR-SRC-007, FR-TRS-001, D-010, OD-01 |
| C-02 | FR-SRC-001, FR-SRC-007, FR-CAT-002, FR-LOC-002, FR-CUS-004, FR-CAN-007, FR-AUTH-012, FR-NOT-001, NFR-PERF-002 |
| C-03 | FR-SRC-001, FR-SRC-007, FR-CAT-002, FR-CAT-003, FR-CAT-007, FR-LOC-002, D-011 |
| C-04 | FR-CAT-002, FR-CAT-003, FR-CAT-005, FR-CAT-007, FR-BKF-007, FR-BKF-012, FR-CAN-003, FR-CAN-007, FR-SRC-007, D-010…012, OD-04b |
| C-05 | FR-BKF-001, FR-BKF-012, FR-CUS-002, FR-CUS-003, FR-GEO-002, FR-SRC-002, FR-SRC-007, FR-CAN-007, FR-AUTH-012, NFR-PERF-003, NFR-SEC-005, D-012, D-020, D-024, D-026 |
| C-06 | FR-SRC-002…007, FR-WRK-007, FR-WRK-009, FR-CAT-009, FR-TRS-001, FR-TRS-007, FR-BKF-012, D-011, D-022 |
| C-07 | FR-WRK-011, FR-TRS-001, FR-SRC-004, FR-SRC-006, FR-SRC-007, FR-REV-004…006, D-013, D-022 |
| C-08 | FR-BKF-002, FR-BKF-003, FR-BKF-007, FR-BKF-012, FR-PAY-001, FR-PAY-005, FR-PAY-013, FR-CAN-003, FR-CAN-007, FR-CAT-005, FR-QUO-010, FR-AUTH-012, FR-SRC-007, NFR-REL-001, NFR-REL-002, NFR-SEC-007, D-010, D-012, D-026, OD-03b, OD-04b |
| C-09 | FR-QUO-001, FR-QUO-002, FR-QUO-011, FR-QUO-012, FR-CUS-003, FR-CAN-007, FR-AUTH-012, NFR-SEC-005, D-024, D-026 |
| C-10 | FR-QUO-002, FR-QUO-003, FR-QUO-005, FR-QUO-008, FR-QUO-011, FR-QUO-012, FR-NOT-001, FR-SRC-006, D-017, OD-04b |
| C-11 | FR-CUS-002, FR-CUS-003, FR-GEO-001…003, NFR-PRV-001, D-020, D-021, D-026 |
| C-12 | FR-CUS-001, FR-AUTH-009 (L), NFR-PRV-001 |
| C-13 | FR-NOT-002, FR-NOT-004, FR-NOT-005, FR-LOC-001, FR-LOC-003, D-024, OD-15 |
| C-14 | FR-AUTH-010, FR-AUTH-013, FR-AUTH-002, FR-AUTH-007, NFR-PRV-002, OD-09 |
| C-15 | FR-BKS-001, FR-BKS-002, FR-BKS-005, FR-BKF-003, FR-BKF-004, FR-BKF-006, FR-BKF-007, FR-BKF-009…011, FR-QUO-012, FR-QUO-013, FR-QUO-015, FR-CAN-001, FR-CAN-003, FR-CAN-004, FR-CAN-007, FR-COMM-001, FR-COMM-002, FR-COM-015, FR-PAY-001, FR-DSP-009, FR-DSP-011, FR-REV-001, FR-REV-006, FR-AUTH-002, NFR-PRV-003, D-012, D-015, D-017, D-026 |
| C-16 | FR-QUO-003, FR-QUO-004, FR-QUO-005, FR-QUO-007, FR-QUO-008, FR-QUO-010, FR-QUO-012…014, FR-SRC-006, OD-04b |
| C-17 | FR-QUO-003, FR-QUO-004, FR-QUO-006…010, FR-QUO-012…015, FR-BKF-007, FR-BKS-001, OD-04b, OD-06b |
| C-18 | FR-BKF-008, FR-BKF-009, FR-BKF-010, FR-BKF-013, FR-PAY-002, FR-PAY-005, FR-PAY-016, FR-DSP-002, FR-AUTH-002, D-010, D-015 |
| C-19 | FR-PAY-001…005, FR-PAY-013, FR-PAY-016, FR-CAN-007, FR-AUTH-012, FR-DSP-003, NFR-REL-001, D-010, OD-03b, OD-04b |
| C-20 | FR-PAY-006, FR-PAY-014, FR-BKF-011, FR-CUS-004, FR-LOC-003, FR-LOC-004, D-017, D-024, OD-04b |
| C-21 | FR-REV-001, FR-REV-002, FR-REV-005, FR-REV-006, D-026 |
| C-22 | FR-CAN-001…003, FR-CAN-007, FR-COMM-001, FR-BKS-001, NFR-REL-002, D-012, D-026 |
| C-23 | FR-DSP-001…004, FR-DSP-008…010, FR-CAN-004, FR-AUTH-012, FR-BKF-009, NFR-SEC-005, D-023 |
| C-24 | FR-DSP-004…010, FR-CUS-004, FR-ADM-006, D-023 |
| C-25 | FR-CUS-004, FR-BKS-005, FR-QUO-011, FR-CAN-007, NFR-SEC-003 |
| C-26 | FR-COMM-001…003, FR-COM-015, FR-ADM-011, NFR-PRV-003, NFR-SEC-005, D-017, D-018, D-026 |
| C-27 | FR-NOT-001…004, FR-PAY-013, FR-LOC-003 |
| C-28 | FR-CUS-001, FR-CUS-004, FR-AUTH-005, FR-AUTH-006, FR-AUTH-010, FR-DSP-010, FR-LOC-001, FR-SRC-007 |
| C-29 | FR-COMM-001, FR-COMM-002, FR-NOT-001, NFR-SEC-003, D-026 |
| C-30 | FR-CUS-004, FR-REV-001, FR-REV-002, FR-REV-004, FR-REV-005, D-026 |
| All screens | NFR-USE-001, NFR-USE-002, NFR-ACC-001, NFR-ACC-002, NFR-SEC-002, NFR-SEC-003, FR-LOC-001…004, FR-ADM-012 (timers from server), D-024 |

## Resolved issues
Issues reported in v0.1 of this file and how they were resolved (UX_OPEN_ISSUES.md, D-029, SRS v1.1 §15).
1. Completion OTP flow unclear → UX-03 (FR-BKF-013; C-18).
2. Quote-job status order in §6.3 → UX-02 (FR-QUO-013, corrected §6.3; C-15, C-16, C-17).
3. Inspection at request stage vs booking → UX-01 (FR-QUO-012; inspection offers on C-10/C-16/C-17; endpoints
   `/job-requests/{id}/inspection-offers…`).
4. How the cancellation visit fee is paid → UX-08 (FR-CAN-007; C-15, C-19, C-22; block on C-02/C-05/C-08/C-09).
5. Changing payment method after a failed online payment → UX-09 (FR-PAY-013; C-19).
6. A-04 role switcher vs separate apps → UX_OPEN_ISSUES Part 2 (mobile = hand-off to the other app; A-04).
7. Screens missing from the inventory → UX_OPEN_ISSUES Part 2 (new C-28 Account hub, C-29 Messages list, C-30 My reviews).
8. Inviting specific providers → UX-07 (later scope; placeholder removed from C-09).
9. Quantity for per-unit/per-hour services → UX-06 (FR-BKF-012; C-05, C-06, C-08).
10. Slot availability before choosing a provider → no business-rule change; endpoint `GET /catalog/services/{id}/slots`
    (new) goes to M03 endpoint unification (UX_OPEN_ISSUES Part 2).
11. Missing job-request and quote status labels → UX_OPEN_ISSUES Part 2 (labels used here; DESIGN_SYSTEM §4 to be updated).
12. Dispute window after Completed → UX-22 (FR-DSP-009; C-15, C-23, C-24).
13. No booking-less support case → UX-25 (FR-DSP-010; C-23, C-24, A-06, C-28).
14. Chat after cancellation → UX-35 (FR-COMM-001 amended; C-26, C-29).
15. Account deletion preconditions and re-authentication → UX-26 (FR-AUTH-013; C-14).
16. Staff sign-in ID and password reset → UX-33 (FR-AUTH-014; A-05).
17. Storing terms acceptance and the 18+ declaration → UX-41 (FR-AUTH-015; A-03).
18. Inventory requirement columns incomplete → UX_OPEN_ISSUES Part 2.
19. Photo limits beyond bookings → UX-36 (C-09, C-23, C-24, C-26).
20. Anonymous browsing → UX-34 (FR-SRC-007; C-01…C-07, A-01, login gate).

Also applied: UX-12 cash amount confirmed at completion (FR-PAY-016; C-18, C-19), UX-18 company job phones (FR-COM-015;
C-15, C-26), UX-24 restricted vs suspended (FR-AUTH-012; A-06 and conventions).

## Still open
- **OD-01** brand name/logo — C-01 placeholder.
- **OD-03b** online payment provider — C-08, C-15, C-19 neutral "Pay online" label.
- **OD-04b** visit/inspection fee refund or credit, materials, VAT and tax invoices — C-04, C-08, C-10, C-15, C-16, C-17,
  C-19, C-20.
- **OD-06b** outcome when the customer rejects a quote after inspection — C-17 neutral copy.
- **OD-09** retention periods — C-14.
- **OD-15** SMS gateway and which events go by SMS — A-01, C-13.

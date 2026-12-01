# Screen Specifications — Admin & Support Portal

Version 0.2 · 2026-11-30 · **APPROVED by owner (D-038)** · updated for SRS v1.1 / D-029

Components, tokens, status labels and patterns: see `DESIGN_SYSTEM.md` (§3 components, §4 status presentation,
§5 patterns, §9 template). Screen IDs from `SCREEN_INVENTORY.md`; journeys from `USER_JOURNEYS.md`; requirements
from `01_Requirements/SRS.md` v1.1 (incl. §15 amendments and the amended §6.3 state machine); decisions from
`00_Project_Baseline/DECISIONS.md` (D-010…D-029); gap answers from `UX_OPEN_ISSUES.md` (UX-01…UX-42, accepted).

---

## 0. Common rules for every admin/support screen
These apply to all 21 screens below and are not repeated in full on each screen.

- **Channel:** Web only. Designed for `lg`+ (left **Admin sidebar** + content). At `md` the sidebar collapses into a
  menu button; tables keep key columns with horizontal scroll inside the table only; detail pages stack to one
  column; editing forms stay usable. English only (D-026, FR-LOC-001).
- **Login:** Staff sign in on `A-05` with work email + password + OTP to their phone (FR-AUTH-008, FR-AUTH-014;
  specified in the shared/auth specs). Password reset only by an admin with `staff.manage` (AD-16). Session expiry →
  silent refresh; if refresh fails → `A-05`, then return to the same screen (§5.2).
- **Shell:** **Admin sidebar** (§3, with the Part 2 additions) — groups and screens:
  Overview = AD-01 · Verification = AD-02, AD-03 · Catalog = AD-04, AD-05, AD-06 · Bookings = AD-08 ·
  Disputes = AD-09, AD-10, AD-11 · Payments = AD-17, Payouts AD-19 · Users = AD-07 ·
  Trust & Safety = AD-12 (fraud flags), AD-18 (review moderation) · Reports = AD-13 · Audit = AD-14 ·
  Settings = AD-15 · Staff = AD-16. Support agents see only **Cases** (SP-01, SP-02).
  Top bar: page title (`font.h1`), signed-in staff name + role, log out.
- **Permissions (D-026, FR-ADM-010, NFR-SEC-002/003/004):** each screen and action names the permission it needs.
  Sidebar items and action buttons are hidden when the permission is missing, but the API enforces every check. A
  direct URL without permission shows the 403 pattern: "You don't have access to this" + "Go to dashboard"
  (support: "Go to my cases"); never reveals whether the record exists.
- **Sensitive actions:** open a **Dialog** that restates the consequence (and amount if any), requires a reason
  (reason picker where a list exists + text; text 10–1,000 characters), and shows the notice "This action is logged
  with your name, the time and your IP address." (NFR-SEC-004). Primary button names the action ("Approve
  application"), Danger variant for destructive ones. Request carries an `Idempotency-Key` (NFR-REL-001) and the
  record's version (NFR-REL-002); a 409 shows "This record changed since you opened it" + "Reload".
- **Tables and search:** **List / Table** data table: sort, filters, pagination 20/50, sticky header, row click →
  detail. Non-personal filters (IDs, statuses, dates) use `GET` query parameters and are kept in the browser URL.
  Free-text search (names, phones, refs) is sent in a POST body to `POST /admin/{resource}/search` and never put in a
  URL (Part 2 fix, privacy rule).
- **API paths:** listed without the `/api/v1` prefix; admin endpoints are under `/api/v1/admin/...`, support
  endpoints under `/api/v1/support/...`.
- **Standard states:** Loading = **Skeleton loader** of the final layout; action loading = button spinner.
  Error = **Error state** with Retry + correlation ID. Offline = **Offline indicator** banner "You're offline.
  Showing the last loaded information."; all actions disabled with helper text "Needs a connection"; document
  view links are never cached. 404 = "We couldn't find this" + back.
- **Dates/money:** Kathmandu time, AD, `Tue, 2 Dec 2026 · 2:30 PM`; amounts `Rs. 1,500` with tabular numbers.
- **Privacy:** documents and photos only through short-lived view links in an in-page viewer, no download button
  (NFR-SEC-005); phone numbers masked (`98XX-XXX-123`) unless the screen states otherwise; "Reveal" of a full phone
  number is an audited action where offered. Booking chat is readable by staff only through a dispute or complaint
  case (FR-ADM-011, D-018).
- **Timers:** every timer shown on these screens (response windows, dispute window, 48 h follow-up, etc.) is read
  from settings (AD-15, FR-ADM-012); text below names the default values.

---

### AD-01 Dashboard
- **Purpose:** Give admins a reconciled overview of platform activity and the queues that need action.
- **Roles / channel:** Admin with `dashboard.view`; W.
- **Entry points:** Default page after `A-05` login for admins; sidebar Overview.
- **Layout & components:**
  1. Header: title "Dashboard"; date-range **Segmented control** (Today · Last 7 days · Last 30 days · Custom with
     date picker); "Last updated {time}" + **Icon button** Refresh.
  2. "Needs action" row of **Card**s (each a single link): Pending KYC · Open disputes & complaints · Unassigned
     cases · Completion follow-up cases (FR-DSP-011) · Company jobs without a member < 2 h before slot
     (FR-COM-012) · Payment exceptions · Payouts due (AD-19) · Open fraud flags. Each shows count + oldest item age.
  3. KPI **Card** grid: New users, Completed bookings, GMV, Cancellations (by party), Active bookings (total).
  4. "Active bookings by status" table: one row per status with §4 **Status chip** (provider label set) and count;
     row → AD-08 filtered by that status.
  5. Footnote: "Figures are calculated from booking, payment and user records. Click any figure to see the records."
- **Data shown:**
  - All figures from `GET /admin/dashboard?from=&to=`; each figure returns a `drillDownQuery` so the click opens the
    list (AD-02, AD-07, AD-08, AD-09, AD-12, AD-17, AD-19) with the same filters — the list total must equal the
    figure (metrics reconcile to source records).
  - GMV: sum of completed booking totals in range (Money); cancellations split by customer/provider/admin/system.
  - Pending KYC split: workers / companies / members.
- **Actions:**
  - Change date range → reload KPIs (Needs-action cards show current queues and are not date-filtered).
  - Click card/row → drill-down list with matching filters. Refresh → reload.
- **Validation:** Custom range: from ≤ to; max 366 days; future dates rejected (inline error).
- **States:**
  - Loading: skeleton cards and table.
  - Empty: all-zero is valid — "0" figures and "No pending work" on the Needs-action row.
  - Error: per-card error (other cards still render) with Retry + correlation ID; whole-page error if the call fails.
  - Offline: banner; last figures shown with their "Last updated" time; Refresh disabled.
  - 403: without `dashboard.view`, staff land on the first sidebar item they can access.
- **Permissions & privacy:** `dashboard.view`. Counts only, no personal data. A card is shown only if the admin holds
  the target screen's view permission; targets enforce their own permissions.
- **API (draft):** `GET /admin/dashboard?from=&to=`.
- **Requirements:** FR-ADM-001, FR-BKF-010, FR-DSP-008, FR-DSP-011, FR-COM-012, FR-PAY-012, FR-PAY-015, FR-TRS-004,
  NFR-SEC-002, NFR-USE-002, D-015, D-026.

### AD-02 KYC queue (workers, companies, members)
- **Purpose:** List verification applications so admins can pick the next one to review.
- **Roles / channel:** Admin with `kyc.review`; W.
- **Entry points:** Sidebar Verification; AD-01 "Pending KYC" card; AD-07 "View application".
- **Layout & components:**
  1. Header: title "Verification queue"; **Tabs**: Workers · Companies · Company members · All. Company admins'
     personal ID verification (FR-COM-016) appears under Company members, tagged "Company admin".
  2. Filter bar: status multi-select (default Submitted + UnderReview), submitted date range, "Re-review only"
     **Checkbox** (FR-WRK-010), "ID document changed" **Checkbox** (FR-WRK-012), search box (name, phone last 4,
     application ref, company reg. no.).
  3. Data table: Application ref · Applicant (name; trade name for companies; "Member of {company}") · Type tag ·
     **Status chip** (KYC set) · Submitted (date + age) · Re-review tag ("Bookable" / "Not bookable — ID document
     changed") · Reviewer (if UnderReview) · Documents count.
  4. Pagination 20/50. Default sort: oldest submitted first.
- **Data shown:** `GET /admin/kyc-applications?status=&type=&from=&to=&rereview=&idChanged=&page=&size=&sort=`;
  text search via `POST /admin/kyc-applications/search`.
- **Actions:** Row click → AD-03. Change tab/filters/sort → reload.
- **Validation:** Search min 2 characters; date range from ≤ to.
- **States:**
  - Loading: table skeleton (10 rows).
  - Empty (no filter): "No applications waiting. New applications appear here when providers submit them."
    Empty (filtered): "No applications match these filters" + "Clear filters".
  - Error: error state + Retry. Offline: last page read-only; filters disabled. 403: standard.
- **Permissions & privacy:** `kyc.review`. Names and masked phone only; no document thumbnails, DOB or ID numbers.
- **API (draft):** `GET /admin/kyc-applications` · `POST /admin/kyc-applications/search`.
- **Requirements:** FR-ADM-002, FR-WRK-006, FR-WRK-010, FR-WRK-012, FR-COM-003, FR-COM-005, FR-COM-016,
  NFR-SEC-004, D-013.

### AD-03 KYC application detail & decision
- **Purpose:** Review one application's details and documents and record approve / reject / request changes.
- **Roles / channel:** Admin with `kyc.review`; W.
- **Entry points:** AD-02 row; AD-07 "View application"; AD-14 audit entry link.
- **Layout & components:**
  1. Header: applicant name, type tag (Individual worker / Company / Company member / Company admin — personal ID),
     KYC **Status chip**, application ref, submitted date, re-review tag; "Previous decisions (n)" link.
     For re-reviews: **Banner** "Provider stays bookable during this re-review" or, when the ID document itself
     changed, "Provider is not bookable until this re-review is approved" (FR-WRK-012).
  2. Left column (2/3):
     - **Card** "Applicant details" — worker/member: full name, photo, DOB with computed age (warning chip "Under 18"
       if < 18, D-025), gender (optional), address, emergency contact (masked), phone (masked, "Phone verified").
       Company: legal name, trade name, registration no., PAN/VAT no., office address, contact, representative.
       Re-reviews highlight changed fields ("Changed from …").
     - **Card** "Documents" — slots per D-013: worker/member: Citizenship certificate *or* National ID (front, back),
       Live selfie. Company: Registration certificate, PAN/VAT certificate, Authority letter. Each slot: type,
       uploaded date, file type/size, "View" (in-page viewer via short-lived link; zoom, rotate; no download; "Link
       expires in {mm:ss}"; auto-closes on expiry with "Open again"). Compare mode: ID photo vs selfie.
     - **Card** "Services & experience" — services, years, skill evidence (view-only links), rates (each with the
       service's min/max), service areas, availability summary.
     - **Card** "Skill checks" — recorded trade checks (service, date, checked by, outcome). "Record skill check"
       (separate from approval; D-013).
     - Company members: link to the company's application and status.
  3. Right column (1/3), sticky: **Card** "Decision" with checklist aids (not stored as rules): name matches ID, photo
     matches selfie, age 18+, document legible. Buttons: "Start review" (when Submitted), then Primary "Approve",
     Secondary "Request changes", Danger "Reject". Below: **Timeline** of application status history.
- **Data shown:** `GET /admin/kyc-applications/{id}` (details, document metadata, decision history, skill checks,
  re-review diff); document content only via `GET /admin/documents/{id}/view-link`.
- **Actions:**
  - Start review → Submitted → UnderReview, reviewer = me; others see "Being reviewed by {name}".
  - View document → view link; each view audited; viewer shows "Your view of this document is logged."
  - Approve → Dialog "Approve {name} as {type}? They will appear in search and can accept jobs." (members: "can be
    assigned jobs by {company}") + optional note + audit notice → Approved; applicant notified; labels only for
    checks done ("ID verified" / "Business verified"; FR-TRS-001).
  - Request changes → Dialog: reason picker (Document unreadable, Document expired/invalid, Details don't match
    document, Selfie doesn't match, Missing document, Other) + required message ("The applicant will see this
    message") → ChangesRequested.
  - Reject → Dialog: reason picker (same list + Under 18, Suspected fraud, Other) + required message to the
    applicant; dialog states "They can re-apply from {date} (30 days)" (FR-WRK-012) → Rejected. Danger button.
  - Record skill check → Dialog: service, check type (Interview / Trade check), date, outcome (Passed / Not passed),
    note, audit notice. "Skill checked" shows only for Passed checks on that service; allowed on Approved providers.
- **Validation:** Approve disabled until UnderReview and every required document slot is present (helper names the
  missing slot). Reason + message required for reject/changes. Server blocks approval if age < 18. Decisions on an
  application not in UnderReview → 409.
- **States:**
  - Loading: skeleton of both columns. Empty: n/a — detail of one record; missing slot shows "Not uploaded".
  - Error: page error; document error inline in the viewer ("Couldn't open this document" + Retry).
  - Offline: details visible; View and decisions disabled. Expired link: "This link has expired" + "Open again".
  - Conflict (409): "This application was updated by {name}" + Reload. 403: standard (also for document links).
- **Permissions & privacy:** `kyc.review` for view, decisions and skill checks. Documents never downloadable, never in
  lists, no public URL; links issued after the server permission check and expire. Each view and decision audited.
  Company admins never see members' ID documents (FR-COM-018) — enforced by the API, noted here for consistency.
- **API (draft):** `GET /admin/kyc-applications/{id}` · `POST /admin/kyc-applications/{id}/start-review` ·
  `POST /admin/kyc-applications/{id}/approve|reject|request-changes` · `GET /admin/documents/{id}/view-link` ·
  `POST /admin/providers/{id}/skill-checks`.
- **Requirements:** FR-ADM-002, FR-WRK-002, FR-WRK-006…008, FR-WRK-010, FR-WRK-012, FR-COM-001…003, FR-COM-005,
  FR-COM-016, FR-COM-018, FR-TRS-001, FR-AUTH-011, FR-NOT-001, NFR-SEC-004, NFR-SEC-005, NFR-PRV-001, D-013, D-025.

### AD-04 Categories
- **Purpose:** Create, edit, reorder, activate and deactivate service categories.
- **Roles / channel:** Admin with `catalog.manage`; W.
- **Entry points:** Sidebar Catalog → Categories.
- **Layout & components:**
  1. Header: title "Categories"; Primary "Add category".
  2. Reorderable table (drag handle + keyboard "Move up/down"): order · icon · name EN · name NE (or "Missing" warning
     chip) · booking type (Fixed-price / Quotation / Both) · services (active/total) · status chip (Active / Inactive)
     · commission % (read-only, from AD-06) · actions Edit, Activate/Deactivate.
  3. Edit panel (side sheet on `lg`, full page on `md`): name EN (required), name NE (required to activate),
     description EN/NE (NE optional — falls back to English), icon **Photo uploader** (PNG/SVG/JPEG, ≤ 1 MB, square;
     default icon fallback), booking type **Radio**. Preview of the **Category tile** in English and Nepali.
- **Data shown:** `GET /admin/catalog/categories` (counts, order, status, translations).
- **Actions:**
  - Add / Edit → Save (new categories are created Inactive) → toast "Category saved"; audited.
  - Reorder → "Save order" appears; Save → `PUT /admin/catalog/categories/order`; Cancel restores.
  - Activate → Dialog + audit notice. Disabled while the Nepali name is missing (helper "Add a Nepali name to
    activate", FR-CAT-010).
  - Deactivate → Dialog "Deactivate {name}? No new bookings or quote requests can be made for its services.
    {n} existing bookings continue; cancel them in Bookings if needed. Customers with those bookings are notified."
    (link to AD-08 filtered by category) + reason + audit notice (FR-TRS-007, FR-CAT-007).
- **Validation:** Names 2–60 chars, unique per language; descriptions ≤ 300; icon type/size; one booking type. Missing
  Nepali description → warning "Customers using Nepali will see English" (allowed).
- **States:**
  - Loading: list skeleton. Empty: "No categories yet" + "Add category".
  - Error: error state; save errors mapped to fields; form keeps input. Offline: read-only.
  - Conflict (409): "Someone else changed this category" + Reload (unsaved text kept). 403: standard.
- **Permissions & privacy:** `catalog.manage`. Commission column visible only with `pricing.manage`. No personal data.
- **API (draft):** `GET /admin/catalog/categories` · `POST /admin/catalog/categories` ·
  `PUT /admin/catalog/categories/{id}` · `PUT /admin/catalog/categories/order` ·
  `POST /admin/catalog/categories/{id}/activate|deactivate`.
- **Requirements:** FR-CAT-001, FR-CAT-002, FR-CAT-007, FR-CAT-010, FR-TRS-007, FR-LOC-002, NFR-SEC-004, D-026.

### AD-05 Services
- **Purpose:** Manage the services inside each category, including booking type and price basis.
- **Roles / channel:** Admin with `catalog.manage`; W.
- **Entry points:** Sidebar Catalog → Services; AD-04 services count link (pre-filtered by category).
- **Layout & components:**
  1. Header: title "Services"; category **Select**; status filter; name filter; Primary "Add service".
  2. Data table: order · name EN/NE · category · booking type · price basis · price range (from AD-06) · visit fee
     (from AD-06) · status chip · "Activation blocked" chip with reason when applicable · actions.
  3. Edit form (full page): Basics (category, name EN required, name NE required to activate, description EN/NE,
     "What's included" EN/NE, icon/image) · Booking type (Fixed-price / Quotation / Both; only types the category
     allows) · Price basis (fixed-price only): **Radio** Fixed amount · Per unit (unit name EN/NE required; customer
     enters quantity, FR-BKF-012) · Per hour (minimum hours required; customer enters hours) · Starting-from + on-site
     quote · Link "Set price range and visit fee" → AD-06 (needs `pricing.manage`) · Preview **Service card** EN/NE.
- **Data shown:** `GET /admin/catalog/services?categoryId=&status=`; `GET /admin/catalog/services/{id}`.
- **Actions:**
  - Save (new services are created Inactive) → audited; toast.
  - Reorder within category → "Save order".
  - Activate → Dialog + audit notice. Blocked (button disabled, helper names the cause) when the Nepali name is
    missing or a fixed-price service has no min/max range (FR-CAT-010).
  - Deactivate → Dialog "Deactivate {name}? It stays on past bookings but cannot be booked. {n} existing bookings
    continue; cancel them in Bookings if needed. Customers with those bookings are notified." + reason + audit notice.
- **Validation:** Names 2–80 chars unique within category; unit name for Per unit; minimum hours > 0 (1 decimal) for
  Per hour; booking type allowed by category; server re-checks activation rules.
- **States:** Loading skeleton; empty "No services in this category" + "Add service"; error/field errors; offline
  read-only; 409 reload prompt; 403.
- **Permissions & privacy:** `catalog.manage`; price columns read-only here (editing needs `pricing.manage`).
- **API (draft):** `GET /admin/catalog/services` · `GET /admin/catalog/services/{id}` · `POST /admin/catalog/services` ·
  `PUT /admin/catalog/services/{id}` · `PUT /admin/catalog/services/order` ·
  `POST /admin/catalog/services/{id}/activate|deactivate`.
- **Requirements:** FR-CAT-001, FR-CAT-002, FR-CAT-003, FR-CAT-007, FR-CAT-010, FR-BKF-012, FR-TRS-007, FR-LOC-002,
  NFR-SEC-004.

### AD-06 Pricing & commission rules
- **Purpose:** Set min/max price and visit/inspection fee per service and commission % per category.
- **Roles / channel:** Admin with `pricing.manage`; W.
- **Entry points:** Sidebar Catalog → Pricing & commission; AD-05 "Set price range and visit fee".
- **Layout & components:**
  1. **Tabs**: Service price ranges · Visit/inspection fees · Commission by category.
  2. Banner (all tabs): "Changes apply to new bookings only. Existing bookings keep the rules in force when they were
     made." (D-011, D-014, FR-CAT-006, FR-PAY-008)
  3. Service price ranges: table service · category · price basis · min · max · providers with rates · inactive rates
     (count) · last changed (by, when) · Edit. Edit **Dialog**: min, max; before saving the dialog shows the impact
     from a server preview: "{n} providers have rates outside the new range. Those rates will become inactive, the
     providers will be told to update them, and they can't be booked for this service until they do. Existing
     bookings keep their price." with link to the affected list (FR-CAT-009).
  4. Visit/inspection fees: table service · fee amount · disclosure text EN/NE · Edit. Banner "Fee amounts, whether
     the fee is refunded or credited when the job goes ahead, and materials handling: Depends on OD-04b." Fee fields
     editable but labelled "Placeholder until OD-04b is decided"; no refund/credit options offered. Inspection fees
     are those shown on inspection offers (FR-QUO-012).
  5. Commission: table category · current % · effective from · changed by · "History" · Edit. Edit Dialog: new % +
     reason + audit notice; history drawer lists all versions (append-only).
- **Data shown:** `GET /admin/pricing-rules` · `POST /admin/pricing-rules/{serviceId}/preview` (affected providers) ·
  `GET /admin/commission-rules` · `GET /admin/commission-rules/{categoryId}/history`.
- **Actions:**
  - Save range → Dialog with old → new values, affected-provider count, reason, audit notice → new rule version;
    out-of-range provider rates deactivated and providers notified by the server.
  - Save fee → Dialog old → new + reason + audit notice.
  - Save commission → Dialog "Change {category} commission from 12% to 10% for new bookings?" + reason + audit notice.
- **Validation:** Amounts ≥ 0, 2 decimals; min ≤ max; max > 0; commission 0–100, 2 decimals; reason required. If the
  affected count changed between preview and save, server returns 409 → dialog refreshes the count.
- **States:** Loading skeleton per tab. Empty: "No fixed-price services yet" (link AD-05); commission tab lists every
  category ("Add categories first" if none). Error, field errors, 409, offline (read-only), 403.
- **Permissions & privacy:** `pricing.manage` for view and edit. No personal data on the tab; affected-provider list
  shows display names only. All changes audited with before/after values.
- **API (draft):** `GET /admin/pricing-rules` · `POST /admin/pricing-rules/{serviceId}/preview` ·
  `PUT /admin/pricing-rules/{serviceId}` · `GET /admin/commission-rules` · `PUT /admin/commission-rules/{categoryId}`
  (new version) · `GET /admin/commission-rules/{categoryId}/history`.
- **Requirements:** FR-CAT-004, FR-CAT-005, FR-CAT-006, FR-CAT-009, FR-CAT-010, FR-PAY-008, FR-QUO-012, NFR-SEC-004,
  D-011, D-014, OD-04b.

### AD-07 Users / providers / companies search & detail
- **Purpose:** Find any account and see its status, roles and history; restrict, suspend or reactivate it.
- **Roles / channel:** Admin with `users.view` (actions: `users.restrict`); W.
- **Entry points:** Sidebar Users; links from AD-03, AD-08, AD-10, AD-12, AD-18, AD-14, AD-19.
- **Layout & components:**
  1. Search page: search box (name, phone, company name/reg. no., user ID) sent as POST body; filters: role
     (Customer, Worker, Company admin, Company member), account status (Active, PendingVerification, Restricted,
     Suspended, Deactivated), KYC status, has open fraud flag. Data table: name · roles · phone (masked) · account
     status chip · KYC chip · joined · last active.
  2. Detail header: name, roles, account status chip, user ID, joined; **Banner** if Restricted/Suspended with
     reason, by, since and what it blocks. Buttons: "Restrict", "Suspend", "Reactivate", "Add fraud flag" (AD-12 form).
  3. Detail **Tabs**:
     - Overview: profile (name, language, masked phone with audited "Reveal"), verification labels, rating, completed
       jobs, member since; company: legal/trade name, company phone, members with status/KYC, company admin.
     - Bookings: as customer / as provider → AD-08. Active bookings marked.
     - Verification: application status → AD-03; skill checks.
     - Cases: complaints, disputes, "Contact support" cases with outcome → AD-10.
     - Payments: customer payments and unpaid cancellation fees; provider earnings, commission owed, recovery
       balance → AD-17 / AD-19 (needs `payments.view`).
     - Flags & restrictions: fraud flags and restriction history (who, when, reason, lifted).
- **Data shown:** `POST /admin/users/search` (body: `q`, filters, page); `GET /admin/users/{id}`;
  `GET /admin/companies/{id}`; tab data loaded lazily.
- **Actions:**
  - Restrict → Dialog explaining (FR-AUTH-012): "Restricted users can log in, view, chat and pay on active bookings
    and raise complaints. They cannot create bookings, accept jobs or quote." Reason picker (Fraud concern, Policy
    breach, Resolved dispute outcome, Cash mismatch pattern, Other) + text, "Tell the user this reason" **Checkbox**
    (default on; FR-TRS-002 "where safe") + audit notice → Restricted.
  - Suspend → Danger Dialog: "Suspended users can only log in to see the notice, pay outstanding amounts and contact
    support." Reason picker (Safety concern, Fraud, Policy breach, Resolved dispute outcome, Other). Lists active
    bookings ({n}): "They continue unless you cancel them. Customers are notified." (FR-TRS-007). With **Safety
    concern** the dialog requires cancelling all listed bookings in the same action (no visit fee, reason "Provider
    suspended for safety"; also needs `bookings.cancel`) → Suspended (+ bookings Cancelled, parties notified).
  - Reactivate → Dialog + reason + audit notice → Active.
  - Reveal phone → audited; full number for this view only.
- **Validation:** Reason required; server rejects actions not allowed from the current status (409). Admins can't
  restrict their own account. Safety suspension without `bookings.cancel` → button disabled with helper.
- **States:** Loading skeleton. Empty search: "Search by name, phone or company"; no results: "No users match" +
  Clear. Empty tabs: "No bookings yet", "No cases", "No flags". Error; offline (read-only); 409; 403 (tabs hidden
  without their permission).
- **Permissions & privacy:** `users.view` (search, detail, reveal phone — audited); `users.restrict`;
  `bookings.cancel` (safety suspension cancellations); `fraud.manage` (add flag); `payments.view` (Payments tab);
  `kyc.review` (open AD-03). No documents here. Penalties use resolved outcomes only; no complaint-count score
  (FR-TRS-003).
- **API (draft):** `POST /admin/users/search` · `GET /admin/users/{id}` · `GET /admin/companies/{id}` ·
  `POST /admin/users/{id}/restrict|suspend|reactivate` · `POST /admin/users/{id}/reveal-phone`.
- **Requirements:** FR-ADM-003, FR-AUTH-007, FR-AUTH-012, FR-TRS-002, FR-TRS-003, FR-TRS-007, FR-COM-008,
  FR-COM-009, FR-WRK-007, FR-CAN-006, FR-CAN-007, NFR-SEC-003, NFR-SEC-004, NFR-PRV-001.

### AD-08 Bookings search & detail
- **Purpose:** Find any booking and inspect its timeline, quotes and payments; cancel or manually complete it.
- **Roles / channel:** Admin with `bookings.view` (actions: `bookings.cancel`, `bookings.complete-manual`); W.
- **Entry points:** Sidebar Bookings; AD-01 drill-downs; links from AD-04/05 deactivation, AD-07, AD-10, AD-11, AD-12,
  AD-15 area disable, AD-17, AD-18, AD-19.
- **Layout & components:**
  1. List: filters — status (§4 chips, multi), type (Fixed-price / Quotation / Inspection booking / Rework follow-up),
     category/service, area, date range (created / scheduled), provider type, payment method, quick filters
     "Waiting for confirmation > 48 h" (D-015), "Company job — no member assigned, slot within 2 h" (FR-COM-012),
     "Has open case", "Unpaid cancellation fee". Search box (booking ref, customer/provider name, phone) via POST.
     Data table: ref · service · customer · provider (member) · scheduled · status chip · total · payment chip.
  2. Detail header: ref, service, type, status chip, created, scheduled; "Dispute window ends {date}" after
     Completed (7 days, FR-DSP-009); buttons "Cancel booking", "Complete manually" (only when allowed).
  3. Detail regions:
     - **Card** Parties: customer (name, masked phone, area/ward; full address only after Accepted), provider (name,
       type, company phone for company jobs), assigned member with assignment and reassignment history (who, when;
       FR-COM-017) → AD-07 links. Warning chip "No member assigned — slot in {time}" when FR-COM-012 applies.
     - **Timeline**: full status history (from → to, action, actor + role, time, reason/notes) (FR-BKS-002).
     - Quotes: **Quote view** per version with approval record (by, time, version, total, channel; for quotation jobs
       "Approved by selection, confirmed {time}", FR-QUO-013); inspection offer if any (FR-QUO-012).
     - **Price summary**: price basis, quantity (FR-BKF-012), visit fee, extra-work quotes, discount, total;
       commission rule applied (category %, version).
     - Payments: method, records with **Status chip** (payment set), cash recorded vs confirmed, cancellation fee
       payable item and its status (FR-CAN-007), refunds (online or manual), ledger link → AD-17.
     - Photos: issue and completion photos via short-lived view links.
     - Cancellation record: actor, role, reason, customer-caused flag (admin cancels), policy rule, fee.
     - Related: cases → AD-10 (incl. Completion follow-up); linked rework follow-up / original booking; reviews →
       AD-18; fraud flags → AD-12. Chat is not shown here (FR-ADM-011): "Chat is available inside a dispute or
       complaint case."
- **Data shown:** `GET /admin/bookings?status=&type=&serviceId=&areaId=&from=&to=&awaitingConfirmationHours=&unassignedWithinHours=&page=`;
  `POST /admin/bookings/search`; `GET /admin/bookings/{id}`; photos via `GET /admin/documents/{id}/view-link`.
- **Actions:**
  - Cancel booking (Requested, Accepted, WorkerEnRoute, Arrived, Inspection, QuotationPending, QuotationApproved;
    §6.3) → Dialog: reason picker + text; when travel has started, **Checkbox** "Reason is customer-caused" — checked:
    "Visit fee Rs. {fee} becomes payable by the customer"; unchecked: "No visit fee" (FR-CAN-008); "Both parties will
    be notified"; audit notice → Cancelled. Hidden in InProgress/WorkSubmitted with helper "Use a dispute for jobs in
    progress".
  - Complete manually (WorkSubmitted ≥ 48 h, D-015) → Dialog "Mark booking {ref} as completed without customer
    confirmation?" Requires the linked Completion follow-up case (shown with its support notes; FR-DSP-011) + reason +
    audit notice → Completed; payment/receipt flow follows FR-BKF-011.
  - Reassignment of company members is done by the company admin (FR-COM-017); admins see it, no admin action.
- **Validation:** Reasons required; server re-checks state, 48 h rule and open cases (409). Blocked while Disputed.
- **States:** Loading skeleton. Empty: "No bookings match these filters" + Clear; none at all: "No bookings yet".
  Error; offline (read-only); 409 "Booking status changed to {status}" + Reload; 403.
- **Permissions & privacy:** `bookings.view`; `bookings.cancel`; `bookings.complete-manual`; payments section needs
  `payments.view` (else hidden). Phones masked; photos only via short-lived links; no chat (FR-ADM-011).
- **API (draft):** `GET /admin/bookings` · `POST /admin/bookings/search` · `GET /admin/bookings/{id}` ·
  `POST /admin/bookings/{id}/cancel` · `POST /admin/bookings/{id}/complete` · `GET /admin/documents/{id}/view-link`.
- **Requirements:** FR-ADM-004, FR-ADM-011, FR-BKS-001, FR-BKS-002, FR-BKS-004, FR-BKS-005, FR-CAN-002, FR-CAN-006,
  FR-CAN-007, FR-CAN-008, FR-BKF-010, FR-BKF-011, FR-BKF-012, FR-QUO-009, FR-QUO-012, FR-QUO-013, FR-COM-012,
  FR-COM-017, FR-DSP-009, FR-DSP-011, FR-PAY-008, NFR-REL-001, NFR-REL-002, NFR-SEC-004, NFR-SEC-005, D-012, D-015.

### AD-09 Disputes & cases list
- **Purpose:** Queue of all support cases (complaints, disputes, contact-support, completion follow-ups) with status,
  age and SLA so admins can assign and resolve them.
- **Roles / channel:** Admin with `disputes.view` (assign: `cases.assign`); W.
- **Entry points:** Sidebar Disputes; AD-01 cards; AD-07/AD-08 related links.
- **Layout & components:**
  1. **Tabs**: Unassigned · Open (Open + UnderReview + AwaitingInformation) · Escalated by support · Resolved ·
     Rejected · All.
  2. Filters: case type (Complaint / Dispute / Contact support / Completion follow-up), complaint category, raised by
     (Customer / Provider / System), assigned agent, "SLA at risk", date range; search box (case ref, booking ref,
     name) via POST.
  3. Data table: case ref · type · booking ref ("—" for Contact support) · raised by · parties · **Status chip**
     (dispute set) · assigned agent · support recommendation · first response due/met · resolution due (3 working
     days, D-023) with "Overdue" chip · "Payout/refund paused" indicator (disputes on bookings).
  4. Bulk action: "Assign to agent".
- **Data shown:** `GET /admin/disputes?status=&type=&assignee=&raisedBy=&slaAtRisk=&from=&to=&page=`;
  `POST /admin/disputes/search`. SLA computed by the server from support hours 9:00–18:00 daily.
- **Actions:** Row → AD-10. Assign (single/bulk) → Dialog: agent **Select**, note, audit notice → assigned; agent
  notified.
- **Validation:** Agent must be an active support agent (server).
- **States:** Loading skeleton; empty Unassigned "All cases are assigned."; empty Open "No open cases."; filtered
  empty + Clear; error; offline (read-only); 403.
- **Permissions & privacy:** `disputes.view`; `cases.assign` for assignment (FR-ADM-010). Names and refs only; no
  per-user complaint counts (FR-TRS-003).
- **API (draft):** `GET /admin/disputes` · `POST /admin/disputes/search` · `POST /admin/disputes/{id}/assign` ·
  `POST /admin/disputes/assign` (bulk).
- **Requirements:** FR-DSP-001, FR-DSP-005, FR-DSP-006, FR-DSP-008, FR-DSP-010, FR-DSP-011, FR-ADM-010, FR-TRS-003,
  D-023.

### AD-10 Dispute / case detail & evidence
- **Purpose:** Show all evidence for one case and let admins manage its progress.
- **Roles / channel:** Admin with `disputes.view`; W.
- **Entry points:** AD-09 row; AD-08 related link; support escalation notification.
- **Layout & components:**
  1. Header: case ref, type, status chip, booking ref link (AD-08; "No booking" for Contact support), raised by +
     time, assigned agent, SLA chips; for disputes on bookings a **Banner** "Payout, settlement and refund for this
     booking are paused while this case is open." (FR-DSP-003).
  2. Left (2/3) **Tabs**:
     - Summary: category, description, evidence photos (view links, up to 5), what each party said.
     - Booking evidence (booking cases only): **Timeline**, quotes and approvals (**Quote view**), payment records,
       cancellation record.
     - Chat (dispute and complaint cases on a booking): read-only **Chat** without composer; reported messages
       highlighted; opening is audited; "Your access to this chat is logged." Not shown for Contact support or
       Completion follow-up cases (FR-ADM-011).
     - Photos: issue, completion, case photos (view links, no download).
     - Notes & activity: internal notes, information requests and replies, support recommendation, status changes;
       Text input "Add internal note".
  3. Right (1/3) sticky **Card** "Case actions": "Request information", "Start review", Primary "Resolve…" (→ AD-11;
     disputes/complaints on a booking), "Close case" (Contact support / Completion follow-up: outcome note shown to
     the user), Secondary "Reject case", "Assign agent". Completion follow-up shows link "Complete manually" →
     AD-08. Below: support recommendation (outcomes, amounts, reason, by, time).
- **Data shown:** `GET /admin/disputes/{id}`; `GET /admin/disputes/{id}/evidence`; `GET /admin/disputes/{id}/chat`;
  photo view links.
- **Actions:**
  - Add internal note → staff only.
  - Request information → Dialog: party (Customer / Provider / Both), message (shown to them), due date →
    AwaitingInformation; party notified.
  - Start review → UnderReview.
  - Reject case → Dialog: reason (shown to both parties, FR-DSP-007) + audit notice → Rejected; pause lifted.
  - Close case (non-dispute types) → Dialog: outcome note shown to the user + audit notice → Resolved.
  - Resolve → AD-11.
- **Validation:** Messages 10–1,000 chars; server enforces FR-DSP-005 transitions (409). A dispute raised after
  Completed must be within the dispute window (7 days, FR-DSP-009) — enforced at creation; the window end is shown.
- **States:** Loading skeleton per tab. Empty tabs: "No chat on this booking", "No photos", "No notes yet". Error per
  tab with Retry; offline (read-only); 409; 403.
- **Permissions & privacy:** `disputes.view` to view (chat audited); `disputes.resolve` for request info, start
  review, reject, close, resolve; `cases.assign` for assignment. Evidence cannot be deleted (FR-DSP-004). Phones
  masked; no KYC documents.
- **API (draft):** `GET /admin/disputes/{id}` · `GET /admin/disputes/{id}/evidence` · `GET /admin/disputes/{id}/chat` ·
  `POST /admin/disputes/{id}/notes` · `POST /admin/disputes/{id}/request-info` · `POST /admin/disputes/{id}/start-review` ·
  `POST /admin/disputes/{id}/reject` · `POST /admin/disputes/{id}/close` · `POST /admin/disputes/{id}/assign` ·
  `GET /admin/documents/{id}/view-link`.
- **Requirements:** FR-DSP-003…011, FR-ADM-010, FR-ADM-011, FR-COMM-003, NFR-PRV-003, NFR-SEC-004, NFR-SEC-005,
  D-018, D-023.

### AD-11 Resolution & refund approval
- **Purpose:** Record a dispute resolution (one or more outcomes) and approve or record any refund.
- **Roles / channel:** Admin with `disputes.resolve` (resolution) and `refunds.approve` (refunds); W.
- **Entry points:** AD-10 "Resolve…"; Pending refunds list (AD-17 Refunds tab, AD-01).
- **Layout & components:**
  1. Header: case ref, booking ref, booking total, amount paid (method, payment status), support recommendation.
  2. Step 1 "Outcomes" — **Checkbox** group, combinable (FR-DSP-009): No action (exclusive) · Partial refund ·
     Full refund (exclusive with partial) · Rework · Provider penalty · Customer penalty.
  3. Step 2 details per selected outcome:
     - Partial refund: amount (≤ refundable = paid − already refunded). Full refund: amount = refundable.
     - Rework: note to provider + target date; "A linked follow-up booking will be created at no charge with the
       same provider." (FR-DSP-009).
     - Provider / customer penalty: "Depends on OD-06b" — neutral free-text "Penalty details" + note "Penalty rules
       are not decided yet (OD-06b)". Based on this resolved outcome only (FR-TRS-003).
  4. Step 3 "Reason": text shown to both parties (FR-DSP-007) + internal note.
  5. Summary panel: final booking status ("Refunded" if any refund, otherwise "Completed", FR-DSP-009), refund amount
     and route (online refund via payment provider, or manual transfer for cash-paid bookings), follow-up booking
     (if rework), ledger effect ("Refund entries are added; nothing is edited"), pause lifted, audit notice.
  6. Refund panel:
     - Online-paid booking: "Approve refund" (if `refunds.approve`) → sent to the payment provider (Depends on OD-03b
       for which provider); otherwise "Submit for refund approval" → Pending.
     - Cash-paid booking (FR-PAY-014): "Record manual refund" — transfer type (Bank / Wallet), transfer reference,
       transfer date, amount; note "This amount will be recovered from {provider}'s next payouts." → creates a
       recovery item in AD-19.
     - Refund status chip: Pending approval / Processing / Refunded / Failed.
- **Data shown:** `GET /admin/disputes/{id}`; `GET /admin/refunds/{id}`; outcome preview from the server
  (`POST /admin/disputes/{id}/resolve/preview`).
- **Actions:**
  - Resolve → Dialog "Resolve case {ref}: {outcomes}{, refund Rs. X}? Booking becomes {status}. Both parties will be
    told the outcome and reason." + audit notice → case Resolved; booking status set; follow-up booking created for
    rework; notifications sent.
  - Approve online refund → Dialog "Refund Rs. X to {customer} through {payment provider}?" + reason + audit notice →
    status updates when the provider confirms (FR-PAY-010).
  - Record manual refund → Dialog restating amount, transfer reference and provider recovery + audit notice →
    Refunded; recovery item created.
  - Decline refund request → reason + audit → back to AD-10.
- **Validation:** At least one outcome; "No action" can't combine with others; refund amount > 0, ≤ refundable,
  2 decimals; manual refund needs reference and date (not in future); reason 10–1,000 chars; idempotency key; 409 if
  already resolved.
- **States:** Loading skeleton. Empty: n/a — opened for one case/refund. Error: form keeps input; provider failure
  "Refund failed at {provider}" + reference + Retry (never a second refund). Offline: read-only. 409: "This case was
  resolved by {name}" + Reload. 403.
- **Permissions & privacy:** `disputes.resolve` for outcomes; `refunds.approve` for approving online refunds and
  recording manual refunds. Support never reaches this screen (FR-DSP-006). All actions audited with before/after.
  No bank/wallet account numbers are shown; only the transfer reference.
- **API (draft):** `POST /admin/disputes/{id}/resolve/preview` · `POST /admin/disputes/{id}/resolve` ·
  `GET /admin/refunds?status=` · `GET /admin/refunds/{id}` · `POST /admin/refunds/{id}/approve` ·
  `POST /admin/refunds/{id}/decline` · `POST /admin/refunds/{id}/record-manual`.
- **Requirements:** FR-DSP-003, FR-DSP-005…007, FR-DSP-009, FR-PAY-007, FR-PAY-010, FR-PAY-014, FR-TRS-003,
  FR-NOT-001, NFR-REL-001, NFR-SEC-004, D-010, OD-03b, OD-06b.

### AD-12 Fraud flags & restrictions
- **Purpose:** Review system-raised and manual fraud flags on users/bookings and decide follow-up.
- **Roles / channel:** Admin with `fraud.manage`; W.
- **Entry points:** Sidebar Trust & Safety → Fraud flags; AD-01 card; AD-07 / AD-08 "Add fraud flag".
- **Layout & components:**
  1. Header + Primary "Add flag".
  2. Filters: status (Open / Under review / Closed — no action / Closed — actioned), source (System rule / Manual),
     rule (Many cancellations, Repeated cash mismatches, Many OTP failures), target type (User / Booking), date.
  3. Data table: flag ref · target · source · rule/reason · created · status chip · owner.
  4. Flag side sheet: rule evidence (linked cancellations / mismatches), notes, history, target's account status;
     banner "Flags never penalise automatically. Decide any action below." Buttons "Restrict account" / "Suspend
     account" (AD-07 dialogs, with the FR-AUTH-012 explanations), "Close flag".
  5. Add flag form: target (user search via POST, or booking ref), reason picker + text, audit notice.
- **Data shown:** `GET /admin/fraud-flags?status=&source=&rule=&targetType=&from=&to=&page=`; `GET /admin/fraud-flags/{id}`.
- **Actions:** Add flag (audited; target not told) · Add note · Close flag (outcome No action / Actioned + reason +
  audit) · Restrict / suspend → AD-07 dialog.
- **Validation:** Target must exist; reason required.
- **States:** Loading skeleton; empty "No open flags."; error; offline (read-only); 409; 403.
- **Permissions & privacy:** `fraud.manage`; `users.restrict` for account actions. Flags are internal, never shown to
  users or used in ranking (D-022).
- **API (draft):** `GET /admin/fraud-flags` · `GET /admin/fraud-flags/{id}` · `POST /admin/fraud-flags` ·
  `POST /admin/fraud-flags/{id}/notes` · `POST /admin/fraud-flags/{id}/close`.
- **Requirements:** FR-TRS-002, FR-TRS-003, FR-TRS-004, FR-AUTH-012, FR-PAY-002, NFR-SEC-004, D-022.

### AD-13 Reports
- **Purpose:** View and export operational, financial and pilot-metric reports.
- **Roles / channel:** Admin with `reports.view`; W.
- **Entry points:** Sidebar Reports.
- **Layout & components:**
  1. Report picker: Bookings · Revenue & commission · Cash vs online · Refunds (online and manual) · Payouts &
     settlements · Provider performance · Pilot metrics.
  2. Filter bar: date range (required), category, area, provider type.
  3. Report body: summary **Card**s + data table; simple charts only where useful, each with a table equivalent.
  4. "Export CSV"; footnote "Totals reconcile with Bookings and Payments records for the same filters."
  - Pilot metrics (SRS §10) — sources: search-to-booking conversion and provider-view funnels from first-party product
    events (search, provider viewed, booking started/submitted; FR-ADM-013, no third-party trackers); acceptance,
    punctuality, completion, cancellation/no-show, quote approval and variance from booking history; satisfaction
    and repeat bookings from reviews/bookings; complaint/dispute rate and resolution time from cases; payment
    success, refunds, reconciliation exceptions from payments; provider earnings and retention from payouts/bookings.
    Note on funnel metrics: "Counts start from the date product events were enabled."
- **Data shown:** `GET /admin/reports/{report}?from=&to=&categoryId=&areaId=&providerType=`.
- **Actions:** Run → loads. Export CSV → `format=csv`; audited; file `{report}_{from}_{to}.csv`.
- **Validation:** from ≤ to; max 366 days; date range required.
- **States:** Loading skeleton; empty "No data for this period"; error; offline (last report visible, export
  disabled); large export "Preparing file…"; 403.
- **Permissions & privacy:** `reports.view`. Aggregates only; product events are counted, never listed per user; CSV
  has no phones or addresses.
- **API (draft):** `GET /admin/reports/{report}?from=&to=&format=csv`.
- **Requirements:** FR-ADM-008, FR-ADM-013, FR-DSP-008, FR-PAY-012, FR-PAY-014, FR-PAY-015, NFR-SEC-004, SRS §10.

### AD-14 Audit log
- **Purpose:** Search who did what, when, to which record and from where.
- **Roles / channel:** Admin with `audit.view`; W.
- **Entry points:** Sidebar Audit; "View audit history" links on detail screens (pre-filtered by target).
- **Layout & components:**
  1. Filters: actor (staff select), action type (KYC decision, Document viewed, Catalog change, Pricing change,
     Commission change, Account restriction, Booking cancel, Manual completion, Case assignment, Dispute resolution,
     Refund approved, Manual refund recorded, Payout run, Settlement recorded, Fraud flag, Review hidden/unhidden,
     Reply hidden/unhidden, Settings change, Staff change, Password reset, Chat accessed, Phone revealed, Export,
     Login), target type + ID, date range (required, default last 7 days), IP.
  2. Data table: time · actor (name, role) · action · target (type + ref link) · IP · reason (truncated).
  3. Entry side sheet: full reason, before/after summary, correlation ID.
- **Data shown:** `GET /admin/audit-logs?actorId=&action=&targetType=&targetId=&from=&to=&ip=&page=`;
  `GET /admin/audit-logs/{id}`. No document contents, OTPs, passwords or tokens (NFR-SEC-006).
- **Actions:** filter; open entry; open target. Read-only, no edit/delete (append-only). No export (not in SRS).
- **Validation:** date range required, ≤ 366 days.
- **States:** Loading skeleton; empty "No audit entries for these filters"; error; offline (read-only); 403.
- **Permissions & privacy:** `audit.view`. Viewing the log is audited. Phones and ID numbers masked in summaries.
- **API (draft):** `GET /admin/audit-logs` · `GET /admin/audit-logs/{id}`.
- **Requirements:** FR-ADM-007, NFR-SEC-004, NFR-SEC-006, NFR-OBS-001.

### AD-15 Settings & pilot areas
- **Purpose:** Manage system settings, all timers and enabled service areas.
- **Roles / channel:** Admin with `settings.manage`; W.
- **Entry points:** Sidebar Settings → System settings / Areas.
- **Layout & components:**
  1. **Tabs**: System settings · Areas.
  2. System settings: grouped forms; each value with current value, unit, allowed range, last changed (by, when).
     Banner: "Changes apply to new items only. Bookings, requests, invitations and cases already started keep the
     value in force when they started." (FR-ADM-012)
     - OTP: expiry (default 5 min), max attempts (5) (FR-AUTH-002); resend cooldown (60 s).
     - Booking timers: response window same-day (30 min) / scheduled (4 h) (D-012); no-show grace (30 min);
       completion follow-up after WorkSubmitted (48 h, FR-DSP-011); company member assignment deadline before slot
       (2 h, FR-COM-012).
     - Quotes: max providers notified (5); job request expiry (7 days); quote validity default (7 days) and maximum
       (30 days) (FR-QUO-014).
     - After completion: chat open (7 days); review window (14 days); dispute window (7 days, FR-DSP-009).
     - Companies: invitation expiry (7 days, FR-COM-017).
     - Verification: re-apply wait after rejection (30 days, FR-WRK-012).
     - Support: hours 9:00–18:00 daily, first response 4 h, resolution 3 working days (D-023) — read-only.
     - Read-only placeholders: retention periods "Depends on OD-09"; SMS gateway "Depends on OD-15"; online payment
       provider "Depends on OD-03b".
     - Save per group → Dialog listing old → new values + reason + audit notice.
  3. Areas: tree Province → District (Kathmandu, Lalitpur, Bhaktapur) → Municipality → Ward with **Switch** per node
     and counts: approved providers covering it, open bookings. Search box. Bulk enable/disable per municipality.
- **Data shown:** `GET /admin/settings`; `GET /admin/areas?parentId=`.
- **Actions:**
  - Save settings group → audited; applies to new items only.
  - Disable area → Dialog "Disable {area}? Customers can't choose addresses there for new bookings or requests.
    {n} existing bookings continue; cancel them in Bookings if needed. Customers with those bookings are notified."
    (link AD-08 filtered by area) + reason + audit notice (FR-TRS-007). Enable → Dialog + audit notice.
- **Validation:** Integers within server-defined ranges shown as helper text (e.g. "1–60 minutes"); quote validity
  default ≤ maximum; reason required.
- **States:** Loading skeleton; empty n/a (seeded reference data, FR-GEO-001; if missing: error "Area data not
  loaded"); error; offline (read-only); 409; 403.
- **Permissions & privacy:** `settings.manage` (view and edit). No personal data.
- **API (draft):** `GET /admin/settings` · `PUT /admin/settings` · `GET /admin/areas` · `PUT /admin/areas`.
- **Requirements:** FR-ADM-005, FR-ADM-012, FR-GEO-001, FR-GEO-003, FR-CUS-003, FR-AUTH-002, FR-QUO-011,
  FR-QUO-014, FR-BKF-003, FR-CAN-004, FR-COMM-001, FR-REV-001, FR-DSP-009, FR-DSP-011, FR-COM-012, FR-COM-017,
  FR-WRK-012, FR-TRS-007, NFR-SEC-004, D-012, D-021, D-023, OD-03b, OD-09, OD-15.

### AD-16 Staff & permissions
- **Purpose:** Create admin and support staff accounts, assign fine-grained permissions and reset passwords.
- **Roles / channel:** Admin with `staff.manage`; W.
- **Entry points:** Sidebar Staff.
- **Layout & components:**
  1. Staff table: name · work email · role (Admin / Support agent) · permissions summary · status chip (Active /
     Deactivated) · last login · actions.
  2. Add/Edit form: full name, work email (sign-in ID, required, unique), phone (**Phone input**, for login OTP),
     role. Permission **Checkbox** grid grouped like the sidebar with one-line descriptions:
     Admin: `dashboard.view`, `kyc.review`, `catalog.manage`, `pricing.manage`, `users.view`, `users.restrict`,
     `bookings.view`, `bookings.cancel`, `bookings.complete-manual`, `disputes.view`, `disputes.resolve`,
     `cases.assign`, `refunds.approve`, `payments.view`, `payments.reconcile`, `payouts.manage`, `fraud.manage`,
     `reviews.moderate`, `reports.view`, `audit.view`, `settings.manage`, `staff.manage`. Support agent: fixed set
     `cases.assigned`, `bookings.view-limited`, `chat.read-for-assigned-case` (D-018); admin permissions can't be
     added to a support agent.
  3. Detail: permission change history (from audit log).
- **Data shown:** `GET /admin/staff`; `GET /admin/staff/{id}`; `GET /admin/permissions`.
- **Actions:**
  - Create → Dialog restating role and permissions + audit notice → account created; a one-time set-up link goes to
    the work email; first login on `A-05` sets the password, then OTP (FR-AUTH-014).
  - Edit permissions → Dialog with added/removed permissions + reason + audit notice; applies on the staff member's
    next request.
  - Reset password → Dialog "Send {name} a password reset link at {work email}? Their current sessions end." +
    reason + audit notice. Only here — staff can't reset their own password (FR-AUTH-014).
  - Deactivate / reactivate → Dialog + reason + audit; deactivation ends sessions. Support agent with open cases:
    "{n} open cases need reassignment" → AD-09 (needs `cases.assign`).
- **Validation (server, FR-AUTH-014):** On your own row, permission checkboxes, Deactivate and Reset password are
  disabled with helper "You can't change your own access." Removing `staff.manage` from, or deactivating, the last
  holder is blocked: "At least one active admin must keep staff.manage." Name required; valid Nepal mobile; unique
  email and phone; at least one permission for admins.
- **States:** Loading skeleton; empty n/a (the current admin is always listed); error; offline (read-only); 409; 403.
- **Permissions & privacy:** `staff.manage`. Admins never see or set passwords.
- **API (draft):** `GET /admin/staff` · `POST /admin/staff` · `GET /admin/staff/{id}` · `PUT /admin/staff/{id}` ·
  `POST /admin/staff/{id}/deactivate|reactivate` · `POST /admin/staff/{id}/reset-password` · `GET /admin/permissions`.
- **Requirements:** FR-ADM-009, FR-ADM-010, FR-AUTH-008, FR-AUTH-014, NFR-SEC-002, NFR-SEC-004, D-018, D-026.

### AD-17 Payments & reconciliation exceptions
- **Purpose:** View payments, refunds and ledger entries and work through reconciliation differences and cash
  mismatches.
- **Roles / channel:** Admin with `payments.view` (actions: `payments.reconcile`); W.
- **Entry points:** Sidebar Payments; AD-01 "Payment exceptions"; AD-08 payments section; AD-07 Payments tab.
- **Layout & components:**
  1. **Tabs**: Exceptions · Payments · Refunds · Ledger.
  2. Exceptions: daily reconciliation runs (date, provider, status, matched, exceptions) and exception table: type
     (Missing at provider / Missing on platform / Amount differs / Status differs / Cash mismatch) · booking ref ·
     platform amount · provider amount · difference · age · status.
  3. Payments: ref · booking · item (Service payment / Cancellation fee, FR-CAN-007) · method (Cash / Online —
     provider Depends on OD-03b) · amount · status chip (Pending, Paid / Verified, Failed, Refunded, Cash mismatch)
     · retries (FR-PAY-013) · verified at.
  4. Refunds: online and manual (FR-PAY-014): booking · amount · route (Online / Manual bank / Manual wallet) ·
     reference · status (Pending approval → AD-11, Processing, Refunded, Failed) · recovery status for manual
     refunds (Pending recovery / Recovered — link AD-19).
  5. Ledger: read-only append-only entries per booking or provider (time, type, debit/credit, amount, reference,
     reversal-of link). Banner "Ledger entries are never edited. Corrections are added as reversal entries."
  6. Exception side sheet: both records side by side, provider reference, related ledger entries, notes.
- **Data shown:** `GET /admin/payments?status=&method=&item=&from=&to=`; `POST /admin/payments/search`;
  `GET /admin/payments/{id}`; `GET /admin/payments/reconciliation?date=&status=`; `GET /admin/ledger?bookingId=&providerId=`;
  `GET /admin/refunds?status=&route=`.
- **Actions:**
  - Resolve exception → Dialog: resolution (Matched after review — no change / Correct with reversal entry / Open a
    dispute case) + reversal amount + reason + audit notice. Corrections add reversal + new entry, never edit.
  - Cash mismatch → link to booking; resolution as above; no automatic penalty.
  - Payout/settlement for bookings with an open dispute is shown "Paused — open dispute" (FR-DSP-003).
- **Validation:** Reversal amount > 0, 2 decimals; reason required; 409 on resolved exceptions.
- **States:** Loading skeleton; empty Exceptions "No reconciliation differences for {date}"; report not received:
  "Provider report for {date} not received yet"; error; offline (read-only); 409; 403.
- **Permissions & privacy:** `payments.view` (read); `payments.reconcile` (resolve); refunds are approved/recorded on
  AD-11 (`refunds.approve`). No card/wallet credentials; only provider references.
- **API (draft):** `GET /admin/payments` · `POST /admin/payments/search` · `GET /admin/payments/{id}` ·
  `GET /admin/payments/reconciliation` · `POST /admin/payments/reconciliation/{exceptionId}/resolve` ·
  `GET /admin/ledger` · `GET /admin/refunds`.
- **Requirements:** FR-PAY-002…004, FR-PAY-007, FR-PAY-009, FR-PAY-010, FR-PAY-012…014, FR-PAY-016, FR-CAN-007,
  FR-DSP-003, NFR-SEC-004, D-010, D-014, OD-03b.

### AD-18 Review moderation
- **Purpose:** Find reviews and provider replies and hide or unhide those that break content rules, with a reason.
- **Roles / channel:** Admin with `reviews.moderate`; W.
- **Entry points:** Sidebar Trust & Safety → Reviews; AD-08 / AD-07 related links.
- **Layout & components:**
  1. Filters: status (Visible / Hidden), reply status (No reply / Reply visible / Reply hidden), rating (1–5),
     provider, date range; text search via POST.
  2. Data table: date · provider (company + member for company bookings, FR-REV-006) · customer (first name +
     initial) · rating · comment (truncated) · reply indicator · status chip · booking ref.
  3. Side sheet: full review, provider reply (with its own status), booking link, moderation history. Buttons:
     "Hide review" / "Unhide review", "Hide reply" / "Unhide reply". No edit controls.
  4. Note: "Hidden reviews don't count toward the provider's rating." (FR-REV-005)
- **Data shown:** `GET /admin/reviews?status=&replyStatus=&rating=&providerId=&from=&to=&page=`;
  `POST /admin/reviews/search`; `GET /admin/reviews/{id}`.
- **Actions:**
  - Hide review → Dialog "Hide this review? It's removed from the provider's profile and rating. The text is kept
    unchanged." reason picker (Abusive language, Personal information, Not about this job, Spam, Other) + text +
    audit notice → Hidden.
  - Unhide review → Dialog "Show this review again? It will count toward the rating." + reason + audit notice.
  - Hide / unhide reply → same pattern for the provider reply.
- **Validation:** Reason required; 409 if already in that state.
- **States:** Loading skeleton; empty "No reviews match"; error; offline (read-only); 409; 403.
- **Permissions & privacy:** `reviews.moderate`. Text is never edited by admins. Customer shown as first name + initial.
- **API (draft):** `GET /admin/reviews` · `POST /admin/reviews/search` · `GET /admin/reviews/{id}` ·
  `POST /admin/reviews/{id}/hide|unhide` · `POST /admin/reviews/{id}/reply/hide|unhide`.
- **Requirements:** FR-REV-001, FR-REV-004, FR-REV-005, FR-REV-006, NFR-SEC-004.

### AD-19 Payouts & settlements
- **Purpose:** Run the weekly provider payout, track commission owed on cash jobs, record settlements and recover
  manual cash-job refunds.
- **Roles / channel:** Admin with `payments.view` (read) and `payouts.manage` (run payouts, record settlements); W.
- **Entry points:** Sidebar Payments → Payouts; AD-01 "Payouts due"; AD-07 Payments tab; AD-11 manual refund
  recovery link; AD-17 Refunds tab.
- **Layout & components:**
  1. **Tabs**: Payout runs · Provider balances · Cash commission settlements · Refund recoveries.
  2. Payout runs: table week (from–to) · status (Draft / Approved / Paid / Partly failed) · providers · total net ·
     created by · paid at. Primary "Prepare this week's payout".
     Run detail: per provider (individual or company) — online earnings net, minus cash commission owed, minus refund
     recoveries, minus held amounts = payout amount; payout account (masked, from P-21; "No payout account" warning
     chip), status per line (Pending / Paid / Failed / Held), transfer reference. Lines with an open dispute are
     "Held — open dispute" and excluded (FR-DSP-003). Payout transfers are made outside the platform in the MVP
     (payout automation is later, SRS §12); admins record the transfer reference per line.
  3. Provider balances: provider · online earnings unpaid · cash commission owed · refund recovery pending · net
     position · last payout. Row → provider statement (per booking: gross, commission, net, payment and payout
     status — same figures the provider sees, FR-PAY-011).
  4. Cash commission settlements: providers whose cash commission exceeds online earnings for the week; amount owed;
     "Record settlement received" (amount, method Bank / Wallet / Cash at office, reference, date).
  5. Refund recoveries: manual refunds on cash jobs (FR-PAY-014): booking · provider · refund amount · recovered so
     far · remaining · status; recovered automatically from the next payout runs.
- **Data shown:** `GET /admin/payouts/runs`; `GET /admin/payouts/runs/{id}`; `GET /admin/payouts/balances?providerId=`;
  `GET /admin/payouts/settlements`; `GET /admin/payouts/recoveries`; amounts from the ledger (append-only).
- **Actions:**
  - Prepare payout → server builds a Draft for the week from ledger balances (no money moves).
  - Approve run → Dialog "Approve payout of Rs. {total} to {n} providers for {week}? {h} held lines excluded." +
    audit notice → Approved.
  - Record transfer per line (or bulk upload of references is later) → reference + date → Paid; Failed → reason;
    failed lines carry over to the next run.
  - Record settlement received → Dialog amount, method, reference, date + audit notice → ledger entry; balance
    reduced.
  - Corrections → reversal entries only (link to AD-17 Ledger); no edit of paid lines.
- **Validation:** One run per week (409 if one exists); lines without a payout account can't be marked Paid; amounts
  > 0, 2 decimals, ≤ amount owed; reference required; dates not in the future; idempotency key on all actions.
- **States:** Loading skeleton; empty runs "No payout runs yet" + "Prepare this week's payout"; empty balances "No
  provider balances"; error; offline (read-only); 409 ("This run was changed by {name}"); 403.
- **Permissions & privacy:** `payments.view` for all tabs read-only; `payouts.manage` for prepare, approve, record
  transfer and record settlement. Payout account numbers masked (last 4 digits); full numbers never shown in lists.
  All actions audited.
- **API (draft):** `GET /admin/payouts/runs` · `POST /admin/payouts/runs` · `GET /admin/payouts/runs/{id}` ·
  `POST /admin/payouts/runs/{id}/approve` · `POST /admin/payouts/runs/{id}/lines/{lineId}/record-transfer|mark-failed` ·
  `GET /admin/payouts/balances` · `GET /admin/payouts/settlements` · `POST /admin/payouts/settlements` ·
  `GET /admin/payouts/recoveries`.
- **Requirements:** FR-PAY-007, FR-PAY-009, FR-PAY-011, FR-PAY-014, FR-PAY-015, FR-DSP-003, NFR-REL-001,
  NFR-REL-002, NFR-SEC-004, D-014.

### SP-01 My cases
- **Purpose:** Show a support agent the cases assigned to them with SLA timers.
- **Roles / channel:** Support agent with `cases.assigned`; W.
- **Entry points:** Default page after `A-05` login for support agents; sidebar "Cases"; assignment notification.
- **Layout & components:**
  1. Header: "My cases"; note "Support hours 9:00–18:00 every day. SLA timers pause outside these hours." (D-023).
  2. **Tabs**: Needs response · Awaiting information · Recommended / escalated · Closed.
  3. Filters: type (Complaint / Dispute / Contact support / Completion follow-up), SLA status (On time / At risk /
     Overdue), date.
  4. Data table: case ref · type · booking ref ("—" for Contact support) · raised by (role + first name; "System"
     for Completion follow-up) · status chip · first response due (text, "Overdue by 1 h" danger chip) · resolution
     due · last update.
  5. Default sort: first response due ascending.
- **Data shown:** `GET /support/cases?assigned=me&status=&type=&sla=&page=` — only the agent's assigned cases.
- **Actions:** Row → SP-02. No create, assign or bulk actions.
- **Validation:** n/a (filters only).
- **States:** Loading skeleton. Empty: "No cases assigned to you. New cases appear here when an admin assigns them."
  Error; offline (last list read-only); 403 (non-support staff) → "Go to dashboard".
- **Permissions & privacy:** `cases.assigned`. Server returns only own cases; another agent's case → 403/404 without
  revealing existence (NFR-SEC-003). First names and refs only.
- **API (draft):** `GET /support/cases?assigned=me&status=&type=&sla=&page=`.
- **Requirements:** FR-ADM-006, FR-DSP-008, FR-DSP-010, FR-DSP-011, NFR-SEC-003, D-023.

### SP-02 Case detail (limited data, notes, escalate)
- **Purpose:** Let a support agent gather information, add notes, recommend an outcome and escalate to an admin.
- **Roles / channel:** Support agent with `cases.assigned`, `bookings.view-limited`, `chat.read-for-assigned-case`; W.
- **Entry points:** SP-01 row; notification "Party replied to your information request".
- **Layout & components:**
  1. Header: case ref, type, status chip, SLA chips, booking ref (text only, no admin link) or "Not linked to a
     booking" (Contact support, FR-DSP-010); for disputes on bookings banner "Payout and refund are paused while
     this case is open." For Completion follow-up: banner "Customer hasn't confirmed completion for {h} hours. Contact
     the customer; if the work is done, escalate for manual completion." (FR-DSP-011, D-015).
  2. Left (2/3) **Tabs**:
     - Case: category, description, photos (short-lived links, up to 5), party replies.
     - Booking (limited; booking cases only — field list adopted per Part 2): service, booking status chip, scheduled
       date, area (municipality + ward only), customer first name + last initial, provider display name/type and
       assigned member first name, **Timeline** (status, time, actor role), quote versions summary (version, total,
       approved yes/no, time), payment method + status + amounts, work-submitted time. Not shown: phone numbers,
       full address, KYC data, documents, other bookings of the parties.
     - Chat (dispute and complaint cases on a booking only, D-018 / FR-ADM-011): read-only booking chat; "Your access
       to this chat is logged." Audited on open. Not shown for Contact support or Completion follow-up.
     - Notes & activity: internal notes, information requests and replies, status changes.
  3. Right (1/3) **Card** "Actions": "Add note", "Request information", "Recommend outcome" (disputes/complaints),
     "Escalate to admin". Note: "Only admins can resolve cases, complete bookings and approve refunds."
- **Data shown:** `GET /support/cases/{id}` (case + limited booking projection); `GET /support/cases/{id}/chat`;
  `GET /support/cases/{id}/attachments/{attachmentId}/view-link`.
- **Actions:**
  - Add note → staff-only.
  - Request information → Dialog: party (Customer / Provider / Both — Contact support: the requester), message,
    due date → AwaitingInformation; party notified. First reply counts as first response (D-023).
  - Recommend outcome → Dialog: outcomes (combinable as on AD-11: No action / Partial refund / Full refund / Rework /
    Provider penalty / Customer penalty), suggested refund amount, reasoning (required), audit notice → stored and
    shown on AD-10/AD-11. Changes no booking or money.
  - Escalate to admin → Dialog: reason (Needs refund decision, Needs manual completion, Safety concern, Needs account
    action, Other) + note + audit notice → AD-09 "Escalated by support".
- **Validation:** Notes 1–2,000 chars; messages to parties 10–1,000; reasoning required; refund amount > 0 and ≤
  amount paid (server); actions on closed or reassigned cases → 409 "This case is no longer assigned to you" + back.
- **States:** Loading skeleton per tab. Empty: "No chat on this booking", "No notes yet", "No photos"; Booking tab for
  Contact support: "This case isn't about a booking." Error per tab; offline (read-only); 409; 403 (not assigned or no
  chat for this case type) → standard message, never reveals the case.
- **Permissions & privacy:** `cases.assigned` (case, notes, request info, recommend, escalate);
  `bookings.view-limited` (Booking tab projection built by the server — hidden fields never sent);
  `chat.read-for-assigned-case` (Chat tab, audited). No resolve, refund, cancel, complete or restrict actions
  (FR-DSP-006, §3).
- **API (draft):** `GET /support/cases/{id}` · `GET /support/cases/{id}/chat` ·
  `GET /support/cases/{id}/attachments/{attachmentId}/view-link` · `POST /support/cases/{id}/notes` ·
  `POST /support/cases/{id}/request-info` · `POST /support/cases/{id}/recommend` · `POST /support/cases/{id}/escalate`.
- **Requirements:** FR-ADM-006, FR-ADM-011, FR-DSP-003…006, FR-DSP-008…011, FR-BKF-010, NFR-PRV-003, NFR-SEC-003,
  NFR-SEC-004, NFR-SEC-005, D-015, D-018, D-023.

---

## Permission map
| Screen / action | Permission(s) |
|---|---|
| AD-01 view dashboard | `dashboard.view` (+ target view permission per card) |
| AD-02 view KYC queue | `kyc.review` |
| AD-03 view application, view documents, start review, approve, reject, request changes, record skill check | `kyc.review` |
| AD-04 view/add/edit/reorder/activate/deactivate categories | `catalog.manage` (commission column: `pricing.manage`) |
| AD-05 view/add/edit/reorder/activate/deactivate services | `catalog.manage` |
| AD-06 price ranges (with impact preview), visit fees, commission | `pricing.manage` |
| AD-07 search/view users, companies; reveal phone (audited) | `users.view` |
| AD-07 restrict / suspend / reactivate | `users.restrict` |
| AD-07 safety suspension with booking cancellations | `users.restrict` + `bookings.cancel` |
| AD-07 Payments tab | `payments.view` |
| AD-08 search/view bookings | `bookings.view` (payments section: `payments.view`) |
| AD-08 cancel booking (incl. customer-caused flag) | `bookings.cancel` |
| AD-08 complete manually | `bookings.complete-manual` |
| AD-09 view cases | `disputes.view` |
| AD-09 / AD-10 / AD-16 assign or reassign case to agent | `cases.assign` |
| AD-10 view evidence incl. chat (audited); add note | `disputes.view` |
| AD-10 request info, start review, reject, close case | `disputes.resolve` |
| AD-11 resolve dispute (outcomes) | `disputes.resolve` |
| AD-11 approve / decline online refund; record manual refund | `refunds.approve` |
| AD-12 view/add/close fraud flags | `fraud.manage` |
| AD-12 restrict/suspend from flag | `users.restrict` |
| AD-13 view reports, export CSV | `reports.view` |
| AD-14 view audit log | `audit.view` |
| AD-15 system settings, timers, areas | `settings.manage` |
| AD-16 manage staff, permissions, password reset | `staff.manage` |
| AD-17 view payments, refunds, ledger, exceptions | `payments.view` |
| AD-17 resolve reconciliation exception / cash mismatch | `payments.reconcile` |
| AD-18 view, hide/unhide reviews and replies | `reviews.moderate` |
| AD-19 view payout runs, balances, settlements, recoveries | `payments.view` |
| AD-19 prepare/approve payout run, record transfer, record settlement | `payouts.manage` |
| SP-01 list own cases | `cases.assigned` |
| SP-02 view case, notes, request info, recommend, escalate | `cases.assigned` |
| SP-02 Booking tab (limited) | `bookings.view-limited` |
| SP-02 Chat tab | `chat.read-for-assigned-case` (audited) |

## Coverage
| Screen | Requirements |
|---|---|
| AD-01 | FR-ADM-001, FR-BKF-010, FR-DSP-008, 011, FR-COM-012, FR-PAY-012, 015, FR-TRS-004, NFR-SEC-002, NFR-USE-002, D-015, D-026 |
| AD-02 | FR-ADM-002, FR-WRK-006, 010, 012, FR-COM-003, 005, 016, NFR-SEC-004, D-013 |
| AD-03 | FR-ADM-002, FR-WRK-002, 006…008, 010, 012, FR-COM-001…003, 005, 016, 018, FR-TRS-001, FR-AUTH-011, FR-NOT-001, NFR-SEC-004, 005, NFR-PRV-001, D-013, D-025 |
| AD-04 | FR-CAT-001, 002, 007, 010, FR-TRS-007, FR-LOC-002, NFR-SEC-004, D-026 |
| AD-05 | FR-CAT-001…003, 007, 010, FR-BKF-012, FR-TRS-007, FR-LOC-002, NFR-SEC-004 |
| AD-06 | FR-CAT-004…006, 009, 010, FR-PAY-008, FR-QUO-012, NFR-SEC-004, D-011, D-014, OD-04b |
| AD-07 | FR-ADM-003, FR-AUTH-007, 012, FR-TRS-002, 003, 007, FR-COM-008, 009, FR-WRK-007, FR-CAN-006, 007, NFR-SEC-003, 004, NFR-PRV-001 |
| AD-08 | FR-ADM-004, 011, FR-BKS-001, 002, 004, 005, FR-CAN-002, 006…008, FR-BKF-010…012, FR-QUO-009, 012, 013, FR-COM-012, 017, FR-DSP-009, 011, FR-PAY-008, NFR-REL-001, 002, NFR-SEC-004, 005, D-012, D-015 |
| AD-09 | FR-DSP-001, 005, 006, 008, 010, 011, FR-ADM-010, FR-TRS-003, D-023 |
| AD-10 | FR-DSP-003…011, FR-ADM-010, 011, FR-COMM-003, NFR-PRV-003, NFR-SEC-004, 005, D-018, D-023 |
| AD-11 | FR-DSP-003, 005…007, 009, FR-PAY-007, 010, 014, FR-TRS-003, FR-NOT-001, NFR-REL-001, NFR-SEC-004, D-010, OD-03b, OD-06b |
| AD-12 | FR-TRS-002…004, FR-AUTH-012, FR-PAY-002, NFR-SEC-004, D-022 |
| AD-13 | FR-ADM-008, 013, FR-DSP-008, FR-PAY-012, 014, 015, NFR-SEC-004, SRS §10 |
| AD-14 | FR-ADM-007, NFR-SEC-004, 006, NFR-OBS-001 |
| AD-15 | FR-ADM-005, 012, FR-GEO-001, 003, FR-CUS-003, FR-AUTH-002, FR-QUO-011, 014, FR-BKF-003, FR-CAN-004, FR-COMM-001, FR-REV-001, FR-DSP-009, 011, FR-COM-012, 017, FR-WRK-012, FR-TRS-007, NFR-SEC-004, D-012, D-021, D-023, OD-03b, OD-09, OD-15 |
| AD-16 | FR-ADM-009, 010, FR-AUTH-008, 014, NFR-SEC-002, 004, D-018, D-026 |
| AD-17 | FR-PAY-002…004, 007, 009, 010, 012…014, 016, FR-CAN-007, FR-DSP-003, NFR-SEC-004, D-010, D-014, OD-03b |
| AD-18 | FR-REV-001, 004…006, NFR-SEC-004 |
| AD-19 | FR-PAY-007, 009, 011, 014, 015, FR-DSP-003, NFR-REL-001, 002, NFR-SEC-004, D-014 |
| SP-01 | FR-ADM-006, FR-DSP-008, 010, 011, NFR-SEC-003, D-023 |
| SP-02 | FR-ADM-006, 011, FR-DSP-003…006, 008…011, FR-BKF-010, NFR-PRV-003, NFR-SEC-003…005, D-015, D-018, D-023 |

All screens: NFR-USE-002 (states), NFR-SEC-002 (server enforcement), NFR-ACC-001, FR-LOC-001 (admin English),
FR-AUTH-008 / FR-AUTH-014 (via A-05).

## Resolved issues
Issues I-01…I-20 reported in v0.1, and how this version applies the owner's answers (D-029).

| v0.1 issue | Resolution | Applied in |
|---|---|---|
| I-01 Sidebar groups | Part 2: Trust & Safety and Staff groups; Payouts under Payments | §0 |
| I-02 Refunds on cash jobs | UX-10 / FR-PAY-014 — manual transfer with reference, recovered from payouts | AD-11, AD-17, AD-19 |
| I-03 Creating cases on behalf | Not covered by UX-01…42 (UX-25 adds user-raised "Contact support" only) — see Still open | — |
| I-04 Case assignment | UX-30 / FR-ADM-010 — `cases.assign` | AD-09, AD-10, AD-16 |
| I-05 Rates outside changed range | UX-14 / FR-CAT-009 — rates become inactive; impact count before saving | AD-06 |
| I-06 Restricted scope | UX-24 / FR-AUTH-012 | AD-07, AD-12 |
| I-07 Effects on active bookings | UX-23 / FR-TRS-007 — existing continue unless cancelled; always cancelled for safety suspensions | AD-04, AD-05, AD-07, AD-15 |
| I-08 Admin cancellation fee | UX-13 / FR-CAN-008 — fee only if marked customer-caused | AD-08 |
| I-09 Admin chat access | UX-29 / FR-ADM-011 — only through a dispute or complaint case | §0, AD-08, AD-10 |
| I-10 Outcome mapping | UX-22 / FR-DSP-009 — combinable; Refunded if any refund else Completed; rework follow-up booking | AD-11, SP-02 |
| I-11 Nepali catalog text | UX-38 / FR-CAT-010 — Nepali name required to activate | AD-04, AD-05 |
| I-12 Fixed-price activation | UX-39 / FR-CAT-010 — min/max required to activate | AD-05 |
| I-13 Pilot metric data | UX-40 / FR-ADM-013 — first-party product events | AD-13 |
| I-14 Configurable timers | UX-37 / FR-ADM-012 — all timers configurable; new items only | AD-15 |
| I-15 Search terms in URLs | Part 2 — search terms in POST body (`POST /admin/{resource}/search`) | §0, AD-02, AD-07, AD-08, AD-09, AD-17, AD-18 |
| I-16 Staff safeguards | UX-32 / FR-AUTH-014 | AD-16 |
| I-17 Hidden reviews | UX-28 / FR-REV-005 (changed) — excluded from rating, unhide audited, replies moderated | AD-18 |
| I-18 48 h follow-up | UX-31 / FR-DSP-011 — auto-created "Completion follow-up" case | AD-01, AD-08, AD-09, SP-01, SP-02 |
| I-19 Support data scope / chat wording | Part 2 (SP-02 field list adopted) + UX-29 wording aligned | SP-02 |
| I-20 Payouts screens | UX-11 / FR-PAY-015 — new AD-19 | AD-19 |

### Still open
- **OD-03b** — online payment provider (AD-11, AD-15, AD-17 placeholders).
- **OD-04b** — visit/inspection fee amounts, refund/credit, materials, VAT (AD-06 placeholder).
- **OD-06b** — provider/customer penalty rules (AD-11 placeholder).
- **OD-09** — retention periods (AD-15 placeholder).
- **OD-15** — SMS gateway (AD-15 placeholder).
- **I-03 (not an OD)** — SRS §3 lets admins and support raise a case on a user's behalf, but no screen or permission
  for it was decided. Not designed here; needs an owner decision or a Part 2 note.

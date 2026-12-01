# Screen Specifications — Provider & Company Portal

Version 0.2 · 2026-11-30 · **APPROVED by owner (D-038)** · updated for SRS v1.1 / D-029
Components, tokens, status labels (§4), patterns (§5) and the template (§9) come from `DESIGN_SYSTEM.md`.
Related: `SRS.md` v1.1 (§6.3 state machine, §15 amendments), `UX_OPEN_ISSUES.md` (UX-01…UX-42, accepted D-029),
`SCREEN_INVENTORY.md`, `USER_JOURNEYS.md`, `DECISIONS.md` (D-010…D-029).
Shared auth screens A-01…A-06 are specified in a separate file and are only referenced here.

---

## 0. Conventions used in this file
- **Roles:** IW = individual worker · CA = company admin (acting in provider mode) · CM = company member.
  One person holds one provider identity only: individual worker **or** member of one company (D-016, FR-COM-010).
  A CA who completes personal ID verification can also be assigned jobs like a member (FR-COM-016).
- **Channel:** W web · M provider mobile app · W/M both (D-019). Provider job screens P-13…P-16 work on responsive web too (UX-42).
- **Base URL:** all endpoints are under `/api/v1`. Endpoints not in the shared list are marked **(new)**.
- **Status labels:** booking, KYC and payment chips use the provider labels in DESIGN_SYSTEM §4. Job-request statuses
  (Open, Quotes received, Booked, Expired, Cancelled) and quote-version statuses (Submitted, Selected, Not selected,
  Approved, Rejected, Expired, Superseded, Withdrawn) use the labels being added to §4 (UX_OPEN_ISSUES Part 2).
- **Money:** server-calculated; the client never sends totals (FR-QUO-004). Shown with the **Money** component.
- **Dates:** **Date/time** component; Kathmandu time; Nepali mode shows BS with AD in small text (D-024, FR-LOC-003).
- **Language:** all strings from `en`/`ne` translation files; catalog names fall back to English (FR-LOC-001/002).
- **Status-changing actions:** send an idempotency key; optimistic concurrency → 409 handled per §5.2 (NFR-REL-001/002).
- **Offline rule:** cached data may be shown read-only; no money or status change is ever queued offline (§5.2).
- **Photo limits (UX-36):** job request 5, case 5, chat 1 per message, work evidence 10.
- **Restricted / Suspended (FR-AUTH-012):** Restricted providers can log in, view, chat and record payments on active
  bookings, and raise complaints, but cannot accept jobs or quote — those buttons are disabled with the reason and a
  **Banner** links to A-06. Suspended providers see only the A-06 notice, outstanding amounts and "Contact support".
- **Contact support (FR-DSP-010):** every provider can open a general support case not tied to a booking from
  Account → Help, P-09 and A-06: `POST /support-cases` **(new — shared with customer spec)**.
- **Server enforcement:** every visibility rule below is also enforced by the API (NFR-SEC-002/003). Hidden buttons are not authorization.
- **Company isolation:** every company-scoped query is filtered by the caller's company on the server; a record of another
  company returns 404 (never reveals existence) and the attempt is logged (FR-COM-009, US-09).

---

### P-01 "Work with us" — choose Individual / Company
- **Purpose:** Let a logged-in user start a provider application as an individual worker or as a company.
- **Roles / channel:** Any logged-in user without a provider identity; W/M (company path is W-primary).
- **Entry points:** Account menu "Work with us"; customer home footer link; provider app first launch after A-02/A-03; A-04 role switcher when no provider role exists.
- **Layout & components:**
  1. **Top app bar** "Work with us" + back; **Language switcher** in menu.
  2. **Banner** (info) when a pending company invitation exists for this phone: "{Company trade name} invited you to join" + "View invitation" → **P-22** (invitation handling lives there).
  3. Intro text: what providers can do; documents needed (ID front/back + live selfie; companies: registration cert, PAN/VAT cert, authority letter — D-013).
  4. Two selectable **Card**s (radio behaviour): "I work on my own (Individual worker)" / "I represent a registered company (Company)".
  5. **Checkbox** "I am 18 or older" (required; D-025) — only if not already confirmed at A-03; stored with timestamp (FR-AUTH-015).
  6. Primary **Button** "Start application".
  7. If a draft exists: **Card** "Continue your application — Step {n} of 6" + "Continue".
- **Data shown:** existing application (type, status, last saved step) from `GET /provider-applications/me`; pending-invitation flag.
- **Actions:**
  - Start application → `POST /provider-applications` `{type: individual|company}` → Individual: P-02; Company: CO-01.
  - Continue draft → first incomplete step. Existing non-draft application → P-09.
- **Validation:** type and age checkbox required. Server: user already has a provider identity → 409 "You already have a provider account" (D-016). Previously rejected less than 30 days ago → 409 "You can apply again from {date}" (FR-WRK-012).
- **States:**
  - Loading: **Skeleton loader** for cards.
  - Empty: n/a — screen always shows the two options.
  - Error: **Error state** + Retry + correlation ID.
  - Offline: **Offline indicator**; "Start application" disabled with reason "Needs internet".
  - Already provider: screen not shown; goes to P-10 (approved) or P-09.
- **Permissions & privacy:** no company data shown here beyond the invitation banner text.
- **API (draft):** `GET /provider-applications/me`, `POST /provider-applications`.
- **Requirements:** FR-AUTH-006, FR-AUTH-011, FR-AUTH-015, FR-WRK-001, FR-WRK-012, FR-COM-001, FR-COM-010, D-013, D-016, D-025.

**Role differences:** IW → individual path. CA → company path (CO-01, CO-02, then P-04…P-08 in company mode). CM → joins only through an invitation (P-22); cannot choose Individual while a member.

---

### P-02 Personal details
- **Purpose:** Capture the person's identity details for KYC (step 1 of the onboarding form).
- **Roles / channel:** IW, CM (own KYC, D-013), CA when completing personal ID verification to be assignable (FR-COM-016); W/M.
- **Entry points:** P-01 start/continue; P-22 after accepting an invitation (CM); CO-03 "Verify my ID" (CA); P-09 "Fix this".
- **Layout & components:**
  1. **Top app bar** "Personal details" + progress "Step 1 of 6" (IW) / "Step 1 of 2" (CM, CA personal ID) (§5.1).
  2. **Banner** (warning) if ChangesRequested: admin reason text for this step.
  3. Profile photo — **Photo uploader** (single, camera or gallery, crop square). Helper: IW "Shown on your public profile"; CM/CA "Shown to customers on jobs assigned to you".
  4. **Text input** Full name as on ID (required). Helper: "Customers see only your first name and last initial" (FR-WRK-011).
  5. Date of birth — date picker; Nepali mode BS with AD below (D-024). Helper: "You must be 18 or older. We check this against your ID."
  6. Gender — **Radio** (Female / Male / Other / Prefer not to say) — optional.
  7. Home address — **Area picker** (Province → District → Municipality → Ward) + **Text input** street/tole/landmark.
  8. Emergency contact — **Text input** name, **Phone input**, **Select** relationship.
  9. Read-only verified phone with "Phone verified" **Verification label**.
  10. Sticky footer: Secondary "Save draft", Primary "Save and continue".
- **Data shown:** saved draft from `GET /provider-applications/me`; phone from `GET /auth/me`.
- **Actions:**
  - Save and continue → `PUT /provider-applications/me/personal` → P-03. **Toast** "Saved".
  - Save draft → same endpoint, stays on screen.
  - Back with unsaved changes → **Dialog** "Leave without saving?".
- **Validation:** name 2–100 chars (Latin or Devanagari); DOB required, age ≥ 18 (FR-AUTH-011); area must exist in geo data; emergency phone valid Nepal mobile, not own phone; photo JPEG/PNG compressed ≤ 1600 px. Server field errors mapped to fields (§5.1).
- **States:**
  - Loading: form skeleton.
  - Empty: n/a — new form with empty fields.
  - Error: form-level **Banner** + Retry; entered data kept.
  - Offline: banner; Save disabled ("Needs internet — your entries stay on this screen").
  - Locked: Submitted/UnderReview → read-only with **Banner** "Under review — you can't edit now".
  - After approval: changing name or DOB triggers re-review; **Dialog** "This sends your details for review again. You stay bookable while we check." (FR-WRK-010, FR-WRK-012).
- **Permissions & privacy:** DOB, gender, address, emergency contact never public (FR-WRK-011); visible only to the person and KYC admins — never to a company admin (FR-COM-018). Consent notice (NFR-PRV-001).
- **API (draft):** `GET /provider-applications/me`, `PUT /provider-applications/me/personal`, `GET /geo/areas?parentId=`, `POST /uploads`, `GET /auth/me`. CM/CA personal ID uses application type `member` (created in P-22 or from CO-03).
- **Requirements:** FR-WRK-001, FR-WRK-010, FR-WRK-012, FR-AUTH-011, FR-GEO-001, FR-COM-005, FR-COM-016, FR-COM-018, NFR-PRV-001, D-013, D-024, D-025.

**Role differences:** IW → step 1 of 6, then P-03. CM → step 1 of 2 (personal + documents); company sets services/rates/areas (FR-COM-006). CA → only for optional personal ID verification (step 1 of 2); company KYC uses CO-01.

---

### P-03 Identity documents + selfie upload
- **Purpose:** Upload ID (citizenship certificate or national ID, front/back) and a live selfie for admin comparison.
- **Roles / channel:** IW, CM, CA (personal ID, FR-COM-016); W/M (selfie needs a camera; mobile primary).
- **Entry points:** P-02 continue; P-09 "Fix this"; CO-03 reminder deep link (CM).
- **Layout & components:**
  1. **Top app bar** "Identity check" + progress ("Step 2 of 6" IW / "Step 2 of 2" CM, CA).
  2. **Banner** (warning) if ChangesRequested, with admin reason (FR-WRK-008).
  3. Privacy text: "Only verification staff can see these files. Customers and your company can't." + consent **Checkbox** (NFR-PRV-001).
  4. Document type — **Radio**: Citizenship certificate / National ID card.
  5. **Document uploader** with "Front" and "Back" slots (both required); limits shown up front.
  6. Document number **Text input** (required); issue district **Select** (required).
  7. Live selfie — **Photo uploader** camera-only with face guide and "Retake". Web without camera: "Use the provider app or a device with a camera" + QR/deep link.
  8. Tips **Card**: good light, all corners visible, no glare.
  9. Footer: "Save draft" / "Save and continue".
- **Data shown:** upload metadata only; owner thumbnails via short-lived signed links (NFR-SEC-005).
- **Actions:**
  - Upload → `POST /uploads` (private) → `uploadId`.
  - Save and continue → `PUT /provider-applications/me/documents` → IW: P-04; CM/CA: P-08.
- **Validation:** front, back, selfie required; type/size/content checked on server (NFR-SEC-005); selfie from camera capture; number 3–30 chars.
- **States:**
  - Loading: skeleton slots. Empty: empty slots "Add front photo".
  - Upload error: per-slot Retry. Save error: banner + Retry + correlation ID.
  - Offline: banner; uploads and save disabled; uploaded files kept.
  - Locked during review: read-only with status chip.
  - Approved: "ID verified" label; replacing the ID document → **Dialog** "Your new ID must be checked again. You won't receive new jobs until it is approved." (FR-WRK-012).
- **Permissions & privacy:** private storage; owner and audited KYC admins only; company admins never see member ID images or numbers (FR-COM-018). Document numbers never logged (NFR-SEC-006). Retention Depends on OD-09 (neutral text "Kept as required by our privacy policy").
- **API (draft):** `POST /uploads`, `PUT /provider-applications/me/documents`, `GET /provider-applications/me`.
- **Requirements:** FR-WRK-002, FR-WRK-010, FR-WRK-012, FR-COM-005, FR-COM-016, FR-COM-018, FR-TRS-001, NFR-SEC-005, NFR-SEC-006, NFR-PRV-001, NFR-PERF-003, D-013, OD-09.

**Role differences:** IW → step 2 of 6, then P-04. CM and CA (personal) → final data step, then P-08. Company documents are CO-02.

---

### P-04 Services, skills, experience, evidence
- **Purpose:** Choose which catalog services the provider offers, with experience and optional skill evidence.
- **Roles / channel:** IW, CA (company services, FR-COM-006); W/M. Also Account → "My services" after approval.
- **Entry points:** P-03 continue (IW); CO-02 continue (CA); P-09 "Fix this"; Account → Services.
- **Layout & components:**
  1. **Top app bar** "Services" + progress ("Step 3 of 6").
  2. **Banner** for ChangesRequested reason.
  3. Category **Card**s (6 MVP categories) with **Checkbox** per active service and booking-type tag ("Fixed price", "Quote", "Both").
  4. Per selected category: **Select** "Years of experience" (required).
  5. Optional evidence: **Document uploader** "Certificates", **Photo uploader** "Past work photos" (private).
  6. Info: "'Skill checked' is shown only after a separate trade check by our team. Uploading certificates does not add this label." (FR-TRS-001, D-013).
  7. Summary chips; footer Save draft / Save and continue.
- **Data shown:** localised categories/services (fallback English); saved selections.
- **Actions:** onboarding `PUT /provider-applications/me/services` → P-05; approved `PUT /provider/services` → **Toast**. Removing a service with upcoming jobs → **Dialog** "Existing jobs are not affected."
- **Validation:** ≥ 1 service; experience per category; file limits; server rejects inactive services (FR-CAT-007).
- **States:** Loading skeleton cards; Empty "No services are open for sign-up right now" + support link; Error / Offline standard (Save disabled offline); Locked during review.
- **Permissions & privacy:** evidence files never public (FR-WRK-011). CM → 403 "Your company manages services".
- **API (draft):** `GET /catalog/categories`, `GET /catalog/categories/{id}/services`, `PUT /provider-applications/me/services`, `GET/PUT /provider/services`, `POST /uploads`.
- **Requirements:** FR-WRK-003, FR-COM-006, FR-CAT-002, FR-CAT-007, FR-TRS-001, FR-LOC-002, D-013, D-016.

**Role differences:** IW → own services. CA → company services. CM → no access.

---

### P-05 Rates
- **Purpose:** Set the provider's price for each selected fixed-price service within the admin min/max range.
- **Roles / channel:** IW, CA; W/M. Onboarding step and Account → "My rates" (J-W6).
- **Entry points:** P-04 continue; P-09 "Fix this"; Account → Rates; P-18/P-23 "Edit rates"; notification "Update your rate for {service}" (FR-CAT-009).
- **Layout & components:**
  1. **Top app bar** "Your rates" + progress (onboarding).
  2. **Banner** (warning) when any rate is inactive: "Allowed prices changed for {n} services. Update them to get bookings for these services again. Existing bookings keep their price." (FR-CAT-009).
  3. Explainer: "Set your price within the allowed range. Customers see this price before booking." (D-011).
  4. One **Card** per fixed-price service: name; price basis (Fixed / Per unit / Per hour min {n} h / Starting-from + on-site quote) (FR-CAT-003); allowed range "Rs. {min} – Rs. {max}"; **Text input** "Your rate (Rs.)"; rate status chip "Active" / "Inactive — outside new range" (text, not colour only); visit-fee disclosure text (amount Depends on OD-04b); "Platform commission for {category}: {x}%" (D-014).
  5. Quote-only services, read-only: "Price set by quote for each job".
  6. Footer: Save draft / Save and continue, or "Save rates".
- **Data shown:** `GET /catalog/services/{id}` (basis, unit, min/max, fee text), commission %, current rates with active flag from `GET /provider/rates`.
- **Actions:** onboarding `PUT /provider-applications/me/rates` → P-06; approved `PUT /provider/rates` → **Toast** "Rates saved. New rates apply to new bookings only." Fixing an inactive rate re-activates bookability for that service.
- **Validation:** required per fixed-price service; > 0; 2 decimals; both digit sets; client range check; **server rejects out-of-range** (D-011, FR-CAT-004) → "Must be between Rs. {min} and Rs. {max}". Range changed since load → 409/422 → reload ranges, highlight rows.
- **States:**
  - Loading: skeleton rows.
  - Empty: no fixed-price services → "Your services are all priced by quote" + Continue.
  - Error / Offline: standard; Save disabled offline.
  - Inactive rates: banner (above) + affected rows first.
- **Permissions & privacy:** rates are public on the profile (FR-WRK-011). CM: no access.
- **API (draft):** `GET /catalog/services/{id}`, `PUT /provider-applications/me/rates`, `GET/PUT /provider/rates`.
- **Requirements:** FR-WRK-004, FR-CAT-003, FR-CAT-004, FR-CAT-005, FR-CAT-006, FR-CAT-009, FR-COM-006, D-011, D-014, OD-04b.

**Role differences:** IW → own rates. CA → company rates. CM → no access.

---

### P-06 Service areas
- **Purpose:** Choose where the provider works, from admin-enabled reference areas.
- **Roles / channel:** IW, CA; W/M.
- **Entry points:** P-05 continue; P-09 "Fix this"; Account → Areas; P-18/P-23.
- **Layout & components:**
  1. **Top app bar** "Where you work" + progress.
  2. Helper: "You'll get requests only from the wards you choose. Matching is by area, not distance." (D-020).
  3. **Area picker** Province → District → Municipality → Ward with search; Kathmandu, Lalitpur, Bhaktapur at launch (D-021); only enabled areas (FR-GEO-003).
  4. Bulk **Checkbox** "All wards in {municipality}".
  5. Selected list grouped by municipality; ward chips with remove; count.
  6. Footer: Save draft / Save and continue (or "Save areas").
- **Data shown:** `GET /geo/areas?parentId=`; selected area IDs.
- **Actions:** onboarding `PUT /provider-applications/me/areas` → P-07; approved `PUT /provider/areas`. Removing areas with upcoming jobs → Dialog "Existing jobs are not affected."
- **Validation:** ≥ 1 ward; server rejects disabled/unknown areas.
- **States:** Loading skeleton; Empty "No areas are open right now"; Error / Offline standard; area later disabled by admin → chip "Not active now" — no new bookings there, existing ones continue (FR-TRS-007).
- **Permissions & privacy:** public profile shows municipality/ward only (FR-WRK-011). CM: no access.
- **API (draft):** `GET /geo/areas?parentId=`, `PUT /provider-applications/me/areas`, `GET/PUT /provider/areas`.
- **Requirements:** FR-WRK-005, FR-GEO-001, FR-GEO-002, FR-GEO-003, FR-COM-006, FR-TRS-007, D-020, D-021.

**Role differences:** IW → own areas. CA → company areas. CM → no access.

---

### P-07 Weekly availability & days off
- **Purpose:** Set weekly working time slots and days off so only free slots are offered or assignable.
- **Roles / channel:** IW, CA (company hours), CM (own days off); W/M. Bottom nav "Schedule".
- **Entry points:** P-06 continue; P-09 "Fix this"; bottom nav "Schedule"; P-10 empty state "Set your hours".
- **Layout & components:**
  1. **Top app bar** "Working hours" (onboarding with progress) / "Schedule".
  2. **Tabs**: "Weekly hours" · "Days off" (CM sees "Days off" only).
  3. Weekly hours: row per weekday (Sunday first) with **Switch** "Working" and time ranges (30-min steps, "+ Add time range"); "Copy to all days".
  4. Days off: date picker (BS+AD in Nepali mode) for a day or range + optional note; list with remove.
  5. **Banner** when a day off overlaps accepted jobs: "You have 2 jobs on this day. Days off and off-duty never cancel accepted jobs — cancel or ask your company admin separately." (FR-COM-014).
  6. Footer: Save draft / Save and continue, or "Save".
- **Data shown:** `GET /provider/availability` (or draft); days off.
- **Actions:** weekly hours → onboarding `PUT /provider-applications/me/availability` → P-08; approved `PUT /provider/availability`. Add day off → `POST /provider/days-off`; remove → `DELETE /provider/days-off/{id}` **(new)**.
- **Validation:** end after start; no overlaps; ≥ 1 range per week (onboarding); days off not in the past. Concurrent edit → 409 "Your schedule changed on another device. Refresh."
- **States:** Loading skeleton week grid; Empty (Days off) "No days off planned" + "Add day off"; Error / Offline standard (read-only offline).
- **Permissions & privacy:** customers see only derived free slots; CA sees members' days off as "Unavailable" in CO-06 (no notes).
- **API (draft):** `GET/PUT /provider/availability`, `POST /provider/days-off`, `DELETE /provider/days-off/{id}` (new), `PUT /provider-applications/me/availability`.
- **Requirements:** FR-WRK-005, FR-COM-006, FR-COM-014, FR-SRC-002, NFR-REL-002, D-024.

**Role differences:** IW → own hours and days off. CA → company hours and, if personally ID-verified, own days off. CM → own days off only (FR-COM-014); members unavailable on those days can't be assigned.

---

### P-08 Review & submit application
- **Purpose:** Show all application steps for a final check and submit for KYC review.
- **Roles / channel:** IW, CA (company application or personal ID), CM (member KYC); W/M.
- **Entry points:** last onboarding step; P-09 after changes requested ("Resubmit").
- **Layout & components:**
  1. **Top app bar** "Review and submit".
  2. Step checklist — **Card** per step with status text (Complete / Missing) and "Edit":
     - IW: Personal details, Identity documents, Services, Rates, Service areas, Working hours (6).
     - CA company: Company details (CO-01), Business documents (CO-02), Services, Rates, Service areas, Working hours (6).
     - CM / CA personal ID (type `member`): Personal details, Identity documents (2).
  3. Summary per card; document cards show "3 files uploaded" (no previews).
  4. What happens next: "Our team checks your documents. You'll get a notification."
  5. **Checkbox** "I confirm the information is true" + provider agreement/terms link; acceptance stored with terms version and time (FR-AUTH-015, NFR-LEG-001).
  6. Primary **Button** "Submit application" (disabled with reason until complete).
- **Data shown:** `GET /provider-applications/me`.
- **Actions:** Submit → **Dialog** "Submit your application? You can't edit it while it's being reviewed." → `POST /provider-applications/me/submit` → P-09.
- **Validation:** server re-validates all steps (422 with step list); age < 18 blocked.
- **States:** Loading skeleton; Empty n/a; Error banner + Retry; Offline Submit disabled; Conflict (submitted elsewhere) → P-09.
- **Permissions & privacy:** applicant's own data only.
- **API (draft):** `GET /provider-applications/me`, `POST /provider-applications/me/submit`.
- **Requirements:** FR-WRK-006, FR-COM-003, FR-COM-005, FR-COM-016, FR-AUTH-015, NFR-LEG-001, D-013.

**Role differences:** in the checklist above.

---

### P-09 Application / verification status
- **Purpose:** Show KYC status, reasons and next steps; route to fixes when changes are requested.
- **Roles / channel:** IW, CA, CM; W/M.
- **Entry points:** after submit; KYC result notification (FR-NOT-001); app launch while not Approved; Account → "Verification".
- **Layout & components:**
  1. **Top app bar** "Application status".
  2. KYC **Status chip** (§4): Draft / Submitted / UnderReview / ChangesRequested / Approved / Rejected / Suspended.
  3. **Timeline** of application events (Kathmandu time).
  4. State panel:
     - Submitted/UnderReview: "We're checking your documents. You can't receive jobs yet." (FR-WRK-007). Re-review after approval: "You stay bookable while we check" — unless the ID document changed: "New jobs are paused until your new ID is approved." (FR-WRK-012).
     - ChangesRequested: **Banner** with reason per step (FR-WRK-008) + "Fix this" per step → P-08 Resubmit.
     - Approved: labels earned ("Phone verified", "ID verified", "Business verified" for companies; "Skill checked" only if granted, D-013); "Go to jobs" (P-10); CA also "Invite members" (CO-04) and "Verify my ID to take jobs myself" (P-02, FR-COM-016).
     - Rejected: reason; "You can apply again from {date}" (30 days, FR-WRK-012); "Contact support".
     - Suspended / Restricted: **Banner** (danger/warning) with reason where safe (FR-TRS-002) and what is still allowed (FR-AUTH-012); link to A-06.
  5. CM: "Member of {trade name} — you can be assigned jobs after approval" (FR-COM-005).
- **Data shown:** `GET /provider-applications/me`.
- **Actions:** Fix this → step; Go to jobs → P-10; Contact support → general support case (FR-DSP-010).
- **Validation:** n/a.
- **States:** Loading skeleton; Empty → redirect to P-01; Error / Offline standard (offline shows cached status with "Last updated").
- **Permissions & privacy:** reviewer shown only as "Verification team".
- **API (draft):** `GET /provider-applications/me`, `POST /support-cases` (new).
- **Requirements:** FR-WRK-006, FR-WRK-007, FR-WRK-008, FR-WRK-012, FR-COM-003, FR-COM-005, FR-COM-016, FR-TRS-001, FR-TRS-002, FR-AUTH-012, FR-DSP-010, FR-NOT-001, D-013.

**Role differences:** IW/CM → personal labels. CA → company labels, members prompt and optional personal ID. Company suspension blocks all company job actions (server).

---

### P-10 Job inbox & today's jobs (+ off-duty toggle)
- **Purpose:** The provider's home: new requests to answer, today's and upcoming jobs, and the off-duty switch.
- **Roles / channel:** IW, CM (assigned jobs only), CA (company inbox via CO-05; personal jobs if ID-verified and assigned); W/M. Bottom nav "Jobs".
- **Entry points:** app launch (Approved); push "New request" / "Job assigned to you" / "Quote selected — confirm schedule"; bottom nav; P-09.
- **Layout & components:**
  1. **Top app bar** "Jobs" + notifications icon button + **Switch** "On duty / Off duty" (IW and CM — FR-COM-014).
  2. **Banner**s when relevant: offline; off duty ("You won't get new requests (or assignments). Your accepted jobs stay."); restricted/suspended (FR-AUTH-012, A-06); "Commission owed: Rs. X" → P-21 (IW).
  3. **Tabs** (max 4): "New" (count) · "Today" · "Upcoming" · "Past".
  4. **New** tab, sorted by deadline:
     - Fixed-price booking requests: service, area (municipality + ward only), slot, price, chip "New request — respond by {time}" with remaining time in text.
     - Job requests (quote jobs): service, area, preferred window, budget if given, request chip "Open", expiry date; own response status if already answered ("Quote v1 submitted" / "Inspection offer sent").
     - Selected quotes / inspection offers: booking in Requested, chip "New request — respond by {time}", hint "Customer chose your quote — confirm the schedule" (FR-QUO-013) / "Customer chose your inspection offer".
  5. **Today / Upcoming** job **Card**s: time, service, customer first name, area, status chip, next action hint.
  6. **Past**: completed/cancelled/disputed with chip and amount; flag "Visit fee to collect" on cancelled cash bookings with an unpaid visit fee (FR-CAN-007).
  7. Pull-to-refresh (M); realtime refresh when online.
- **Data shown:** `GET /provider/jobs?view=inbox|today|upcoming|past`; duty status from `GET /provider/profile`.
- **Actions:**
  - Tap request → P-11; tap job → P-13.
  - Off-duty toggle → `PUT /provider/duty-status` → Toast. First use **Dialog**: "Off duty stops new requests and assignments. Your accepted jobs stay on your schedule." (FR-COM-014).
- **Validation:** toggle blocked for suspended accounts (403 → banner).
- **States:**
  - Loading: skeleton cards per tab.
  - Empty: New — "No new requests. Check your hours and areas." + "Check schedule" (IW); Today — "No jobs today"; Past — "No past jobs yet".
  - Error: Error state + Retry + correlation ID.
  - Offline: cached Today/Upcoming read-only with "Last updated"; New tab "Connect to see new requests".
  - Expired request: removed from New with Toast "Request expired".
  - Restricted: New items visible, accept/quote disabled with reason (FR-AUTH-012).
  - Not approved: redirect to P-09.
- **Permissions & privacy:** no exact address or customer phone in the inbox (D-017, D-026). CM list filtered server-side to assigned jobs (D-016, NFR-SEC-003).
- **API (draft):** `GET /provider/jobs?view=`, `PUT /provider/duty-status`, `GET /provider/profile`.
- **Requirements:** FR-WRK-007, FR-WRK-009, FR-BKF-003, FR-BKF-004, FR-QUO-002, FR-QUO-012, FR-QUO-013, FR-BKS-005, FR-COM-007, FR-COM-014, FR-CAN-007, FR-PAY-009, FR-AUTH-012, NFR-SEC-003, D-012, D-016, D-017, D-026.

**Role differences:**
- IW: all tabs and duty switch.
- CM: no "New" tab (requests never go to members); Today · Upcoming · Past with assigned jobs; own duty switch (FR-COM-014); no commission banner.
- CA: "Jobs" opens CO-05; if personally ID-verified (FR-COM-016), a "My assigned jobs" filter shows jobs assigned to themself, handled like CM.

---

### P-11 Request detail (accept / reject / quote / inspection offer)
- **Purpose:** Show enough detail about a new request to decide: accept or reject a booking request, confirm the schedule of a selected quote/inspection, or answer a job request with a quote or an inspection offer.
- **Roles / channel:** IW, CA (company requests via CO-05); W/M. Not available to CM.
- **Entry points:** P-10 New tab; push; CO-05 (CA).
- **Layout & components:**
  1. **Top app bar** "New request" + back.
  2. Chip: bookings "New request — respond by {time}" + remaining time text; job requests "Open until {date}" (FR-QUO-011).
  3. Service block: icon, service, booking type, price basis.
  4. Where & when: municipality + ward + area only ("Exact address shown after you accept" — D-026); slot or preferred window (BS+AD in Nepali mode).
  5. Customer: first name, "Phone verified" (no number — D-017).
  6. Description + photo thumbnails (signed links).
  7. Money (by request type):
     - Fixed-price booking: **Price summary** (rate × quantity for per-unit/per-hour, FR-BKF-012; visit fee disclosure, amount Depends on OD-04b; server estimated total; commission % and estimated net, D-014; payment method — "Customer pays after the work is done", D-010).
     - Job request: budget (optional), preferred window.
     - Selected quote (booking Requested): **Quote view** of the selected version, "Confirming means this quote is approved and fixed" (FR-QUO-013).
     - Selected inspection offer (booking Requested): inspection fee and terms you offered.
  8. Sticky action bar:
     - Fixed-price: Primary "Accept" · Secondary "Reject".
     - Job request: Primary "Create quote" (P-12) · Secondary "Offer inspection" · Tertiary "Not interested".
     - Selected quote / inspection offer: Primary "Confirm schedule" · Secondary "Decline".
- **Data shown:** `GET /provider/jobs/{bookingId}` (bookings) or `GET /provider/job-requests/{id}` (job requests).
- **Actions:**
  - Accept (fixed-price) → **Dialog** "Accept this job on {date, time} for Rs. {total}? The slot will be blocked." → `POST /bookings/{id}/accept` → IW: Accepted → P-13; CA: Assigned → CO-06 (assign now or later, at least 2 h before slot — FR-COM-012).
  - Confirm schedule (selected quote) → Dialog "Confirm {date, time}? Quote v{n} for Rs. {total} becomes the approved price." → `POST /bookings/{id}/accept` → QuotationApproved (FR-QUO-013); CA: member assignment as above.
  - Confirm schedule (inspection offer) → `POST /bookings/{id}/accept` → Accepted; flow continues Accepted → WorkerEnRoute → Arrived → Inspection → QuotationPending (FR-QUO-012).
  - Reject / Decline → **Bottom sheet** reason (required; reason list per UX_OPEN_ISSUES Part 2) + optional text → confirm Dialog → `POST /bookings/{id}/reject` → P-10, Toast.
  - Create quote → P-12.
  - Offer inspection → **Bottom sheet**: inspection fee (from service config; amount Depends on OD-04b), terms text, proposed date/time; confirm Dialog "Send inspection offer? If the customer chooses it, a visit is booked and you quote after inspecting." → `POST /job-requests/{id}/inspection-offers` → Toast "Inspection offer sent".
  - Not interested → optional reason → `POST /job-requests/{id}/decline` **(new)**.
- **Validation:** server re-checks approval, restriction/suspension (FR-AUTH-012), eligibility, area, availability, rate active (FR-CAT-009) (FR-BKF-005, FR-WRK-007); expired window → 409/410; one response (quote or inspection offer) per provider per job request.
- **States:**
  - Loading: skeleton. Empty: n/a.
  - Error: Error state; 404 / 403 per §5.2.
  - Offline: read-only; actions disabled ("Needs internet").
  - Conflict: "This job was already accepted by another provider" / "This request has expired" / "The customer chose another provider" → back to inbox (S-2).
  - Expired while open: countdown 0 → actions disabled, chip "Expired".
  - Restricted: actions disabled with reason (FR-AUTH-012).
- **Permissions & privacy:** exact address, map pin and phone hidden until Accepted (D-017, D-026); server returns a redacted address in Requested status. Competitors' quotes/offers never visible.
- **API (draft):** `GET /provider/jobs/{bookingId}`, `GET /provider/job-requests/{id}`, `POST /bookings/{id}/accept`, `POST /bookings/{id}/reject`, `POST /job-requests/{id}/inspection-offers`, `POST /job-requests/{id}/decline` (new).
- **Requirements:** FR-BKF-002…005, FR-BKF-012, FR-QUO-002, FR-QUO-003, FR-QUO-011, FR-QUO-012, FR-QUO-013, FR-COM-007, FR-COM-012, FR-CAT-009, FR-WRK-007, FR-AUTH-012, FR-SRC-006, FR-PAY-008, NFR-REL-001, NFR-REL-002, NFR-SEC-005, D-010, D-012, D-014, D-017, D-026, OD-04b.

**Role differences:** IW → acts for self. CA → acts for the company; accepted/confirmed bookings then need a member (CO-06). CM → no access (403).

---

### P-12 Create / revise quote (line items)
- **Purpose:** Build an itemized quote: v1 for a job request, a quote after inspection, a revision, or an extra-work quote during a job.
- **Roles / channel:** IW, CA; W/M. **CM cannot quote** (D-016) — members flag extra work instead (FR-COM-013).
- **Entry points:** P-11 "Create quote"; P-13 "Send quote" (Inspection), "Send revised quote" (QuotationApproved before work), "Add extra work quote" (InProgress); CO-05 extra-work flag from a member (CA); P-13 when a quote expired.
- **Layout & components:**
  1. **Top app bar** "New quote" / "Quote after inspection" / "Revise quote (v{n+1})" / "Extra work quote".
  2. Context **Card**: service, customer first name, area, reference; revisions show current version collapsed in **Quote view**. Extra work from a member flag (CA): the member's notes and photos shown read-only.
  3. Line items (repeatable): **Select** type (Labour / Materials / Travel / Other), description (required), quantity, unit, unit price; row preview; add/remove row.
  4. Discount (Rs.).
  5. Estimated duration (hours/days).
  6. Valid until — date picker, default today + 7 days, max today + 30 days (FR-QUO-014); BS+AD in Nepali mode.
  7. Terms / notes (counter).
  8. Tax line: Depends on OD-04b — placeholder "Tax: as per policy", hidden until decided (FR-QUO-010).
  9. Materials note: Depends on OD-04b (neutral helper "Describe who buys materials").
  10. Totals panel (**Price summary**) labelled "Preview — final total is calculated by the server".
  11. Revision: "Changed from v{n}" highlights.
  12. Footer: Primary **Button** "Send quote".
- **Data shown:** request/booking context; versions from `GET /bookings/{id}/quotes`.
- **Actions:**
  - Send → **Dialog** "Send quote v{n} for about Rs. {total}? You can't edit it after sending; changes need a new version." → job request: `POST /job-requests/{id}/quotes`; booking (after inspection, revision, extra work): `POST /bookings/{id}/quotes` → Toast "Quote sent. Waiting for customer approval".
  - Resulting status: after inspection or revision → QuotationPending ("Waiting for customer approval"); extra work → booking stays InProgress with "Extra work quote pending" — submitting work is blocked until it is approved, rejected or withdrawn (FR-QUO-015).
  - Withdraw a pending extra-work quote (from P-13 quotes list) → Dialog → `POST /bookings/{id}/quotes/{quoteId}/withdraw` **(new)** → status Withdrawn.
- **Validation:** ≥ 1 line; quantity > 0; unit price ≥ 0; discount ≤ subtotal; validity today…today + 30 days (server enforces, FR-QUO-014); description 2–200 chars. Server calculates totals (FR-QUO-004). Server rejects: request closed/expired, provider not eligible or restricted (FR-AUTH-012), CM caller (403).
- **States:**
  - Loading: context skeleton. Empty: one blank line row.
  - Error: form-level banner, data kept.
  - Offline: Send disabled; data stays on screen.
  - Conflict: "The customer already chose another provider" / "This request expired" → read-only.
  - History: previous versions read-only, statuses Superseded / Expired / Rejected / Withdrawn (FR-QUO-007).
- **Permissions & privacy:** only the quoting provider (IW, or CA of that company) sees its quotes; approved versions immutable (FR-QUO-007).
- **API (draft):** `GET /provider/job-requests/{id}`, `POST /job-requests/{id}/quotes`, `POST /bookings/{id}/quotes`, `GET /bookings/{id}/quotes`, `POST /bookings/{id}/quotes/{quoteId}/withdraw` (new).
- **Requirements:** FR-QUO-003, FR-QUO-004, FR-QUO-006…008, FR-QUO-010, FR-QUO-012, FR-QUO-014, FR-QUO-015, FR-BKF-007, FR-COM-013, FR-AUTH-012, FR-LOC-004, NFR-REL-001, D-016, OD-04b.

**Role differences:** IW → quotes for self. CA → quotes for the company, incl. extra-work quotes raised from a member's flag (FR-COM-013). CM → no access; uses "Flag extra work" on P-13.

---

### P-13 Active job detail (address, customer first name, chat)
- **Purpose:** Single place to run an accepted job: details, address, contact, timeline, quotes and the next status action.
- **Roles / channel:** IW, CM (assigned), CA (company jobs); W/M (UX-42).
- **Entry points:** P-10 Today/Upcoming/Past; push (quote approved, customer cancelled, work confirmed, job assigned/reassigned); CO-05 (CA).
- **Layout & components:**
  1. **Top app bar** "Job #{ref}" + overflow (Report problem / Cancel job → P-20).
  2. **Status chip** (provider label §4) + one-line next step.
  3. Primary next-action **Button** (one per state):
     - Assigned (CA) → "Assign member" (CO-06), deadline "Assign by {slot − 2 h}" (FR-COM-012)
     - Accepted / QuotationApproved (before visit) → "Start travel" (P-14)
     - WorkerEnRoute → "I've arrived — enter code" (P-14)
     - Arrived → "Start work" (fixed price / approved quote) or "Start inspection" (inspection booking) → `POST /bookings/{id}/request-inspection` → Inspection
     - Inspection → "Send quote" (P-12; CA for company jobs)
     - QuotationPending → none ("Waiting for customer approval")
     - QuotationApproved (on site) → "Start work"
     - InProgress → "Submit work" (P-15) — disabled while an extra-work quote is pending, reason "Waiting for the customer to answer the extra work quote" (FR-QUO-015); secondary "Add extra work quote" (IW/CA, P-12) or "Flag extra work" (CM)
     - WorkSubmitted → "Enter completion code" (P-15 step 2) and "Record cash received" (cash jobs, P-16); never a provider "Complete" button
     - Completed + cash not recorded → "Record cash received" (P-16)
     - Cancelled with unpaid cash visit fee → "Record visit fee received" (P-16, FR-CAN-007)
  4. Customer **Card**: first name; phone with call icon only from Accepted until Completed/Cancelled (D-017); "Chat".
     Company jobs: assigned member and CA both see the customer's phone while active; customer sees the member's and the company phone (FR-COM-015).
  5. Address **Card**: full address, ward, landmark, optional map pin "Open in maps" (D-020) — from Accepted (D-026).
  6. Job **Card**: service, quantity, slot (BS+AD), description, customer photos.
  7. Money **Card**: **Price summary** (approved amounts only), payment method, payment status chip; "Pay after the work is done" (D-010).
  8. Quotes: **Quote view** list with version statuses and approvals (FR-QUO-009); pending extra-work quote has "Withdraw" (IW/CA).
  9. **Timeline** (FR-BKS-005).
  10. Chat: side panel on W, separate screen on M; notice "Phone numbers are shared while this booking is active". Read-only immediately after cancellation and 7 days after completion (FR-COMM-001 as changed).
- **Data shown:** `GET /provider/jobs/{bookingId}`, `GET /bookings/{id}/quotes`, `GET /bookings/{id}/messages`.
- **Actions:**
  - Start work → **Dialog** "Start work now?" → `POST /bookings/{id}/start-work` → InProgress.
  - Start inspection → Dialog → `POST /bookings/{id}/request-inspection` → Inspection.
  - Flag extra work (CM) → **Bottom sheet**: notes (required), photos (max 5) → `POST /bookings/{id}/extra-work-flag` → Toast "Your company admin has been asked to send a quote" (FR-COM-013).
  - Chat send / photo (1 per message) → `POST /bookings/{id}/messages`; report message (FR-COMM-003).
  - Other actions → P-12, P-14, P-15, P-16, P-20, CO-06.
- **Validation:** all transitions server-side; illegal ones → 409 with clear message (FR-BKS-004); client never sends a status.
- **States:**
  - Loading: skeleton. Empty: quotes "No quotes on this job"; chat "No messages yet".
  - Error: Error state; 403/404 per §5.2.
  - Offline: cached job read-only (useful on site); status buttons disabled "Needs internet".
  - Conflict: "The customer cancelled this booking" → banner, actions removed.
  - Cancelled / Completed: phone hidden (D-017); chat read-only per above.
  - Disputed: **Banner** "Problem reported — our team will contact you" + case link.
  - Reassigned away (CM): "This job was reassigned by your company" → back to P-10.
- **Permissions & privacy:** address/phone from Accepted only; CM sees assigned jobs only (404 otherwise); CA company jobs only (FR-COM-009).
- **API (draft):** `GET /provider/jobs/{bookingId}`, `POST /bookings/{id}/start-work`, `POST /bookings/{id}/request-inspection`, `POST /bookings/{id}/extra-work-flag`, `GET /bookings/{id}/quotes`, `GET/POST /bookings/{id}/messages`, `POST /uploads`.
- **Requirements:** FR-BKS-001…005, FR-BKF-006…009, FR-BKF-013, FR-QUO-009, FR-QUO-012, FR-QUO-015, FR-COMM-001…003, FR-COM-007, FR-COM-012, FR-COM-013, FR-COM-015, FR-CAN-007, FR-PAY-016, NFR-PRV-003, D-015, D-017, D-020, D-026.

**Role differences:** IW → all actions. CM → status actions on assigned jobs; "Flag extra work" instead of quoting; no cancel; money card without commission/net. CA → full company view incl. assigned member; can quote, withdraw, cancel, assign/reassign; status actions only on jobs assigned to themself (if ID-verified).

---

### P-14 Start travel / arrival OTP entry
- **Purpose:** Mark travel start and confirm arrival by entering the customer's arrival code.
- **Roles / channel:** IW, CM (assigned), CA when assigned to themself; W/M (mobile primary, responsive web — UX-42).
- **Entry points:** P-13 next-action button; reminder push before slot.
- **Layout & components:**
  1. **Top app bar** "On the way" / "Arrival".
  2. Step 1 (Accepted / QuotationApproved): job summary (time, address, first name, call/chat); "When you tap Start travel, the customer is told you are on the way. After this, the customer pays the visit fee if they cancel." (D-012); Primary "Start travel".
  3. Step 2 (WorkerEnRoute): "Ask {first name} for the 6-digit arrival code" + **OTP input** (purpose title "Arrival code"); attempts-left text; Primary "Confirm arrival".
  4. Tertiary "Customer can't find the code?" → explanation + chat/call.
  5. After slot start + 30 min grace (FR-CAN-004): Tertiary "Customer not here?" → P-20 (no-show report).
- **Data shown:** `GET /provider/jobs/{bookingId}`.
- **Actions:**
  - Start travel → **Dialog** → `POST /bookings/{id}/start-travel` → WorkerEnRoute.
  - Confirm arrival → `POST /bookings/{id}/verify-arrival` `{code}` → Arrived → P-13, announcement "Arrival confirmed".
- **Validation:** 6 digits (both digit sets); server checks purpose = arrival (completion code rejected), expiry 5 min, 5 attempts (FR-AUTH-002); messages "Wrong code — {n} tries left", "Code expired — ask the customer to refresh it", "Too many tries — ask the customer for a new code".
- **States:** Loading skeleton/button spinner; Empty n/a; inline OTP error; Offline buttons disabled, code never stored; Conflict "The customer cancelled" → P-13.
- **Permissions & privacy:** arrival code never shown to the provider and never logged (NFR-SEC-006); only the assigned person can call these endpoints.
- **API (draft):** `POST /bookings/{id}/start-travel`, `POST /bookings/{id}/verify-arrival`, `GET /provider/jobs/{bookingId}`.
- **Requirements:** FR-BKF-006, FR-AUTH-002, FR-CAN-003, FR-CAN-004, FR-BKS-001, NFR-REL-001, NFR-SEC-006, D-012, D-026, UX-42.

**Role differences:** IW and CM identical (CM assigned only). CA → only when assigned to themself; otherwise sees status in P-13/CO-05.

---

### P-15 Submit work & completion code
- **Purpose:** Submit completion evidence, then optionally enter the customer's completion code on site.
- **Roles / channel:** IW, CM (assigned), CA when assigned to themself; W/M (UX-42).
- **Entry points:** P-13 "Submit work" (InProgress) / "Enter completion code" (WorkSubmitted).
- **Layout & components:**
  1. **Top app bar** "Submit work".
  2. Approved scope **Card**: service/quote + approved extra-work quotes.
  3. Blocking **Banner** if an extra-work quote is pending: "The customer must approve or reject the extra work quote first, or you can withdraw it." + link to quotes (FR-QUO-015); Submit disabled.
  4. Step 1 — **Photo uploader** "Photos of finished work" (max 10, UX-36; compressed on device) + **Text input** notes.
  5. Step 2 (after WorkSubmitted) — "Ask {first name} to check the work. They can confirm in their app or read you their completion code." + **OTP input** (purpose title "Completion code") + Primary "Confirm with code" (FR-BKF-013).
  6. Rule text: "Only the customer can confirm the job — in their app or by giving you their code."
- **Data shown:** booking + quotes from `GET /provider/jobs/{bookingId}`.
- **Actions:**
  - Submit → **Dialog** "Submit work for {first name} to check? You can't change the evidence after submitting." → `POST /bookings/{id}/submit-work` `{photoUploadIds[], notes}` → WorkSubmitted → step 2.
  - Confirm with code → `POST /bookings/{id}/verify-completion` `{code}` **(new)** → Completed (counts as the customer's confirmation) → P-13; cash jobs prompt P-16.
  - Skip code → P-13 "Waiting for customer confirmation".
- **Validation:** ≥ 1 photo or notes ≥ 10 chars (FR-BKF-008); ≤ 10 photos; server rejects submit while an extra-work quote is pending (FR-QUO-015). Code: purpose = completion (arrival code rejected), expiry/attempts per FR-AUTH-002.
- **States:** Loading per-photo progress / button spinner; Empty uploader "Add photos"; Error per-photo retry, submit banner; Offline Submit/Confirm disabled, photos kept; Conflict (status changed, e.g. customer already confirmed in app) → refresh to Completed.
- **Permissions & privacy:** photos private; visible to customer, provider side, admins/support on cases (NFR-SEC-005). Completion code never logged or displayed to the provider.
- **API (draft):** `POST /uploads`, `POST /bookings/{id}/submit-work`, `POST /bookings/{id}/verify-completion` (new).
- **Requirements:** FR-BKF-008, FR-BKF-009, FR-BKF-010, FR-BKF-013, FR-QUO-015, FR-AUTH-002, FR-DSP-004, NFR-PERF-003, NFR-SEC-005, D-015, UX-36, UX-42.

**Role differences:** IW and CM identical. CA → only when assigned to themself; otherwise read-only evidence in P-13.

---

### P-16 Record cash received
- **Purpose:** Record cash received for a job (from WorkSubmitted) or for a visit fee on a cancelled booking.
- **Roles / channel:** IW, CM (assigned), CA when assigned to themself; W/M (UX-42).
- **Entry points:** P-13 at WorkSubmitted/Completed (cash method) or Cancelled with unpaid cash visit fee; P-15 after completion code; push "Record cash".
- **Layout & components:**
  1. **Top app bar** "Cash received" / "Visit fee received".
  2. **Price summary**: amount due (server) — job: service, approved extras, visit fee; cancellation: visit fee only.
  3. **Text input** "Amount received (Rs.)" (empty — type the real amount).
  4. Info: job — "The customer confirms this amount when they confirm completion. Differences are checked by our team." (FR-PAY-002, FR-PAY-016); visit fee — "Recording this clears the customer's unpaid fee." (FR-CAN-007). IW: "Commission on cash jobs ({x}%) is added to what you owe" (D-014).
  5. Primary "Record cash".
- **Data shown:** `GET /provider/jobs/{bookingId}` (amount due, payment status, fee status).
- **Actions:** Record → **Dialog** "Record Rs. {amount} received from {first name}?" → job: `POST /bookings/{id}/cash/record`; visit fee: `POST /bookings/{id}/cancellation-fee/cash/record` → payment chip Pending → Paid or Cash mismatch.
- **Validation:** amount > 0, 2 decimals; one record per item (409); job: payment method Cash and status WorkSubmitted or later (FR-PAY-016); visit fee: booking Cancelled with an unpaid fee. Amount ≠ due → warning "Different from the amount due (Rs. X). Continue?" (allowed; mismatch flagged, S-6).
- **States:** Loading spinner; Empty n/a; Error banner + Retry (idempotent); Offline disabled ("Money actions need internet"); Already recorded → read-only; Mismatch → **Banner** "Customer confirmed Rs. X. Our team will review." (no penalty, FR-TRS-004).
- **Permissions & privacy:** assigned person or IW only; CA sees outcome; ledger append-only (FR-PAY-007).
- **API (draft):** `POST /bookings/{id}/cash/record`, `POST /bookings/{id}/cancellation-fee/cash/record`, `GET /provider/jobs/{bookingId}`.
- **Requirements:** FR-PAY-002, FR-PAY-007, FR-PAY-009, FR-PAY-016, FR-CAN-007, FR-TRS-004, NFR-REL-001, D-014, UX-42.

**Role differences:** IW → records, sees commission note. CM → records only, no commission info (D-016). CA → records only when assigned to themself; sees cash status in CO-05/CO-07.

---

### P-17 Earnings
- **Purpose:** Show per-booking earnings: gross, commission, net, payment and payout status.
- **Roles / channel:** IW; W/M. Bottom nav "Earnings". (Company: CO-07. Payout account, payout history and commission owed: P-21.)
- **Entry points:** bottom nav; payout notification.
- **Layout & components:**
  1. **Top app bar** "Earnings" + link "Payout details" (P-21).
  2. Period filter: **Segmented control** This week · Last week · This month · Custom (BS+AD in Nepali mode).
  3. Summary **Card**s: Gross · Commission · Net · Cash commission owed (→ P-21) · Next weekly payout (D-014).
  4. Job rows: date, service, ref, method (Cash/Online), gross, commission (%), net, payment chip (Pending / Paid / Verified / Failed / Refunded / Cash mismatch), payout status (Pending / Included in payout {date} / On hold — dispute / Recovered — refund).
  5. **Banner** when a booking is Disputed: "Payout for this job is paused until the problem is resolved." (FR-DSP-003).
  6. Refunds on cash jobs appear as a deduction row "Refund recovered from payout" (FR-PAY-014).
- **Data shown:** `GET /provider/earnings/summary`, `GET /provider/earnings?from=&to=`.
- **Actions:** change period → reload; row → P-13 (read-only).
- **Validation:** range ≤ 1 year; from ≤ to.
- **States:** Loading skeleton; Empty "No earnings in this period" + change period; Error standard; Offline cached read-only with "Last updated".
- **Permissions & privacy:** own records only; CM 403 (D-016); commission rule at booking time (FR-PAY-008).
- **API (draft):** `GET /provider/earnings/summary`, `GET /provider/earnings?from=&to=`.
- **Requirements:** FR-PAY-008, FR-PAY-009, FR-PAY-011, FR-PAY-014, FR-PAY-015, FR-DSP-003, FR-LOC-003, FR-LOC-004, D-014, D-016.

**Role differences:** IW → full screen. CM → hidden; direct link → 403 "Your company manages earnings". CA → CO-07.

---

### P-18 Provider profile & public preview
- **Purpose:** Manage the individual worker's profile and see exactly what customers see.
- **Roles / channel:** IW; CM (limited account settings); W/M. Bottom nav "Account". (Company public profile: P-23.)
- **Entry points:** Account tab; P-09 Approved.
- **Layout & components:**
  1. **Top app bar** "My profile" + **Segmented control** "Edit" · "Public view".
  2. Edit mode — **Card**s with "Edit": photo + display name (first name + last initial public, FR-WRK-011); Services → P-04; Rates → P-05 (inactive-rate warning, FR-CAT-009); Areas → P-06; Schedule → P-07; verification labels with explanation (FR-TRS-001); identity data → P-02/P-03 with note "You stay bookable during re-review unless you change your ID document" (FR-WRK-012); language and notification settings; Reviews → P-19; Payout details → P-21; Help → Contact support (FR-DSP-010).
  3. Public view — customer-facing **Provider card** and profile as C-07: photo, display name, type tag, services, rates, areas, labels, rating ("New" if < 3 reviews, D-022; hidden reviews excluded, FR-REV-005), completed jobs, member since. Banner "This is what customers see. Phone, documents and address are never shown."
- **Data shown:** `GET /provider/profile` (+ services, rates, areas).
- **Actions:** edit section → screen; profile basics → `PUT /provider/profile`; identity change → Dialog per FR-WRK-012.
- **Validation:** photo rules as P-02.
- **States:** Loading skeleton; Empty n/a (initials avatar if no photo); Error / Offline standard (offline read-only).
- **Permissions & privacy:** public view never shows phone, documents, DOB or full address (FR-WRK-011, FR-SRC-006).
- **API (draft):** `GET/PUT /provider/profile`, `GET /provider/services`, `GET /provider/rates`, `GET /provider/areas`.
- **Requirements:** FR-WRK-010, FR-WRK-011, FR-WRK-012, FR-CAT-009, FR-TRS-001, FR-SRC-006, FR-REV-005, FR-DSP-010, FR-LOC-001, D-022.

**Role differences:** IW → full screen. CA → P-23 (company) plus own account settings. CM → photo, language, notifications, days off/duty (P-07), "Reviews of my jobs" (P-24), Help; no public provider profile of their own.

---

### P-19 Reviews received (reply)
- **Purpose:** List reviews received and post one public reply per review.
- **Roles / channel:** IW, CA; W/M. (Members: P-24.)
- **Entry points:** P-18 / P-23; push "New review".
- **Layout & components:**
  1. **Top app bar** "Reviews".
  2. Rating summary: average (or "New" if < 3 reviews), count, distribution — hidden reviews excluded (FR-REV-005).
  3. Rows: stars (text "4 of 5 stars"), comment, customer first name, date, service; CA: "Done by {member name}" (internal, FR-REV-006); reply block with status or Tertiary "Reply".
  4. Reply **Bottom sheet**: **Text input** (counter); note "Your reply is public, can't be changed, and follows our content rules."
- **Data shown:** `GET /provider/reviews` (paged).
- **Actions:** Reply → Dialog → `POST /provider/reviews/{id}/reply`.
- **Validation:** 1 reply per review (409); 2–500 chars.
- **States:** Loading skeleton; Empty "No reviews yet"; Error standard; Offline read-only, Reply disabled; Hidden review → "This review was hidden by our team" (not counted); Hidden reply → "Your reply was hidden by our team" with reason where given (replies moderated like reviews, FR-REV-005).
- **Permissions & privacy:** customer first name only; member attribution visible to CA only.
- **API (draft):** `GET /provider/reviews`, `POST /provider/reviews/{id}/reply`.
- **Requirements:** FR-REV-001, FR-REV-004, FR-REV-005, FR-REV-006, D-022.

**Role differences:** IW → own reviews. CA → company reviews with member attribution; replies as the company. CM → P-24 (read-only).

---

### P-20 Provider cancel / report problem
- **Purpose:** Let a provider cancel a booking where allowed, or report a problem / no-show with evidence.
- **Roles / channel:** IW, CA (cancel and report); CM report via company (see role differences); W/M.
- **Entry points:** P-13 overflow; P-14 "Customer not here?"; CO-05 / CO-03 (CA, member deactivation).
- **Layout & components:**
  1. **Top app bar** "Cancel job" / "Report a problem" (**Segmented control** when both allowed).
  2. Cancel mode:
     - Only in Requested, Assigned, Accepted, WorkerEnRoute, Arrived, Inspection, QuotationPending, QuotationApproved (§6.3).
     - Reason **Radio** (required; list per UX_OPEN_ISSUES Part 2) + optional text.
     - Consequence: "Provider cancellations are recorded and reviewed. Penalties apply only after review." (D-012); details Depends on OD-06b. Company reason "Member deactivated / unavailable" → "No penalty applies; the customer is notified." (FR-COM-017). CA tip: "You can reassign to another member before travel starts instead" → CO-06.
     - Danger **Button** "Cancel job".
  3. InProgress / WorkSubmitted: cancel hidden; **Banner** "You can't cancel now. Report a problem instead." (D-026).
  4. Report mode: **Select** category (no-show, safety, payment, other — Part 2 list), description (required), **Photo uploader** (max 5, UX-36). No-show only after slot start + 30 min (FR-CAN-004).
  5. "Our team replies within 4 support hours (9:00–18:00 daily)." (D-023).
- **Data shown:** booking status, slot, first name from `GET /provider/jobs/{bookingId}`.
- **Actions:**
  - Cancel → **Dialog** "Cancel this job for {first name}? This can't be undone." → `POST /bookings/{id}/cancel` `{reasonCode, note}` → Cancelled; chat read-only, phones hidden.
  - Report → Dialog → `POST /bookings/{id}/report-problem` → case; Toast; P-13 case banner.
- **Validation:** reason required; description 10–1000; photos ≤ 5; server enforces allowed statuses (409 "This job can't be cancelled now"). Restricted providers may still report (FR-AUTH-012).
- **States:** Loading; Empty n/a; Error banner + Retry; Offline disabled; Conflict (customer already cancelled) → refresh.
- **Permissions & privacy:** IW own jobs; CA company jobs; evidence can't be deleted (FR-DSP-004).
- **API (draft):** `POST /bookings/{id}/cancel`, `POST /bookings/{id}/report-problem`, `POST /uploads`, `GET /provider/jobs/{bookingId}`.
- **Requirements:** FR-CAN-001…004, FR-COM-017, FR-DSP-001, FR-DSP-004, FR-DSP-008, FR-TRS-003, FR-AUTH-012, D-012, D-023, D-026, OD-06b.

**Role differences:** IW → cancel + report. CA → cancel + report for company jobs; no-penalty reason for member deactivation/unavailability. CM → cannot cancel or open booking complaints (§3 "via company"); menu shows "Tell my company admin" (chat/notify) and "Contact support" (general case, FR-DSP-010).

---

### P-21 Payout details
- **Purpose:** Manage the payout account, see weekly payout history and commission owed on cash jobs.
- **Roles / channel:** IW, CA (company payout account); W/M (CA: W).
- **Entry points:** P-17 "Payout details" / "Cash commission owed"; P-10 commission banner; CO-07 (CA); P-18 Account.
- **Layout & components:**
  1. **Top app bar** "Payout details".
  2. Payout account **Card**: type (Bank account / Wallet — wallet provider Depends on OD-03b), account holder name, bank/wallet name, account number masked "•••• 4821", status. "Edit" / "Add payout account" (Primary when missing).
  3. Edit form (**Bottom sheet** / page): account type **Radio**; holder name; bank **Select** or wallet name; account/wallet number **Text input**; branch (bank). Note "Payouts are sent weekly to this account." (D-014). The user types these themselves; no prefill.
  4. Commission owed **Card**: total owed on cash jobs, list of cash jobs with commission, "Deducted from your online earnings or settled weekly" (D-014, FR-PAY-009); settlement records from admin (date, amount, reference) (FR-PAY-015).
  5. Payout history list: week, gross online earnings, deductions (cash commission, refunds recovered — FR-PAY-014), net paid, status (Pending / Paid / On hold), reference.
  6. **Banner** when no account: "Add a payout account to receive weekly payouts."
- **Data shown:** `GET /provider/payout-account`, `GET /provider/payouts`, `GET /provider/earnings/summary` (commission owed).
- **Actions:** Save account → **Dialog** "Save payout account ending {last 4}? Future payouts go to this account." → `PUT /provider/payout-account` → Toast. Payout row → detail sheet with included bookings.
- **Validation:** all fields required; account number digits only, length per bank (server); holder name should match the verified provider/legal company name — mismatch is shown as a warning for admin review (server flag), not blocked.
- **States:** Loading skeleton; Empty — no account (banner) / "No payouts yet" / "No commission owed"; Error standard; Offline read-only, Save disabled.
- **Permissions & privacy:** account number masked after save; full number never returned to the client after save and never logged (NFR-SEC-006); CM 403 (D-016); CA company account only (FR-COM-009). Changes audited.
- **API (draft):** `GET/PUT /provider/payout-account`, `GET /provider/payouts`, `GET /provider/earnings/summary`.
- **Requirements:** FR-PAY-009, FR-PAY-011, FR-PAY-014, FR-PAY-015, FR-COM-009, NFR-SEC-006, D-014, D-016, OD-03b.

**Role differences:** IW → own account. CA → company payout account and company payouts. CM → no access.

---

### P-22 Accept company invitation
- **Purpose:** Let an invited person review and accept a company's invitation and start their member ID check.
- **Roles / channel:** Invited user (future CM); W/M.
- **Entry points:** invitation SMS deep link `/invite/{token}` (after A-01/A-02 if not logged in); P-01 invitation banner.
- **Layout & components:**
  1. **Top app bar** "Company invitation".
  2. **Card**: company trade name and logo, "Business verified" label if earned, invited on / expires on (7 days, FR-COM-017).
  3. "What this means" list: "You'll see only jobs your company assigns to you." · "You can't quote or see company earnings." · "You can't work as an individual worker at the same time." (D-016) · "You need to complete your own ID check before you get jobs." (FR-COM-005) · "Your company can't see your ID documents." (FR-COM-018).
  4. Primary "Accept invitation" · Tertiary "Not now".
- **Data shown:** `GET /company/invitations/{token}` **(new)** — trade name, logo, expiry, status.
- **Actions:** Accept → **Dialog** "Join {trade name} as a member?" → `POST /company/invitations/{token}/accept` → member application (type `member`) created → P-02 (Step 1 of 2). Not now → back (invitation stays until expiry).
- **Validation:** token single-use and bound to the invited phone (server); expired/cancelled → 410/404; user already an individual worker or another company's member → 409 (D-016).
- **States:**
  - Loading skeleton. Empty n/a.
  - Expired / cancelled: **Empty state** "This invitation has expired. Ask the company to send a new one."
  - Wrong phone: "This invitation was sent to a different number." (no company detail revealed).
  - Conflict (already a provider): "You're registered as an individual worker. A person can't be both. Contact support." Accept disabled; Contact support (FR-DSP-010).
  - Error / Offline standard (Accept disabled offline).
- **Permissions & privacy:** shows only public company info; no member or company records exposed.
- **API (draft):** `GET /company/invitations/{token}` (new), `POST /company/invitations/{token}/accept`.
- **Requirements:** FR-COM-004, FR-COM-005, FR-COM-010, FR-COM-017, FR-COM-018, FR-DSP-010, D-016.

**Role differences:** only for invited users; IW and existing members see the conflict state.

---

### P-23 Company public profile preview
- **Purpose:** Show the company admin exactly what customers see about the company, with links to edit each part.
- **Roles / channel:** CA; W/M (W primary).
- **Entry points:** Company nav "Public profile"; P-09 Approved; CO-01 "Preview".
- **Layout & components:**
  1. **Top app bar** "Company profile" + **Segmented control** "Edit" · "Public view".
  2. Edit mode **Card**s: Company details → CO-01; Services → P-04; Rates → P-05 (inactive-rate warning, FR-CAT-009); Areas → P-06; Hours → P-07; Reviews → P-19.
  3. Public view: **Provider card** and profile as C-07 — logo, trade name, "Company" tag, labels ("Phone verified", "Business verified"; "Skill checked" only if granted), services, rates, areas, rating ("New" if < 3 reviews; hidden reviews excluded), completed jobs, member since. Banner "Customers see your company phone and the assigned member's phone only during an active booking (FR-COM-015). Registration numbers and documents are never shown."
- **Data shown:** `GET /company/profile` (public projection), provider services/rates/areas.
- **Actions:** edit links only.
- **Validation:** n/a.
- **States:** Loading skeleton; Empty n/a (initials avatar if no logo); Error / Offline standard.
- **Permissions & privacy:** CA of this company only (FR-COM-009); members don't see it.
- **API (draft):** `GET /company/profile`, `GET /provider/services`, `GET /provider/rates`, `GET /provider/areas`.
- **Requirements:** FR-WRK-011, FR-COM-001, FR-COM-006, FR-COM-009, FR-COM-015, FR-CAT-009, FR-TRS-001, FR-REV-005, FR-SRC-006, D-022.

**Role differences:** CA only.

---

### P-24 Reviews of my jobs
- **Purpose:** Let a company member see reviews of the jobs they did (reviews count for the company).
- **Roles / channel:** CM; CA personally assigned (optional filter); W/M.
- **Entry points:** P-18 Account (CM) "Reviews of my jobs"; push "New review on your job".
- **Layout & components:**
  1. **Top app bar** "Reviews of my jobs".
  2. Summary: count and average of reviews on own jobs, note "These reviews count for {trade name}." (FR-REV-006).
  3. Rows: stars (text), comment, customer first name, date, service, company reply if any. No reply action.
- **Data shown:** `GET /provider/reviews` — for CM the server returns only reviews linked to the member's own jobs.
- **Actions:** row → P-13 (past job, read-only).
- **Validation:** n/a.
- **States:** Loading skeleton; Empty "No reviews on your jobs yet"; Error standard; Offline cached read-only; hidden reviews omitted.
- **Permissions & privacy:** member sees only own jobs' reviews (NFR-SEC-003); company reply is public; no company totals shown.
- **API (draft):** `GET /provider/reviews`.
- **Requirements:** FR-REV-004, FR-REV-005, FR-REV-006, NFR-SEC-003, D-016.

**Role differences:** CM → read-only. CA → uses P-19.

---

## Company portal

### CO-01 Company details
- **Purpose:** Capture the company's legal and contact details (first company onboarding step; later editable).
- **Roles / channel:** CA; W.
- **Entry points:** P-01 "Company"; P-09 "Fix this"; Company → "Company profile"; P-23.
- **Layout & components:**
  1. **Top app bar** "Company details" + "Step 1 of 6".
  2. **Banner** for ChangesRequested reason.
  3. Two-column form at `md`+: legal name, trade name (public), registration number, PAN/VAT number (all required); logo **Photo uploader** (optional, public).
  4. Office address: **Area picker** + street/landmark.
  5. Contact: company **Phone input** (shown to customers on active company bookings, FR-COM-015), optional email.
  6. Representative: name, designation, **Phone input** (defaults to logged-in phone); note "An authority letter is needed next" (D-013).
  7. Footer: Save draft / Save and continue; "Preview" → P-23 (approved).
- **Data shown:** `GET /provider-applications/me` (type company) or `GET /company/profile`.
- **Actions:** onboarding `PUT /provider-applications/me/company` → CO-02; approved `PUT /company/profile` — legal name, registration or PAN changes trigger re-review (FR-COM-003, FR-WRK-010); company stays bookable during re-review (FR-WRK-012) — Dialog explains.
- **Validation:** required fields; PAN format hint (server is source of truth); registration/PAN uniqueness → 409 "Already registered. Contact support."
- **States:** Loading skeleton; Empty n/a; Error / Offline standard; Locked during review.
- **Permissions & privacy:** public: trade name, logo, services, areas, rating. Not public: legal/registration/PAN numbers, representative phone. Company phone only during active bookings. Own company only (FR-COM-009).
- **API (draft):** `POST /provider-applications` (type company), `PUT /provider-applications/me/company`, `GET/PUT /company/profile`, `GET /geo/areas?parentId=`, `POST /uploads`.
- **Requirements:** FR-COM-001, FR-COM-003, FR-COM-009, FR-COM-015, FR-GEO-001, FR-WRK-010, FR-WRK-012, D-013.

---

### CO-02 Business documents & authority letter
- **Purpose:** Upload the registration certificate, PAN/VAT certificate and the representative's authority letter.
- **Roles / channel:** CA; W.
- **Entry points:** CO-01 continue; P-09 "Fix this".
- **Layout & components:**
  1. **Top app bar** "Business documents" + "Step 2 of 6".
  2. **Banner** for ChangesRequested reason.
  3. Privacy note + consent **Checkbox** (NFR-PRV-001).
  4. Three **Document uploader** slots (required; PDF/JPEG/PNG): Registration certificate · PAN/VAT certificate · Authority letter.
  5. Info: "'Business verified' appears only after our team checks these documents." (FR-TRS-001).
  6. Footer: Save draft / Save and continue → P-04 (company mode).
- **Data shown:** upload metadata only (company documents only — FR-COM-018).
- **Actions:** upload → `POST /uploads`; save → `PUT /provider-applications/me/company-documents`.
- **Validation:** all three required; type/size/content checked server-side (NFR-SEC-005).
- **States:** Loading skeleton; Empty slots "Add file"; per-file error + Retry; Offline disabled; Locked during review.
- **Permissions & privacy:** private storage; CA and audited KYC admins only. Retention Depends on OD-09.
- **API (draft):** `POST /uploads`, `PUT /provider-applications/me/company-documents`, `GET /provider-applications/me`.
- **Requirements:** FR-COM-002, FR-COM-003, FR-COM-018, FR-TRS-001, NFR-SEC-005, NFR-PRV-001, D-013, OD-09.

---

### CO-03 Members list (status, KYC, deactivate)
- **Purpose:** See company members and invitations with status and KYC, and deactivate members.
- **Roles / channel:** CA; W (table; list rows at `sm`).
- **Entry points:** Company nav "Members"; P-09 "Invite members"; member KYC notifications.
- **Layout & components:**
  1. Title "Members" + Primary "Invite member" (CO-04).
  2. **Tabs**: All · Active · Pending KYC · Invited · Deactivated.
  3. **Table**: name (or phone for invitations), phone (masked for invitations), KYC chip, account status, availability (On duty / Off duty / Day off today — FR-COM-014), "Can be assigned" (KYC Approved + active), upcoming jobs, completed jobs, joined date; invitations "Expires {date}" (7 days).
  4. "You (company admin)" row: personal ID status; "Verify my ID to take jobs myself" → P-02 (FR-COM-016).
  5. Row actions: "Deactivate" (Danger) · "Cancel invitation" · "Resend".
  6. Member side panel: name, phone, KYC status and admin reason if ChangesRequested (no documents — FR-COM-018), upcoming assigned jobs, completed count, rating on their jobs.
- **Data shown:** `GET /company/members` (members + invitations).
- **Actions:**
  - Deactivate → **Dialog** with required reason: "Deactivate {name}? They lose access immediately. Past jobs stay." If upcoming jobs exist, the dialog lists them, each with "Reassign" (before WorkerEnRoute → CO-06) or "Cancel (no penalty, customer notified)" (P-20); deactivation completes once each job is handled (FR-COM-017, FR-COM-008) → `POST /company/members/{id}/deactivate`.
  - Cancel invitation → Dialog → `DELETE /company/invitations/{id}`.
  - Resend → CO-04 prefilled.
- **Validation:** cannot deactivate self (disabled with reason).
- **States:** Loading skeleton; Empty "No members yet. Invite your staff." + Invite; Error standard; Offline read-only; Conflict (already deactivated) → refresh.
- **Permissions & privacy:** own company only (FR-COM-009); no member ID images/numbers (FR-COM-018).
- **API (draft):** `GET /company/members`, `POST /company/members/{id}/deactivate`, `DELETE /company/invitations/{id}`, `POST /bookings/{id}/reassign`.
- **Requirements:** FR-COM-004, FR-COM-005, FR-COM-008, FR-COM-009, FR-COM-014, FR-COM-016, FR-COM-017, FR-COM-018, FR-WRK-008, NFR-SEC-003.

---

### CO-04 Invite member
- **Purpose:** Invite a staff member by phone number.
- **Roles / channel:** CA; W (Dialog; full page at `sm`).
- **Entry points:** CO-03 "Invite member" / "Resend".
- **Layout & components:**
  1. **Dialog** "Invite a member".
  2. **Phone input** (required); name (optional, for your list).
  3. Info: "They get an SMS link, log in with OTP and complete their own ID check. You can assign jobs after we approve their ID." (FR-COM-004/005) · "A person can be a member of only one company and can't also work as an individual worker." (D-016) · "The invitation expires in 7 days." (FR-COM-017).
  4. Primary "Send invitation"; Tertiary "Cancel".
- **Data shown:** form only.
- **Actions:** Send → `POST /company/invitations` → Toast → CO-03 Invited tab. SMS gateway Depends on OD-15.
- **Validation:** valid Nepal mobile, not own; active invitation exists → 409 "Already invited"; person is an individual worker or another company's member → generic 409 "This person can't be invited. Ask them to contact support." (no company revealed, FR-COM-009); rate-limited (NFR-SEC-007).
- **States:** Loading spinner; Empty n/a; Error inline/banner; Offline Send disabled.
- **Permissions & privacy:** invitee sees only public company info (P-22).
- **API (draft):** `POST /company/invitations`.
- **Requirements:** FR-COM-004, FR-COM-005, FR-COM-009, FR-COM-010, FR-COM-017, NFR-SEC-007, D-016, OD-15.

---

### CO-05 Company job inbox
- **Purpose:** Company admin's view of requests and jobs: respond, quote, assign, reassign and track.
- **Roles / channel:** CA; W/M (W table; M list like P-10).
- **Entry points:** Company nav "Jobs"; push "New request for {trade name}" / "Assign a member by {time}" / "Extra work flagged by {member}".
- **Layout & components:**
  1. Title "Company jobs" + **Tabs** New · Needs action · Active · Past; filters (date, service, member, status).
  2. **Table**: ref, service, type, area (ward only until accepted), slot (BS+AD), status chip, assigned member, amount, payment status.
  3. "Needs action" tab:
     - Unassigned jobs (Assigned, or QuotationApproved/Accepted company bookings without a member) with deadline "Assign by {slot − 2 h}" and remaining time in text; overdue rows flagged "Assignment overdue — admins alerted" (FR-COM-012). Primary "Assign" (CO-06).
     - Extra-work flags from members: notes/photos preview + Primary "Create extra-work quote" (P-12) (FR-COM-013).
     - Cash visit fees still to collect on cancelled bookings (FR-CAN-007).
  4. Row actions (Active, before WorkerEnRoute): "Reassign" (CO-06, FR-COM-017).
  5. Row click → P-11 (New) or P-13 (company view).
- **Data shown:** `GET /company/jobs?view=new|needs-action|active|past`.
- **Actions:** Accept/Reject/Confirm schedule/Quote/Offer inspection → P-11/P-12; Assign/Reassign → CO-06; Cancel/Report → P-20.
- **Validation:** server checks company approval and restriction/suspension (FR-AUTH-012) before accept/quote.
- **States:** Loading skeleton; Empty per tab ("No new requests" / "Nothing needs your action" / "No active jobs"); Error standard; Offline read-only; Conflict (two admins act at once) → "Already accepted/assigned" (S-2).
- **Permissions & privacy:** own company only (FR-COM-009); address/phone only after acceptance (D-017, D-026).
- **API (draft):** `GET /company/jobs?view=`, plus P-11/P-12/P-13 endpoints.
- **Requirements:** FR-COM-007, FR-COM-009, FR-COM-012, FR-COM-013, FR-COM-017, FR-BKF-004, FR-BKF-005, FR-QUO-002, FR-QUO-004, FR-QUO-012, FR-QUO-013, FR-CAN-007, FR-BKS-005, FR-AUTH-012, D-012, D-016, D-017, D-026.

---

### CO-06 Assign member to job
- **Purpose:** Choose one approved, available member for a company job, or reassign before travel starts.
- **Roles / channel:** CA; W/M (Dialog / Bottom sheet).
- **Entry points:** P-11 Accept/Confirm (CA); CO-05 "Assign"/"Reassign"; CO-03 deactivation dialog.
- **Layout & components:**
  1. Header: job summary (service, slot, area) + "Assign by {slot − 2 h}" (FR-COM-012).
  2. Member list (**Radio** rows): photo, name, KYC chip, jobs that day, clash warning. Includes "You" if CA is personally ID-verified (FR-COM-016).
  3. Ineligible members disabled with reason text: "ID not approved yet" (FR-COM-005), "Off duty", "Day off", "Has a job at this time", "Deactivated" (FR-COM-014).
  4. Reassign mode: current member shown; note "The current member is told the job was reassigned. Allowed until travel starts." (FR-COM-017).
  5. Info: "The customer sees {trade name}, the member's first name and phone, and the company phone while the booking is active." (FR-COM-015).
  6. Primary "Assign {name}" / "Reassign to {name}".
- **Data shown:** `GET /company/members` (eligibility computed server-side).
- **Actions:** Assign → **Dialog** "Assign {name} to this job on {date}?" → `POST /bookings/{id}/assign` `{memberId}` → Assigned → Accepted (Confirmed) for fixed-price; quotation/inspection bookings keep their status with a member set. Reassign → Dialog → `POST /bookings/{id}/reassign` `{memberId}`. Member(s) and customer notified.
- **Validation:** server: same company, KYC Approved, active, on duty, no day off, no clash (concurrency-safe, NFR-REL-002); reassign only before WorkerEnRoute (409 otherwise).
- **States:** Loading skeleton; Empty "No members can take this job" + "Invite member" / "Cancel job" (P-20; normal provider-cancel review applies unless the cause is a member deactivation, FR-COM-017); Error standard; Offline disabled; Conflict "Assigned by another admin" / "Travel already started" → refresh.
- **Permissions & privacy:** own members only; member sees job only after assignment (D-016).
- **API (draft):** `GET /company/members`, `POST /bookings/{id}/assign`, `POST /bookings/{id}/reassign`.
- **Requirements:** FR-COM-005, FR-COM-007, FR-COM-009, FR-COM-012, FR-COM-014, FR-COM-015, FR-COM-016, FR-COM-017, FR-BKS-003, NFR-REL-002, D-016, D-026.

---

### CO-07 Company earnings & reports
- **Purpose:** Company-wide earnings per booking and simple company reports.
- **Roles / channel:** CA; W.
- **Entry points:** Company nav "Earnings & reports"; payout notification.
- **Layout & components:**
  1. Title + period filter (BS+AD in Nepali mode) + link "Payout details" (P-21, company account).
  2. Summary **Card**s: Gross · Commission · Net · Cash commission owed · Next weekly payout (D-014).
  3. **Tabs**: Bookings · Reports.
  4. Bookings table: date, ref, service, member, method, gross, commission, net, payment chip, payout status (On hold when Disputed — FR-DSP-003; refund recovered — FR-PAY-014).
  5. Reports: jobs completed by member, cancellations by company, average rating, acceptance/assignment times ("Co reports only", §3). CSV export not specified for companies — hidden in MVP.
- **Data shown:** `GET /company/earnings?from=&to=`, `GET /company/reports?from=&to=`.
- **Actions:** filter; row → P-13 (read-only); payouts → P-21.
- **Validation:** range rules as P-17.
- **States:** Loading skeleton; Empty "No earnings in this period"; Error standard; Offline cached read-only.
- **Permissions & privacy:** CA only; members never (D-016); company-isolated (FR-COM-009).
- **API (draft):** `GET /company/earnings`, `GET /company/reports`.
- **Requirements:** FR-PAY-008, FR-PAY-009, FR-PAY-011, FR-PAY-014, FR-PAY-015, FR-DSP-003, FR-COM-009, FR-LOC-003, FR-LOC-004, D-014, D-016.

---

## Coverage

| Screen | Requirements |
|---|---|
| P-01 | FR-AUTH-006, FR-AUTH-011, FR-AUTH-015, FR-WRK-001, FR-WRK-012, FR-COM-001, FR-COM-010, D-013, D-016, D-025 |
| P-02 | FR-WRK-001, FR-WRK-010, FR-WRK-012, FR-AUTH-011, FR-GEO-001, FR-COM-005, FR-COM-016, FR-COM-018, NFR-PRV-001, D-024, D-025 |
| P-03 | FR-WRK-002, FR-WRK-010, FR-WRK-012, FR-COM-005, FR-COM-016, FR-COM-018, FR-TRS-001, NFR-SEC-005/006, NFR-PRV-001, NFR-PERF-003, D-013 |
| P-04 | FR-WRK-003, FR-COM-006, FR-CAT-002, FR-CAT-007, FR-TRS-001, FR-LOC-002 |
| P-05 | FR-WRK-004, FR-CAT-003…006, FR-CAT-009, FR-COM-006, D-011, D-014 |
| P-06 | FR-WRK-005, FR-GEO-001…003, FR-COM-006, FR-TRS-007, D-020, D-021 |
| P-07 | FR-WRK-005, FR-COM-006, FR-COM-014, FR-SRC-002, NFR-REL-002 |
| P-08 | FR-WRK-006, FR-COM-003, FR-COM-005, FR-COM-016, FR-AUTH-015, NFR-LEG-001 |
| P-09 | FR-WRK-006…008, FR-WRK-012, FR-COM-003, FR-COM-005, FR-COM-016, FR-TRS-001/002, FR-AUTH-012, FR-DSP-010, FR-NOT-001 |
| P-10 | FR-WRK-007, FR-WRK-009, FR-BKF-003/004, FR-QUO-002, FR-QUO-012, FR-QUO-013, FR-COM-007, FR-COM-014, FR-CAN-007, FR-PAY-009, FR-AUTH-012, D-016 |
| P-11 | FR-BKF-002…005, FR-BKF-012, FR-QUO-002/003/011/012/013, FR-COM-007, FR-COM-012, FR-CAT-009, FR-AUTH-012, FR-SRC-006, D-012, D-017, D-026 |
| P-12 | FR-QUO-003, FR-QUO-004, FR-QUO-006…008, FR-QUO-010, FR-QUO-012, FR-QUO-014, FR-QUO-015, FR-BKF-007, FR-COM-013, D-016 |
| P-13 | FR-BKS-001…005, FR-BKF-006…009, FR-BKF-013, FR-QUO-009, FR-QUO-012, FR-QUO-015, FR-COMM-001…003, FR-COM-012/013/015, FR-CAN-007, FR-PAY-016, NFR-PRV-003, D-015, D-017 |
| P-14 | FR-BKF-006, FR-AUTH-002, FR-CAN-003/004, NFR-SEC-006, D-012 |
| P-15 | FR-BKF-008…010, FR-BKF-013, FR-QUO-015, FR-AUTH-002, FR-DSP-004, NFR-PERF-003, D-015 |
| P-16 | FR-PAY-002, FR-PAY-007, FR-PAY-009, FR-PAY-016, FR-CAN-007, FR-TRS-004, D-014 |
| P-17 | FR-PAY-008, FR-PAY-009, FR-PAY-011, FR-PAY-014, FR-PAY-015, FR-DSP-003, D-014, D-016 |
| P-18 | FR-WRK-010…012, FR-CAT-009, FR-TRS-001, FR-SRC-006, FR-REV-005, FR-DSP-010, FR-LOC-001, D-022 |
| P-19 | FR-REV-001, FR-REV-004…006, D-022 |
| P-20 | FR-CAN-001…004, FR-COM-017, FR-DSP-001, FR-DSP-004, FR-DSP-008, FR-DSP-010, FR-TRS-003, FR-AUTH-012, D-012, D-023, D-026 |
| P-21 | FR-PAY-009, FR-PAY-011, FR-PAY-014, FR-PAY-015, FR-COM-009, NFR-SEC-006, D-014, D-016 |
| P-22 | FR-COM-004, FR-COM-005, FR-COM-010, FR-COM-017, FR-COM-018, FR-DSP-010, D-016 |
| P-23 | FR-WRK-011, FR-COM-001, FR-COM-006, FR-COM-009, FR-COM-015, FR-CAT-009, FR-TRS-001, FR-REV-005, FR-SRC-006, D-022 |
| P-24 | FR-REV-004…006, NFR-SEC-003, D-016 |
| CO-01 | FR-COM-001, FR-COM-003, FR-COM-009, FR-COM-015, FR-GEO-001, FR-WRK-010, FR-WRK-012, D-013 |
| CO-02 | FR-COM-002, FR-COM-003, FR-COM-018, FR-TRS-001, NFR-SEC-005, NFR-PRV-001, D-013 |
| CO-03 | FR-COM-004, FR-COM-005, FR-COM-008, FR-COM-009, FR-COM-014, FR-COM-016…018 |
| CO-04 | FR-COM-004, FR-COM-005, FR-COM-009, FR-COM-010, FR-COM-017, NFR-SEC-007, D-016 |
| CO-05 | FR-COM-007, FR-COM-009, FR-COM-012, FR-COM-013, FR-COM-017, FR-BKF-004/005, FR-QUO-002/004/012/013, FR-CAN-007, FR-AUTH-012, D-017, D-026 |
| CO-06 | FR-COM-005, FR-COM-007, FR-COM-009, FR-COM-012, FR-COM-014…017, FR-BKS-003, NFR-REL-002, D-016 |
| CO-07 | FR-PAY-008, FR-PAY-009, FR-PAY-011, FR-PAY-014, FR-PAY-015, FR-DSP-003, FR-COM-009, D-014, D-016 |

Cross-cutting on every screen: FR-LOC-001…004, FR-AUTH-012, NFR-USE-001/002, NFR-ACC-001/002, NFR-SEC-002/003.

---

## Resolved issues
Issues reported in v0.1 of this file (source tag P-n in `UX_OPEN_ISSUES.md`) and where they were resolved.

| # | v0.1 issue | Resolved by | Applied in |
|---|---|---|---|
| 1 | Member application type missing | Part 2 (type `member`) | P-02, P-08, P-22 |
| 2 | No invitation-accept screen | Part 2 (inventory) | P-22 (P-01 points to it) |
| 3 | Inspection before quoting had no state/endpoint | UX-01 (FR-QUO-012), `inspection-offers` | P-11, P-13, P-12 |
| 4 | Assignment on company quote jobs; extra-work quotes by members | UX-15, UX-16 | P-11, P-13, CO-05, CO-06 |
| 5 | No deadline to assign a member | UX-15 (≥ 2 h before slot) | P-11, CO-05, CO-06 |
| 6 | Member availability / off-duty | UX-17 | P-07, P-10, CO-03, CO-06 |
| 7 | Off-duty effect on accepted jobs | UX-17 | P-07, P-10 |
| 8 | Phone visibility on company jobs | UX-18 (FR-COM-015) | P-13, CO-01, CO-06, P-23 |
| 9 | Payout setup and cash-commission settlement | UX-11 (FR-PAY-015) | P-21, P-17, CO-07 |
| 10 | Timing of cash recording | UX-12 (FR-PAY-016) | P-13, P-16 |
| 11 | P-14/15/16 mobile-only | UX-42 | P-14, P-15, P-16 |
| 12 | Company public profile; member reviews | Part 2 (inventory) | P-23, P-24 |
| 13 | Company admin doing jobs | UX-19 (FR-COM-016) | P-02, P-03, P-09, CO-03, CO-06 |
| 14 | Bookable during re-review; re-apply | UX-27 (FR-WRK-012) | P-01, P-02, P-03, P-09, P-18, CO-01 |
| 15 | Company admin access to member IDs | UX-21 (FR-COM-018) | P-02, P-03, CO-02, CO-03, P-22 |
| 16 | Member has no channel to report problems | UX-25 (FR-DSP-010) | P-20, §0 Contact support |
| 17 | Quote validity default/max | UX-05 (FR-QUO-014) — fee amounts stay OD-04b | P-12 |
| 18 | Missing §4 labels for job requests/quotes | Part 2 (DESIGN_SYSTEM §4) | §0, P-10, P-12 |
| 19 | Inventory P-11 roles | Part 2 (inventory) | P-11 |
| 20 | Reason lists undefined | Part 2 (reason lists) | P-11, P-20 |
| 21 | Submit work with a pending extra-work quote | UX-04 (FR-QUO-015) | P-12, P-13, P-15 |
| 22 | Days-off removal endpoint | Part 2 (endpoint unification, M03) | P-07 (`DELETE /provider/days-off/{id}` kept as new) |
| 23 | Invitation expiry; deactivation with upcoming jobs | UX-20 (FR-COM-017) | CO-03, CO-04, CO-06, P-20, P-22 |

Also applied: UX-02 (P-11 confirm schedule → QuotationApproved), UX-03 (P-15 completion code), UX-08 (P-16 visit fee),
UX-14 (P-05 inactive rates), UX-24 (§0, P-09, P-10, P-11), UX-28 (P-19 reply moderation), UX-35 (P-13 chat), UX-36 (P-15 photo limit).

### Still open
- **OD-01** brand name — affects app name/logo tokens only.
- **OD-03b** payment provider — wallet payout option on P-21; online payment wording.
- **OD-04b** visit/inspection fee amounts, materials, VAT on quotes — P-05, P-11, P-12, P-13.
- **OD-06b** quote rejected after inspection; provider cancellation penalties — P-20 (and P-13 QuotationPending outcome).
- **OD-09** retention of documents/photos/chat — P-03, CO-02.
- **OD-15** SMS gateway — CO-04 invitations.

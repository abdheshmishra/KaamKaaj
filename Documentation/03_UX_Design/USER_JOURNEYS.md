# User Journeys — Worker Marketplace

Version 0.1 DRAFT · 2026-11-30 · Phase 1 (M01)
Each journey lists its steps with the screen IDs from `SCREEN_INVENTORY.md` and the SRS requirements it covers.
Channel: **W** = web, **M** = mobile app, **W/M** = both.

---

## Customer journeys

### J-C1 First-time customer: sign up and set up an address (W/M)
1. Opens the app or website → Welcome / language choice (`C-01`).
2. Enters phone number → receives OTP → enters OTP (`A-01`, `A-02`).
3. Enters name → profile created (`A-03`).
4. Adds first address: area picker, ward, landmark, optional map pin (`C-11`).
Covers: FR-AUTH-001…003, FR-CUS-001…003. Failure paths: wrong OTP, expired OTP, rate limit reached, area outside pilot.

### J-C2 Book a fixed-price service (W/M)
1. Home → category (`C-02`, `C-03`) → service detail with price basis (`C-04`).
2. Chooses address and date/time slot (`C-05`).
3. Describes the issue, adds photos (optional) (`C-05`).
4. Sees eligible providers, filters/sorts (`C-06`) → opens a provider profile (`C-07`).
5. Reviews price summary, terms, payment method → submits (`C-08`).
6. Waits for acceptance; booking detail shows timeline (`C-15`).
7. Gets "worker on the way" → shows arrival OTP to worker (`C-15`).
8. If an extra-work quote arrives → reviews and approves/rejects (`C-17`).
9. Gets "work submitted" → inspects → confirms with completion OTP or reports a problem (`C-18`).
10. Pays (cash confirm or online) → receipt (`C-19`, `C-20`).
11. Leaves a review (`C-21`).
Covers: FR-SRC, FR-BKF, FR-QUO-007, FR-PAY, FR-REV. Failure paths: no providers available, provider rejects/timeout, slot taken, payment fails, problem reported.

### J-C3 Request quotes for a custom job (W/M)
1. Home → "Get quotes" → job request form: service, description, photos, address, time window, budget (`C-09`).
2. Submits → request status page showing quotes as they arrive (`C-10`).
3. If a provider requests an inspection → sees fee and terms → accepts or declines (`C-17`).
4. Compares quotes side by side (`C-16`) → selects one.
5. Provider confirms → approves final quote version (`C-17`).
6. Continues as J-C2 steps 7–11.
Covers: FR-QUO-001…011. Failure paths: no quotes received, quote expired, request expired.

### J-C4 Cancel a booking (W/M)
1. Booking detail (`C-15`) → Cancel → sees any fee that applies and why → picks reason → confirms (`C-22`).
Covers: FR-CAN-001…003.

### J-C5 Report a problem / complaint (W/M)
1. From booking detail or completion screen → "Report a problem" → category, description, photos (`C-23`).
2. Tracks the case status and messages from support (`C-24`).
Covers: FR-DSP-001…007.

### J-C6 Manage profile, addresses, notifications, language (W/M)
Screens `C-12`, `C-11`, `C-13`, `C-14`. Covers FR-CUS, FR-NOT-005, FR-LOC-001, FR-AUTH-010.

---

## Individual worker journeys

### J-W1 Sign up and get verified (M primary, W)
1. Login (`A-01`, `A-02`) → "Work with us" → choose Individual or Company (`P-01`).
2. Personal details (`P-02`) → ID documents + selfie (`P-03`) → services, skills, experience (`P-04`).
3. Rates (`P-05`) → service areas (`P-06`) → weekly availability (`P-07`).
4. Reviews and submits application (`P-08`) → status page: Submitted / Under review / Changes requested / Approved / Rejected with reason (`P-09`).
Covers: FR-WRK-001…008. Failure paths: bad file type/size, changes requested.

### J-W2 Receive and accept a booking (M/W)
1. Push notification → job inbox (`P-10`) → request detail: service, area (exact address hidden until accepted, D-026), time, price, photos (`P-11`).
2. Accept or reject with reason before the response window ends.
Covers: FR-BKF-004/005.

### J-W3 Quote on a custom job (M/W)
1. Job inbox → open request (`P-11`) → request inspection (with fee) or create quote (`P-12`): line items, discount, validity, terms.
2. Submits → waits for selection; can submit a new version if asked.
Covers: FR-QUO-003…008.

### J-W4 Do the job (M primary)
1. Today's jobs (`P-10`) → job detail with address and chat (`P-13`).
2. "Start travel" → "I've arrived" → enter customer's arrival OTP (`P-14`).
3. Start work → if extra work needed, create extra-work quote (`P-12`).
4. Submit work: photos, notes (`P-15`) → wait for customer confirmation.
5. Cash: record amount received (`P-16`).
Covers: FR-BKF-006…009, FR-PAY-002.

### J-W5 Earnings (M/W)
1. Earnings screen: per-booking gross, commission, net, payment and payout status; cash commission owed (`P-17`).
Covers: FR-PAY-011.

### J-W6 Manage availability, areas, rates, off-duty (M/W)
Screens `P-05`, `P-06`, `P-07`, toggle on `P-10`. Covers FR-WRK-004/005/009.

---

## Company journeys

### J-CO1 Register a company (W primary)
1. Login → "Work with us" → Company (`P-01`).
2. Company details (`CO-01`) → business documents + authority letter (`CO-02`) → services/rates/areas/availability (`P-04`…`P-07` in company mode) → submit → status (`P-09`).
Covers: FR-COM-001…003.

### J-CO2 Invite and manage members (W)
1. Members list (`CO-03`) → invite by phone (`CO-04`) → member accepts via OTP and completes their KYC (`A-01`, `A-02`, `P-03`).
2. Deactivate a member (`CO-03`).
Covers: FR-COM-004/005/008.

### J-CO3 Accept a job and assign a member (W/M)
1. Company job inbox (`CO-05`) → accept → choose an approved, available member (`CO-06`).
2. Member gets the job in their app and follows J-W4.
Covers: FR-COM-007.

### J-CO4 Company earnings and reports (W)
Screen `CO-07`. Covers FR-PAY-011 (company scope).

---

## Admin and support journeys

### J-AD1 Review KYC (W)
1. Dashboard (`AD-01`) → KYC queue (`AD-02`) → application detail with documents via time-limited links (`AD-03`).
2. Approve / reject / request changes with reason.
Covers: FR-ADM-002, FR-WRK-006/008.

### J-AD2 Manage catalog and pricing (W)
Categories (`AD-04`) → services (`AD-05`) → pricing/commission rules (`AD-06`). Covers FR-CAT-001…006.

### J-AD3 Resolve a dispute (W)
1. Disputes list (`AD-09`) → dispute detail: timeline, quotes, approvals, chat, photos, payments, support notes (`AD-10`).
2. Choose resolution with reason → refund approval if needed (`AD-11`).
Covers: FR-DSP-003…007, FR-PAY-010.

### J-AD4 Restrict an account / fraud flag (W)
User detail (`AD-07`) → restrict/suspend with reason; fraud flags (`AD-12`). Covers FR-TRS-002/004.

### J-AD5 Reports, audit, settings, staff (W)
`AD-13` reports, `AD-14` audit log, `AD-15` settings & pilot areas, `AD-16` staff & permissions.

### J-SP1 Support agent handles a case (W)
1. My cases (`SP-01`) → case detail with limited booking/customer info, internal notes (`SP-02`).
2. Request info from parties → recommend resolution → escalate to admin.
Covers: FR-ADM-006, FR-DSP-006.

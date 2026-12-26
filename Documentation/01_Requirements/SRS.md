# Software Requirements Specification — Worker Marketplace

| Item | Value |
|---|---|
| Version | 1.3 — APPROVED 2026-11-30 (v1.2 + API-work answers, §16, D-035) |
| Date | 2026-11-30 |
| Phase | Phase 1 — Requirements and UX design (M01) |
| Source baseline | `00_Project_Baseline/WorkerMarketplace_Project_Roadmap_and_Progress_Tracker.pdf` v1.0 |
| Status | APPROVED. Remaining open items (§13.2) are resolved later via DECISIONS.md before the phase that needs them. |

**How to read this document**
- Requirements come from the approved baseline or from decisions recorded on 2026-11-30 (`DECISIONS.md` D-010…D-026).
  Items marked [PROPOSED] in v0.1 were all accepted (D-026); the markers have been removed.
- Items that depend on an unresolved business question point to **OD-nn** in §13.
- Priority: **M** = MVP (needed for the Kathmandu pilot), **L** = later (after the pilot).
- IDs are permanent. Do not renumber; mark removed requirements as `WITHDRAWN`.

---

## 1. Introduction

### 1.1 Purpose
This SRS defines what the Worker Marketplace must do for its first release (the MVP pilot in the
Kathmandu Valley). It is the basis for the UX screen specifications, database schema, API contracts and test
cases.

### 1.2 Product summary
A trusted service marketplace that connects customers with verified individual tradespeople and registered
service companies. Customers discover, compare, book, communicate, approve quotations, pay and review.
Providers manage skills, availability, jobs and earnings. Administrators manage verification, safety,
disputes, payments and operations.

### 1.3 Goals
| ID | Goal | Measured by (pilot metric) |
|---|---|---|
| G-1 | Customers can reliably find an available, verified provider | Search-to-booking conversion; acceptance rate and time |
| G-2 | Prices are transparent and never change without customer approval | Quote approval rate; quote-to-final-price variance; disputes about price |
| G-3 | Providers receive worthwhile, fairly managed work | Provider earnings; provider retention; completion rate |
| G-4 | Problems are handled fairly and traceably | Complaint/dispute rate; time to resolution |
| G-5 | Money records are correct | Payment success; refund and reconciliation exception rates |

### 1.4 Scope
**In MVP scope**
- Customer, individual worker, company administrator, company member, administrator and support agent roles.
- Six service categories: Plumbing, Electrical, Carpentry, Painting, Cleaning, Masonry.
- Fixed-price bookings and quotation-based custom jobs.
- Cash payment records and one authorized online payment provider (D-010).
- Customer web, worker web/company portal, admin web, and Android/iOS customer + provider apps from one codebase (D-019).
- The whole Kathmandu Valley (Kathmandu, Lalitpur, Bhaktapur districts) (D-021).

**Out of MVP scope** — see §12.

### 1.5 Definitions
| Term | Meaning |
|---|---|
| Provider | An individual worker **or** a company that delivers services |
| Company member | A worker employed by or affiliated with a company, acting only on jobs the company assigns |
| Fixed-price service | A catalog service with a price basis defined in advance (fixed amount, per unit, per hour, etc.) |
| Quotation job | A custom job where providers submit itemized quotes and the customer chooses one |
| Quote version | An immutable snapshot of a quotation. Any change creates a new version |
| Arrival OTP | One-time code the customer gives the provider to confirm arrival at the job site |
| Completion OTP | One-time code the customer gives to confirm the work is complete |
| KYC | Identity/business document review done by an administrator |
| Verification label | A badge that describes exactly which checks were completed (e.g. "ID verified") |

### 1.6 References
- Baseline PDF v1.0 (29 Nov 2026), sections 1–4.
- `PROJECT_CONTEXT.md`, `DECISIONS.md`.

---

## 2. Users and personas

### 2.1 Personas
| Persona | Description | Main needs | Key worries |
|---|---|---|---|
| **Sita — homeowner (customer)** | 38, lives in Lalitpur, uses a smartphone daily, pays with eSewa or cash | Fast fix for a leak; know the price before the work starts; trust the person entering her home | Overcharging, no-shows, unsafe strangers |
| **Ramesh — office manager (customer)** | Books cleaning and electrical work for a small office; needs receipts | Quotes he can compare; invoices/receipts | Unclear scope, tax/receipt handling |
| **Hari — independent plumber (individual worker)** | 30, 8 years of experience, Android phone, limited time for paperwork | Steady nearby jobs; simple onboarding; fair cancellation rules; quick payment | Customers cancelling after travel; disputes; commission size |
| **Gita — company admin** | Runs a cleaning company with 12 staff | Receive jobs as a company; assign staff; see company earnings | Staff seeing data they shouldn't; reputation |
| **Bikash — company member** | Cleaner employed by Gita's company | See only jobs assigned to him; update job status | Complex apps |
| **Anita — platform administrator** | Operations staff | Review KYC quickly; manage catalog; resolve disputes; see reports | Fraud, audit gaps |
| **Suman — support agent** | Handles customer/provider tickets | See only the case details he needs; escalate | Too little or too much access |

### 2.2 User environment
- Mostly mobile users; mobile data can be slow or unreliable. Many providers use mid-range Android devices.
- English and Nepali (Devanagari) are both required (FR-LOC).
- Time zone Asia/Kathmandu (UTC+05:45). Currency NPR.

---

## 3. Roles and permission matrix

Legend: ✔ allowed · Own = only own records · Co = only own company's records · Asg = only assigned
records · ✖ not allowed · Aud = allowed and audited.

| Capability | Customer | Individual worker | Company admin | Company member | Admin | Support agent |
|---|---|---|---|---|---|---|
| Register / log in with phone OTP | ✔ | ✔ | ✔ | ✔ (by invitation) | ✔ (provisioned) | ✔ (provisioned) |
| Manage own profile & addresses | Own | Own | Own | Own | Own | Own |
| Browse catalog & search providers | ✔ | ✔ | ✔ | ✖ | ✔ | ✔ |
| Create booking / quotation request | ✔ | ✖ | ✖ | ✖ | ✖ | ✖ |
| Accept / reject booking | ✖ | Own (if approved) | Co | ✖ | ✖ | ✖ |
| Submit / revise quotation | ✖ | Own | Co | ✖ (D-016) | ✖ | ✖ |
| Approve quotation | Own | ✖ | ✖ | ✖ | ✖ | ✖ |
| Assign job to member | ✖ | ✖ | Co | ✖ | ✖ | ✖ |
| Update job status (en route, arrived, work submitted) | ✖ | Own | Co | Asg | ✖ | ✖ |
| Confirm completion | Own | ✖ | ✖ | ✖ | ✖ | ✖ |
| Cancel booking | Own | Own | Co | ✖ | Aud | ✖ (escalate) |
| Message the other party on a booking | Own | Own | Co | Asg | ✖ | Read only, assigned dispute case (Aud) |
| Pay / record payment | Own | Cash receipt on Own | Co | Asg (cash receipt) | Aud | ✖ |
| Review provider | Own (eligible) | ✖ | ✖ | ✖ | Moderate (Aud) | ✖ |
| Raise complaint / dispute | Own | Own | Co | ✖ (via company) | ✔ | ✔ on behalf (Aud) |
| Upload KYC documents | ✖ | Own | Co | Own | ✖ | ✖ |
| View KYC documents | ✖ | Own | Co | Own | Aud | ✖ |
| Approve / reject KYC | ✖ | ✖ | ✖ | ✖ | Aud | ✖ |
| Manage categories/services/pricing rules | ✖ | ✖ | ✖ | ✖ | Aud | ✖ |
| View earnings | ✖ | Own | Co | ✖ (D-016) | Aud | ✖ |
| Manage company members | ✖ | ✖ | Co | ✖ | Aud | ✖ |
| Restrict / suspend accounts | ✖ | ✖ | ✖ (only remove members) | ✖ | Aud | ✖ |
| Resolve dispute / issue refund | ✖ | ✖ | ✖ | ✖ | Aud | ✖ (recommend only) |
| View audit logs & reports | ✖ | ✖ | Co reports only | ✖ | ✔ | ✖ |
| View support cases | Own | Own | Co | ✖ | ✔ | Asg |
 Administrator permissions are split into finer permissions (e.g. `kyc.review`,
`catalog.manage`, `disputes.resolve`, `refunds.approve`, `users.restrict`, `reports.view`) so least privilege
can be applied to individual admin staff (NFR-SEC-004).

---

## 4. Functional requirements

### 4.1 Identity and access (FR-AUTH)
| ID | Requirement | Pri |
|---|---|---|
| FR-AUTH-001 | Users register and log in with a Nepal mobile number verified by an SMS OTP. | M |
| FR-AUTH-002 | OTPs expire (default 5 min, configurable), allow limited attempts (default 5), are stored hashed, and can be used only once, for one stated purpose (login, arrival, completion, phone change). | M |
| FR-AUTH-003 | OTP sending is rate-limited per phone number, per device and per IP. | M |
| FR-AUTH-004 | Sessions use a short-lived access token and a rotating refresh token. Reusing a refresh token revokes that token family. | M |
| FR-AUTH-005 | A user can log out of the current device and see/revoke active sessions. | M (list: L) |
| FR-AUTH-006 | One account can hold several roles (e.g. customer and worker) but acts in one active role context at a time. | M |
| FR-AUTH-007 | Account statuses: Active, PendingVerification, Restricted, Suspended, Deactivated. Restricted and suspended accounts are blocked from the affected actions on the server. | M |
| FR-AUTH-008 | Admin and support accounts are created by an administrator only. They require stronger authentication (password + OTP). | M |
| FR-AUTH-009 | A user can change their phone number after verifying both the old and the new number. | L |
| FR-AUTH-010 | A user can request account deletion. Records needed for legal/financial reasons are kept and anonymised according to the retention policy (OD-09). | M |
| FR-AUTH-011 | Customers and providers must be 18 or older. Users confirm their age at sign-up; provider age is checked against their ID during KYC (D-025). | M |

### 4.2 Customer profile (FR-CUS)
| ID | Requirement | Pri |
|---|---|---|
| FR-CUS-001 | A customer manages their name, optional email, preferred language and profile photo (optional). | M |
| FR-CUS-002 | A customer saves several addresses with a label, municipality/area, ward, street/landmark description and an optional map pin. | M |
| FR-CUS-003 | Only areas enabled by admin can be selected as booking addresses. At launch all Kathmandu Valley areas are enabled (D-021). | M |
| FR-CUS-004 | A customer sees their booking history, payments/receipts, reviews and complaints. | M |

### 4.3 Service catalog and pricing (FR-CAT)
| ID | Requirement | Pri |
|---|---|---|
| FR-CAT-001 | Admins create, edit, reorder, activate and deactivate categories and services without a code release. | M |
| FR-CAT-002 | Each category and service has names and descriptions in English and Nepali, an icon/image, and a flag for whether it can be booked as fixed-price, quotation, or both. | M |
| FR-CAT-003 | Fixed-price services have a price basis: Fixed amount, Per unit (with unit name), Per hour (with minimum hours), or Starting-from + on-site quote. | M |
| FR-CAT-004 | Admins set a minimum and maximum price per fixed-price service. Each provider sets their own rate within that range. Rates outside the range are rejected by the server (D-011). | M |
| FR-CAT-005 | Admins configure visit/inspection fees and their disclosure text per service. Fee amounts, whether they are refunded when the job goes ahead, and materials handling are still open (OD-04b). | M |
| FR-CAT-006 | Admins set a commission percentage per category, the same for individual workers and companies (D-014). Changes apply only to new bookings. | M |
| FR-CAT-007 | Deactivated services stay attached to past bookings but cannot be booked. | M |
| FR-CAT-008 | Admins can attach a standard quote template (common line items) to a service. | L |

### 4.4 Location (FR-LOC-GEO)
| ID | Requirement | Pri |
|---|---|---|
| FR-GEO-001 | The system holds verified reference data: Province → District → Municipality → Ward/Area, seeded for the Kathmandu Valley. | M |
| FR-GEO-002 | Providers choose service areas from this reference data. Matching uses these areas, not distance. Customers can add an optional map pin to an address. Distance search and live location are later (D-020). | M |
| FR-GEO-003 | Admins can enable/disable areas for the pilot. | M |

### 4.5 Individual worker onboarding and profile (FR-WRK)
| ID | Requirement | Pri |
|---|---|---|
| FR-WRK-001 | A registered user applies as an individual worker with full name, photo, date of birth, gender (optional), address and emergency contact. | M |
| FR-WRK-002 | The worker uploads a citizenship certificate or national ID card (front and back) and a live selfie. An admin compares them. Files go to private storage (D-013). | M |
| FR-WRK-003 | The worker selects services/skills, years of experience and optional skill evidence (certificates, past work photos). | M |
| FR-WRK-004 | The worker sets rates for services where providers set prices (within admin limits). | M |
| FR-WRK-005 | The worker selects service areas and weekly availability (time slots), and can add days off. | M |
| FR-WRK-006 | Application statuses: Draft → Submitted → UnderReview → Approved / Rejected / ChangesRequested. Suspended can follow Approved. | M |
| FR-WRK-007 | Only Approved workers who are not suspended appear in live search and can accept bookings or quote. | M |
| FR-WRK-008 | Rejections and change requests always include a reason shown to the worker. | M |
| FR-WRK-009 | A worker can mark themself temporarily unavailable ("off duty"). | M |
| FR-WRK-010 | Changes to verified identity data after approval require re-review. | M |
| FR-WRK-011 | Public profile shows: photo, first name + last initial, services, rates, areas, verification labels, rating, completed job count, member since. It never shows phone number, documents or full address. | M |

### 4.6 Company onboarding and members (FR-COM)
| ID | Requirement | Pri |
|---|---|---|
| FR-COM-001 | A user applies to register a company with legal name, trade name, registration number, PAN/VAT number, office address, contact and representative details. | M |
| FR-COM-002 | The company uploads business documents (registration certificate, PAN/VAT certificate) and proof of the representative's authority (D-013). | M |
| FR-COM-003 | Company approval follows the same statuses as FR-WRK-006. | M |
| FR-COM-004 | The company admin invites members by phone number. The invitation expires after a set time. The member accepts after verifying by OTP. | M |
| FR-COM-005 | Company members complete their own identity KYC (FR-WRK-002) before they can be assigned jobs (D-013). | M |
| FR-COM-006 | The company admin sets company services, rates, service areas and availability. | M |
| FR-COM-007 | Company bookings are accepted by the company admin, who assigns one approved member to each job. | M |
| FR-COM-008 | The company admin can deactivate members. Deactivated members lose access immediately. Their past job records stay. | M |
| FR-COM-009 | All company data is isolated: no company user can read or change another company's records. | M |
| FR-COM-010 | A worker can belong to one company at a time and cannot work as an individual worker while a company member (D-016). | M |
| FR-COM-011 | Company members can have additional company roles (e.g. dispatcher). | L |

### 4.7 Search and discovery (FR-SRC)
| ID | Requirement | Pri |
|---|---|---|
| FR-SRC-001 | Customers browse categories → services, and search by keyword (English and Nepali). | M |
| FR-SRC-002 | For a selected service, address area and preferred date/time, the system lists eligible providers: approved, active, offering the service, covering the area and available in the slot. | M |
| FR-SRC-003 | Filters: provider type (individual/company), rating, price, verification label. Sorting: recommended, rating, price. | M |
| FR-SRC-004 | Results show price basis, verification labels, rating, completed jobs and next availability. | M |
| FR-SRC-005 | "Recommended" order: soonest availability first, then rating (counted only after 3+ reviews), then completed jobs. New providers are rotated into the top results so they get a fair start. Unverified complaint counts are never used (D-022). | M |
| FR-SRC-006 | Search results and profiles never expose provider contact details or exact location. | M |

### 4.8 Fixed-price booking (FR-BKF)
| ID | Requirement | Pri |
|---|---|---|
| FR-BKF-001 | The customer selects a service, address, preferred date/time slot and describes the issue. Photos are optional (up to 5, size-limited). | M |
| FR-BKF-002 | The customer chooses a provider and sees a price summary before submitting: price basis, estimated total, visit fee (if any) and cancellation terms. | M |
| FR-BKF-003 | On submit the booking is `Requested` and the selected slot is held for that provider until they respond or the response window ends: 30 minutes for same-day requests, 4 hours for scheduled ones (configurable) (D-012). | M |
| FR-BKF-004 | The provider accepts or rejects within the response window. If the provider rejects or the window expires, the customer is notified and can choose another provider. | M |
| FR-BKF-005 | Acceptance re-checks eligibility and availability on the server and is concurrency-safe. Only one acceptance can succeed (NFR-REL-002). | M |
| FR-BKF-006 | Before the visit the provider marks `WorkerEnRoute`. On arrival they enter the arrival OTP the customer gives them → `Arrived`. | M |
| FR-BKF-007 | If extra work or materials are needed, the provider submits an additional quotation (FR-QUO). Nothing extra is charged without the customer's approval. | M |
| FR-BKF-008 | The provider marks work as submitted with completion evidence (photos and/or notes) → `WorkSubmitted`. | M |
| FR-BKF-009 | The customer confirms completion by giving the completion OTP or confirming in the app → `Completed`. The customer can instead report a problem → `Disputed` (FR-DSP). | M |
| FR-BKF-010 | If the customer doesn't respond after `WorkSubmitted`, the system sends reminders. There is no automatic completion. After 48 hours support follows up and an admin can complete the booking manually with a recorded reason (audited) (D-015). | M |
| FR-BKF-011 | After completion a payment record and receipt are produced (FR-PAY) and both parties may review (FR-REV). | M |

### 4.9 Quotation jobs and quotations (FR-QUO)
| ID | Requirement | Pri |
|---|---|---|
| FR-QUO-001 | The customer creates a custom job request: service/category, description, photos, address, preferred time window and optional budget. | M |
| FR-QUO-002 | The system notifies eligible providers (FR-SRC-002 rules), up to a configurable maximum (5). The customer may also invite specific providers. | M |
| FR-QUO-003 | If an on-site inspection is needed before quoting, the provider requests one and the inspection fee and terms are shown to the customer, who must accept before it is booked. | M |
| FR-QUO-004 | Providers submit itemized quotes: line items (labour, materials, travel, other) with quantity, unit price and amount, plus discount, total, estimated duration, validity date and terms. Totals are calculated on the server. | M |
| FR-QUO-005 | The customer compares quotes side by side and selects one. The other quotes are closed and those providers notified. | M |
| FR-QUO-006 | The selected provider confirms the assignment and schedule. Work can start only after the customer approves the final quote → `QuotationApproved`. | M |
| FR-QUO-007 | A submitted or approved quote is never edited. Any change creates a new version linked to the previous one and needs fresh customer approval. | M |
| FR-QUO-008 | Quotes past their validity date cannot be approved. The provider can submit a new version. | M |
| FR-QUO-009 | Each approval records the approving user, time, quote version, total and the channel used. | M |
| FR-QUO-010 | VAT/tax display on quotes follows OD-04b. | M |
| FR-QUO-011 | The job request expires if no quote is accepted by a set date (7 days). | M |

### 4.10 Booking lifecycle and state machine (FR-BKS)
| ID | Requirement | Pri |
|---|---|---|
| FR-BKS-001 | Booking status changes happen only through named server actions (accept, reject, start travel, verify arrival, submit quote, approve quote, start work, submit work, confirm completion, cancel, open dispute, resolve dispute, refund). Clients never send a status value. | M |
| FR-BKS-002 | Every status change writes a history entry: from, to, action, actor, role, time (UTC), reason/notes. History is never edited. | M |
| FR-BKS-003 | Only one confirmed provider assignment per booking. | M |
| FR-BKS-004 | Allowed transitions are listed in §6.3. Any other transition is rejected with a clear error and tested. | M |
| FR-BKS-005 | The customer and provider see a timeline of the booking's status history. | M |

### 4.11 Cancellation, no-show and rescheduling (FR-CAN)
| ID | Requirement | Pri |
|---|---|---|
| FR-CAN-001 | Customers and providers can cancel by selecting a reason from a list (plus optional text). | M |
| FR-CAN-002 | Each cancellation records actor, role, reason, time and the policy rule applied, including any fee. | M |
| FR-CAN-003 | A customer can cancel for free until the provider taps "Start travel". After that, the service's visit fee is charged. Provider cancellations are recorded and reviewed; penalties apply only after review; no automatic penalties in the pilot (D-012, D-060). | M |
| FR-CAN-004 | Either party can report a no-show after the slot start time plus a grace period (30 min). No-show reports are reviewed before any penalty. | M |
| FR-CAN-005 | Rescheduling by mutual agreement before `Arrived`. | L |
| FR-CAN-006 | Admins can cancel any booking, with a reason. The action is audited. | M |

### 4.12 Payments (FR-PAY)
| ID | Requirement | Pri |
|---|---|---|
| FR-PAY-001 | The customer chooses cash or an online method when booking and may change it before completion. | M |
| FR-PAY-002 | Cash: the provider records the amount received. The customer confirms the amount in the app. Mismatches are flagged for review. | M |
| FR-PAY-003 | Online: payment is started by the server with the provider (eSewa or Khalti — OD-03b). Success is recorded only after server-side verification with the payment provider. A browser/app redirect alone is never trusted. | M |
| FR-PAY-004 | Payment callbacks/webhooks are authenticated as the provider allows and are idempotent. Duplicate callbacks never create duplicate records. | M |
| FR-PAY-005 | Online payment happens only after the customer confirms completion. There is one online payment provider in the MVP (eSewa or Khalti, OD-03b). The platform never holds customer money before the work (D-010). | M |
| FR-PAY-006 | Each completed booking gets a receipt (amount breakdown, payment method, provider details, booking reference). Formal tax invoices follow OD-04. | M |
| FR-PAY-007 | Every money movement creates append-only ledger entries. Corrections use reversal entries. | M |
| FR-PAY-008 | Commission is calculated per booking using the rules in force at booking time (FR-CAT-006). | M |
| FR-PAY-009 | On cash jobs the provider owes the commission. It is deducted from their online earnings or settled weekly. Payouts are weekly (D-014). | M |
| FR-PAY-010 | Refunds are approved by an admin with permission, linked to the original payment, and processed through the payment provider. | M |
| FR-PAY-011 | Providers see earnings per booking: gross, commission, net, payment status, payout status. | M |
| FR-PAY-012 | Daily reconciliation compares platform records with payment provider reports and flags differences. | M |

### 4.13 Communication and notifications (FR-COMM, FR-NOT)
| ID | Requirement | Pri |
|---|---|---|
| FR-COMM-001 | Customer and assigned provider can chat in-app, only within a booking, from assignment until a set time after completion (7 days). | M |
| FR-COMM-002 | Chat supports text and photos. Customer and provider phone numbers are shown to each other from `Accepted` until the booking is completed or cancelled, then hidden again. They are never shown in search or before acceptance (D-017). | M |
| FR-COMM-003 | Messages can be reported. Reported messages are kept as evidence. | M |
| FR-NOT-001 | Notifications for every booking status change, new quote, quote approval, payment, review request, KYC result, dispute update. | M |
| FR-NOT-002 | Channels: in-app notification list (always), push (mobile/web where supported), SMS for OTP and critical events (OD-15); since D-131 WhatsApp for OTP and for booking made, accepted and finished. | M |
| FR-NOT-003 | Notifications are saved before sending and retried on failure. Retries never repeat the business action. | M |
| FR-NOT-004 | Notifications use the user's preferred language. | M |
| FR-NOT-005 | Users can turn off marketing messages. Transactional notifications can't be turned off. | M |

### 4.14 Reviews (FR-REV)
| ID | Requirement | Pri |
|---|---|---|
| FR-REV-001 | After `Completed`, the customer can rate the provider 1–5 stars with an optional comment within a set window (14 days). | M |
| FR-REV-002 | One review per booking per reviewer. Duplicate submissions are rejected. | M |
| FR-REV-003 | Providers can rate customers (visible to providers/admins only). | L |
| FR-REV-004 | Providers can post one public reply to a review. | M |
| FR-REV-005 | Admins can hide reviews that break content rules, with a reason. The action is audited. Reviews are never edited by admins. | M |
| FR-REV-006 | For company bookings, the review counts for the company and is linked to the member who did the job. | M |

### 4.15 Complaints and disputes (FR-DSP)
| ID | Requirement | Pri |
|---|---|---|
| FR-DSP-001 | Customers and providers can raise a complaint about a booking (category, description, evidence photos). | M |
| FR-DSP-002 | A customer reporting a problem at `WorkSubmitted` opens a dispute instead of completing. Completion is never forced. | M |
| FR-DSP-003 | An open dispute pauses settlement, payout and refund actions for that booking. | M |
| FR-DSP-004 | Disputes keep all evidence: status history, quotes and approvals, chat, photos, payment records. Evidence cannot be deleted by either party. | M |
| FR-DSP-005 | Dispute statuses: Open → UnderReview → AwaitingInformation → Resolved / Rejected. Resolutions: no action, partial refund, full refund, rework, provider penalty, customer penalty. | M |
| FR-DSP-006 | Support agents gather information and recommend. Only admins with permission resolve disputes and approve refunds. | M |
| FR-DSP-007 | Both parties get the outcome and reason. | M |
| FR-DSP-008 | Support works 9:00–18:00 every day. First response within 4 hours (within support hours). Disputes resolved within 3 working days (D-023). | M |

### 4.16 Trust and safety (FR-TRS)
| ID | Requirement | Pri |
|---|---|---|
| FR-TRS-001 | Verification labels describe only checks actually completed: "Phone verified", "ID verified", "Business verified", "Skill checked" (only after a separate interview or trade check, which is not required for approval — D-013). Uploading a document is not "verified". | M |
| FR-TRS-002 | Admins can place fraud flags on users/bookings with a reason, and restrict or suspend accounts. All such actions are audited and the user is told the reason where safe. | M |
| FR-TRS-003 | Penalties are based on resolved complaint outcomes, never raw complaint counts. | M |
| FR-TRS-004 | The system flags suspicious patterns for review (e.g. many cancellations, repeated cash mismatches, many OTP failures). It does not penalise automatically. | M (basic rules) |
| FR-TRS-005 | Worker location is shared with the customer only for an active booking between `WorkerEnRoute` and `Arrived`, with consent, and is not kept after the retention period (OD-09). | L (D-020) |
| FR-TRS-006 | A customer or provider can block the other party from future bookings. | L |

### 4.17 Administration and support (FR-ADM)
| ID | Requirement | Pri |
|---|---|---|
| FR-ADM-001 | Dashboard: new users, pending KYC, active bookings by status, completed bookings, GMV, cancellations, open disputes, payment exceptions. | M |
| FR-ADM-002 | KYC queue for workers, companies and members: view documents through time-limited links, approve/reject/request changes with a reason. | M |
| FR-ADM-003 | User, provider and company search and detail view, with restrict/suspend/reactivate. | M |
| FR-ADM-004 | Booking oversight: search, view timeline/quotes/payments, cancel with reason. | M |
| FR-ADM-005 | Catalog, pricing rules, commission rules, pilot areas and system settings (OTP limits, response windows, etc.) are managed in the admin portal. | M |
| FR-ADM-006 | Support case list: cases assigned to the agent, with limited customer/booking details; internal notes; escalate to admin. | M |
| FR-ADM-007 | Audit log search: who did what, when, to which record, from where. | M |
| FR-ADM-008 | Reports: bookings, revenue/commission, cash vs online, refunds, provider performance, pilot metrics. Export to CSV. | M |
| FR-ADM-009 | Admin staff management with permission sets (§3). | M |

### 4.18 Localisation (FR-LOC)
| ID | Requirement | Pri |
|---|---|---|
| FR-LOC-001 | All customer and provider screens are available in English and Nepali. The user picks a language, saved to their profile. Admin portal: English for MVP. | M |
| FR-LOC-002 | Catalog content is entered in both languages. If a translation is missing, English is shown. | M |
| FR-LOC-003 | Dates/times are shown in Asia/Kathmandu time. Nepali mode shows Bikram Sambat (BS) dates with AD alongside; English mode shows AD (D-024). | M |
| FR-LOC-004 | Money is shown as NPR with "Rs." and Nepali/English digit formatting per language. | M |

---

## 5. Non-functional requirements

| ID | Category | Requirement | Pri |
|---|---|---|---|
| NFR-SEC-001 | Security | All traffic over HTTPS. HSTS on web. | M |
| NFR-SEC-002 | Security | Authorization is enforced on the server for every endpoint. Hiding buttons in the UI is not authorization. | M |
| NFR-SEC-003 | Security | Object-level checks: a user can access only records allowed by §3 (own / company / assigned). | M |
| NFR-SEC-004 | Security | Least privilege for admin/support. Sensitive admin actions are audited (actor, action, target, before/after summary, time, IP). | M |
| NFR-SEC-005 | Security | KYC documents and job photos are in private storage, accessed only through short-lived signed links after a permission check. File type, size and content are validated. | M |
| NFR-SEC-006 | Security | No secrets in source control. OTPs, tokens and document contents are never logged. | M |
| NFR-SEC-007 | Security | Rate limiting on auth, OTP, search and booking creation. | M |
| NFR-SEC-008 | Security | Protection against OWASP Top 10 (injection, XSS, CSRF where cookies are used, SSRF on file handling). | M |
| NFR-PRV-001 | Privacy | Collect only needed personal data. Show a privacy notice and get consent for document upload and location. | M |
| NFR-PRV-002 | Privacy | Retention periods defined for documents, chat, location and logs (OD-09). | M |
| NFR-PRV-003 | Privacy | Phone numbers are shared between customer and provider only while a booking is active (D-017). Support agents can read chat only for a dispute case assigned to them. | M |
| NFR-REL-001 | Reliability | Payment and booking-changing endpoints accept an idempotency key. Repeating a request does not repeat the action. | M |
| NFR-REL-002 | Reliability | Optimistic concurrency (rowversion) on bookings, assignments, availability and financial records. | M |
| NFR-REL-003 | Reliability | Daily database backups. Restore tested before pilot. RPO ≤ 24 h, RTO ≤ 8 h for pilot. | M |
| NFR-PERF-001 | Performance | 95% of API reads < 500 ms and writes < 1 s at pilot load (≈ 200 concurrent users). | M |
| NFR-PERF-002 | Performance | Customer web first screen usable within 3 s on a mid-range phone on 4G. | M |
| NFR-PERF-003 | Performance | Images are compressed on the device before upload. | M |
| NFR-AVL-001 | Availability | 99.5% monthly uptime during pilot, excluding announced maintenance. | M |
| NFR-USE-001 | Usability | Mobile-first, responsive web from 360 px width. | M |
| NFR-USE-002 | Usability | Every screen has loading, empty, error and offline states. | M |
| NFR-ACC-001 | Accessibility | WCAG 2.2 AA for web: contrast, keyboard access, labels, focus order, text scaling to 200%. | M |
| NFR-ACC-002 | Accessibility | Mobile: screen-reader labels, minimum 44×44 pt touch targets. | M |
| NFR-OBS-001 | Observability | Structured logs with correlation IDs; health checks; error monitoring; key business metrics. | M |
| NFR-MNT-001 | Maintainability | Modular monolith with module boundaries; automated tests for domain rules and authorization; CI build on every push. | M |
| NFR-CMP-001 | Compatibility | Web: latest 2 versions of Chrome, Edge, Firefox, Safari. Mobile: Android 9+ and iOS 16+. | M |
| NFR-LEG-001 | Legal | Terms of service, privacy policy, cancellation/refund policy and provider agreement reviewed by a Nepal lawyer before pilot. | M |

---

## 6. Workflows

### 6.1 Fixed-price booking (happy path)
1. Customer picks service → address → date/time slot → describes issue (photos optional).
2. System lists eligible providers (FR-SRC-002) with price basis, labels and availability.
3. Customer picks a provider, sees price summary and terms, chooses payment method, submits → `Requested`.
4. Provider accepts → `Accepted` (or rejects / window expires → customer chooses again).
5. On the day, provider starts travel → `WorkerEnRoute`; arrives and enters customer's arrival OTP → `Arrived`.
6. Provider starts work → `InProgress`. (If extra work is needed → additional quote → customer approval.)
7. Provider submits completion evidence → `WorkSubmitted`.
8. Customer inspects, confirms with completion OTP → `Completed`; or reports a problem → `Disputed`.
9. Payment recorded/verified, receipt issued, review requested.

### 6.2 Quotation job (happy path)
1. Customer creates job request (description, photos, address, time window, optional budget) → request `Open`.
2. Eligible providers notified. A provider may request an inspection (fee disclosed, customer accepts) or quote directly.
3. Providers submit itemized quotes (version 1) before the request closes.
4. Customer compares and selects one quote. A booking is created → `QuotationPending` with the chosen provider; other quotes closed.
5. Provider confirms schedule → `Accepted`. (After inspection the provider may submit a revised version; customer approves.)
6. Customer approves the final quote version → `QuotationApproved`.
7. Same as fixed-price steps 5–9 (en route → arrived → in progress → work submitted → completed).
8. Any change during work → new quote version → customer approval before the extra work is charged.

### 6.3 Booking state machine (approved; quote/inspection rows amended in v1.1)

| From | Action | To | Who |
|---|---|---|---|
| (new, fixed-price) | Create booking | Requested | Customer |
| (new, quotation) | Select quote (counts as approval of that version once provider confirms) | Requested | Customer |
| (new, quotation) | Select inspection offer | Requested (inspection booking) | Customer |
| Requested (quotation) | Provider confirms schedule | QuotationApproved | Provider |
| Requested (inspection) | Provider confirms schedule | Accepted | Provider |
| Requested | Accept | Accepted | Provider (approved) |
| Requested | Reject / response window expires | Cancelled (reason: provider declined/timeout) | Provider / System |
| Requested | Company accepts | Assigned → Accepted when member assigned | Company admin |
| Accepted | Start travel | WorkerEnRoute | Provider |
| QuotationApproved (before visit) | Start travel | WorkerEnRoute | Provider |
| WorkerEnRoute | Verify arrival OTP | Arrived | Provider (with customer's OTP) |
| Arrived | Request inspection | Inspection | Provider |
| Inspection | Submit quote (after inspecting) | QuotationPending | Provider |
| QuotationApproved / InProgress | Submit revision or extra-work quote | QuotationPending (revision) / InProgress with pending quote (extra work) | Provider (company admin for company jobs) |
| QuotationPending | Approve quote | QuotationApproved | Customer |
| QuotationPending | Reject quote | Customer chooses: Cancelled ("End the job", fee due) or back to Inspection / Arrived for a new price within 24 h, at most 3 prices (D-060) | Customer |
| Arrived / QuotationApproved | Start work | InProgress | Provider |
| InProgress | Submit extra-work quote | InProgress (quote pending approval; work on extra items waits) | Provider |
| InProgress | Submit work | WorkSubmitted | Provider |
| WorkSubmitted | Confirm completion (OTP/app) | Completed | Customer |
| WorkSubmitted | Report problem | Disputed | Customer |
| Completed | Raise dispute within 7 days | Disputed | Customer / Provider |
| Disputed | Resolve | Refunded if any refund, otherwise Completed; rework creates a linked follow-up booking | Admin |
| Requested, Assigned, Accepted, WorkerEnRoute, Arrived, Inspection, QuotationPending, QuotationApproved | Cancel | Cancelled | Customer / Provider / Admin (fees per D-012) |
| Completed / Cancelled | Refund approved and processed | Refunded | Admin |

Not allowed (examples, each must have a test): provider → `Completed`; any party → status skip such as
`Requested` → `InProgress`; changes after `Completed` except dispute/refund; cancel during `InProgress` or
`WorkSubmitted` (must use dispute).

### 6.4 Sample review scenarios (to walk through in the review meeting)
| # | Scenario | Expected handling |
|---|---|---|
| S-1 | Tap repair (fixed Rs. 500 + visit fee). On arrival, plumber finds the pipe also needs replacing. | Plumber submits extra-work quote (pipe Rs. 800 + labour Rs. 300). Customer approves in app. Receipt shows both. If customer rejects, plumber completes only the tap repair. |
| S-2 | Two plumbers press "Accept" on a company job at the same time. | Only the first succeeds; the second gets "already accepted". |
| S-3 | Room painting quote job. Three quotes received; customer chooses the cheapest. After inspection, painter finds damp walls needing treatment. | Painter submits version 2 with the treatment line. Customer must approve v2 before work starts; v1 stays unchanged in history. |
| S-4 | Customer cancels 30 min before the slot after the worker has started travelling. | Cancellation recorded with actor/reason; visit fee charged because travel had started (D-012). |
| S-5 | Worker submits work; customer says the leak continues. | Customer reports problem → `Disputed`. Payout paused. Support collects photos/chat. Admin decides rework or refund. |
| S-6 | Cash job: worker records Rs. 1,500 received; customer confirms Rs. 1,000. | Mismatch flagged; payment record held for review; no automatic penalty. |
| S-7 | eSewa sends the same success callback twice. | One payment record and one set of ledger entries. |
| S-8 | Company member leaves the company mid-job. | Company admin reassigns the job (L) or cancels with a reason; customer notified. |

---

## 7. User stories with acceptance criteria (MVP core)

Format: *As a … I want … so that …* followed by Given/When/Then criteria. Full story list for every journey is in
`03_UX_Design/USER_JOURNEYS.md`. These are the core ones used for end-to-end tests.

**US-01 Customer login** (FR-AUTH-001/002/003)
As a customer I want to log in with my phone number so that I don't need a password.
- Given a valid Nepal mobile number, when I request an OTP, then I receive an SMS and can request again only after 60 s.
- Given a correct OTP within 5 minutes, when I submit it, then I am logged in.
- Given 5 wrong attempts, then that OTP is invalidated and I must request a new one.

**US-02 Book a fixed-price service** (FR-BKF-001…005)
As a customer I want to book a plumber for a fixed-price tap repair so that I know the cost upfront.
- Given I chose service, address and slot, when providers are listed, then each is approved, covers my area and is free in that slot.
- Given I submit, then the booking is `Requested`, I see the price summary and the provider is notified.
- Given the provider doesn't respond within the response window, then I'm notified and can pick another provider.

**US-03 Accept a booking** (FR-BKF-004/005, FR-WRK-007)
As an approved worker I want to accept a booking request so that I get the job.
- Given I'm approved and available, when I accept, then the booking becomes `Accepted` and the slot is blocked.
- Given I'm not approved or suspended, when I try to accept, then I get 403 and nothing changes.
- Given another provider already accepted, then I get a conflict error.

**US-04 Submit and approve a quote** (FR-QUO-004…009)
- Given I'm an eligible provider, when I submit line items, then totals are calculated by the server and the quote is version 1.
- Given a quote is submitted, when I try to edit it, then I must create a new version.
- Given I'm the customer, when I approve version 2, then the approval records me, the time and v2's total; v1 is unchanged.
- Given a quote has expired, then it cannot be approved.

**US-05 Arrival and completion** (FR-BKF-006…009)
- Given the booking is `WorkerEnRoute`, when the worker enters the customer's arrival OTP, then status becomes `Arrived`.
- Given an arrival OTP, when it is used for completion, then it is rejected (purpose-bound).
- Given `WorkSubmitted`, when the customer reports a problem, then the status becomes `Disputed` and completion is not recorded.
- Given I am the worker, when I call "complete", then I get 403.

**US-06 Pay online** (FR-PAY-003/004)
- Given the payment provider returns success to the browser but server verification fails, then the payment is not marked successful.
- Given a duplicate callback, then no duplicate payment or ledger entry is created.

**US-07 Review** (FR-REV-001/002)
- Given a completed booking within 14 days, when I submit a rating, then it appears on the provider profile.
- Given I already reviewed, when I submit again, then I get a conflict error.

**US-08 KYC approval** (FR-WRK-006/007/008, FR-ADM-002)
- Given a submitted application, when an admin approves it, then the worker appears in search and the action is audited.
- Given a rejection, then a reason is required and shown to the worker.

**US-09 Company isolation** (FR-COM-009)
- Given I'm an admin of company A, when I request any record of company B, then I get 404/403 and the attempt is logged.

**US-10 Dispute pauses payout** (FR-DSP-003)
- Given a booking is `Disputed`, when a payout or refund is attempted, then it is blocked until the dispute is resolved.

---

## 8. Data requirements (summary)
The entity inventory is in `04_Database/DATABASE_SCHEMA.md`. Key data rules:
- Money: `decimal`, NPR, server-calculated totals.
- All times stored in UTC.
- Booking history, quote versions, approvals, ledger entries, audit logs: append-only.
- Personal documents: stored outside the database; database keeps metadata and a storage key.
- Soft delete / anonymisation for user deletion requests; financial records kept as required by law (OD-09).

## 9. External interfaces
| Interface | Purpose | Decision |
|---|---|---|
| SMS gateway (Nepal) | OTP and critical notifications | OD-15 |
| Payment providers (eSewa, Khalti, others) | Online payments, verification, refunds | D-010; provider choice OD-03b |
| Push (FCM/APNs via Expo) | Mobile push | Phase 8 |
| Object storage | Documents and photos | Phase 2/3 |
| Maps/geocoding | Address pin, later distance | Pin only in MVP (D-020); provider D-009 |

## 10. Reporting and pilot metrics
Admin reports must make these pilot metrics measurable (baseline PDF §9): active approved providers by
category/area; search-to-booking conversion; acceptance rate and time; punctuality and completion rate;
cancellation and no-show rate by party; quote approval rate and quote-to-final variance; satisfaction and repeat
bookings; complaint/dispute rate and resolution time; payment success, refund and reconciliation exceptions;
provider earnings and retention.

## 11. Assumptions and constraints
- A-1: Users have a Nepal mobile number that can receive SMS.
- A-2: Providers have a smartphone (Android majority).
- A-3: At least one online payment provider grants merchant access before Phase 9.
- C-1: No informal wallet or escrow without legal review (D-008).
- C-2: Solo developer / small team — the scope must stay small.

## 12. MVP versus later scope
| Feature | MVP | Later |
|---|---|---|
| Six launch categories | ✔ | More categories (appliance, AC, pest control, gardening, vehicle, moving, IT, professional) |
| Phone OTP login | ✔ | Social login, email login |
| Fixed-price + quotation bookings | ✔ | Multi-worker jobs, recurring bookings, subscriptions |
| Area-based matching | ✔ | Distance-based matching, auto-dispatch |
| Cash + one online provider, pay after completion | ✔ | Second provider, cards, payouts automation |
| In-app chat (text + photo) | ✔ | Masked voice calls |
| Customer → provider reviews | ✔ | Provider → customer reviews, trust score |
| Basic fraud flags (manual review) | ✔ | Automated risk scoring |
| Map pin on address | ✔ | Distance search, live worker location (FR-TRS-005) |
| Rescheduling | — | ✔ (FR-CAN-005) |
| BS + AD dates in Nepali mode | ✔ | |
| Company sub-roles | — | ✔ (FR-COM-011) |
| Formal tax invoices | OD-04b | |

---

## 13. Decisions and remaining open questions

### 13.1 Answered on 2026-11-30 (details in `DECISIONS.md`)
| OD | Decision | Ref |
|---|---|---|
| OD-02 | Workers and company members: citizenship certificate or national ID + selfie, checked by an admin. The "Skill checked" label is given only after a separate trade check, which is not required for approval. Companies: registration certificate, PAN/VAT certificate, representative's authority letter. | D-013 |
| OD-03 | One online payment provider in MVP. Customer pays online only after confirming completion. | D-010 |
| OD-04 (part) | Providers set their own rates within an admin min/max per service. | D-011 |
| OD-05 | Commission: % per category, same for individuals and companies. Cash-job commission owed by provider, deducted from online earnings or settled weekly. Weekly payouts. | D-014 |
| OD-06 (part) | Free customer cancellation until provider starts travel; visit fee after that. Response window 30 min (same-day) / 4 h (scheduled). | D-012 |
| OD-07 | No auto-completion. Reminders; support follows up after 48 h; admin may complete manually with a reason. | D-015 |
| OD-08 | Launch across the whole Kathmandu Valley. | D-021 |
| OD-10 | Company members only see and update assigned jobs; cannot quote or see company earnings. One provider identity per person. | D-016 |
| OD-11 | Phone numbers shown to both sides from acceptance until completion/cancellation. Support reads chat only for assigned dispute cases. | D-017 |
| OD-12 | One Expo codebase producing a customer app and a provider app. | D-019 |
| OD-13 | Optional address map pin only; area-based matching. | D-020 |
| OD-14 | Ranking: availability → rating (3+ reviews) → completed jobs, with rotation for new providers. | D-022 |
| OD-16 | Support 9:00–18:00 daily; first response 4 h; dispute resolution 3 working days. | D-023 |
| OD-17 | Nepali mode shows BS + AD; English shows AD. | D-024 |
| OD-18 | 18+ for all users. | D-025 |
| [PROPOSED] items | All accepted as written in v0.1. | D-026 |

### 13.2 Still open
| ID | Question | Who / when |
|---|---|---|
| OD-01 | Public product name and domain | Owner — before public launch (D-007) |
| OD-03b | Which payment provider: eSewa or Khalti | After merchant onboarding talks — before Phase 9 |
| OD-04b | Visit/inspection fee amounts; refunded or credited if the job goes ahead? Materials: provider buys and charges at cost, or customer buys? VAT on services and commission; who issues tax invoices? | Owner + tax adviser — before Phase 9 |
| OD-06b | ~~When a customer rejects a quote after an inspection; provider cancellation penalties~~ — **answered 2026-12-09 (D-060)**: customer chooses end (fee due) or ask for a new price (24 h, max 3 prices); penalties only by admin review, none automatic in the pilot. | Answered |
| OD-09 | Retention periods for KYC documents, chat, photos, location, logs | Legal review — before Phase 11 |
| OD-15 | SMS gateway provider | Evaluate local gateways — before Phase 8 (development uses a fake SMS sender) |

---

## 14. Document history
| Version | Date | Change |
|---|---|---|
| 0.1 | 2026-11-30 | First draft from baseline PDF v1.0 |
| 0.2 | 2026-11-30 | Recorded owner answers to OD-02…OD-18 (D-010…D-026); [PROPOSED] items accepted; added FR-AUTH-011 (age) |
| 1.0 | 2026-11-30 | Approved by project owner after review; MVP scope frozen (D-027) |
| 1.1 | 2026-11-30 | UX gap resolutions UX-01…UX-42 accepted (D-029); §6.3 quote/inspection rows corrected; §15 amendments added |
| 1.2 | 2026-11-30 | FR-COM-019 company booking capacity added (D-034) |
| 1.3 | 2026-11-30 | §16: 41 business answers from the API work (D-035); §6.3 cancel allowed from Assigned |

---

## 15. v1.1 amendments (2026-11-30, D-029)
These requirements are added or changed by the UX gap resolutions in `03_UX_Design/UX_OPEN_ISSUES.md`. Where an
amendment conflicts with an earlier requirement, the amendment wins. The UX-nn ID gives the full reasoning.

### 15.1 New requirements
| ID | Requirement | Pri | From |
|---|---|---|---|
| FR-QUO-012 | A provider can answer a job request with an "inspection needed" offer showing the inspection fee and terms instead of a quote. If the customer selects it, a booking is created and follows Accepted → WorkerEnRoute → Arrived → Inspection → QuotationPending. There is no inspection state outside a booking. | M | UX-01 |
| FR-QUO-013 | Selecting a quote creates a booking in `Requested`. When the provider confirms the schedule within the response window, the selected version counts as the customer's approval and the booking goes to `QuotationApproved`. | M | UX-02 |
| FR-QUO-014 | Quote validity defaults to 7 days, maximum 30 days. | M | UX-05 |
| FR-QUO-015 | Work cannot be submitted while an extra-work quote is pending. It must be approved, rejected or withdrawn first. | M | UX-04 |
| FR-BKF-012 | For per-unit and per-hour services, the customer enters a quantity (units/hours), used for the estimated total. | M | UX-06 |
| FR-BKF-013 | The customer confirms completion in their app, or reads their completion code to the provider, who enters it. A valid customer completion code counts as the customer's confirmation. A worker can never complete a booking without the customer's code or confirmation. | M | UX-03 |
| FR-CAN-007 | A visit fee charged on cancellation becomes a payable item on the cancelled booking, paid online or in cash to the provider (provider records it). Unpaid fees block the customer from creating new bookings until paid. | M | UX-08 |
| FR-CAN-008 | When an admin cancels after travel has started, the visit fee is charged only if the admin marks the reason as customer-caused. | M | UX-13 |
| FR-PAY-013 | If online payment fails after completion, the customer can retry or switch to cash. Payment stays Pending, with reminders. | M | UX-09 |
| FR-PAY-014 | Refunds on cash-paid bookings are recorded by an admin as a manual transfer (bank/wallet) with a reference. The amount is recovered from the provider's next payouts. | M | UX-10 |
| FR-PAY-015 | Weekly payout run and cash-commission settlement are managed in the admin portal (AD-19). Providers manage their payout account and see payout history (P-21). | M | UX-11 |
| FR-PAY-016 | Cash received can be recorded from `WorkSubmitted` onward. The customer confirms the amount when confirming completion. | M | UX-12 |
| FR-CAT-009 | When a service's min/max changes, provider rates outside the new range become inactive, the provider is notified, and they aren't bookable for that service until they update. Existing bookings keep their price. | M | UX-14 |
| FR-CAT-010 | A category or service needs a Nepali name before activation (descriptions may fall back to English). A fixed-price service needs a min/max range before activation. | M | UX-38, UX-39 |
| FR-COM-012 | A company may accept a booking without assigning a member, but must assign one at least 2 hours before the slot. Otherwise the company admin is reminded and admins are alerted. The same applies to quotation jobs after confirmation. | M | UX-15 |
| FR-COM-013 | Members flag "extra work needed" with notes and photos. The company admin creates the extra-work quote. | M | UX-16 |
| FR-COM-014 | Members have their own off-duty toggle and days off. Only available members can be assigned. Off-duty never affects already-accepted jobs (also true for individual workers). | M | UX-17 |
| FR-COM-015 | On company jobs the customer sees the assigned member's phone and the company phone. The member and company admin see the customer's phone while the booking is active (extends D-017). | M | UX-18 |
| FR-COM-016 | A company admin can be assigned jobs only after completing personal ID verification. | M | UX-19 |
| FR-COM-017 | A company admin can reassign a job to another available member before `WorkerEnRoute`. When a member with upcoming jobs is deactivated, those jobs are reassigned or cancelled with no provider penalty, and the customer is notified. Invitations expire after 7 days. (Replaces FR-CAN-005-style "later" handling for company reassignment; customer rescheduling stays later.) | M | UX-20 |
| FR-COM-018 | Company admins see company documents only, never members' ID documents. | M | UX-21 |
| FR-DSP-009 | A dispute can be raised up to 7 days after completion. Outcomes can be combined. Final booking status is `Refunded` if any refund was made, otherwise `Completed`. Rework creates a linked follow-up booking at no charge. | M | UX-22 |
| FR-DSP-010 | A "Contact support" case can be raised without a booking (including by restricted users). | M | UX-25 |
| FR-DSP-011 | 48 hours after `WorkSubmitted` without confirmation, the system creates a "Completion follow-up" case for support. | M | UX-31 |
| FR-AUTH-012 | Restricted accounts can log in, view, chat and pay on active bookings, and raise complaints, but cannot create bookings, accept jobs or quote. Suspended accounts can only log in to see the notice, pay outstanding amounts and contact support. | M | UX-24 |
| FR-AUTH-013 | Account deletion is blocked while there are active bookings, open disputes or unpaid amounts, and needs a fresh OTP with purpose "account deletion". | M | UX-26 |
| FR-AUTH-014 | Staff sign in with work email + password + OTP to phone. Password reset only by an admin with `staff.manage`. Admins can't change their own permissions, and the last `staff.manage` holder can't be removed. | M | UX-32, UX-33 |
| FR-AUTH-015 | Terms acceptance (with terms version) and the 18+ declaration are stored with a timestamp. | M | UX-41 |
| FR-WRK-012 | A provider stays bookable while changed profile data is re-reviewed, unless the ID document itself changed. Rejected applicants can re-apply after 30 days. | M | UX-27 |
| FR-ADM-010 | New permission `cases.assign` for assigning cases to support agents. | M | UX-30 |
| FR-ADM-011 | Admins can read booking chat only through a dispute or complaint case (same rule as support; aligns D-018 and NFR-PRV-003). | M | UX-29 |
| FR-ADM-012 | All timers (response windows, no-show grace, chat window, review window, request expiry, dispute window, 48 h follow-up, invitation expiry) are admin-configurable. Changes apply to new items only. | M | UX-37 |
| FR-ADM-013 | First-party product events (search, provider viewed, booking started/submitted) are recorded for pilot metrics. No third-party trackers. | M | UX-40 |
| FR-SRC-007 | Visitors can browse the catalog and provider search without logging in. Login is required to book, request quotes or chat. | M | UX-34 |
| FR-COM-019 | A company can accept a booking only if at least one active, on-duty, available member is free for that slot; assigning a member blocks that member's slot (company booking capacity). | M | DR-01 / D-034 |
| FR-TRS-007 | When a provider is suspended, an area disabled or a category deactivated, no new bookings are taken. Existing bookings continue unless an admin cancels them (always for safety suspensions), and customers are notified. | M | UX-23 |

### 15.2 Changed requirements
| ID | Change | From |
|---|---|---|
| FR-QUO-003 | Inspection is offered as a response to the job request (FR-QUO-012), not as a separate pre-booking step. | UX-01 |
| FR-QUO-002 | Inviting specific providers to quote moves to Later. MVP uses system matching only. | UX-07 |
| FR-COMM-001 | Chat becomes read-only immediately after cancellation, and phone numbers are hidden. | UX-35 |
| FR-BKF-001 / FR-QUO-001 / FR-DSP-001 / FR-COMM-002 | Photo limits: booking 5, job request 5, case 5, chat 1 per message, work evidence 10. | UX-36 |
| FR-REV-005 | Hidden reviews don't count toward the rating. Admins can unhide (audited). Provider replies are moderated the same way. | UX-28 |
| FR-BKF-006…009 (provider side) | Provider job screens (travel, arrival code, submit work, record cash) are available on responsive web as well as mobile. | UX-42 |

---

## 16. v1.3 amendments (2026-11-30, D-035)
Business answers accepted while writing the API contracts. Full wording and reasons: `05_API/API_OPEN_QUESTIONS.md`
Part 2 (Q-nn). Where these conflict with earlier requirements, these win.

| ID | Rule | From |
|---|---|---|
| FR-BKF-014 | Booking slots start on the hour or half hour; each service has a default duration (default 2 h); per-hour quantity lengthens the slot | Q-01 |
| FR-BKF-015 | Maximum quantity per booking: 20 units or 12 hours; larger jobs use "Get quotes" | Q-02 |
| FR-SRC-008 | "New provider" = fewer than 3 reviews; one of the top 5 search positions shows a randomly chosen new provider | Q-03 |
| FR-QUO-016 | Initial quotes include a proposed date/time; the customer chooses the payment method when selecting a quote | Q-04 |
| FR-WRK-013 | A day-off entry covers at most 30 days; company admins can add company-wide closed days | Q-05 |
| FR-COM-020 | Company capacity counts member weekly hours and accepted-but-unassigned bookings; Requested bookings don't count | Q-06 |
| FR-COM-021 | Assigning a member is allowed until the slot starts; a company booking still unassigned at slot start is cancelled automatically with no customer fee and recorded as a provider cancellation (penalty only after review) | Q-07 |
| FR-COM-022 | A member with an in-progress job can be deactivated only after it finishes; company admins can deactivate other admins but not the owner | Q-08 |
| FR-COM-023 | Members report no-shows and problems through their company admin | Q-09 |
| FR-COM-024 | A pending invitation can be accepted in the app when the signed-in phone number matches it | Q-10 |
| FR-QUO-017 | If the provider rejects or times out on a selected quote/inspection booking, or the customer cancels it while Requested, the job request reopens (if not expired) and the other quotes become selectable again | Q-11 |
| FR-CAN-009 | Bookings can be cancelled from `Assigned` under the same rules as `Accepted` | Q-12 |
| FR-COMM-004 | Phone numbers are shown in `Assigned` and hidden in `Disputed` (contact goes through the case) | Q-13 |
| FR-BKF-016 | "Starting-from" services: after arrival the provider submits an on-site quote of at least the starting price; work starts after customer approval | Q-14 |
| FR-QUO-018 | A provider can withdraw the main quote while `QuotationPending`; the booking returns to `Inspection` (after an inspection) or is cancelled as a provider cancellation | Q-15 |
| FR-CAN-010 | Cancelling an inspection booking after travel started charges the inspection fee (amount OD-04b) | Q-16 |
| FR-QUO-019 | Customers can cancel an open job request; providers can withdraw an inspection offer that wasn't selected | Q-17 |
| FR-TRS-008 | Suspended providers can still act on existing bookings unless an admin cancels them; restricted providers are hidden from search | Q-18, Q-19 |
| FR-AUTH-016 | Every new phone account gets the Customer role; staff sign in with work email and may hold a separate customer account on their phone | Q-20 |
| FR-AUTH-017 | A phone number can't sign up again until the closed account is anonymised; a company owner must transfer ownership or close the company before deleting their account | Q-21 |
| FR-CUS-005 | An address used by an active booking can still be deleted (the booking keeps its copy) | Q-22 |
| FR-DSP-012 | Before payment, money outcomes of a dispute are a price reduction; refunds apply only to money already paid | Q-23 |
| FR-PAY-017 | Refunds and price reductions are fault-based: provider fault → recovered from the provider's next payouts with commission reversed in proportion; platform fault → paid by the platform with no commission on the refunded part | Q-24 |
| FR-PAY-018 | No commission on cancellation or visit fees; normal commission on inspection fees | Q-25 |
| FR-PAY-019 | In a cash mismatch, commission uses the amount the admin accepts when resolving it | Q-26 |
| FR-DSP-013 | A disputed booking resolved without a refund ends `Completed` (completion by admin) | Q-27 |
| FR-PAY-020 | New or changed payout accounts are reviewed by an admin before the first payout; payouts are held meanwhile | Q-28 |
| FR-PAY-021 | Paid cancellation fees get a receipt; receipts are numbered `RC-…` | Q-29, T-17 |
| FR-PAY-022 | Weekly payouts every Friday, covering Friday to Thursday | Q-30 |
| FR-PAY-023 | Admins don't record payments in the MVP; they resolve cash mismatches instead | Q-31 |
| FR-PAY-024 | A payment is marked Failed only when the provider confirms failure and the customer abandons; otherwise it stays Pending | Q-32 |
| FR-REV-007 | A booking can be reviewed after a dispute if it ended `Completed`, not if it was fully refunded | Q-33 |
| FR-DSP-014 | The other party sees that a case about them exists and the messages marked for both parties; company admins see cases about their company's jobs | Q-34 |
| FR-DSP-015 | No-show cases are resolved like disputes | Q-35 |
| FR-TRS-009 | Admins can revoke any badge with a reason; "Skill checked" is recorded per category | Q-36 |
| FR-CAT-011 | A service can't be activated while its category is inactive | Q-37 |
| FR-ADM-014 | Admins can suspend a whole company (provider-level), not only individual users | Q-38 |
| FR-NOT-006 | Chat messages send a push; the notification list shows one grouped "new messages" entry per booking | Q-39 |
| FR-ADM-015 | Company CSV export is not in the MVP | Q-40 |
| FR-DSP-016 | Cases allow up to 5 photos per message and 20 per case | Q-41 |
| — | Confirmed assumptions: F-04 (member attached without status change), F-06 (members act through their company), F-07 (choosing an inspection offer closes other quotes/offers), F-10 (reviewer sees "Not shown publicly"); F-01 (staff raising a complaint for a user) is not in the MVP | B-24, C-1 |
| FR-PAY-025 | A charged inspection fee on a cancelled inspection booking is a cancellation fee: no commission | G-12 / D-036 |
| FR-DSP-017 | In a dispute, cash recorded by the provider counts as paid even if the customer hasn't confirmed it, so money back is a refund | G-13 / D-036 |

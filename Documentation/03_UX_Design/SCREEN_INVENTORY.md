# Screen Inventory — Worker Marketplace

Version 0.2 · 2026-11-30 · Phase 1 (M01) — updated for SRS v1.1 / D-029 (UX_OPEN_ISSUES Part 2) · **APPROVED by owner (D-038)**

This is the list of screens needed for the MVP. Detailed per-screen specifications (components, actions,
validation, states, API data) come in the next Phase 1 task: `SCREEN_SPECS_*.md`.

Channel: **W** web · **M** mobile app · **W/M** both. Every screen must also define loading, empty, error and
offline states (NFR-USE-002).

## Shared — authentication (A)
| ID | Screen | Channel | Roles | Journeys | Key requirements |
|---|---|---|---|---|---|
| A-01 | Enter phone number | W/M | All | J-C1, J-W1 | FR-AUTH-001, 003 |
| A-02 | Enter OTP | W/M | All | J-C1, J-W1 | FR-AUTH-002 |
| A-03 | Complete basic profile (name, language, terms, 18+) | W/M | All | J-C1 | FR-CUS-001, FR-AUTH-011, FR-AUTH-015 |
| A-04 | Role switcher (customer ↔ provider mode). On mobile it hands off to the other app (D-019) | W/M | Multi-role users | — | FR-AUTH-006 |
| A-05 | Admin/support login (work email + password + OTP) | W (admin) | Admin, Support | — | FR-AUTH-008, FR-AUTH-014 |
| A-06 | Account restricted / suspended notice | W/M | All | — | FR-AUTH-007, FR-AUTH-012 |

## Customer (C)
| ID | Screen | Channel | Journeys | Key requirements |
|---|---|---|---|---|
| C-01 | Welcome / language select | W/M | J-C1 | FR-LOC-001 |
| C-02 | Home (categories, search, recent bookings, "Get quotes") | W/M | J-C2, J-C3 | FR-SRC-001 |
| C-03 | Category → services list | W/M | J-C2 | FR-SRC-001, FR-CAT-002 |
| C-04 | Service detail (price basis, what's included, visit fee) | W/M | J-C2 | FR-CAT-003, 005 |
| C-05 | Booking details form (address, slot, issue, photos) | W/M | J-C2 | FR-BKF-001 |
| C-06 | Provider results (filters, sort) | W/M | J-C2 | FR-SRC-002…006 |
| C-07 | Provider public profile (labels, rating, reviews, rates) | W/M | J-C2 | FR-WRK-011, FR-TRS-001 |
| C-08 | Review & confirm booking (price summary, terms, payment method) | W/M | J-C2 | FR-BKF-002, FR-PAY-001 |
| C-09 | Custom job request form | W/M | J-C3 | FR-QUO-001 |
| C-10 | Job request status (quotes arriving) | W/M | J-C3 | FR-QUO-002, 011 |
| C-11 | Addresses list / add / edit | W/M | J-C1, J-C6 | FR-CUS-002, 003 |
| C-12 | My profile | W/M | J-C6 | FR-CUS-001 |
| C-13 | Notification settings & language | W/M | J-C6 | FR-NOT-005, FR-LOC-001 |
| C-14 | Delete account | W/M | J-C6 | FR-AUTH-010 |
| C-15 | Booking detail + timeline (arrival OTP, chat entry, cancel, no-show report) | W/M | J-C2, J-C4 | FR-BKS-002, FR-BKS-005, FR-BKF-006, FR-CAN-004 |
| C-16 | Compare quotes | W/M | J-C3 | FR-QUO-005 |
| C-17 | Quote / inspection approval (version history) | W/M | J-C2, J-C3 | FR-QUO-003, 006…009 |
| C-18 | Confirm completion / report problem (completion OTP) | W/M | J-C2 | FR-BKF-009, FR-DSP-002 |
| C-19 | Payment (choose method, pay online, confirm cash amount) | W/M | J-C2 | FR-PAY-001…003 |
| C-20 | Receipt | W/M | J-C2 | FR-PAY-006 |
| C-21 | Write review | W/M | J-C2 | FR-REV-001, 002 |
| C-22 | Cancel booking (reason, fee shown) | W/M | J-C4 | FR-CAN-001…003 |
| C-23 | Report a problem / complaint | W/M | J-C5 | FR-DSP-001 |
| C-24 | My cases (complaints/disputes) | W/M | J-C5 | FR-DSP-007 |
| C-25 | My bookings list (upcoming / past / cancelled) | W/M | J-C2 | FR-CUS-004 |
| C-26 | Booking chat | W/M | J-C2 | FR-COMM-001…003 |
| C-27 | Notifications list | W/M | all | FR-NOT-001 |
| C-28 | Account hub (Account tab) | W/M | J-C6 | FR-CUS-001, FR-CUS-004 |
| C-29 | Messages list (Messages tab) | W/M | J-C2 | FR-COMM-001 |
| C-30 | My reviews (written by me) | W/M | J-C6 | FR-CUS-004, FR-REV-001 |

## Provider — individual worker, company member, company admin in provider mode (P)
| ID | Screen | Channel | Roles | Journeys | Key requirements |
|---|---|---|---|---|---|
| P-01 | "Work with us" — choose Individual / Company | W/M | New provider | J-W1, J-CO1 | — |
| P-02 | Personal details | W/M | Worker, Member | J-W1 | FR-WRK-001 |
| P-03 | Identity documents + selfie upload | W/M | Worker, Member | J-W1, J-CO2 | FR-WRK-002, NFR-SEC-005 |
| P-04 | Services, skills, experience, evidence | W/M | Worker, Company | J-W1, J-CO1 | FR-WRK-003 |
| P-05 | Rates | W/M | Worker, Company | J-W1, J-W6 | FR-WRK-004, FR-CAT-004 |
| P-06 | Service areas | W/M | Worker, Company | J-W1, J-W6 | FR-WRK-005, FR-GEO-002 |
| P-07 | Weekly availability & days off | W/M | Worker, Company | J-W1, J-W6 | FR-WRK-005 |
| P-08 | Review & submit application | W/M | Worker, Company | J-W1 | FR-WRK-006 |
| P-09 | Application / verification status | W/M | Worker, Company | J-W1 | FR-WRK-006, 008 |
| P-10 | Job inbox & today's jobs (+ off-duty toggle) | W/M | Worker, Member | J-W2, J-W4 | FR-WRK-009 |
| P-11 | Request detail (accept / reject / quote / inspection offer) | W/M | Worker, Company admin | J-W2, J-W3 | FR-BKF-004, FR-QUO-012 |
| P-12 | Create / revise quote (line items) | W/M | Worker, Company | J-W3, J-W4 | FR-QUO-004, 007 |
| P-13 | Active job detail (address, customer first name, chat) | M/W | Worker, Member | J-W4 | FR-BKS-005 |
| P-14 | Start travel / arrival OTP entry | M/W | Worker, Member, Company admin | J-W4 | FR-BKF-006 |
| P-15 | Submit work (photos, notes, completion code entry) | M/W | Worker, Member, Company admin | J-W4 | FR-BKF-008, FR-BKF-013 |
| P-16 | Record cash received (incl. cancellation visit fee) | M/W | Worker, Member, Company admin | J-W4 | FR-PAY-002, FR-PAY-016, FR-CAN-007 |
| P-17 | Earnings | W/M | Worker | J-W5 | FR-PAY-011 |
| P-18 | Provider profile & public preview | W/M | Worker | J-W6 | FR-WRK-010, 011 |
| P-19 | Reviews received (reply) | W/M | Worker, Company | — | FR-REV-004 |
| P-20 | Provider cancel / report problem / contact support | W/M | Worker, Company | — | FR-CAN, FR-DSP-001, FR-DSP-010 |
| P-21 | Payout details (payout account, history, cash commission owed) | W/M | Worker, Company admin | J-W5 | FR-PAY-011, FR-PAY-015 |
| P-22 | Accept company invitation | W/M | Invited member | J-CO2 | FR-COM-004, FR-COM-017 |
| P-23 | Company public profile preview | W | Company admin | J-CO1 | FR-WRK-011 |
| P-24 | Reviews of my jobs (member view) | W/M | Member | — | FR-REV-006 |

## Company portal (CO)
| ID | Screen | Channel | Journeys | Key requirements |
|---|---|---|---|---|
| CO-01 | Company details | W | J-CO1 | FR-COM-001 |
| CO-02 | Business documents & authority letter | W | J-CO1 | FR-COM-002 |
| CO-03 | Members list (status, KYC, deactivate) | W | J-CO2 | FR-COM-008 |
| CO-04 | Invite member | W | J-CO2 | FR-COM-004 |
| CO-05 | Company job inbox | W/M | J-CO3 | FR-COM-007 |
| CO-06 | Assign member to job | W/M | J-CO3 | FR-COM-007 |
| CO-07 | Company earnings & reports | W | J-CO4 | FR-PAY-011 |

## Admin portal (AD) — web only
| ID | Screen | Journeys | Key requirements |
|---|---|---|---|
| AD-01 | Dashboard | J-AD1 | FR-ADM-001 |
| AD-02 | KYC queue (workers, companies, members) | J-AD1 | FR-ADM-002 |
| AD-03 | KYC application detail & decision | J-AD1 | FR-ADM-002, FR-WRK-008 |
| AD-04 | Categories | J-AD2 | FR-CAT-001, 002 |
| AD-05 | Services | J-AD2 | FR-CAT-001…005 |
| AD-06 | Pricing & commission rules | J-AD2 | FR-CAT-004…006 |
| AD-07 | Users / providers / companies search & detail | J-AD4 | FR-ADM-003 |
| AD-08 | Bookings search & detail (timeline, quotes, payments) | — | FR-ADM-004 |
| AD-09 | Disputes & complaints list | J-AD3 | FR-DSP-005 |
| AD-10 | Dispute detail & evidence | J-AD3 | FR-DSP-004 |
| AD-11 | Resolution & refund approval | J-AD3 | FR-DSP-005, FR-PAY-010 |
| AD-12 | Fraud flags & restrictions | J-AD4 | FR-TRS-002, 004 |
| AD-13 | Reports (pilot metrics, finance, CSV export) | J-AD5 | FR-ADM-008 |
| AD-14 | Audit log | J-AD5 | FR-ADM-007 |
| AD-15 | Settings & pilot areas | J-AD5 | FR-ADM-005, FR-GEO-003 |
| AD-16 | Staff & permissions | J-AD5 | FR-ADM-009 |
| AD-17 | Payments & reconciliation exceptions | — | FR-PAY-012 |
| AD-18 | Review moderation | — | FR-REV-005 |
| AD-19 | Payouts & settlements (weekly payouts, cash commission, manual refunds recovery) | — | FR-PAY-014, FR-PAY-015 |

## Support portal (SP) — web only
| ID | Screen | Journeys | Key requirements |
|---|---|---|---|
| SP-01 | My cases | J-SP1 | FR-ADM-006 |
| SP-02 | Case detail (limited data, notes, escalate) | J-SP1 | FR-ADM-006, FR-DSP-006 |

## Totals
Shared 6 · Customer 30 · Provider 24 · Company 7 · Admin 19 · Support 2 = **88 screens** (many share components).
v0.2 added C-28…C-30, P-21…P-24, AD-19 (D-029).

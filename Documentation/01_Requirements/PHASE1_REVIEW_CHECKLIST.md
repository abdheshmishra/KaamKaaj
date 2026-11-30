# Phase 1 Review Checklist

Use this to review `SRS.md`, `03_UX_Design/USER_JOURNEYS.md` and `03_UX_Design/SCREEN_INVENTORY.md`.
Tick an item only after you have read it and agree. Record answers to open decisions in `DECISIONS.md`.

## A. Open decisions (SRS §13) — answer each
- [x] OD-02 Verification standard (documents, skill check, member KYC)
- [x] OD-03 Payment provider(s) and payment timing
- [~] OD-04 Pricing policy — who sets prices answered (D-011); visit fees, materials, VAT still open (OD-04b)
- [x] OD-05 Commission rates, cash-job commission collection, payout schedule
- [~] OD-06 Response/cancellation windows answered (D-012); post-inspection rejection + provider penalties open (OD-06b)
- [x] OD-07 Auto-completion (yes/no, after how long)
- [x] OD-08 Pilot municipalities/wards
- [ ] OD-09 Data retention periods (needs legal input) — open
- [x] OD-10 Company member permissions; individual + member at the same time?
- [x] OD-11 Phone number sharing; support access to chat
- [x] OD-12 One mobile app or two
- [x] OD-13 Maps in MVP (pin only?) and provider
- [x] OD-14 "Recommended" ordering rule
- [ ] OD-15 SMS gateway — open
- [x] OD-16 Support hours and dispute targets
- [x] OD-17 Bikram Sambat dates
- [x] OD-18 Minimum age
- [ ] OD-01 Brand (can stay deferred)

## B. [PROPOSED] items — accept, change or reject  (all accepted 2026-11-30, D-026)
- [x] Fine-grained admin permissions (§3)
- [x] One account, several roles, one active role context (FR-AUTH-006)
- [x] Admin/support login = password + OTP (FR-AUTH-008)
- [x] Public name shown as first name + last initial (FR-WRK-011)
- [x] Company members do their own KYC (FR-COM-005)
- [x] One company per worker; not individual and member at once (FR-COM-010)
- [x] Max 5 providers notified per quote request; request expires in 7 days (FR-QUO-002, 011)
- [x] No-show grace period 30 min (FR-CAN-004)
- [x] Chat open until 7 days after completion (FR-COMM-001)
- [x] Review window 14 days (FR-REV-001)
- [x] Exact address hidden until booking accepted (J-W2)
- [x] Company accept → Assigned → Accepted when member assigned (§6.3)
- [x] No cancellation during InProgress/WorkSubmitted — use dispute instead (§6.3)
- [x] Admin portal English-only for MVP (FR-LOC-001)
- [x] NFR targets: backups/RPO/RTO, performance, 99.5% uptime, Android 9+/iOS 16+

## C. Content review
- [ ] Personas (§2) match the people you expect in the pilot.
- [ ] Permission matrix (§3) — no role can do more than it should.
- [ ] Booking state machine (§6.3) — walk through scenarios S-1 … S-8 (§6.4).
- [ ] MVP vs later table (§12) — nothing important missing, nothing extra.
- [ ] Every journey has its screens; every MVP screen belongs to a journey.

## D. Sign-off (Phase 1 exit criteria, part 1)
- [x] SRS version bumped to 1.0 and approved (2026-11-30, project owner).
- [x] Booking, quote, payment and dispute rules approved (open sub-items OD-04b, OD-06b tracked).
- [x] MVP scope frozen — later changes go through DECISIONS.md (D-027).

Remaining Phase 1 work after sign-off: design system + per-screen specifications, ERD/schema (M02),
API contracts (M03).

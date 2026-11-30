# ROADMAP — Worker Marketplace

Last updated: 2026-11-30

Status labels: `NOT STARTED` · `IN PROGRESS` · `BLOCKED` · `IN REVIEW` · `DONE` · `DEFERRED`.
A phase is DONE only when **every** exit criterion is demonstrated with evidence.

> Numbering note: the baseline PDF uses three numbering schemes (roadmap Phases 0–11, prompt
> Phases 0–14, milestones M00–M12). This file uses the **roadmap Phases 0–11** as canonical, with the
> matching milestone and PDF prompt listed per phase. See DECISIONS D-005.

## Summary

| Phase | Name | Milestone(s) | PDF prompt | Status |
|---|---|---|---|---|
| 0 | Project control and setup | M00 | Phase 0 | IN REVIEW |
| 1 | Requirements and UX design (SRS, journeys, screens, ERD, API contracts) | M01, M02, M03 | Phases 1–4 | NOT STARTED |
| 2 | Backend foundation and identity | M04 | Phase 5 | NOT STARTED |
| 3 | Catalog, worker and company onboarding | M05 | Phase 6 | NOT STARTED |
| 4 | Booking and quotation engine | M06 | Phase 7 | NOT STARTED |
| 5 | Customer web application | M07 | Phase 8 | NOT STARTED |
| 6 | Worker web and company portal | M07 | Phase 9 | NOT STARTED |
| 7 | Mobile applications | M08 | Phase 10 | NOT STARTED |
| 8 | Real-time, maps and notifications | M09 | Phase 11 | NOT STARTED |
| 9 | Payments, ledger and reconciliation | M10 | Phase 12 | NOT STARTED |
| 10 | Admin, trust and support | M11 | Phase 13 | NOT STARTED |
| 11 | QA, security and pilot launch | M12 | Phase 14 | NOT STARTED |

---

## Phase 0 — Project control and setup  (0.5–1 week) — IN REVIEW
Goal: repository, documentation, coding standards, environments and task tracking.

Work items
- [x] Create folder structure (Backend, Frontend, Database, Documentation/00–08).
- [x] Create PROJECT_CONTEXT, ROADMAP, PROGRESS_LOG, DECISIONS, KNOWN_ISSUES, SESSION_HANDOVER,
      API_CONTRACT, DATABASE_SCHEMA.
- [x] Temporary internal name `WorkerMarketplace`; public brand undecided.
- [x] Inventory installed tools (see `Documentation/07_Deployment/ENVIRONMENT_SETUP.md`).
- [ ] Install .NET 10 SDK (KI-001) and a working SQL Server instance (KI-002) + SSMS.
- [x] Git repo initialised, `.gitignore`, `.editorconfig`, `.gitattributes`.
- [ ] Initial commit on `main`, then `develop` branch created.

Exit criteria
- [x] Repository has a documented clean initial state (no code yet; README explains layout).
- [ ] Project control documents exist **and are committed**.
- [x] Environment versions and setup instructions are recorded.

## Phase 1 — Requirements and UX design  (1–2 weeks + design time)
Goal: SRS, personas, journeys, wireframes, design system, MVP scope; then ERD and API contracts.

Work items
- [ ] SRS with requirement IDs, role/permission matrix, user stories, acceptance criteria (`01_Requirements/SRS.md`).
- [ ] Customer, worker, company, admin and support journeys.
- [ ] Screen inventory + low-fidelity wireframes (`03_UX_Design/`).
- [ ] Design system: tokens, components, responsive rules, accessibility, English/Nepali localisation,
      loading/empty/error states.
- [ ] Review fixed-price and quotation flows with sample scenarios.
- [ ] Freeze MVP scope and record deferred features.
- [ ] M02: ERD and detailed schema (`04_Database/DATABASE_SCHEMA.md`) — approval before any migration.
- [ ] M03: API contracts (`05_API/API_CONTRACT.md`) — DTOs, status codes, policies, idempotency.

Exit criteria
- [ ] SRS reviewed and versioned.
- [ ] Every MVP journey has screens and acceptance criteria.
- [ ] Booking, quote, payment and dispute rules approved.
- [ ] MVP scope frozen; changes go through DECISIONS.md.

## Phase 2 — Backend foundation and identity  (2–3 weeks)
- [ ] API, Application, Core, Infrastructure, Tests projects.
- [ ] SQL Server + EF Core migrations.
- [ ] Users, roles, OTP provider abstraction, login, refresh-token rotation.
- [ ] Policy-based authorization and account status checks.
- [ ] Structured logging, global exception handling, health checks, API versioning, Swagger.
- [ ] Unit/integration test foundation; seed reference roles.

Exit: migrations apply to clean DB · auth tests pass · cross-role access rejected · no secrets committed, logs don't expose OTPs/documents.

## Phase 3 — Catalog, worker and company onboarding  (2–3 weeks)
- [ ] Categories, services, configurable pricing models.
- [ ] Worker profile, skills, rates, availability, service areas.
- [ ] Company profile, documents, members, role-scoped access.
- [ ] Secure document upload + admin review workflow.
- [ ] Worker search filters and verification labels.

Exit: admin edits catalog without code changes · unapproved providers can't accept bookings · company isolation · search returns only eligible providers.

## Phase 4 — Booking and quotation engine  (2–4 weeks)
- [ ] Fixed-price booking creation and acceptance.
- [ ] Custom job request + provider quotation submission.
- [ ] Quote items, expiry, approval, revisions.
- [ ] Assignment and conflict prevention.
- [ ] Arrival verification, work evidence, completion OTP.
- [ ] Cancellation, status history, dispute entry points.

Exit: all allowed/forbidden transitions tested · concurrent accept can't double-assign · price changes need approval · completion needs customer confirmation.

## Phase 5 — Customer web  (2–3 weeks)
- [ ] Registration/login, profile/addresses. - [ ] Home, discovery, worker search.
- [ ] Worker profile, prices, verification labels. - [ ] Fixed-price + quotation request flows.
- [ ] Booking timeline, notifications, chat entry, history. - [ ] Reviews and complaints.

Exit: end-to-end test booking on web · responsive mobile/desktop · backend enforces permissions · loading/empty/error/offline states.

## Phase 6 — Worker web and company portal  (2–3 weeks)
- [ ] Worker onboarding + document status. - [ ] Company admin/member management.
- [ ] Availability, service area, rates. - [ ] Booking inbox, accept/reject, quotation creation.
- [ ] Job status, evidence upload, earnings.

Exit: worker completes test job request→submission · company boundaries tested · worker can't change approved pricing or bypass status rules.

## Phase 7 — Mobile applications  (3–5 weeks)
- [ ] Expo Router + shared tokens/components. - [ ] Auth + secure token storage.
- [ ] Customer discovery/booking/history. - [ ] Worker onboarding, inbox, job updates.
- [ ] Push registration and deep links. - [ ] Permissions, camera/photo, location consent, lifecycle.

Exit: Android+iOS builds complete core flows · push works in test envs · tokens in secure storage · permissions requested only when needed.

## Phase 8 — Real-time, maps and notifications  (1–3 weeks)
- [ ] Authenticated SignalR + group authorization. - [ ] Transactional outbox + retrying delivery.
- [ ] Push + SMS provider. - [ ] Maps/geocoding, service-area search. - [ ] Booking-scoped location sharing, chat protections.

Exit: authorized real-time events · offline users see durable notifications · retries without duplicate actions · location scoped/consented/time-limited.

## Phase 9 — Payments, ledger and reconciliation  (2–4 weeks)
- [ ] Payment/ledger/commission/refund/payout rules. - [ ] Cash collection + customer confirmation.
- [ ] Merchant onboarding + sandbox. - [ ] Server-side verification, authenticated webhooks.
- [ ] Idempotency, reconciliation, refunds, audit reports.

Exit: duplicate callbacks don't duplicate ledger · success based on provider verification · cash/online reconcile · legal review before any fund-holding.

## Phase 10 — Admin, trust and support  (2–3 weeks)
- [ ] Admin dashboard, role-scoped admin. - [ ] KYC queue with reasons.
- [ ] Complaints, evidence, disputes, refunds. - [ ] Fraud flags, rate limits, restrictions, audit search.
- [ ] Operational and financial reports.

Exit: sensitive actions protected + audited · support sees only authorized data · disputes/adjustments traceable · dashboard reconciles.

## Phase 11 — QA, security and pilot launch  (3–4 weeks)
- [ ] Unit, integration, E2E, device tests. - [ ] Security review. - [ ] Backup/restore, monitoring, incidents.
- [ ] Privacy, terms, refund policy, provider agreements (legal review). - [ ] Limited pilot. - [ ] Feedback + metrics.

Exit: no open critical/high security issues · restore demonstrated · bookings/payments reconcile · support & disputes operational.

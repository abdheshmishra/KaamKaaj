# PROJECT_CONTEXT — Worker Marketplace

> Short current truth. Read this first in every session. Source baseline:
> `WorkerMarketplace_Project_Roadmap_and_Progress_Tracker.pdf` v1.0 (29 Nov 2026), in this folder.

Last updated: 2026-11-30 (decisions added)

## Product
A Nepal-first trusted service marketplace connecting customers with verified individual tradespeople
and registered service companies. Customers discover, compare, book, communicate, approve quotations,
pay and review. Providers manage skills, availability, jobs and earnings. Admins manage verification,
safety, disputes, payments and operations.

| Item | Baseline |
|---|---|
| Internal name | `WorkerMarketplace` (code/namespaces). Repo folder is `D:\KaamKaaj`. Public brand **undecided**. |
| Launch market | Kathmandu Valley first; expand after pilot validation |
| Platforms | Customer + worker Android/iOS apps; customer/worker web; admin web portal |
| Booking types | Fixed-price service bookings **and** quotation-based custom jobs |
| Payments | Cash + online (eSewa/Khalti or other authorized Nepal providers, subject to merchant onboarding) |
| Providers | Individual workers and registered companies |
| Roles | Customer, Individual worker, Company administrator, Company member, Administrator, Support agent |

### MVP service categories
Plumbing, Electrical, Carpentry, Painting, Cleaning, Masonry. Admin must be able to add categories and
services without a code release. Later categories (appliance repair, AC, pest control, etc.) are **not** MVP.

## Stack
| Layer | Technology |
|---|---|
| Web (customer, worker, admin) | React + Vite + TypeScript |
| Mobile | React Native + Expo + TypeScript (Expo Router) |
| API | ASP.NET Core Web API, modular monolith, `/api/v1/` — **.NET 9** (SDK 9.0.101 pinned by `global.json`, D-031); upgrade to .NET 10 LTS later (KI-001) |
| Database | Microsoft SQL Server + EF Core migrations |
| Real-time | SignalR; durable outbox for notifications; push + SMS providers |
| Files | Private object storage, time-limited URLs |
| CI/CD | GitHub Actions |

## Architecture
Modular monolith (no microservices initially). Projects:
`WorkerMarketplace.API`, `.Application`, `.Core`, `.Infrastructure`, `.Tests`.

Backend modules: Identity & Access · Customers · Workers · Companies · Catalog & Pricing · Bookings ·
Payments & Ledger · Communication · Trust & Safety · Administration & Reporting.

## Non-negotiable business rules
- One confirmed provider assignment per booking.
- Server-side availability checks + concurrency protection against double-booking.
- Approved quotations are immutable; changes create a new version needing customer approval.
- A worker cannot unilaterally mark a booking completed.
- Arrival OTP and completion OTP are separate; completion is never forced when customer reports a problem.
- Every cancellation records actor, reason, timestamp, policy.
- Disputes preserve evidence and pause affected settlement/refund actions.
- Reviews only for eligible completed bookings; no duplicates.
- Financial transactions and audit history are never silently overwritten/deleted (append-only ledger, reversal entries).
- Booking status transitions are explicit server-side state machine; clients never set arbitrary statuses.
- No informal platform wallet / escrow without legal review and an authorized payment partner.

Booking statuses (draft): Requested, Assigned, Accepted, WorkerEnRoute, Arrived, Inspection,
QuotationPending, QuotationApproved, InProgress, WorkSubmitted, Completed, Disputed, Cancelled, Refunded.

## Key business decisions (2026-11-30, see DECISIONS.md D-010…D-026)
- Launch area: whole Kathmandu Valley. Matching by service areas/wards; optional address map pin only.
- Payment: cash or one online provider; online payment only **after** customer confirms completion.
- Pricing: admin min/max per service; providers set rates within it. Commission % per category.
- Cancellation: free until provider starts travel, then visit fee. Response window 30 min same-day / 4 h scheduled.
- No auto-completion. Phone numbers visible to both sides only while a booking is active.
- KYC: citizenship/national ID + selfie (workers and company members); "Skill checked" only after a trade check.
- Company members: assigned jobs only, no quoting, no company earnings.
- Apps: one Expo codebase → customer app + provider app. Nepali mode shows BS + AD dates. Users 18+.

## Engineering conventions
- BIGINT identity keys internally; public GUID/ULID for exposed resources.
- `decimal` for money (never float/double). Times stored in Nepal time (D-048); code and API use UTC; display in `Asia/Kathmandu`.
- Never hard-delete business data: hide it with the table's flag (Status / IsActive / IsEnabled / RevokedAt / DeletedAt).
- FKs, unique/check constraints and indexes intentionally; rowversion for booking/availability/financial rows.
- API: request/response DTOs, server validation, consistent error envelope, pagination, policy auth,
  idempotency for payment/booking ops, OpenAPI.
- Structured logs with correlation IDs; never log OTPs, tokens or documents.
- No secrets in source control (use user-secrets / environment variables).

## Working rules
1. Start each session by reading `SESSION_HANDOVER.md`, this file, `ROADMAP.md`, `PROGRESS_LOG.md`,
   `DECISIONS.md`, `KNOWN_ISSUES.md`.
2. One agreed task at a time; stay inside the current phase.
3. Never mark anything DONE without evidence (commands + results).
4. Update progress files and `SESSION_HANDOVER.md` at the end of every session.

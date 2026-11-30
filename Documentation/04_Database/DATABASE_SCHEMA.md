# DATABASE_SCHEMA — Worker Marketplace

Status: **NOT STARTED** (Phase 1 / M02). Logical entity inventory only. No migration may be generated
until the detailed schema is approved.

## Standards
- BIGINT identity PKs; public GUID/ULID for exposed resources.
- `decimal(18,2)` (or agreed precision) for money — never float.
- UTC `datetime2`; display in Asia/Kathmandu.
- FKs, unique/check constraints, intentional indexes.
- `rowversion` on bookings, assignments, availability and financial rows.
- Append-only ledger; reversal entries instead of edits.
- Minimise sensitive data; documents in private storage, DB holds references only.

## Entity inventory (from baseline)
| Domain | Tables |
|---|---|
| Identity | Users, Roles, UserRoles, RefreshTokens, OTPRequests, UserSessions |
| Customer | CustomerProfiles, Addresses |
| Worker | WorkerProfiles, WorkerDocuments, WorkerSkills, WorkerServices, WorkerRates, WorkerAvailability, WorkerServiceAreas |
| Company | CompanyProfiles, CompanyDocuments, CompanyMembers, CompanyInvitations |
| Catalog | ServiceCategories, Services, ServicePricingRules |
| Location | Provinces, Districts, Municipalities, Areas (seed verified Kathmandu Valley data) |
| Booking | Bookings, BookingAssignments, BookingQuotes, BookingQuoteItems, BookingStatusHistory, BookingPhotos, BookingOTPs |
| Payment | Payments, PaymentTransactions, LedgerEntries, Commissions, Refunds, Payouts |
| Communication | Conversations, ConversationMembers, Messages, Notifications, NotificationOutbox |
| Trust | Reviews, Complaints, Disputes, FraudFlags, AdminActions, AuditLogs |

## Detailed schema
_To be designed in Phase 1 (M02)._

## Migration notes
_None._

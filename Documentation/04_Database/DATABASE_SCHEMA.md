# DATABASE_SCHEMA — Worker Marketplace

| Item | Value |
|---|---|
| Version | 1.1 — APPROVED (D-034); v1.1 fixes from API work applied (D-035) |
| Milestone | Phase 1 / M02 — ERD and detailed schema |
| Status | **APPROVED.** Migrations may be generated in Phase 2, following the plan in §8. |
| Target | SQL Server 2016 SP3 (compatibility level 130), database `WorkerMarketplace_Dev` on 192.168.9.85 (D-030) |
| ORM | EF Core 9 (.NET 9, D-031), code-first migrations |
| Detail | Every table and column: `SCHEMA_TABLES.md` (77 tables) |
| Sources | SRS v1.1 (incl. §15), DECISIONS D-010…D-032, screen specs v0.2 |

---

## 1. Conventions

| Topic | Rule | Why |
|---|---|---|
| Schemas | One SQL schema per backend module: `idn` identity, `geo` locations, `cus` customers, `cat` catalog, `prv` providers, `bkg` bookings, `pay` payments, `com` communication, `trs` trust & safety, `fil` files, `ops` admin/audit | Mirrors the modular monolith; each module owns its tables and EF configuration |
| Keys | `Id bigint IDENTITY` (small reference tables: `smallint`/`int`). Exposed resources also have `PublicId uniqueidentifier` (GUID v7 from .NET 9 `Guid.CreateVersion7()`), UNIQUE | Internal joins stay small and fast; APIs never expose sequential IDs (no guessing other people's records) |
| Human references | `Bookings.BookingNumber` `WM-10001`, `Cases.CaseNumber` `CS-1001` from SQL SEQUENCEs | Short codes customers and support can read over the phone |
| Money | `decimal(18,2)`, NPR, never float. Percent `decimal(5,2)` | Exact arithmetic |
| Time | `datetime2(3)` in **Nepal time** (UTC+05:45, D-048, v1.2); column names have no `Utc` ending (`CreatedAt`). The application works in UTC and converts at the database boundary; the API sends UTC. Weekly availability uses local `time(0)`. SQL Server history-period columns (`ValidFromUtc/ValidToUtc`) stay UTC | Owner's choice: readable times in SSMS and reports; one clock inside the code |
| Text | `nvarchar` for anything a person types or reads (Nepali Devanagari). `varchar` only for codes, phone numbers, statuses | Nepali stored correctly; codes stay compact |
| Statuses/types | `varchar(30)` + `CHECK` with the allowed values, mapped to C# enums (EF value converter to string) | Readable in SSMS and reports; still constrained |
| Admin-editable lists | Lookup tables (`ops.ReasonCodes`, `cat.*`, `geo.Wards.IsEnabled`, `ops.SystemSettings`) | Changes without a code release (FR-CAT-001, UX-37) |
| Standard columns | `CreatedAtUtc`, `CreatedByUserId`, `UpdatedAtUtc`, `UpdatedByUserId` — filled by an EF `SaveChanges` interceptor | Who/when on every row |
| Concurrency | `rowversion` on bookings, assignments, quotes, payments, payouts, providers, cases and other contested rows | Concurrent accepts, double edits (NFR-REL-002) fail safely with 409 |
| Append-only | Status history, quote items, ledger entries, payment transactions, audit logs, OTP/terms records: a trigger rejects UPDATE/DELETE; corrections are new rows | FR-BKS-002, FR-PAY-007, NFR-SEC-004 |
| History of settings | SQL Server **temporal tables** for catalog, provider rates, wards and settings | Free "what was the price/range on date X" for disputes and audits |
| JSON | `nvarchar(max)` + `CHECK (ISJSON(col) = 1)` — only for payloads, audit snapshots and event props | SQL 2016 has no JSON type |
| Deletes | No hard deletes of business records; things are hidden with a per-table flag (Status, IsActive, IsEnabled, RevokedAt, DeletedAt — D-048). Users are **anonymised** (`Users.Status = Anonymised`, phone/name cleared) while bookings and ledger stay (FR-AUTH-010) | Financial and dispute history must survive |
| Secrets | OTPs and refresh tokens stored as hashes only. Arrival/completion codes stored encrypted + hashed (§6, DB-06). Payout account numbers encrypted in the app | A database leak doesn't expose usable codes or account numbers |
| Files | Database stores metadata and a private storage key only (`fil.Files`); bytes live in private object storage | NFR-SEC-005 |
| Naming | Tables plural PascalCase, columns PascalCase, FKs `<Entity>Id`, indexes `IX_<Table>_<Cols>`, unique `UX_…`, checks `CK_…` | Predictable |

---

## 2. Big picture

```mermaid
flowchart LR
  subgraph idn[Identity]
    Users --- UserRoles --- Roles
    Users --- StaffPermissions --- Permissions
    Users --- UserSessions --- RefreshTokens
  end
  subgraph prv[Providers]
    Providers --- CompanyProfiles
    Providers --- CompanyMembers
    WorkerProfiles
    Providers --- ProviderServices
    Providers --- ProviderServiceAreas
    ProviderApplications --- KycDocuments
  end
  subgraph cat[Catalog]
    ServiceCategories --- Services
    ServiceCategories --- CommissionRules
  end
  subgraph bkg[Bookings]
    JobRequests --- Quotes --- QuoteVersions --- QuoteItems
    JobRequests --- InspectionOffers
    Bookings --- BookingAssignments
    Bookings --- BookingStatusHistory
    Bookings --- BookingOtps
  end
  subgraph pay[Payments]
    Payments --- PaymentTransactions
    LedgerEntries --- LedgerAccounts
    Payouts --- PayoutRuns
  end
  subgraph trs[Trust]
    Reviews
    Cases --- DisputeResolutions
  end
  Users --> Providers
  Users --> WorkerProfiles
  Services --> ProviderServices
  geo[(geo.Wards)] --> ProviderServiceAreas
  Users --> Bookings
  Providers --> Bookings
  Services --> Bookings
  Bookings --> Payments
  Bookings --> Reviews
  Bookings --> Cases
  Bookings --> com[(com.Conversations)]
```

---

## 3. ERD by area
Columns shown are the keys and the fields that explain relationships. Full definitions: `SCHEMA_TABLES.md`.

### 3.1 Identity, customers and locations
```mermaid
erDiagram
  Users ||--o{ UserRoles : has
  Roles ||--o{ UserRoles : grants
  Users ||--o{ StaffPermissions : "staff only"
  Permissions ||--o{ StaffPermissions : grants
  Users ||--o{ UserSessions : opens
  UserSessions ||--o{ RefreshTokens : rotates
  Users ||--o{ OtpRequests : requests
  Users ||--o{ TermsAcceptances : accepts
  Users ||--o| CustomerProfiles : is
  Users ||--o{ Addresses : saves
  Provinces ||--o{ Districts : contains
  Districts ||--o{ Municipalities : contains
  Municipalities ||--o{ Wards : contains
  Wards ||--o{ Addresses : locates
  Users {
    bigint Id PK
    uuid PublicId UK
    varchar PhoneNumber UK
    varchar Status
    bit IsStaff
  }
  Addresses {
    bigint Id PK
    bigint UserId FK
    int WardId FK
    decimal Latitude "nullable"
  }
  Wards {
    int Id PK
    int MunicipalityId FK
    tinyint WardNo
    bit IsEnabled
  }
```

### 3.2 Providers, companies and KYC
```mermaid
erDiagram
  Users ||--o| WorkerProfiles : "works as"
  Users ||--o{ Providers : owns
  Providers ||--o| CompanyProfiles : "if company"
  Providers ||--o{ CompanyMembers : employs
  Users ||--o{ CompanyMembers : "member of (max 1 active)"
  Providers ||--o{ CompanyInvitations : sends
  Users ||--o{ ProviderApplications : submits
  ProviderApplications ||--o{ KycDocuments : includes
  ProviderApplications ||--o{ ApplicationChecks : "reviewed with"
  Providers ||--o{ ProviderBadges : earns
  Providers ||--o{ ProviderServices : offers
  Services ||--o{ ProviderServices : "offered by"
  Providers ||--o{ ProviderServiceAreas : covers
  Wards ||--o{ ProviderServiceAreas : "covered by"
  Providers ||--o{ AvailabilityRules : "works hours"
  Providers ||--o{ DaysOff : takes
  Providers ||--o{ PayoutAccounts : "paid to"
  Providers {
    bigint Id PK
    varchar Type "Individual|Company"
    bigint OwnerUserId FK
    varchar Status "KYC status"
    decimal RatingAverage
  }
  ProviderServices {
    bigint ProviderId PK
    int ServiceId PK
    decimal Rate "within Min..Max"
    varchar RateStatus
  }
  CompanyMembers {
    bigint CompanyProviderId FK
    bigint UserId FK
    varchar MemberRole
    bit IsOnDuty
  }
```

### 3.3 Catalog
```mermaid
erDiagram
  ServiceCategories ||--o{ Services : groups
  ServiceCategories ||--o{ CommissionRules : "commission over time"
  ServiceCategories ||--o{ ProviderBadges : "skill checked in"
  Services {
    int Id PK
    int CategoryId FK
    varchar BookingMode
    varchar PriceBasis
    decimal MinPrice
    decimal MaxPrice
    decimal VisitFee
  }
  CommissionRules {
    int Id PK
    int CategoryId FK
    decimal CommissionPercent
    datetime EffectiveFromUtc
  }
```

### 3.4 Job requests, quotes and bookings
```mermaid
erDiagram
  Users ||--o{ JobRequests : creates
  JobRequests ||--o{ JobRequestRecipients : "sent to (max 5)"
  Providers ||--o{ JobRequestRecipients : receives
  JobRequests ||--o{ InspectionOffers : "may get"
  JobRequests ||--o{ Quotes : "may get"
  Bookings ||--o{ Quotes : "revision / extra work"
  Quotes ||--|{ QuoteVersions : "immutable versions"
  QuoteVersions ||--|{ QuoteItems : lines
  Users ||--o{ Bookings : books
  Providers ||--o{ Bookings : serves
  Services ||--o{ Bookings : "for service"
  JobRequests |o--o| Bookings : "becomes"
  InspectionOffers |o--o| Bookings : "becomes"
  QuoteVersions |o--o| Bookings : "approved price"
  Bookings ||--o{ BookingAssignments : "assigned (1 active)"
  Bookings ||--|{ BookingStatusHistory : "every change"
  Bookings ||--o{ BookingOtps : "arrival / completion"
  Bookings ||--o{ BookingFiles : photos
  Bookings ||--o{ ExtraWorkFlags : "member flags"
  Bookings |o--o{ Bookings : "rework follow-up"
  Bookings {
    bigint Id PK
    varchar BookingNumber UK
    varchar BookingType
    varchar Status
    datetime SlotStartUtc
    decimal EstimatedTotal
    decimal CommissionPercent "snapshot"
    rowversion RowVersion
  }
  BookingAssignments {
    bigint BookingId FK
    bigint ProviderId FK
    bigint MemberUserId FK "company jobs"
    datetime SlotStartUtc
    bit IsActive
  }
  QuoteVersions {
    bigint Id PK
    bigint QuoteId FK
    int VersionNo
    varchar Status
    decimal Total
  }
```

### 3.5 Payments, ledger and payouts
```mermaid
erDiagram
  Bookings ||--o{ Payments : "booking / cancellation fee"
  Payments ||--o{ PaymentTransactions : "provider calls (unique ref)"
  Payments ||--o{ Refunds : refunded
  Bookings ||--o| Commissions : "commission snapshot"
  LedgerAccounts ||--o{ LedgerEntries : posts
  Payments |o--o{ LedgerEntries : "source"
  Refunds |o--o{ LedgerEntries : "source"
  Payouts |o--o{ LedgerEntries : "source"
  PayoutRuns ||--o{ Payouts : "weekly"
  Providers ||--o{ Payouts : receives
  PayoutAccounts ||--o{ Payouts : "paid into"
  Providers ||--o{ CashCommissionSettlements : settles
  Payments |o--o{ ReconciliationExceptions : flagged
  LedgerEntries {
    bigint Id PK
    uuid JournalId "balanced group"
    int AccountId FK
    decimal Debit
    decimal Credit
    bigint ReversesEntryId FK
  }
```

### 3.6 Communication, trust and operations
```mermaid
erDiagram
  Bookings ||--o| Conversations : "chat"
  Conversations ||--o{ ConversationMembers : includes
  Conversations ||--o{ Messages : contains
  Users ||--o{ Notifications : receives
  Bookings ||--o{ Reviews : "1 per reviewer"
  Reviews ||--o| ReviewReplies : "provider reply"
  Bookings |o--o{ Cases : "complaint / dispute"
  Users ||--o{ Cases : raises
  Cases ||--o{ CaseMessages : thread
  Cases ||--o{ CaseRecommendations : "support advice"
  Cases ||--o| DisputeResolutions : "admin decision"
  DisputeResolutions ||--|{ DisputeOutcomes : "combinable"
  Users ||--o{ AccountRestrictions : "restricted / suspended"
  Users ||--o{ FraudFlags : flagged
  Users ||--o{ AuditLogs : "acts (actor)"
  ReasonCodes ||--o{ Cases : categorises
```
Not drawn: `com.OutboxMessages`, `ops.SystemSettings`, `ops.ProductEvents`, `ops.IdempotencyRecords`, `fil.Files` (referenced from many tables).

---

## 4. How the key business rules are protected

| Rule (source) | Database protection | Application protection |
|---|---|---|
| One confirmed provider per booking (FR-BKS-003) | Filtered UNIQUE on `BookingAssignments(BookingId) WHERE IsActive=1` | Accept/assign domain action |
| No double-booking (FR-BKF-005) | Filtered UNIQUE per provider/member + slot start; `rowversion` on Bookings | Transaction + `sp_getapplock` per provider for overlapping slots; availability re-check |
| Only domain actions change status (FR-BKS-001) | CHECK on allowed values; every change writes `BookingStatusHistory` (append-only) | State machine in `Bookings` module; no "set status" endpoint |
| Approved quotes immutable (FR-QUO-007) | Trigger blocks amount changes on `QuoteVersions`; `QuoteItems` append-only; totals CHECK | New version = new row |
| Worker can't complete alone (FR-BKF-013) | `CompletionMethod` recorded; Completion OTP consumed only with the customer's code | Authorization policy |
| Arrival and completion codes separate, one-time (FR-AUTH-002) | `BookingOtps.Purpose`; filtered UNIQUE for one live code per purpose; attempts columns | Purpose-bound verification, attempt limits |
| Cancellation records actor/reason/policy (FR-CAN-002) | CHECK on Bookings when Cancelled | Cancel action |
| Dispute pauses money (FR-DSP-003) | `Bookings.HasOpenDispute` | Payout/refund services refuse while set |
| One review per booking (FR-REV-002) | UNIQUE `Reviews(BookingId, ReviewerUserId)` | 14-day window check |
| Ledger never edited (FR-PAY-007) | Append-only trigger; CHECK debit/credit; reversals via `ReversesEntryId` | Posting service writes balanced journals; nightly balance check |
| Duplicate callbacks (FR-PAY-004) | UNIQUE `PaymentTransactions(ProviderName, ProviderTxnRef, Kind)`; `Payments.IdempotencyKey` UNIQUE | Verify with provider before marking Paid |
| Idempotent API calls (NFR-REL-001) | `ops.IdempotencyRecords` PK (UserId, Key) | Middleware |
| One company per worker (FR-COM-010) | Filtered UNIQUE `CompanyMembers(UserId) WHERE Status='Active'` | Individual-vs-member rule |
| Company data isolation (FR-COM-009) | Every company-owned row carries `ProviderId`/`CompanyProviderId` | All queries filtered by the caller's company (EF global query filter + policy tests) |
| Admins can't edit own permissions (UX-32) | CHECK `GrantedByUserId <> UserId` | Last `staff.manage` holder check |
| Activation rules (UX-38/39) | CHECKs on categories/services | Admin UI validation |

---

## 5. Data volumes (pilot estimate, for index planning)
Assumed for design only (not a forecast): ~5,000 customers, ~300 providers, ~200 bookings/day → ~75,000 bookings/year,
~1 M status-history rows/year, ~3 M chat messages/year, ~0.5 M ledger lines/year. All comfortably within one SQL
Server instance; the listed indexes cover the screen queries (search by ward + service, inbox by provider + status,
admin queues by status + due time).

---

## 6. Design choices that need your approval

| ID | Choice | Alternative considered | Recommendation |
|---|---|---|---|
| DB-01 | One `Providers` table for both individual workers and companies; people who do the work are `WorkerProfiles` | Separate WorkerProviders and CompanyProviders tables | One table: search, bookings, reviews and payouts all point to one "provider" |
| DB-02 | Statuses as text + CHECK (`'Requested'`) | Numeric codes + lookup tables | Text: readable in SSMS and reports |
| DB-03 | Complaints, disputes, support contacts, follow-ups and no-shows are one `trs.Cases` table with a `Type` | Separate tables per type | One table: same workflow, assignment and deadlines |
| DB-04 | Baseline `AdminActions` merged into `ops.AuditLogs` | Two tables | One audit trail is easier to search |
| DB-05 | Double-entry ledger (`LedgerAccounts` + `LedgerEntries`) | Single "transactions" list | Double entry: reconciliation and payouts add up by construction |
| DB-06 | Arrival/completion codes stored **encrypted (reversible)** plus a hash, so the customer app can show the code again | Hash only (code shown once, lost if the app closes) | Encrypted: customers often reopen the app at the door; key kept outside the DB |
| DB-07 | Temporal (system-versioned) tables for catalog, provider rates, wards and settings | Manual history tables | Temporal: built into SQL 2016 and EF Core |
| DB-08 | Commission: rule history in `CommissionRules` **and** a percent snapshot on each booking | Snapshot only | Both: history for reports, snapshot for correctness |
| DB-09 | Address snapshot copied onto each booking | Booking points to the live address only | Snapshot: editing/deleting an address never changes past bookings |
| DB-10 | Notification text rendered and stored in the user's language at creation | Store a template + parameters | Rendered: simpler; language changes affect only new notifications |

---

## 7. Risks and open points

| ID | Risk / gap | Impact | Proposed handling |
|---|---|---|---|
| DR-01 | **Company capacity is undefined.** A company may serve several bookings at once, but the SRS has no rule for how many. | Without a limit, a company could accept more jobs than it has free members | Proposal: a company can accept a booking only if at least one active, on-duty, available member exists for that slot; assignment then blocks that member. Needs owner OK (new business rule). |
| DR-02 | SQL Server 2016 is out of extended support (KI-006) and EF Core 9 tests against newer versions | Possible SQL generation issues; no security patches | Set EF `UseCompatibilityLevel(130)`; Phase 2 spike runs all migrations and the test suite on the real server before any feature work |
| DR-03 | `sysadmin` login shared with other databases (KI-006) | A wrong script could hit other databases | Migrations target only `WorkerMarketplace_Dev`; request a dedicated `db_owner`-only login before Phase 2 |
| DR-04 | Encryption keys (OTP display, payout accounts) need safe storage | Lost key = unreadable data; leaked key = exposed data | Dev: `dotnet user-secrets`. Before pilot: a proper secret store; key rotation plan in Phase 11 |
| DR-05 | Retention periods not decided (OD-09) | Can't schedule deletion of KYC files, chat, events | Columns `RetentionUntilUtc`/`DeletedAtUtc` exist; jobs added once OD-09 is answered |
| DR-06 | Visit/inspection fee amounts and VAT (OD-04b) | Invoice/tax fields may be missing | Fee columns exist; a VAT/tax-invoice change will be a later migration |
| DR-07 | Overlapping, non-grid time slots can't be blocked by a unique index alone | Double-booking if the app lock is skipped | All slot writes go through one service using `sp_getapplock`; integration test for concurrent accepts (Phase 4 exit criterion) |
| DR-08 | Ward reference data must be verified (753 local units nationally; Kathmandu Valley subset) | Wrong areas = wrong matching | Seed from an official government list; owner/admin verifies before go-live |

---

## 8. EF Core migration plan (after approval)

1. **Phase 2 spike** (first backend task): create the solution with EF Core 9, `UseSqlServer(conn, o => o.UseCompatibilityLevel(130))`, one migration with only the `idn` + `geo` tables, applied to `WorkerMarketplace_Dev`. Proves the toolchain on SQL Server 2016.
2. **One migration per module, in dependency order:** `idn` → `geo` → `fil` → `cus` → `cat` → `prv` → `bkg` → `pay` → `com` → `trs` → `ops`. Each module owns its `IEntityTypeConfiguration` classes in its own folder.
3. **Raw SQL in migrations** (EF doesn't model these): append-only triggers, the QuoteVersions immutability trigger, sequences, filtered unique indexes with complex filters, temporal table periods (EF supports `IsTemporal()` natively).
4. **Seed data:** roles, permissions, reason codes (DESIGN_SYSTEM §5.7), system settings defaults, the 6 MVP categories, and verified Kathmandu Valley provinces/districts/municipalities/wards in `Database/SeedData/`.
5. **Review before apply:** every migration is also exported as a SQL script (`dotnet ef migrations script --idempotent`) into `Database/Scripts/`, reviewed, then applied. Migrations are never edited after being applied; fixes are new migrations.
6. **Clean-database test** (Phase 2 exit criterion): drop and recreate a throwaway database, apply all migrations from zero, run the integration tests.

---

## 9. Approval checklist (owner)
- [x] §1 conventions (UTC, NPR decimal, nvarchar for Nepali, text statuses, no hard deletes)
- [x] §6 design choices DB-01 … DB-10
- [x] DR-01 company capacity rule — accepted as proposed (SRS FR-COM-019)
- [~] DR-03 dedicated login — recommendation stands; owner to ask the DBA before Phase 2 (KI-006)
- [x] `SCHEMA_TABLES.md` table list (76 tables)
- [x] Approved 2026-11-30 → Phase 2 may generate migrations

## 11. Baseline entity mapping (PDF §4 → this design)
| Baseline entity | Now |
|---|---|
| Users, Roles, UserRoles, RefreshTokens, UserSessions | `idn.*` same names |
| OTPRequests | `idn.OtpRequests` (login/phone/deletion/staff) + `bkg.BookingOtps` (arrival/completion) |
| CustomerProfiles, Addresses | `cus.*` |
| WorkerProfiles | `prv.WorkerProfiles` (person) + `prv.Providers` (bookable party) |
| WorkerDocuments, CompanyDocuments | `prv.KycDocuments` (per application) |
| WorkerSkills, WorkerServices, WorkerRates | `prv.ProviderServices` (service + rate) and `prv.ProviderBadges` (skill checked) |
| WorkerAvailability | `prv.AvailabilityRules` + `prv.DaysOff` |
| WorkerServiceAreas | `prv.ProviderServiceAreas` |
| CompanyProfiles, CompanyMembers, CompanyInvitations | `prv.*` same names |
| ServiceCategories, Services | `cat.*` |
| ServicePricingRules | `cat.Services` (price basis, min/max, fees) + `cat.CommissionRules` |
| Provinces, Districts, Municipalities, Areas | `geo.*` — "Areas" = `geo.Wards` |
| Bookings, BookingAssignments, BookingStatusHistory, BookingOTPs | `bkg.*` |
| BookingQuotes, BookingQuoteItems | `bkg.Quotes` + `bkg.QuoteVersions` + `bkg.QuoteItems`; new `bkg.JobRequests`, `bkg.InspectionOffers` |
| BookingPhotos | `bkg.BookingFiles` + `fil.Files` |
| Payments, PaymentTransactions, LedgerEntries, Commissions, Refunds, Payouts | `pay.*` (+ LedgerAccounts, PayoutRuns, CashCommissionSettlements, ReconciliationExceptions) |
| Conversations, ConversationMembers, Messages, Notifications | `com.*` |
| NotificationOutbox | `com.OutboxMessages` (all outbound events) |
| Reviews | `trs.Reviews` + `trs.ReviewReplies` |
| Complaints, Disputes | `trs.Cases` (+ messages, recommendations, resolutions, outcomes) — DB-03 |
| FraudFlags | `trs.FraudFlags` + `trs.AccountRestrictions` |
| AdminActions, AuditLogs | `ops.AuditLogs` — DB-04 |
| (new) | `idn.Permissions`, `StaffPermissions`, `TermsAcceptances`, `DeviceTokens`; `ops.ReasonCodes`, `SystemSettings`, `ProductEvents`, `IdempotencyRecords` |

## 12. Change log
| Version | Date | Change |
|---|---|---|
| 0.0 | 2026-11-30 | Entity inventory from baseline PDF |
| 0.1 | 2026-11-30 | Full logical/physical design: conventions, ERDs, 76 tables, rule protection, risks, migration plan |
| 1.0 | 2026-11-30 | Approved by owner, including DR-01 company capacity rule (D-034) |
| 1.1 | 2026-11-30 | API-work fixes T-01…T-17 and decisions Q-01…Q-41 (D-035): PublicIds on 16 tables, staff password links (+1 table), new columns, statuses, settings, receipt numbers, company assignment index change |
| 1.2 | 2026-12-01 | D-048: stored times in Nepal time, `Utc` dropped from column names; `IsActive` added to provider service areas, weekly hours and KYC documents (hide instead of delete) |

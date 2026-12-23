# Schema Tables — Worker Marketplace (detailed definitions)

Version 1.1 · 2026-11-30 · Phase 1 / M02 · **APPROVED (D-034); v1.1 technical fixes and API decisions applied (D-035); v1.2 (D-048): stored times are Nepal time and column names have no `Utc` ending; v1.3 (D-051): 5 columns renamed to plainer names** — changes marked `(v1.1)`.
Read `DATABASE_SCHEMA.md` first for conventions, diagrams, risks and the approval checklist.

**How to read a column line:** `Name` type `NULL` (only when nullable) — notes.
Every table also has the **standard columns** unless it says otherwise:
`CreatedAt datetime2(3)` (Nepal time; default `DATEADD(MINUTE, 345, SYSUTCDATETIME())`), `CreatedByUserId bigint NULL`,
`UpdatedAt datetime2(3) NULL`, `UpdatedByUserId bigint NULL`. Tables marked **[RV]** also have
`RowVersion rowversion` for optimistic concurrency. Tables marked **[APPEND-ONLY]** have no Updated* columns and a
trigger that rejects UPDATE and DELETE. Tables marked **[TEMPORAL]** are SQL Server system-versioned tables
(history kept automatically in `<schema>.<Table>History`).

Status and type columns are `varchar(30)` with a `CHECK` constraint listing the allowed values (shown in `{ }`).
They map one-to-one to C# enums. Admin-editable lists (reasons) are lookup tables instead.

---

## 1. `idn` — Identity and access

### idn.Users [RV]
- `Id` bigint IDENTITY PK
- `PublicId` uniqueidentifier — UNIQUE; exposed in APIs (generated in app, GUID v7)
- `PhoneNumber` varchar(15) NULL — E.164 `+97798XXXXXXXX`; UNIQUE filtered `WHERE PhoneNumber IS NOT NULL AND IsStaff = 0`, and separately UNIQUE `WHERE PhoneNumber IS NOT NULL AND IsStaff = 1` — a staff member's phone may also have a separate customer account (v1.1, T-18 / Q-20); NULL after anonymisation
- `PhoneVerifiedAt` datetime2(3) NULL
- `FullName` nvarchar(150) NULL — NULL until A-03 completed
- `Email` nvarchar(256) NULL — staff: required work email (CHECK: `IsStaff = 0 OR Email IS NOT NULL`); UNIQUE filtered where not null
- `PreferredLanguage` char(2) — `{en, ne}`, default `en`
- `Status` varchar(30) — `{PendingProfile, Active, Restricted, Suspended, Deactivated, Anonymised}` (FR-AUTH-007/012)
- `IsStaff` bit — admin/support accounts (FR-AUTH-008/014)
- `PasswordHash` nvarchar(256) NULL — staff only (ASP.NET Core Identity v3 hash); CHECK: `IsStaff = 1 OR PasswordHash IS NULL`
- `MustChangePassword` bit — staff set-up/reset link flow (F-03)
- `FailedLoginCount` tinyint default 0; `LockedUntil` datetime2(3) NULL — staff login lockout (v1.1)
- `LastLoginAt` datetime2(3) NULL
- `DeletionRequestedAt` datetime2(3) NULL; `AnonymisedAt` datetime2(3) NULL (FR-AUTH-010/013)
- Indexes: `IX_Users_Status`

### idn.Roles
- `Id` smallint PK (seeded, not identity) — 1 Customer, 2 IndividualWorker, 3 CompanyAdmin, 4 CompanyMember, 5 Admin, 6 SupportAgent
- `Code` varchar(30) UNIQUE; `Name` nvarchar(60)
- No standard columns (reference data).

### idn.UserRoles
- `UserId` bigint FK→Users; `RoleId` smallint FK→Roles; PK (`UserId`, `RoleId`)
- `GrantedAt` datetime2(3); `RevokedAt` datetime2(3) NULL
- A user holds several roles; the active role is per session (FR-AUTH-006).

### idn.Permissions
- `Id` smallint PK (seeded); `Code` varchar(50) UNIQUE — `dashboard.view, kyc.review, catalog.manage, pricing.manage, users.view, users.restrict, bookings.view, bookings.cancel, bookings.complete-manual, disputes.view, disputes.resolve, refunds.approve, payments.view, payments.reconcile, payouts.manage, fraud.manage, reviews.moderate, reports.view, audit.view, settings.manage, staff.manage, cases.assign, cases.assigned, bookings.view-limited, chat.read-for-assigned-case`
- `Description` nvarchar(200)

### idn.StaffPermissions [APPEND-ONLY history via RevokedAt]
- `Id` bigint IDENTITY PK; `UserId` bigint FK→Users; `PermissionId` smallint FK→Permissions
- `GrantedByUserId` bigint FK→Users; `GrantedAt`; `RevokedByUserId` bigint NULL; `RevokedAt` NULL
- UNIQUE filtered (`UserId`, `PermissionId`) `WHERE RevokedAt IS NULL`
- CHECK `GrantedByUserId <> UserId` (admins can't change their own permissions — UX-32). "Last `staff.manage` holder" rule is enforced in the application.

### idn.OtpRequests [APPEND-ONLY except attempt/consume columns]
- `Id` bigint IDENTITY PK
- `PhoneNumber` varchar(15); `UserId` bigint NULL FK→Users
- `Purpose` varchar(30) — `{Login, PhoneChangeOld, PhoneChangeNew, AccountDeletion, StaffLogin}`
- `CodeHash` varbinary(32) — HMAC-SHA256(code, server secret); the code itself is never stored or logged
- `ExpiresAt` datetime2(3); `AttemptCount` tinyint default 0; `MaxAttempts` tinyint default 5
- `ConsumedAt` datetime2(3) NULL; `InvalidatedAt` datetime2(3) NULL
- `RequestIp` varchar(45) NULL; `DeviceId` varchar(64) NULL
- Indexes: (`PhoneNumber`, `Purpose`, `CreatedAt` DESC) — rate limits and "latest active OTP" lookup

### idn.StaffPasswordLinks (v1.1, T-02)
- `Id` bigint IDENTITY PK; `UserId` FK→Users (staff only)
- `Purpose` varchar(30) `{SetUp, Reset}`; `TokenHash` varbinary(32) UNIQUE; `ExpiresAt` (24 h); `UsedAt` NULL
- `IssuedByUserId` FK→Users (holder of `staff.manage`)
- Login lockout: `Users.FailedLoginCount` tinyint, `Users.LockedUntil` datetime2(3) NULL (5 failures → 15 min)

### idn.UserSessions
- `Id` bigint IDENTITY PK; `PublicId` uniqueidentifier UNIQUE; `UserId` bigint FK→Users
- `ActiveRoleId` smallint FK→Roles; `App` varchar(30) `{CustomerApp, ProviderApp, CustomerWeb, ProviderWeb, AdminWeb}`
- `DeviceName` nvarchar(100) NULL; `Platform` varchar(20) NULL
- `LastSeenAt`; `RevokedAt` NULL; `RevokedReason` varchar(30) NULL
- Index (`UserId`, `RevokedAt`)

### idn.RefreshTokens [APPEND-ONLY except revoke columns]
- `Id` bigint IDENTITY PK; `SessionId` bigint FK→UserSessions; `UserId` bigint FK→Users
- `TokenHash` varbinary(32) UNIQUE — SHA-256 of the token; the token itself is never stored
- `FamilyId` uniqueidentifier — reuse of a rotated token revokes the whole family (FR-AUTH-004)
- `ExpiresAt`; `UsedAt` NULL; `ReplacedByTokenId` bigint NULL FK→RefreshTokens; `RevokedAt` NULL
- Index (`FamilyId`)

### idn.TermsAcceptances [APPEND-ONLY]
- `Id` bigint IDENTITY PK; `UserId` FK→Users
- `DocumentType` varchar(30) `{Terms, Privacy, ProviderAgreement}`; `DocumentVersion` varchar(20)
- `ConfirmedOver18` bit (FR-AUTH-011/015); `AcceptedAt`; `IpAddress` varchar(45) NULL

### idn.DeviceTokens
- `Id` bigint IDENTITY PK; `UserId` FK→Users; `SessionId` NULL FK→UserSessions
- `App` varchar(30); `Platform` varchar(20) `{android, ios, web}`; `Token` varchar(512) UNIQUE; `LastSeenAt`; `DisabledAt` NULL

### idn.NotificationPreferences
- `UserId` bigint PK FK→Users; `MarketingOptIn` bit default 0 (FR-NOT-005)

---

## 2. `geo` — Locations (reference data, seeded and verified)

### geo.Provinces
- `Id` smallint PK; `NameEn` nvarchar(100); `NameNe` nvarchar(100)

### geo.Districts
- `Id` smallint PK; `ProvinceId` FK→Provinces; `NameEn`; `NameNe`

### geo.Municipalities
- `Id` int PK; `DistrictId` FK→Districts; `NameEn`; `NameNe`
- `Type` varchar(30) `{Metropolitan, SubMetropolitan, Municipality, RuralMunicipality}`

### geo.Wards [TEMPORAL]
- `Id` int IDENTITY PK; `MunicipalityId` FK→Municipalities; `WardNo` tinyint; UNIQUE (`MunicipalityId`, `WardNo`)
- `IsEnabled` bit — admin toggles pilot areas (FR-GEO-003); all Kathmandu Valley wards enabled at launch (D-021)
- Ward is the "area" used everywhere (addresses, service areas, matching).

---

## 3. `cus` — Customers

### cus.CustomerProfiles
- `UserId` bigint PK FK→Users; `ProfilePhotoFileId` bigint NULL FK→Files

### cus.Addresses [RV]
- `Id` bigint IDENTITY PK; `PublicId` uniqueidentifier UNIQUE; `UserId` FK→Users
- `Label` nvarchar(50); `WardId` int FK→Wards; `StreetLandmark` nvarchar(300)
- `Latitude` decimal(9,6) NULL; `Longitude` decimal(9,6) NULL (optional map pin, D-020); CHECK both NULL or both NOT NULL
- `IsDefault` bit; `IsDeleted` bit (bookings keep an address snapshot, so deleting is safe)
- UNIQUE filtered (`UserId`) `WHERE IsDefault = 1 AND IsDeleted = 0`

---

## 4. `cat` — Catalog and pricing

### cat.ServiceCategories [TEMPORAL] [RV]
- `Id` int IDENTITY PK; `PublicId` uniqueidentifier UNIQUE
- `NameEn` nvarchar(100); `NameNe` nvarchar(100) NULL; `DescriptionEn` nvarchar(500) NULL; `DescriptionNe` nvarchar(500) NULL
- `IconFileId` bigint NULL FK→Files; `SortOrder` int; `IsActive` bit
- CHECK `IsActive = 0 OR NameNe IS NOT NULL` (UX-38)

### cat.Services [TEMPORAL] [RV]
- `Id` int IDENTITY PK; `PublicId` uniqueidentifier UNIQUE; `CategoryId` FK→ServiceCategories
- `NameEn`, `NameNe` NULL, `DescriptionEn` NULL, `DescriptionNe` NULL (as above)
- `BookingMode` varchar(30) `{FixedPrice, Quotation, Both}`
- `PriceBasis` varchar(30) NULL `{Fixed, PerUnit, PerHour, StartingFrom}` — required when BookingMode ≠ Quotation
- `UnitNameEn` nvarchar(30) NULL; `UnitNameNe` nvarchar(30) NULL (per-unit services); `MinHours` decimal(5,2) NULL (per-hour)
- `MinPrice` decimal(18,2) NULL; `MaxPrice` decimal(18,2) NULL — provider rate range (D-011); CHECK `MinPrice <= MaxPrice`
- `VisitFee` decimal(18,2) NULL; `InspectionFee` decimal(18,2) NULL — amounts still OD-04b
- `FeeDisclosureEn` nvarchar(500) NULL; `FeeDisclosureNe` nvarchar(500) NULL
- `WhatsIncludedEn` nvarchar(1000) NULL; `WhatsIncludedNe` nvarchar(1000) NULL (v1.1)
- `DefaultDurationMinutes` smallint default 120 — slot length (v1.1, Q-01); per-hour quantity lengthens the slot
- `MaxQuantity` smallint default 20 (12 for per-hour) (v1.1, Q-02)
- `SortOrder`; `IsActive`
- CHECK active fixed-price service has range: `IsActive = 0 OR BookingMode = 'Quotation' OR (PriceBasis IS NOT NULL AND MinPrice IS NOT NULL AND MaxPrice IS NOT NULL)` (UX-39); CHECK active needs `NameNe`
- Index (`CategoryId`, `IsActive`, `SortOrder`)

### cat.CommissionRules [APPEND-ONLY except EffectiveTo]
- `Id` int IDENTITY PK; `CategoryId` FK→ServiceCategories
- `CommissionPercent` decimal(5,2) — CHECK 0–100 (D-014: per category, same for individuals and companies)
- `EffectiveFrom`; `EffectiveTo` NULL
- UNIQUE filtered (`CategoryId`) `WHERE EffectiveTo IS NULL` — one current rule per category
- Bookings store a snapshot of the percent, so rule changes never affect existing bookings (FR-CAT-006).

---

## 5. `prv` — Providers, workers and companies

**Model:** a **Provider** is the bookable party — either one individual worker or one company. A **WorkerProfile**
is a person who does jobs (an individual worker, a company member, or a company admin who works jobs).

### prv.Providers [RV]
- `Id` bigint IDENTITY PK; `PublicId` uniqueidentifier UNIQUE
- `Type` varchar(30) `{Individual, Company}`
- `OwnerUserId` bigint FK→Users — the individual worker, or the company's primary admin
- `DisplayName` nvarchar(150) — "Hari T." (first name + last initial, D-026) or company trade name
- `Status` varchar(30) `{Draft, Submitted, UnderReview, ChangesRequested, Approved, Rejected, Suspended}` (FR-WRK-006)
- `IsOnDuty` bit (individuals; companies use member-level duty) (FR-WRK-009)
- `ApprovedAt` NULL; `ReapplyAllowedAfter` NULL (30 days after rejection, UX-27)
- `RatingAverage` decimal(3,2) NULL; `RatingCount` int default 0; `CompletedJobCount` int default 0 — denormalised for search, recalculated on review/completion
- `ProfilePhotoFileId` NULL FK→Files; `BioEn` nvarchar(500) NULL; `BioNe` nvarchar(500) NULL; `MemberSince` date NULL
- UNIQUE filtered (`OwnerUserId`) `WHERE Type = 'Individual'` — one individual provider per person
- Index (`Status`, `Type`) INCLUDE (`RatingAverage`, `RatingCount`, `CompletedJobCount`)

### prv.WorkerProfiles [RV]
- `UserId` bigint PK FK→Users
- `LegalFullName` nvarchar(150); `DateOfBirth` date — 18+ checked at KYC (D-025); `Gender` varchar(20) NULL
- `AddressText` nvarchar(300); `HomeWardId` int NULL FK→Wards
- `EmergencyContactName` nvarchar(150); `EmergencyContactPhone` varchar(15); `EmergencyContactRelation` nvarchar(50) NULL (v1.1)
- `ExperienceYears` tinyint NULL
- `IdVerifiedAt` datetime2(3) NULL — set when an Approved KYC includes ID + selfie
- `IdChangePendingReview` bit — UX-27: provider is not bookable while this is 1

### prv.CompanyProfiles [RV]
- `ProviderId` bigint PK FK→Providers (Type must be Company — enforced in app + trigger)
- `LegalName` nvarchar(200); `TradeName` nvarchar(150); `RegistrationNo` varchar(50); `PanVatNo` varchar(20)
- `OfficeAddressText` nvarchar(300); `OfficeWardId` NULL FK→Wards; `ContactPhone` varchar(15) — shown to customers on company jobs (UX-18)
- `RepresentativeUserId` FK→Users; `RepresentativeTitle` nvarchar(100); `Email` nvarchar(256) NULL (v1.1)
- UNIQUE `RegistrationNo`; UNIQUE `PanVatNo`

### prv.CompanyMembers [RV]
- `Id` bigint IDENTITY PK; `CompanyProviderId` FK→Providers; `UserId` FK→Users
- `PublicId` uniqueidentifier UNIQUE — exposed in APIs (v1.1, T-01)
- `MemberRole` varchar(30) `{CompanyAdmin, Member}`
- `Status` varchar(30) `{Active, Deactivated}`; `JoinedAt`; `DeactivatedAt` NULL; `DeactivatedByUserId` NULL
- `IsOnDuty` bit (UX-17); `CanBeAssigned` bit — company admins only after personal ID verification (UX-19)
- UNIQUE filtered (`UserId`) `WHERE Status = 'Active'` — one company at a time (FR-COM-010)
- App rule: a user with an active membership cannot own an active Individual provider (D-016).

### prv.CompanyInvitations
- `Id` bigint IDENTITY PK; `CompanyProviderId` FK→Providers; `PhoneNumber` varchar(15); `DisplayName` nvarchar(150) NULL (v1.1)
- `PublicId` uniqueidentifier UNIQUE — exposed in APIs (v1.1, T-01)
- `TokenHash` varbinary(32) UNIQUE; `ExpiresAt` (7 days, UX-20)
- `Status` varchar(30) `{Pending, Accepted, Expired, Revoked}`; `AcceptedByUserId` NULL; `AcceptedAt` NULL
- Index (`CompanyProviderId`, `Status`)
- (v1.3, D-052) Index (`PhoneNumber`, `Status`) for the in-app banner; UNIQUE filtered (`CompanyProviderId`,
  `PhoneNumber`) `WHERE Status = 'Pending'`; CHECK an `Accepted` row has `AcceptedByUserId` and `AcceptedAt`

### prv.ProviderApplications [RV]  — KYC applications (one row per submission round)
- `Id` bigint IDENTITY PK; `PublicId` uniqueidentifier UNIQUE
- `Type` varchar(30) `{Individual, Company, Member, IdChange}`
- `ApplicantUserId` FK→Users; `ProviderId` NULL FK→Providers; `CompanyProviderId` NULL FK→Providers (Member type)
- `Status` varchar(30) `{Draft, Submitted, UnderReview, ChangesRequested, Approved, Rejected}`
- `CurrentStep` varchar(30) NULL — draft progress (`personal, documents, services, rates, areas, availability, company, company-documents`)
- `SubmittedAt` NULL; `ReviewStartedAt` NULL; `ReviewedByUserId` NULL; `ReviewedAt` NULL
- `DecisionReasonCodeId` NULL FK→ops.ReasonCodes; `DecisionNote` nvarchar(1000) NULL — required for Rejected/ChangesRequested (CHECK)
- `PreviousApplicationId` NULL FK→ProviderApplications (resubmission chain)
- `DraftJson` nvarchar(max) NULL CHECK ISJSON — draft changes during re-review; copied to the live profile only when Approved (v1.1, T-06)
- Index (`Status`, `SubmittedAt`) — KYC queue (AD-02)

### prv.KycDocuments
- `Id` bigint IDENTITY PK; `ApplicationId` FK→ProviderApplications; `OwnerUserId` FK→Users
- `DocumentType` varchar(30) `{CitizenshipFront, CitizenshipBack, NationalIdFront, NationalIdBack, Selfie, CompanyRegistration, PanVatCertificate, AuthorityLetter, SkillCertificate, PastWorkPhoto}` (D-013)
- `FileId` FK→Files (Sensitivity = Restricted)
- `ReviewStatus` varchar(30) `{Pending, Accepted, Rejected}`
- `DocumentNumber` nvarchar(50) NULL; `IssueDistrictId` smallint NULL FK→geo.Districts (v1.1, T-05)
- `IsActive` bit (v1.2 — a replaced document row is hidden, not deleted)

### prv.ApplicationChecks [APPEND-ONLY]
- `Id` bigint IDENTITY PK; `ApplicationId` FK; `CheckCode` varchar(50) (e.g. `doc-type-valid, name-dob-match, selfie-match, age-18, no-duplicate`)
- `Passed` bit; `CheckedByUserId` FK→Users; `CheckedAt`; `Note` nvarchar(500) NULL

### prv.ProviderBadges
- `Id` bigint IDENTITY PK; `ProviderId` FK→Providers
- `PublicId` uniqueidentifier UNIQUE — exposed in APIs (v1.1, T-01)
- `Badge` varchar(30) `{PhoneVerified, IdVerified, BusinessVerified, SkillChecked}` (FR-TRS-001)
- `CategoryId` int NULL FK→ServiceCategories — required for SkillChecked (CHECK)
- `GrantedByUserId` NULL (NULL = system, e.g. phone); `GrantedAt`; `EvidenceNote` nvarchar(500) NULL
- `RevokedAt` NULL; `RevokedByUserId` NULL
- UNIQUE filtered (`ProviderId`, `Badge`, `CategoryId`) `WHERE RevokedAt IS NULL`

### prv.ProviderServices [TEMPORAL] [RV]
- `ProviderId` FK→Providers; `ServiceId` FK→Services; PK (`ProviderId`, `ServiceId`)
- `Rate` decimal(18,2) NULL — required for fixed-price services; validated against Services.Min/Max on save (D-011)
- `RateStatus` varchar(30) `{Active, OutOfRange}` — OutOfRange after an admin changes the range (UX-14, not bookable)
- `IsActive` bit

### prv.ProviderServiceAreas
- `ProviderId` FK→Providers; `WardId` FK→Wards; PK (`ProviderId`, `WardId`); `IsActive` bit (v1.2 — removed areas are hidden, not deleted)
- Index (`WardId`) INCLUDE (`ProviderId`) — matching by area (FR-SRC-002)

### prv.AvailabilityRules
- `Id` bigint IDENTITY PK; `ProviderId` FK→Providers; `MemberUserId` bigint NULL FK→Users (member-level hours, UX-17)
- `IsActive` bit (v1.2 — replaced hours are hidden, not deleted)
- `DayOfWeek` tinyint CHECK 0–6; `StartTime` time(0); `EndTime` time(0) — Asia/Kathmandu local time; CHECK Start < End
- Index (`ProviderId`, `DayOfWeek`)

### prv.DaysOff
- `Id` bigint IDENTITY PK; `ProviderId` FK; `MemberUserId` NULL FK→Users (NULL on a company = company-wide closed day, Q-05); `OffDate` date; `Note` nvarchar(200) NULL
- `PublicId` uniqueidentifier UNIQUE — exposed in APIs (v1.1, T-01)
- UNIQUE (`ProviderId`, `MemberUserId`, `OffDate`)

### prv.PayoutAccounts [RV]
- `Id` bigint IDENTITY PK; `ProviderId` FK→Providers
- `PublicId` uniqueidentifier UNIQUE — exposed in APIs (v1.1, T-01)
- `Method` varchar(30) `{BankTransfer, Wallet}` (wallet depends on OD-03b)
- `AccountHolderName` nvarchar(150); `BankOrWalletName` nvarchar(100); `BranchName` nvarchar(100) NULL (v1.1)
- `AccountNumberEncrypted` varbinary(256) — encrypted in the app (key outside the database); `AccountNumberLast4` char(4)
- `HolderNameMismatch` bit (F-05 warning); `Status` varchar(30) `{PendingReview, Active, Replaced, Rejected}` — every new/changed account is reviewed before the first payout; payouts held meanwhile (v1.1, Q-28)
- UNIQUE filtered (`ProviderId`) `WHERE Status = 'Active'`

---

## 6. `bkg` — Job requests, quotes and bookings

### bkg.JobRequests [RV]
- `Id` bigint IDENTITY PK; `PublicId` uniqueidentifier UNIQUE
- `CustomerUserId` FK→Users; `ServiceId` int NULL FK→Services; `CategoryId` FK→ServiceCategories
- `Description` nvarchar(2000); `AddressId` FK→cus.Addresses; `WardId` FK→Wards (snapshot for matching)
- `PreferredFrom` NULL; `PreferredTo` NULL; `PreferredTimeOfDay` varchar(30) NULL `{Morning, Afternoon, Evening, Any}` (v1.1); `BudgetMin` decimal(18,2) NULL; `BudgetMax` decimal(18,2) NULL
- `Status` varchar(30) `{Open, QuotesReceived, Booked, Expired, Cancelled}`
- `ExpiresAt` (default +7 days, FR-QUO-011); `BookedBookingId` bigint NULL FK→Bookings
- Index (`Status`, `ExpiresAt`); Index (`CustomerUserId`, `CreatedAt` DESC)

### bkg.JobRequestRecipients
- `JobRequestId` FK; `ProviderId` FK→Providers; PK (`JobRequestId`, `ProviderId`)
- `NotifiedAt`; `Response` varchar(30) `{Pending, Quoted, InspectionOffered, Declined}`; `DeclineReasonCodeId` NULL
- Max 5 recipients per request enforced in the app (D-026).

### bkg.InspectionOffers [RV]
- `Id` bigint IDENTITY PK; `PublicId` UNIQUE; `JobRequestId` FK; `ProviderId` FK
- `Fee` decimal(18,2); `TermsText` nvarchar(1000); `ValidUntil`
- `ProposedSlotStart` datetime2(0); `ProposedSlotEnd` datetime2(0) — provider proposes the visit time (v1.1, T-05)
- `Status` varchar(30) `{Offered, Selected, NotSelected, Withdrawn, Expired}` (UX-01)
- UNIQUE filtered (`JobRequestId`, `ProviderId`) `WHERE Status = 'Offered'`

### bkg.Quotes — a quote "thread" (all versions from one provider for one job)
- `Id` bigint IDENTITY PK; `PublicId` UNIQUE
- `JobRequestId` NULL FK; `BookingId` NULL FK→Bookings — at least one set (CHECK)
- `ProviderId` FK; `Purpose` varchar(30) `{Initial, AfterInspection, ExtraWork, OnSite}` — OnSite = starting-from services priced after arrival (v1.1, T-19 / Q-14)
- `CurrentVersionNo` int

### bkg.QuoteVersions [immutable amounts]
- `Id` bigint IDENTITY PK; `QuoteId` FK→Quotes; `VersionNo` int; UNIQUE (`QuoteId`, `VersionNo`)
- `Status` varchar(30) `{Submitted, Selected, NotSelected, Approved, Rejected, Expired, Superseded, Withdrawn}`
- `Subtotal`, `Discount`, `Total` decimal(18,2) — calculated by the server from items; CHECK `Total = Subtotal - Discount AND Discount >= 0 AND Total >= 0`
- `EstimatedDuration` nvarchar(50) NULL; `TermsText` nvarchar(1000) NULL
- `ProposedSlotStart` datetime2(0) NULL; `ProposedSlotEnd` datetime2(0) NULL — required on initial quotes so selecting a quote has a time (v1.1, Q-04)
- `ValidUntil` — default +7 days, max +30 days (UX-05, app rule)
- `SubmittedByUserId` FK→Users; `SubmittedAt`
- `DecidedByUserId` NULL; `DecidedAt` NULL; `DecisionChannel` varchar(30) NULL `{App, Web}`
- **Trigger:** rejects any UPDATE that changes Subtotal/Discount/Total/ValidUntil/TermsText or items after insert (FR-QUO-007). Only status/decision columns can change.

### bkg.QuoteItems [APPEND-ONLY]
- `Id` bigint IDENTITY PK; `QuoteVersionId` FK; `LineNo` smallint; UNIQUE (`QuoteVersionId`, `LineNo`)
- `ItemType` varchar(30) `{Labour, Materials, Travel, Other}`
- `Description` nvarchar(300); `Quantity` decimal(10,2) CHECK > 0; `Unit` nvarchar(30) NULL; `UnitPrice` decimal(18,2) CHECK >= 0
- `Amount` AS CAST(ROUND(Quantity * UnitPrice, 2) AS decimal(18,2)) PERSISTED

### bkg.Bookings [RV]
- `Id` bigint IDENTITY PK; `PublicId` uniqueidentifier UNIQUE
- `BookingNumber` varchar(20) UNIQUE — `WM-` + value from SEQUENCE `bkg.BookingNumberSeq`
- `BookingType` varchar(30) `{FixedPrice, Quotation, Inspection}`
- `CustomerUserId` FK→Users; `ProviderId` FK→Providers; `ServiceId` FK→Services
- `JobRequestId` NULL FK; `InspectionOfferId` NULL FK; `ParentBookingId` NULL FK→Bookings (rework follow-up, UX-22)
- `Status` varchar(30) `{Requested, Assigned, Accepted, WorkerEnRoute, Arrived, Inspection, QuotationPending, QuotationApproved, InProgress, WorkSubmitted, Completed, Disputed, Cancelled, Refunded}` — changed only by domain actions (FR-BKS-001)
- Address snapshot: `AddressId` FK; `WardId` FK; `AddressText` nvarchar(400); `Latitude`/`Longitude` decimal(9,6) NULL
- `SlotStart` datetime2(0); `SlotEnd` datetime2(0); CHECK start < end
- `Description` nvarchar(2000) NULL; `Quantity` decimal(10,2) NULL (FR-BKF-012)
- Price snapshot: `UnitPrice` decimal(18,2) NULL; `EstimatedTotal` decimal(18,2) NULL; `VisitFee` decimal(18,2) NULL; `InspectionFee` decimal(18,2) NULL; `CommissionPercent` decimal(5,2)
- `ApprovedQuoteVersionId` NULL FK→QuoteVersions; `FinalAmount` decimal(18,2) NULL (set at completion)
- `PaymentMethod` varchar(30) `{Cash, Online}`
- `ResponseDueAt` NULL (30 min / 4 h, D-012); `AssignDueAt` NULL (company: slot − 2 h, UX-15)
- Milestones: `AcceptedAt`, `EnRouteAt`, `ArrivedAt`, `WorkStartedAt`, `WorkSubmittedAt`, `CompletedAt` — all NULL
- `CompletionMethod` varchar(30) NULL `{CustomerApp, CustomerCodeViaProvider, AdminManual}` (FR-BKF-013, D-015)
- Cancellation: `CancelledAt` NULL; `CancelledByUserId` NULL; `CancelledByRole` varchar(30) NULL; `CancelReasonCodeId` NULL; `CancelNote` nvarchar(500) NULL; `CancellationFee` decimal(18,2) NULL; `CancelPolicyCode` varchar(50) NULL; `CancelCustomerCaused` bit NULL (UX-13)
- `HasOpenDispute` bit — blocks payout/refund (FR-DSP-003)
- Company bookings still unassigned at slot start are cancelled by the system (no customer fee; provider cancellation) (v1.1, Q-07)
- CHECK when Status = Cancelled → CancelledAt, CancelledByRole and CancelReasonCodeId NOT NULL (FR-CAN-002)
- Indexes: (`CustomerUserId`, `CreatedAt` DESC); (`ProviderId`, `Status`, `SlotStart`); (`Status`, `ResponseDueAt`) filtered `WHERE Status = 'Requested'`; (`Status`, `WorkSubmittedAt`) filtered `WHERE Status = 'WorkSubmitted'` (48 h follow-up job)

### bkg.BookingAssignments [RV] — who will do the job and when (double-booking guard)
- `Id` bigint IDENTITY PK; `BookingId` FK; `ProviderId` FK; `MemberUserId` bigint NULL FK→Users
- `SlotStart`, `SlotEnd` (copied from booking); `AssignedByUserId`; `AssignedAt`
- `IsActive` bit; `EndedAt` NULL; `EndReason` varchar(30) NULL `{Reassigned, Cancelled, Completed}`
- UNIQUE filtered (`BookingId`) `WHERE IsActive = 1` — one confirmed assignment (FR-BKS-003)
- `ProviderType` varchar(30) `{Individual, Company}` (copied from Providers, v1.1)
- UNIQUE filtered (`ProviderId`, `SlotStart`) `WHERE IsActive = 1 AND ProviderType = 'Individual'` — an individual can't hold two jobs in one slot
- Company bookings get an assignment row only when a member is assigned (T-09); capacity (FR-COM-019, Q-06) is checked in the app
- UNIQUE filtered (`MemberUserId`, `SlotStart`) `WHERE IsActive = 1 AND MemberUserId IS NOT NULL` — a member can't hold two jobs in one slot
- Plus: acceptance runs in a transaction with `sp_getapplock` on the provider (overlapping, non-grid slots) and RowVersion on the booking (concurrent accept → one wins, FR-BKF-005).

### bkg.BookingStatusHistory [APPEND-ONLY]
- `Id` bigint IDENTITY PK; `BookingId` FK
- `FromStatus` varchar(30) NULL; `ToStatus` varchar(30); `Action` varchar(50) (e.g. `accept`, `verify-arrival`, `confirm-completion`)
- `ActorUserId` NULL (NULL = system); `ActorRole` varchar(30); `ReasonCodeId` NULL; `Note` nvarchar(500) NULL
- `OccurredAt`; `CorrelationId` varchar(64) NULL
- Index (`BookingId`, `OccurredAt`)

### bkg.BookingOtps
- `Id` bigint IDENTITY PK; `BookingId` FK; `Purpose` varchar(30) `{Arrival, Completion}`
- `CodeEncrypted` varbinary(128) — encrypted with an app key so the customer's app can **display** it (a hash alone can't be shown back)
- `CodeHash` varbinary(32) — HMAC for verification; `ExpiresAt`; `AttemptCount` tinyint; `MaxAttempts` tinyint
- `ConsumedAt` NULL; `ConsumedByUserId` NULL; `InvalidatedAt` NULL
- UNIQUE filtered (`BookingId`, `Purpose`) `WHERE ConsumedAt IS NULL AND InvalidatedAt IS NULL`

### bkg.BookingFiles
- `Id` bigint IDENTITY PK; `BookingId` NULL FK; `JobRequestId` NULL FK (one of them, CHECK); `FileId` FK→Files
- `Kind` varchar(30) `{CustomerIssuePhoto, WorkEvidence, ExtraWorkPhoto, InspectionPhoto}`
- `UploadedByUserId`; limits per kind enforced in app (UX-36)

### bkg.ExtraWorkFlags
- `Id` bigint IDENTITY PK; `BookingId` FK; `FlaggedByUserId` (member) FK→Users; `Note` nvarchar(1000)
- `PublicId` uniqueidentifier UNIQUE — exposed in APIs (v1.1, T-01)
- `ResolvedQuoteVersionId` NULL FK→QuoteVersions; `ResolvedAt` NULL (UX-16)

---

## 7. `pay` — Payments, ledger and payouts

### pay.Payments [RV]
- `Id` bigint IDENTITY PK; `PublicId` UNIQUE; `BookingId` FK→Bookings
- `Purpose` varchar(30) `{BookingPayment, CancellationFee, InspectionFee}`
- `Method` varchar(30) `{Cash, Online}`; `ProviderName` varchar(30) NULL `{eSewa, Khalti}` (OD-03b)
- `Amount` decimal(18,2) CHECK > 0
- `Status` varchar(30) `{Pending, Paid, Failed, CashMismatch, Refunded, PartiallyRefunded}`
- Cash: `CashRecordedAmount` NULL; `CashRecordedByUserId` NULL; `CashRecordedAt` NULL; `CustomerConfirmedAmount` NULL; `CustomerConfirmedAt` NULL (FR-PAY-002/016)
- Online: `VerifiedAt` NULL — set only after server-side verification with the provider (FR-PAY-003)
- `IdempotencyKey` varchar(64) UNIQUE
- `ReceiptNumber` varchar(20) NULL UNIQUE — `RC-` + SEQUENCE `pay.ReceiptNumberSeq`, set when Paid (incl. cancellation fees, Q-29) (v1.1, T-17)
- UNIQUE filtered (`BookingId`, `Purpose`) `WHERE Status IN ('Pending','Paid','CashMismatch')` — one live payment per purpose

### pay.PaymentTransactions [APPEND-ONLY]
- `Id` bigint IDENTITY PK; `PaymentId` FK
- `Kind` varchar(30) `{Initiate, Redirect, Callback, Verify, Refund}`
- `ProviderName` varchar(30); `ProviderTxnRef` varchar(100) NULL; `Status` varchar(30); `Amount` decimal(18,2) NULL
- `PayloadJson` nvarchar(max) NULL — CHECK `ISJSON(PayloadJson) = 1`; secrets stripped before saving
- `ReceivedAt`
- UNIQUE filtered (`ProviderName`, `ProviderTxnRef`, `Kind`) `WHERE ProviderTxnRef IS NOT NULL` — duplicate callbacks rejected (FR-PAY-004)

### pay.LedgerAccounts
- `Id` int IDENTITY PK
- `AccountType` varchar(30) `{PaymentClearing, CustomerReceivable, ProviderPayable, ProviderCashCommissionDue, PlatformCommission, RefundsPayable, CashHeldByProvider, PlatformBank, PlatformRefundExpense}` (v1.1)
- `ProviderId` NULL FK→Providers (provider-specific accounts)
- UNIQUE (`AccountType`, `ProviderId`)

### pay.LedgerEntries [APPEND-ONLY]
- `Id` bigint IDENTITY PK; `JournalId` uniqueidentifier — groups the lines of one balanced posting
- `PublicId` uniqueidentifier UNIQUE — exposed in APIs (v1.1, T-01)
- `AccountId` FK→LedgerAccounts; `Debit` decimal(18,2) default 0; `Credit` decimal(18,2) default 0
- CHECK `Debit >= 0 AND Credit >= 0 AND (Debit = 0 OR Credit = 0) AND Debit + Credit > 0`
- `BookingId` NULL; `PaymentId` NULL; `RefundId` NULL; `PayoutId` NULL; `SettlementId` NULL (FKs)
- `ReversesEntryId` NULL FK→LedgerEntries — corrections are reversal entries, never edits (FR-PAY-007)
- `Description` nvarchar(300); `PostedAt`
- Indexes: (`AccountId`, `PostedAt`); (`JournalId`); (`BookingId`)
- Balance rule (sum debits = sum credits per JournalId) enforced by the posting service + a nightly check.

### pay.Commissions
- `BookingId` bigint PK FK→Bookings
- `CommissionPercent` decimal(5,2); `GrossAmount`, `CommissionAmount`, `NetAmount` decimal(18,2); CHECK `NetAmount = GrossAmount - CommissionAmount`
- `CollectionMethod` varchar(30) `{DeductedFromOnline, OwedFromCash}` (D-014)
- Commission applies to the job price and inspection fees only — never to cancellation or visit fees (v1.1, Q-25)
- `Status` varchar(30) `{Pending, Settled, Reversed}`

### pay.Refunds [RV]
- `Id` bigint IDENTITY PK; `PublicId` UNIQUE; `PaymentId` FK; `BookingId` FK; `CaseId` NULL FK→trs.Cases
- `Amount` decimal(18,2) CHECK > 0
- `Method` varchar(30) `{ProviderReversal, ManualTransfer}` (UX-10); `ManualTransferRef` varchar(100) NULL
- `Status` varchar(30) `{Requested, Approved, Declined, Processed, Failed}` (v1.1)
- `FaultParty` varchar(30) `{Provider, Platform}` — who bears it; Provider → recovered from payouts and commission reversed in proportion (v1.1, Q-24)
- `ApprovedByUserId` NULL; `ApprovedAt` NULL; `ProcessedAt` NULL
- `RecoverFromProvider` bit; `ReasonCodeId` NULL; `Note` nvarchar(500) NULL

### pay.PayoutRuns [RV]
- `Id` int IDENTITY PK; `PeriodStart`; `PeriodEnd`; UNIQUE (`PeriodStart`, `PeriodEnd`)
- `PublicId` uniqueidentifier UNIQUE — exposed in APIs (v1.1, T-01)
- `Status` varchar(30) `{Draft, Approved, Paid, PartlyFailed, Cancelled}`; `ApprovedByUserId` NULL; `ApprovedAt` NULL
- Weekly run every Friday covering Friday–Thursday (Q-30)

### pay.Payouts [RV]
- `Id` bigint IDENTITY PK; `PayoutRunId` FK; `ProviderId` FK; `PayoutAccountId` FK
- `PublicId` uniqueidentifier UNIQUE — exposed in APIs (v1.1, T-01)
- `GrossPayable`, `CashCommissionDeducted`, `RefundRecoveryDeducted`, `Amount` decimal(18,2)
- `Status` varchar(30) `{Pending, Paid, Failed, Held}`; `TransferRef` varchar(100) NULL; `PaidAt` NULL
- UNIQUE (`PayoutRunId`, `ProviderId`)

### pay.CashCommissionSettlements
- `Id` bigint IDENTITY PK; `ProviderId` FK; `Amount` decimal(18,2) CHECK > 0
- `PublicId` uniqueidentifier UNIQUE — exposed in APIs (v1.1, T-01)
- `Method` varchar(30) `{DeductedFromPayout, BankTransfer, Wallet, CashAtOffice}` (F-02 placeholders)
- `PayoutId` NULL FK; `Reference` varchar(100) NULL; `RecordedByUserId`; `RecordedAt`

### pay.ReconciliationExceptions
- `Id` bigint IDENTITY PK; `RunDate` date; `ProviderName` varchar(30); `ProviderTxnRef` varchar(100) NULL; `PaymentId` NULL FK
- `PublicId` uniqueidentifier UNIQUE — exposed in APIs (v1.1, T-01)
- `ExceptionType` varchar(30) `{MissingOnPlatform, MissingAtProvider, AmountMismatch, StatusMismatch, CashMismatch}`
- `PlatformAmount` NULL; `ProviderAmount` NULL; `Status` varchar(30) `{Open, Resolved, Ignored}`; `ResolvedByUserId` NULL; `ResolutionNote` NULL

---

## 8. `com` — Communication and notifications

### com.Conversations
- `Id` bigint IDENTITY PK; `BookingId` bigint UNIQUE FK→Bookings
- Created with the first message. ~~`ReadOnlyFrom`~~ dropped (D-100): open / read-only is worked out from the booking (cancellation → at once; completion + 7 days, D-026, UX-35)

### com.ConversationMembers
- `ConversationId` FK; `UserId` FK; PK (`ConversationId`, `UserId`); `MemberRole` varchar(30) `{Customer, Provider, CompanyAdmin, Member}`; `LastReadMessageId` bigint NULL — rows only keep read pointers; who may read or write is checked against the booking's parties each time (D-100)

### com.Messages
- `Id` bigint IDENTITY PK; `ConversationId` FK; `SenderUserId` FK→Users
- `PublicId` uniqueidentifier UNIQUE — exposed in APIs (v1.1, T-01)
- `Body` nvarchar(2000) NULL; `FileId` NULL FK→Files (1 photo per message, UX-36); CHECK body or file present
- `ClientMessageId` uniqueidentifier — UNIQUE (`SenderUserId`, `ClientMessageId`) so retries don't duplicate
- `CreatedAt` (was `SentAt`, D-100); `ReportedAt` NULL; `ReportedByUserId` NULL; `ReportReasonCodeId` NULL FK→ReasonCodes (`message-report` list); `ReportNote` nvarchar(500) NULL — all report columns set together (CHECK); reported messages are kept as evidence (FR-COMM-003)
- [APPEND-ONLY] trigger: only the report columns can change, nothing can be deleted (D-100)
- Index (`ConversationId`, `Id`); filtered UNIQUE `FileId` (each photo used once)

### com.Notifications
- `Id` bigint IDENTITY PK; `UserId` FK; `Side` varchar(30) `{Customer, Provider}` — which app shows it and gets its push (D-096); `Type` varchar(50) (e.g. `booking.accepted`)
- `PublicId` uniqueidentifier UNIQUE — exposed in APIs (v1.1, T-01)
- `Title` nvarchar(150); `Body` nvarchar(500) — rendered in the user's language at creation (FR-NOT-004)
- `DeepLink` varchar(300) NULL; `BookingId` NULL; `CaseId` NULL
- `ReadAt` NULL
- `OutboxMessageId` NULL FK→OutboxMessages — UNIQUE (`OutboxMessageId`, `UserId`) where set, so a retried event adds no second entry (D-096)
- `DeliveredAt` NULL — push step done; filtered index on the rows still to deliver (D-096)
- Index (`UserId`, `ReadAt`, `Id` DESC)

### com.OutboxMessages — transactional outbox (domain events + deliveries)
- `Id` bigint IDENTITY PK; `MessageType` varchar(100); `PayloadJson` nvarchar(max) CHECK ISJSON
- `Channel` varchar(30) NULL `{Push, Sms, SignalR, Email, Internal}`
- `IdempotencyKey` varchar(100) UNIQUE — retries never repeat the business action (FR-NOT-003)
- `Status` varchar(30) `{Pending, Processing, Sent, Failed, Dead}`; `Attempts` tinyint; `NextAttemptAt`; `LastError` nvarchar(1000) NULL; `ProcessedAt` NULL
- Index (`Status`, `NextAttemptAt`)
- Written in the same transaction as the business change.

---

## 9. `trs` — Trust, reviews, cases and disputes

### trs.Reviews [RV]
- `Id` bigint IDENTITY PK; `BookingId` FK; `ReviewerUserId` FK; `ProviderId` FK; `MemberUserId` NULL (company jobs, FR-REV-006)
- `PublicId` uniqueidentifier UNIQUE — exposed in APIs (v1.1, T-01)
- `Rating` tinyint CHECK 1–5; `Comment` nvarchar(1000) NULL
- `HiddenAt` NULL; `HiddenByUserId` NULL; `HiddenReasonCodeId` NULL — hidden reviews excluded from rating (UX-28)
- UNIQUE (`BookingId`, `ReviewerUserId`) (FR-REV-002)
- Index (`ProviderId`, `HiddenAt`, `CreatedAt` DESC)

### trs.ReviewReplies [RV]
- `Id` bigint IDENTITY PK; `ReviewId` UNIQUE FK; `AuthorUserId`; `Body` nvarchar(1000)
- `HiddenAt` NULL; `HiddenByUserId` NULL; `HiddenReasonCodeId` NULL

### trs.Cases [RV] — complaints, disputes, support contacts, follow-ups, no-shows
- `Id` bigint IDENTITY PK; `PublicId` UNIQUE; `CaseNumber` varchar(20) UNIQUE (SEQUENCE `trs.CaseNumberSeq`, `CS-…`)
- `Type` varchar(30) `{Complaint, Dispute, ContactSupport, CompletionFollowUp, NoShow}` (UX-25, UX-31)
- `CategoryReasonCodeId` NULL FK; `BookingId` NULL FK (required unless ContactSupport — CHECK)
- `RaisedByUserId` NULL (NULL = system); `RaisedByRole` varchar(30); `AgainstUserId` NULL
- `Status` varchar(30) `{Open, UnderReview, AwaitingInformation, Resolved, Rejected}`
- `AssignedToUserId` NULL; `AssignedByUserId` NULL; `AssignedAt` NULL (cases.assign)
- `FirstResponseDueAt`; `ResolutionDueAt` (D-023); `FirstRespondedAt` NULL; `ResolvedAt` NULL
- `EscalatedAt` NULL; `InfoRequestDueAt` NULL (v1.1)
- Type list also includes `NoShow` resolved like a dispute (Q-35)
- Index (`Status`, `AssignedToUserId`); Index (`BookingId`)

### trs.CaseMessages [APPEND-ONLY]
- `Id` bigint IDENTITY PK; `CaseId` FK; `AuthorUserId` NULL; `Visibility` varchar(30) `{Parties, Internal}`
- `PublicId` uniqueidentifier UNIQUE — exposed in APIs (v1.1, T-01)
- `Body` nvarchar(2000) NULL; `FileId` NULL FK→Files; `CreatedAt`

### trs.CaseRecommendations [APPEND-ONLY]
- `Id` bigint IDENTITY PK; `CaseId` FK; `AgentUserId` FK; `RecommendedOutcomesJson` nvarchar(1000) CHECK ISJSON; `Note` nvarchar(1000)

### trs.DisputeResolutions
- `Id` bigint IDENTITY PK; `CaseId` UNIQUE FK; `ResolvedByUserId` FK; `ResolvedAt`; `ReasonNote` nvarchar(2000)
- `FinalBookingStatus` varchar(30) `{Completed, Refunded, Cancelled}`; `FollowUpBookingId` NULL FK→Bookings

### trs.DisputeOutcomes — outcomes can be combined (UX-22)
- `Id` bigint IDENTITY PK; `ResolutionId` FK; `Outcome` varchar(30) `{NoAction, PriceReduction, PartialRefund, FullRefund, Rework, ProviderPenalty, CustomerPenalty}` — PriceReduction when nothing was paid yet (v1.1, Q-23)
- `FaultParty` varchar(30) NULL `{Provider, Platform}` (Q-24)
- `Amount` decimal(18,2) NULL (refunds); `RefundId` NULL FK→pay.Refunds; UNIQUE (`ResolutionId`, `Outcome`)

### trs.FraudFlags [RV]
- `Id` bigint IDENTITY PK; `SubjectUserId` NULL; `ProviderId` NULL; `BookingId` NULL (at least one, CHECK)
- `PublicId` uniqueidentifier UNIQUE — exposed in APIs (v1.1, T-01)
- `FlagType` varchar(50) (e.g. `many-cancellations, cash-mismatch, otp-failures`); `Source` varchar(30) `{Rule, Admin}`
- `Severity` varchar(30) `{Low, Medium, High}`; `Status` varchar(30) `{Open, Dismissed, Actioned}` — never auto-penalises (FR-TRS-004)
- `Note` nvarchar(1000) NULL; `ResolvedByUserId` NULL; `ResolvedAt` NULL

### trs.AccountRestrictions [RV]
- `Id` bigint IDENTITY PK; `UserId` FK; `Level` varchar(30) `{Restricted, Suspended}`
- `ReasonCodeId` FK; `Note` nvarchar(1000); `StartsAt`; `EndsAt` NULL; `LiftedAt` NULL; `LiftedByUserId` NULL
- `Users.Status` is the current effective value; this table is the history and reason.
- As built (D-116): also `PublicId` uniqueidentifier UNIQUE (returned by the API) and a filtered unique index on
  `UserId` WHERE `LiftedAt IS NULL` (one restriction in force per account).

---

## 10. `fil` — Files

### fil.Files
- `Id` bigint IDENTITY PK; `PublicId` uniqueidentifier UNIQUE
- `StorageKey` nvarchar(400) UNIQUE — path in private object storage; never a public URL (NFR-SEC-005)
- `OriginalFileName` nvarchar(255) NULL; `ContentType` varchar(100); `SizeBytes` bigint; `Sha256` varbinary(32)
- `Purpose` varchar(30) `{KycDocument, BookingPhoto, WorkEvidence, ChatPhoto, CaseEvidence, CategoryIcon, ProfilePhoto}`
- `Sensitivity` varchar(30) `{Public, Private, Restricted}` — Restricted = KYC (verification staff only)
- `UploadedByUserId` FK; `ScanStatus` varchar(30) `{Pending, Clean, Rejected}`
- `RetentionUntil` NULL (OD-09); `DeletedAt` NULL

---

## 11. `ops` — Administration, audit and settings

### ops.AuditLogs [APPEND-ONLY]
- `Id` bigint IDENTITY PK; `OccurredAt`
- `ActorUserId` NULL; `ActorRole` varchar(30); `Action` varchar(100) (e.g. `kyc.approve`, `booking.cancel`, `refund.approve`)
- `EntityType` varchar(50); `EntityId` varchar(50)
- `BeforeJson` nvarchar(max) NULL; `AfterJson` nvarchar(max) NULL (CHECK ISJSON; personal data minimised)
- `ReasonCodeId` NULL; `Note` nvarchar(1000) NULL; `IpAddress` varchar(45) NULL; `CorrelationId` varchar(64) NULL
- Indexes: (`EntityType`, `EntityId`, `OccurredAt`); (`ActorUserId`, `OccurredAt`); (`Action`, `OccurredAt`)
- Replaces the baseline's separate `AdminActions` table (one audit trail).

### ops.ReasonCodes
- `Id` int IDENTITY PK; `ListCode` varchar(50) `{customer-cancel, provider-reject, provider-cancel, problem-report, contact-support, kyc-decision, restriction, review-hide, refund, admin-cancel, quote-reject, message-report, company-member-unavailable, support-escalation}` (v1.1 adds the last four)
- `Code` varchar(50); UNIQUE (`ListCode`, `Code`); `LabelEn` nvarchar(150); `LabelNe` nvarchar(150)
- `RequiresText` bit; `IsCustomerCaused` bit NULL (admin-cancel list, UX-13); `IsActive`; `SortOrder`
- Seeded from DESIGN_SYSTEM §5.7.

### ops.SystemSettings [TEMPORAL]
- `Key` varchar(100) PK (e.g. `booking.response-window.same-day-minutes` = 30, `booking.response-window.scheduled-minutes` = 240, `otp.expiry-seconds` = 300, `otp.max-attempts` = 5, `noshow.grace-minutes` = 30, `chat.after-completion-days` = 7, `review.window-days` = 14, `jobrequest.expiry-days` = 7, `jobrequest.max-recipients` = 5, `dispute.window-days` = 7, `completion.followup-hours` = 48, `invitation.expiry-days` = 7, `company.assign-before-slot-minutes` = 120, `quote.validity-default-days` = 7, `quote.validity-max-days` = 30; v1.1: `otp.resend-cooldown-seconds` = 60, `provider.reapply-days` = 30, `quote.max-lines` = 50, `upload.public-link-hours` = 24, `staff.password-link-hours` = 24, `staff.password-min-length` = 12, `staff.lockout-failures` = 5, `staff.lockout-minutes` = 15, `booking.max-quantity-units` = 20, `booking.max-quantity-hours` = 12, `search.new-provider-review-threshold` = 3, `search.new-provider-slots-in-top5` = 1, `payout.weekday` = Friday, `daysoff.max-range-days` = 30, `terms.version.terms`, `terms.version.privacy`, `terms.version.provider-agreement`)
- `Value` nvarchar(400); `ValueType` varchar(20) `{int, decimal, bool, string}`; `Description` nvarchar(300)
- Changes apply to new items only (UX-37) — items copy the value they used (e.g. `Bookings.ResponseDueAt`).

### ops.ProductEvents [APPEND-ONLY] (UX-40)
- `Id` bigint IDENTITY PK; `EventType` varchar(50) `{search, provider-viewed, booking-started, booking-submitted, quote-request-started, quote-request-submitted}`
- `UserId` NULL; `AnonymousId` uniqueidentifier NULL; `SessionPublicId` NULL; `OccurredAt`
- `PropsJson` nvarchar(2000) NULL CHECK ISJSON — no personal data
- Index (`EventType`, `OccurredAt`); retention short (e.g. 13 months, OD-09)

### ops.IdempotencyRecords
- `UserId` bigint; `IdempotencyKey` varchar(64); PK (`UserId`, `IdempotencyKey`)
- `Endpoint` varchar(200); `RequestHash` varbinary(32); `ResponseStatus` smallint; `ResponseBodyJson` nvarchar(max) NULL
- `CreatedAt`; `ExpiresAt` (24 h) — NFR-REL-001

---

## 12. Sequences
- `bkg.BookingNumberSeq` — bigint, START 10001 → `WM-10001`
- `trs.CaseNumberSeq` — bigint, START 1001 → `CS-1001`
- `pay.ReceiptNumberSeq` — bigint, START 10001 → `RC-10001` (v1.1)

## 13. Table count
idn 12 · geo 4 · cus 2 · cat 3 · prv 14 · bkg 12 · pay 10 · com 5 · trs 9 · fil 1 · ops 5 = **77 tables** (v1.1 added idn.StaffPasswordLinks)

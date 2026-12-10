# Database scripts

One reviewed SQL script per EF Core migration, numbered in the order they are applied (D-040).
Scripts are generated with `dotnet dotnet-ef migrations script --idempotent` and are safe to run twice.
Never edit a script or migration after it has been applied; make a new migration instead.

| # | Script | What it creates | Applied to dev |
|---|---|---|---|
| 016 | `016_BookingQuotes.sql` | `bkg.ExtraWorkFlags` (a member's note that more work is needed; resolved together with the price that answers it — check), `bkg.Bookings.NewPriceDueAt` (filtered index for the new-price timer), 3 new `system-cancel` reasons | 2026-12-10 |
| 015 | `015_QuoteRequests.sql` | `bkg.JobRequests`, `bkg.JobRequestRecipients`, `bkg.InspectionOffers`, `bkg.Quotes`, `bkg.QuoteVersions` (totals check; trigger lets only status and decision change) and `bkg.QuoteItems` (append-only trigger; amount worked out by the database); one first quote per provider and request, one open inspection offer per provider and request (filtered unique indexes); links from bookings and booking files | 2026-12-09 |
| 014 | `014_BookingCodes.sql` | `bkg.BookingOtps`: the customer's arrival and completion codes (encrypted copy + HMAC, expiry, attempt count); one live code per booking and purpose (filtered unique index); attempts never above the limit (check) | 2026-12-09 |
| 013 | `013_BookingAssignments.sql` | `bkg.BookingAssignments`: who does each job and when (individual worker, or the company member picked by the admin); 3 filtered unique indexes stop two current assignments per booking and two jobs at the same start time for one worker or member; checks for member/provider type and ended rows | 2026-12-09 |
| 012 | `012_BookingsAndOutbox.sql` | Schemas `bkg` and `com`: `bkg.Bookings` (status, slot, price, address and cancellation checks; timer indexes), `bkg.BookingStatusHistory` (append-only trigger), `bkg.BookingFiles`, `com.OutboxMessages`, sequence `bkg.BookingNumberSeq` (from 10001); new reason list `system-cancel` with 2 reasons | 2026-12-09 |
| 011 | `011_CustomersAndReasonLists.sql` | Schema `cus`: `cus.CustomerProfiles` (filled for existing customers) and `cus.Addresses` (one default per customer, pin both-or-neither); `ops.ReasonCodes` with 35 reasons in 6 lists; reason foreign keys on `ops.AuditLogs` (column now int) and `prv.ProviderApplications` | 2026-12-07 |
| 010 | `010_CompanyInvitations.sql` | `prv.CompanyInvitations`: invitations by phone (token hash only, one pending per company and phone, status check) | 2026-12-01 |
| 009 | `009_ClearerColumnNames.sql` | Renames 5 columns to plainer names: `AvailabilityRules.StartLocalTime/EndLocalTime` → `StartTime/EndTime`, `DaysOff.LocalDate` → `OffDate`, `TermsAcceptances.AgeConfirmed18` → `ConfirmedOver18`, `WorkerProfiles.IdDocumentChangedPendingReview` → `IdChangePendingReview`; rebuilds the terms append-only trigger | 2026-12-01 |
| 008 | `008_DaysOffUniqueForAll.sql` | Rebuilds the days-off unique index without the automatic "member not empty" filter, so an individual or company also gets one row per date | 2026-12-01 |
| 007 | `007_DaysOff.sql` | `prv.DaysOff`: days off per provider, member or whole company (one row per date, hidden with `IsActive` instead of deleted) | 2026-12-01 |
| 006 | `006_NepalTimeAndKeepHistory.sql` | D-048: existing times converted to Nepal time, 192 columns renamed without `Utc`, Nepal-time defaults, 14 indexes renamed, append-only triggers rebuilt; `IsActive` on provider service areas, weekly hours, KYC documents | 2026-12-01 |
| 005 | `005_Providers.sql` | Schema `prv`: 11 provider tables + ProviderServices history; append-only trigger on ApplicationChecks; company-only trigger on CompanyProfiles; unique registration/PAN, one individual provider per person, one active company per person | 2026-12-01 |
| 004 | `004_IdempotencyRecords.sql` | `ops.IdempotencyRecords` (first answer per user + Idempotency-Key, 24 h) | 2026-12-01 |
| 003 | `003_Catalog.sql` | Schemas `fil` and `cat`: `fil.Files`, `cat.ServiceCategories` + history, `cat.Services` + history, `cat.CommissionRules` (append-only trigger); activation and price-range checks; 6 MVP categories seeded inactive | 2026-12-01 |
| 002 | `002_AuditLog.sql` | Schema `ops` with `ops.AuditLogs` (append-only trigger, JSON checks, 3 indexes) | 2026-12-01 |
| 001 | `001_IdentityAndLocations.sql` | Schemas `idn` and `geo`: 12 identity tables (users, roles, permissions, OTP codes, sessions, refresh tokens, terms, devices, preferences) and 4 location tables (wards keep history); 12 check rules; 4 append-only triggers; 6 roles and 25 staff permissions | 2026-12-01 |

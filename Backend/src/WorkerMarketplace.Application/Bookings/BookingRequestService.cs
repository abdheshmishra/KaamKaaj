using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Customers;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>
/// The customer's side of a fixed-price booking: the price preview and sending the request. Both run the same checks,
/// so a preview that succeeds means the request will too (unless something changes in between).
/// </summary>
public sealed class BookingRequestService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IBookingCalendar calendar,
    BookingRequestChecks checks,
    EligibleProviderFinder finder,
    BookingClashes clashes,
    BookingHistory history,
    FileService files,
    IOptions<DiscoveryOptions> discoveryOptions,
    IOptions<BookingOptions> bookingOptions)
{
    /// <summary>POST /bookings/price-preview.</summary>
    public async Task<BookingPricePreview> PreviewAsync(BookingPreviewRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var plan = await PlanAsync(input, currentUser.RequireUserId(), ct).ConfigureAwait(false);
        return PreviewOf(plan);
    }

    /// <summary>POST /bookings: checks again under the provider lock, then saves the request.</summary>
    public async Task<BookingSummary> CreateAsync(CreateBookingRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var customerId = currentUser.RequireUserId();
        await EnsureProfileFinishedAsync(customerId, ct).ConfigureAwait(false);
        var providerId = await db.Set<Provider>().Where(p => p.PublicId == input.ProviderId)
                             .Select(p => (long?)p.Id).FirstOrDefaultAsync(ct).ConfigureAwait(false)
                         ?? throw AppException.NotFound();

        Booking? booking = null;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            await calendar.LockProviderAsync(providerId, attemptToken).ConfigureAwait(false);
            var plan = await PlanAsync(input, customerId, attemptToken).ConfigureAwait(false);
            if (plan.Price.EstimatedTotal != input.ExpectedEstimatedTotal)
            {
                throw new AppException(ErrorKind.Conflict, BookingErrors.PriceChanged,
                        "The price has changed. Please check the new price before booking.")
                    .WithDetail("preview", PreviewOf(plan));
            }

            var photos = await ClaimPhotosAsync(input.UploadIds ?? [], customerId, attemptToken).ConfigureAwait(false);
            booking = await NewBookingAsync(plan, input, customerId, attemptToken).ConfigureAwait(false);
            db.Set<Booking>().Add(booking);
            await db.SaveChangesAsync(attemptToken).ConfigureAwait(false);

            foreach (var photo in photos)
            {
                db.Set<BookingFile>().Add(new BookingFile
                {
                    BookingId = booking.Id, FileId = photo.Id, Kind = BookingFileKind.CustomerIssuePhoto,
                    UploadedByUserId = customerId,
                });
            }

            history.Record(booking, null, BookingActions.Create, customerId, ActorRoles.Customer,
                clock.UtcNow.UtcDateTime);
            await db.SaveChangesAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        return new BookingSummary(booking!.PublicId, booking.BookingNumber, booking.BookingType, booking.Status,
            AllowedActions.For(booking, BookingCaller.Customer, clock.UtcNow.UtcDateTime),
            ResponseDueAtUtc: booking.ResponseDueAt, EstimatedTotal: booking.EstimatedTotal);
    }

    // ---------- the checks shared by preview and create ----------

    private async Task<BookingPlan> PlanAsync(BookingPreviewRequest input, long customerId, CancellationToken ct)
    {
        var service = await BookableServiceAsync(input.ServiceId!.Value, ct).ConfigureAwait(false);
        var address = await db.Set<Address>().AsNoTracking()
                          .FirstOrDefaultAsync(a => a.PublicId == input.AddressId && a.UserId == customerId
                                                                                  && !a.IsDeleted, ct)
                          .ConfigureAwait(false)
                      ?? throw AppException.NotFound();
        var wardEnabled = await db.Set<Ward>().AnyAsync(w => w.Id == address.WardId && w.IsEnabled, ct)
            .ConfigureAwait(false);
        if (!wardEnabled)
        {
            throw BookingErrors.AreaNotServedNow();
        }

        var quantity = CheckQuantity(service, input.Quantity);
        var slot = CheckSlot(service, quantity, input.SlotStartUtc!.Value, input.SlotEndUtc!.Value);
        var provider = await AvailableProviderAsync(service, address.WardId, input.ProviderId!.Value, slot, ct)
            .ConfigureAwait(false);

        var now = clock.UtcNow.UtcDateTime;
        var sameDay = SlotGrid.NepalDateOf(slot.StartUtc) == SlotGrid.NepalDateOf(now);
        var windowMinutes = sameDay
            ? discoveryOptions.Value.SameDayResponseMinutes
            : discoveryOptions.Value.ScheduledResponseMinutes;

        // The provider must answer before the job would start, whichever comes first.
        var responseDue = now.AddMinutes(windowMinutes);
        if (responseDue > slot.StartUtc)
        {
            responseDue = slot.StartUtc;
        }

        var price = BookingPricing.Calculate(service, provider.Provider.Rate, quantity);
        return new BookingPlan(service, address, provider, slot, quantity, price, windowMinutes, responseDue);
    }

    /// <summary>An active fixed-price service in an active category; otherwise SERVICE_NOT_BOOKABLE.</summary>
    private async Task<Service> BookableServiceAsync(Guid serviceId, CancellationToken ct)
    {
        var found = await (from service in db.Set<Service>().AsNoTracking()
                           join category in db.Set<ServiceCategory>().AsNoTracking()
                               on service.CategoryId equals category.Id
                           where service.PublicId == serviceId
                           select new { service, CategoryActive = category.IsActive })
                        .FirstOrDefaultAsync(ct).ConfigureAwait(false)
                    ?? throw AppException.NotFound();
        if (!found.service.IsActive || !found.CategoryActive)
        {
            throw BookingErrors.NotBookable();
        }

        if (found.service.BookingMode == BookingMode.Quotation)
        {
            throw BookingErrors.NotBookable("This service is booked by asking for quotes.");
        }

        return found.service;
    }

    /// <summary>
    /// Fixed and "starting from" services take no quantity; per-unit and per-hour ones must have one.
    /// </summary>
    private int? CheckQuantity(Service service, int? quantity)
    {
        if (service.PriceBasis is not (PriceBasis.PerUnit or PriceBasis.PerHour) && quantity is not null)
        {
            throw FieldErrors.Invalid("quantity", "NOT_ALLOWED", "This service doesn't take a quantity.");
        }

        return checks.CheckQuantity(service, quantity);
    }

    /// <summary>
    /// The slot starts on the half-hour grid, in the future and inside the booking window, and is exactly as long as
    /// the service needs.
    /// </summary>
    private TimeSlot CheckSlot(Service service, int? quantity, DateTime startInput, DateTime endInput)
    {
        var start = startInput.ToUniversalTime();
        var end = endInput.ToUniversalTime();
        var (firstDay, lastDay) = checks.BookingWindow(clock);
        var day = SlotGrid.NepalDateOf(start);
        if (!SlotGrid.IsOnGrid(start) || start <= clock.UtcNow.UtcDateTime || day < firstDay || day > lastDay)
        {
            throw FieldErrors.Invalid("slotStartUtc", "INVALID_VALUE", "Please choose one of the offered times.");
        }

        if (end != start + SlotGrid.LengthFor(service, quantity))
        {
            throw FieldErrors.Invalid("slotEndUtc", "INVALID_VALUE", "Please choose one of the offered times.");
        }

        return new TimeSlot(start, end);
    }

    /// <summary>
    /// The provider offers the service in the ward, works at that time and has room for the job.
    /// Individuals can't hold two overlapping requests or jobs; companies need a free member.
    /// </summary>
    private async Task<ProviderCalendar> AvailableProviderAsync(Service service, int wardId, Guid providerPublicId,
        TimeSlot slot, CancellationToken ct)
    {
        var providerId = await db.Set<Provider>().Where(p => p.PublicId == providerPublicId)
                             .Select(p => (long?)p.Id).FirstOrDefaultAsync(ct).ConfigureAwait(false)
                         ?? throw AppException.NotFound();
        var day = SlotGrid.NepalDateOf(slot.StartUtc);
        var found = await finder.FindAsync(service, wardId, day, day, providerId, ct).ConfigureAwait(false);
        var provider = found.FirstOrDefault();
        if (provider is null || !provider.IsOpenAt(slot))
        {
            throw BookingErrors.Unavailable();
        }

        if (provider.Provider.Type == ProviderType.Individual)
        {
            if (await clashes.IndividualIsBusyAsync(providerId, slot, null, countWaitingRequests: true, ct)
                    .ConfigureAwait(false))
            {
                throw BookingErrors.Taken();
            }
        }
        else if (!await clashes.CompanyHasRoomAsync(provider, slot, null, ct).ConfigureAwait(false))
        {
            throw BookingErrors.NoFreeMember();
        }

        return provider;
    }

    // ---------- create helpers ----------

    /// <summary>Customers can book once their name is saved and the current terms accepted (account Active).</summary>
    private async Task EnsureProfileFinishedAsync(long customerId, CancellationToken ct)
    {
        var status = await db.Set<User>().Where(u => u.Id == customerId).Select(u => u.Status)
            .FirstAsync(ct).ConfigureAwait(false);
        if (status == UserStatus.PendingProfile)
        {
            throw BookingErrors.ProfileNotFinished();
        }
    }

    /// <summary>The customer's own recent photo uploads, each used by one booking only.</summary>
    private async Task<List<StoredFile>> ClaimPhotosAsync(IReadOnlyList<Guid> uploadIds, long customerId,
        CancellationToken ct)
    {
        var photos = new List<StoredFile>();
        foreach (var uploadId in uploadIds)
        {
            var photo = await files.ClaimUploadAsync(uploadId, FilePurpose.BookingPhoto, customerId, null, "uploadIds",
                ct).ConfigureAwait(false);
            var alreadyUsed = await db.Set<BookingFile>().AnyAsync(f => f.FileId == photo.Id, ct).ConfigureAwait(false);
            if (alreadyUsed)
            {
                throw FieldErrors.Invalid("uploadIds", "FILE_ALREADY_USED",
                    "That photo is already on another booking.");
            }

            photos.Add(photo);
        }

        return photos;
    }

    private async Task<Booking> NewBookingAsync(BookingPlan plan, CreateBookingRequest input, long customerId,
        CancellationToken ct)
    {
        var area = await (from ward in db.Set<Ward>().AsNoTracking()
                          join municipality in db.Set<Municipality>().AsNoTracking()
                              on ward.MunicipalityId equals municipality.Id
                          where ward.Id == plan.Address.WardId
                          select new { municipality.NameEn, ward.WardNo })
            .FirstAsync(ct).ConfigureAwait(false);
        var isCompany = plan.Provider.Provider.Type == ProviderType.Company;
        return new Booking
        {
            BookingNumber = await calendar.NextBookingNumberAsync(ct).ConfigureAwait(false),
            BookingType = BookingType.FixedPrice,
            CustomerUserId = customerId,
            ProviderId = plan.Provider.Provider.Id,
            ServiceId = plan.Service.Id,
            AddressId = plan.Address.Id,
            WardId = plan.Address.WardId,
            AddressText = $"{plan.Address.StreetLandmark}, {area.NameEn}-{area.WardNo}",
            Latitude = plan.Address.Latitude,
            Longitude = plan.Address.Longitude,
            SlotStart = plan.Slot.StartUtc,
            SlotEnd = plan.Slot.EndUtc,
            Description = input.Description?.Trim(),
            Quantity = plan.Quantity,
            UnitPrice = plan.Price.UnitPrice,
            EstimatedTotal = plan.Price.EstimatedTotal,
            VisitFee = plan.Service.VisitFee,
            CommissionPercent = await CommissionPercentAsync(plan.Service.CategoryId, ct).ConfigureAwait(false),
            PaymentMethod = Enum.Parse<PaymentMethod>(input.PaymentMethod!),
            ResponseDueAt = plan.ResponseDueAtUtc,
            AssignDueAt = isCompany
                ? plan.Slot.StartUtc.AddMinutes(-bookingOptions.Value.AssignBeforeSlotMinutes)
                : null,
        };
    }

    /// <summary>The category's commission in force now; 0 when none has been set.</summary>
    private async Task<decimal> CommissionPercentAsync(int categoryId, CancellationToken ct)
    {
        var now = clock.UtcNow.UtcDateTime;
        return await db.Set<CommissionRule>()
            .Where(r => r.CategoryId == categoryId && r.EffectiveFrom <= now
                                                   && (r.EffectiveTo == null || r.EffectiveTo > now))
            .OrderByDescending(r => r.EffectiveFrom)
            .Select(r => (decimal?)r.CommissionPercent)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false) ?? 0m;
    }

    private static BookingPricePreview PreviewOf(BookingPlan plan)
    {
        var service = plan.Service;
        return new BookingPricePreview(
            service.PriceBasis ?? PriceBasis.Fixed,
            plan.Price.UnitPrice,
            plan.Quantity,
            service.UnitNameEn,
            plan.Price.Lines,
            plan.Price.EstimatedTotal,
            service.VisitFee,
            BookingPricing.VisitFeeDisclosure(service.VisitFee),
            IsStartingPrice: service.PriceBasis == PriceBasis.StartingFrom,
            BookingPricing.PaymentAfterCompletion,
            new CancellationTerms(BookingPricing.FreeUntilTravel, service.VisitFee ?? 0),
            plan.ResponseWindowMinutes,
            plan.ResponseDueAtUtc);
    }
}

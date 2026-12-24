using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Communication;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Trust.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Trust;

/// <summary>
/// Support cases seen from the people involved: raising a complaint, a no-show report or a support contact, the
/// list of one's cases, a case with its messages, and adding a message or photos. A case can be read by whoever
/// raised it and by the other side of the booking; internal notes never leave the support team.
/// Raising a case is for customers in this release step; providers raise theirs with the provider web (Phase 6).
/// </summary>
public sealed class CaseService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    ICaseNumbers caseNumbers,
    BookingProblemService problems,
    BookingLookups lookups,
    FileService files,
    OutboxWriter outbox)
{
    public const int MaxPhotosPerMessage = 5;
    public const int MaxPhotosPerCase = 20;
    public const int NoShowGraceMinutes = 30;
    public const string PhotoLimitReached = "PHOTO_LIMIT_REACHED";
    public const string NoShowTooEarly = "NO_SHOW_TOO_EARLY";
    public const string CaseClosed = "CASE_CLOSED";
    public const string SideRaised = "Raised";
    public const string SideAboutMe = "AboutMe";

    private static readonly BookingStatus[] NoShowStatuses =
        [BookingStatus.Accepted, BookingStatus.QuotationApproved, BookingStatus.WorkerEnRoute];

    private static readonly CaseStatus[] OpenStatuses =
        [CaseStatus.Open, CaseStatus.UnderReview, CaseStatus.AwaitingInformation];

    /// <summary>POST /cases.</summary>
    public async Task<CaseRaised> RaiseAsync(RaiseCaseRequest input, string language, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var userId = currentUser.RequireUserId();
        if (!Enum.TryParse<CaseType>(input.Type, true, out var type) || type == CaseType.CompletionFollowUp)
        {
            throw FieldErrors.Invalid("type", "INVALID_VALUE", "Choose Complaint, Dispute, NoShow or ContactSupport.");
        }

        if (type == CaseType.ContactSupport && input.BookingId is not null)
        {
            throw FieldErrors.Invalid("bookingId", "INVALID_VALUE", "A support contact is not about a booking.");
        }

        if (type != CaseType.ContactSupport && input.BookingId is null)
        {
            throw FieldErrors.Invalid("bookingId", "REQUIRED", "Choose the booking this is about.");
        }

        if (currentUser.Role != nameof(RoleId.Customer))
        {
            throw new AppException(ErrorKind.Forbidden, ErrorCodes.Forbidden,
                "Providers report problems from the provider app.");
        }

        if (type != CaseType.ContactSupport && await IsSuspendedAsync(userId, ct).ConfigureAwait(false))
        {
            throw new AppException(ErrorKind.Forbidden, ErrorCodes.AccountSuspended,
                "Your account is suspended. You can still contact support.");
        }

        if (type == CaseType.Dispute)
        {
            var reported = await problems.ReportAsync(input.BookingId!.Value,
                new ReportProblemRequest(input.CategoryCode, input.Description, input.UploadIds), ct)
                .ConfigureAwait(false);
            var dispute = await db.Set<SupportCase>().AsNoTracking()
                .FirstAsync(c => c.PublicId == reported.Case.PublicId, ct).ConfigureAwait(false);
            return await RaisedAsync(dispute, language, ct).ConfigureAwait(false);
        }

        var category = type == CaseType.NoShow
            ? await CategoryAsync(ReasonLists.ProblemReport, "no-show", ct).ConfigureAwait(false)
            : await CategoryAsync(type == CaseType.ContactSupport ? ReasonLists.ContactSupport : ReasonLists.ProblemReport,
                input.CategoryCode!, ct).ConfigureAwait(false);
        Booking? booking = null;
        if (input.BookingId is { } bookingId)
        {
            booking = await db.Set<Booking>().AsNoTracking()
                .FirstOrDefaultAsync(b => b.PublicId == bookingId && b.CustomerUserId == userId, ct)
                .ConfigureAwait(false) ?? throw AppException.NotFound();
        }

        var now = clock.UtcNow.UtcDateTime;
        if (type == CaseType.NoShow)
        {
            EnsureNoShowAllowed(booking!, now);
        }

        var againstUserId = booking is null
            ? (long?)null
            : await db.Set<Provider>().Where(p => p.Id == booking.ProviderId).Select(p => (long?)p.OwnerUserId)
                .FirstAsync(ct).ConfigureAwait(false);
        var (firstResponseDue, resolutionDue) = SupportHours.DisputeDueDates(now);
        var supportCase = new SupportCase
        {
            CaseNumber = await caseNumbers.NextCaseNumberAsync(ct).ConfigureAwait(false),
            Type = type,
            CategoryReasonCodeId = category.Id,
            BookingId = booking?.Id,
            RaisedByUserId = userId,
            RaisedByRole = AllowedActions.ActorRoleOf(BookingCaller.Customer),
            AgainstUserId = againstUserId,
            Status = CaseStatus.Open,
            FirstResponseDueAt = firstResponseDue,
            ResolutionDueAt = resolutionDue,
        };

        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            db.Set<SupportCase>().Add(supportCase);
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await AddMessagesAsync(supportCase, userId, input.Description, input.UploadIds, 0, attemptToken)
                .ConfigureAwait(false);
            outbox.Add("case.created",
                new { caseId = supportCase.PublicId, caseNumber = supportCase.CaseNumber, type = type.ToString() },
                $"case.created:{supportCase.PublicId}");
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        return await RaisedAsync(supportCase, language, ct).ConfigureAwait(false);
    }

    /// <summary>GET /cases: newest first; open = Open, UnderReview, AwaitingInformation.</summary>
    public async Task<BookingPage<CaseListItem>> ListAsync(string? status, string? side, string? cursorText,
        int? limit, string language, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        // A completion follow-up shows once support has written to the customer on it.
        var query = Visible(userId).Where(c => c.Type != CaseType.CompletionFollowUp
                                               || db.Set<CaseMessage>().Any(m => m.CaseId == c.Id && m.Visibility == CaseMessageVisibility.Parties));
        query = side?.ToLowerInvariant() switch
        {
            null or "" or "all" => query,
            "raised" => query.Where(c => c.RaisedByUserId == userId),
            "about-me" => query.Where(c => c.RaisedByUserId != userId),
            _ => throw FieldErrors.Invalid("side", "INVALID_VALUE"),
        };
        query = status?.ToLowerInvariant() switch
        {
            null or "" => query,
            "open" => query.Where(c => OpenStatuses.Contains(c.Status)),
            "closed" => query.Where(c => !OpenStatuses.Contains(c.Status)),
            _ => throw FieldErrors.Invalid("status", "INVALID_VALUE"),
        };

        var cursor = ListCursor.Decode(cursorText);
        var take = ListCursor.Limit(limit);
        if (cursor is { SortValue: { } before })
        {
            var lastId = cursor.LastId;
            query = query.Where(c => c.CreatedAt < before || (c.CreatedAt == before && c.Id < lastId));
        }

        var rows = await query.AsNoTracking().OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Take(take + 1).ToListAsync(ct).ConfigureAwait(false);
        string? nextCursor = null;
        if (rows.Count > take)
        {
            rows.RemoveAt(take);
            nextCursor = new ListCursor(rows[^1].CreatedAt, rows[^1].Id).Encode();
        }

        var caseIds = rows.Select(c => c.Id).ToList();
        var lastMessages = await db.Set<CaseMessage>().AsNoTracking()
            .Where(m => caseIds.Contains(m.CaseId) && m.Visibility == CaseMessageVisibility.Parties)
            .GroupBy(m => m.CaseId).Select(g => new { CaseId = g.Key, Last = g.Max(m => m.CreatedAt) })
            .ToDictionaryAsync(x => x.CaseId, x => x.Last, ct).ConfigureAwait(false);
        var categories = await CategoriesAsync(rows, language, ct).ConfigureAwait(false);
        var bookings = await BookingRefsAsync(rows, language, ct).ConfigureAwait(false);
        var items = rows.Select(c =>
        {
            var updated = c.UpdatedAt ?? c.CreatedAt;
            if (lastMessages.TryGetValue(c.Id, out var lastMessage) && lastMessage > updated)
            {
                updated = lastMessage;
            }

            return new CaseListItem(c.PublicId, c.CaseNumber, c.Type, c.Status, SideOf(c, userId),
                categories.GetValueOrDefault(c.CategoryReasonCodeId ?? 0),
                c.BookingId is { } b ? bookings[b] : null, c.CreatedAt, updated);
        }).ToList();
        return new BookingPage<CaseListItem>(items, nextCursor);
    }

    /// <summary>GET /cases/{id}: the case, its messages for the parties (with photo links) and its steps.</summary>
    public async Task<CaseDetail> GetAsync(Guid caseId, string language, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var supportCase = await FindAsync(caseId, userId, ct).ConfigureAwait(false);
        var messages = await db.Set<CaseMessage>().AsNoTracking()
            .Where(m => m.CaseId == supportCase.Id && m.Visibility == CaseMessageVisibility.Parties)
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            .ToListAsync(ct).ConfigureAwait(false);
        var views = await ViewsAsync(messages, userId, ct).ConfigureAwait(false);
        var categories = await CategoriesAsync([supportCase], language, ct).ConfigureAwait(false);
        var bookings = await BookingRefsAsync([supportCase], language, ct).ConfigureAwait(false);
        var photoCount = await PhotoCountAsync(supportCase.Id, ct).ConfigureAwait(false);
        return new CaseDetail(supportCase.PublicId, supportCase.CaseNumber, supportCase.Type, supportCase.Status,
            SideOf(supportCase, userId), categories.GetValueOrDefault(supportCase.CategoryReasonCodeId ?? 0),
            supportCase.BookingId is { } b ? bookings[b] : null, supportCase.CreatedAt,
            supportCase.FirstResponseDueAt,
            supportCase.Status == CaseStatus.AwaitingInformation ? supportCase.InfoRequestDueAt : null,
            photoCount, views, Timeline(supportCase));
    }

    /// <summary>POST /cases/{id}/messages: one row for the text and one per photo. Not on a closed case.</summary>
    public async Task<CaseMessagesAdded> AddMessageAsync(Guid caseId, CaseMessageRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var userId = currentUser.RequireUserId();
        var supportCase = await FindAsync(caseId, userId, ct).ConfigureAwait(false);
        if (!OpenStatuses.Contains(supportCase.Status))
        {
            throw new AppException(ErrorKind.Conflict, CaseClosed, "This case is closed.");
        }

        List<CaseMessage> added = [];
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            var photosSoFar = await PhotoCountAsync(supportCase.Id, attemptToken).ConfigureAwait(false);

            // An answer to support's question puts the case back under review.
            var tracked = await db.Set<SupportCase>().FirstAsync(c => c.Id == supportCase.Id, attemptToken).ConfigureAwait(false);
            await db.Entry(tracked).ReloadAsync(attemptToken).ConfigureAwait(false);
            if (tracked.Status == CaseStatus.AwaitingInformation)
            {
                tracked.Status = CaseStatus.UnderReview;
                tracked.InfoRequestDueAt = null;
            }

            added = await AddMessagesAsync(supportCase, userId, input.Body, input.UploadIds, photosSoFar,
                attemptToken).ConfigureAwait(false);
            outbox.Add("case.message", new { caseId = supportCase.PublicId, caseNumber = supportCase.CaseNumber },
                $"case.message:{added[0].PublicId}");
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        return new CaseMessagesAdded(await ViewsAsync(added, userId, ct).ConfigureAwait(false));
    }

    /// <summary>GET /cases/categories: active categories in list order, in the asked language when available.</summary>
    public async Task<CaseCategories> CategoryListAsync(string language, CancellationToken ct)
    {
        var rows = await db.Set<ReasonCode>().AsNoTracking()
            .Where(r => r.IsActive && (r.ListCode == ReasonLists.ProblemReport || r.ListCode == ReasonLists.ContactSupport))
            .OrderBy(r => r.SortOrder).ThenBy(r => r.Id)
            .ToListAsync(ct).ConfigureAwait(false);
        CaseCategory View(ReasonCode r) => new(r.Code, LocalText.Pick(language, r.LabelEn, r.LabelNe) ?? r.Code);
        return new CaseCategories(
            rows.Where(r => r.ListCode == ReasonLists.ProblemReport).Select(View).ToList(),
            rows.Where(r => r.ListCode == ReasonLists.ContactSupport).Select(View).ToList());
    }

    // ---------- rules ----------

    /// <summary>
    /// A no-show can be reported once the visit should have started (30 minutes after the slot start) and only while
    /// the provider is still on the way or about to come. The booking itself doesn't change until support decides.
    /// </summary>
    private static void EnsureNoShowAllowed(Booking booking, DateTime now)
    {
        if (!NoShowStatuses.Contains(booking.Status))
        {
            throw new AppException(ErrorKind.Conflict, BookingErrors.InvalidStateTransition,
                "A no-show can be reported only before the provider arrives.");
        }

        if (now < booking.SlotStart.AddMinutes(NoShowGraceMinutes))
        {
            throw new AppException(ErrorKind.BusinessRule, NoShowTooEarly,
                $"You can report a no-show {NoShowGraceMinutes} minutes after the booked time.");
        }
    }

    /// <summary>Text first, then each photo as its own row (a message holds one file). Photos: 5 a message, 20 a case.</summary>
    private async Task<List<CaseMessage>> AddMessagesAsync(SupportCase supportCase, long userId, string? body,
        IReadOnlyList<Guid>? uploadIds, int photosSoFar, CancellationToken ct)
    {
        var photos = uploadIds ?? [];
        if (photos.Count > MaxPhotosPerMessage || photosSoFar + photos.Count > MaxPhotosPerCase)
        {
            throw new AppException(ErrorKind.BusinessRule, PhotoLimitReached,
                $"A case can have up to {MaxPhotosPerCase} photos, {MaxPhotosPerMessage} at a time.");
        }

        List<CaseMessage> added = [];
        if (!string.IsNullOrWhiteSpace(body))
        {
            added.Add(Message(supportCase, userId, body.Trim(), null));
        }

        foreach (var uploadId in photos.Distinct())
        {
            var photo = await files.ClaimUploadAsync(uploadId, FilePurpose.CaseEvidence, userId, null, "uploadIds", ct)
                .ConfigureAwait(false);
            if (await db.Set<CaseMessage>().AnyAsync(m => m.FileId == photo.Id, ct).ConfigureAwait(false))
            {
                throw FieldErrors.Invalid("uploadIds", "UPLOAD_INVALID", "That photo is already on a case.");
            }

            added.Add(Message(supportCase, userId, null, photo.Id));
        }

        db.Set<CaseMessage>().AddRange(added);
        return added;
    }

    private static CaseMessage Message(SupportCase supportCase, long userId, string? body, long? fileId) => new()
    {
        CaseId = supportCase.Id,
        AuthorUserId = userId,
        Visibility = CaseMessageVisibility.Parties,
        Body = body,
        FileId = fileId,
    };

    // ---------- reading ----------

    /// <summary>Cases the user raised or that are about them. Company admins see company cases from Phase 6.</summary>
    private IQueryable<SupportCase> Visible(long userId) =>
        db.Set<SupportCase>().Where(c => c.RaisedByUserId == userId || c.AgainstUserId == userId);

    private async Task<SupportCase> FindAsync(Guid caseId, long userId, CancellationToken ct) =>
        await Visible(userId).AsNoTracking().FirstOrDefaultAsync(c => c.PublicId == caseId, ct).ConfigureAwait(false)
        ?? throw AppException.NotFound();

    private static string SideOf(SupportCase supportCase, long userId) =>
        supportCase.RaisedByUserId == userId ? SideRaised : SideAboutMe;

    private Task<int> PhotoCountAsync(long caseId, CancellationToken ct) =>
        db.Set<CaseMessage>().CountAsync(m => m.CaseId == caseId && m.FileId != null, ct);

    /// <summary>
    /// The steps the case went through, as far as the case row records them: opened, first answer, settled. A full
    /// status history comes with the support tools (Phase 10).
    /// </summary>
    private static List<CaseTimelineEntry> Timeline(SupportCase supportCase)
    {
        List<CaseTimelineEntry> steps = [new(CaseStatus.Open, supportCase.CreatedAt)];
        if (supportCase.FirstRespondedAt is { } answered)
        {
            steps.Add(new CaseTimelineEntry(CaseStatus.UnderReview, answered));
        }

        if (supportCase.ResolvedAt is { } settled)
        {
            steps.Add(new CaseTimelineEntry(supportCase.Status, settled));
        }
        else if (supportCase.Status == CaseStatus.AwaitingInformation)
        {
            steps.Add(new CaseTimelineEntry(supportCase.Status, supportCase.UpdatedAt ?? supportCase.CreatedAt));
        }

        return steps;
    }

    /// <summary>Who wrote each message as the reader sees it, and a short-lived link for each photo.</summary>
    private async Task<List<CaseMessageView>> ViewsAsync(IReadOnlyList<CaseMessage> messages, long userId,
        CancellationToken ct)
    {
        var fileIds = messages.Where(m => m.FileId != null).Select(m => m.FileId!.Value).ToList();
        var stored = await db.Set<StoredFile>().AsNoTracking()
            .Where(f => fileIds.Contains(f.Id) && f.DeletedAt == null && f.ScanStatus == FileScanStatus.Clean)
            .ToDictionaryAsync(f => f.Id, ct).ConfigureAwait(false);
        var supportCaseIds = messages.Select(m => m.CaseId).Distinct().ToList();
        var parties = await db.Set<SupportCase>().AsNoTracking().Where(c => supportCaseIds.Contains(c.Id))
            .Select(c => new { c.Id, c.RaisedByUserId, c.AgainstUserId })
            .ToDictionaryAsync(c => c.Id, ct).ConfigureAwait(false);
        return messages.Select(m =>
        {
            var party = parties[m.CaseId];
            var author = m.AuthorUserId == userId ? "You"
                : m.AuthorUserId is { } a && (a == party.RaisedByUserId || a == party.AgainstUserId) ? "OtherParty"
                : "SupportTeam";
            CasePhoto? photo = null;
            if (m.FileId is { } fileId && stored.TryGetValue(fileId, out var file))
            {
                var link = files.Link(file);
                photo = new CasePhoto(link.FileId, link.Url, link.ExpiresAtUtc);
            }

            return new CaseMessageView(m.PublicId, author, m.Body, photo, m.CreatedAt);
        }).ToList();
    }

    private async Task<Dictionary<int, CaseCategory>> CategoriesAsync(IEnumerable<SupportCase> cases,
        string language, CancellationToken ct)
    {
        var ids = cases.Where(c => c.CategoryReasonCodeId != null).Select(c => c.CategoryReasonCodeId!.Value)
            .Distinct().ToList();
        return await db.Set<ReasonCode>().AsNoTracking().Where(r => ids.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id,
                r => new CaseCategory(r.Code, LocalText.Pick(language, r.LabelEn, r.LabelNe) ?? r.Code), ct)
            .ConfigureAwait(false);
    }

    private async Task<Dictionary<long, CaseBookingRef>> BookingRefsAsync(IEnumerable<SupportCase> cases,
        string language, CancellationToken ct)
    {
        var ids = cases.Where(c => c.BookingId != null).Select(c => c.BookingId!.Value).Distinct().ToList();
        var bookings = await db.Set<Booking>().AsNoTracking().Where(b => ids.Contains(b.Id))
            .ToListAsync(ct).ConfigureAwait(false);
        var services = await lookups.ServicesAsync(bookings.Select(b => b.ServiceId), language, ct)
            .ConfigureAwait(false);
        return bookings.ToDictionary(b => b.Id,
            b => new CaseBookingRef(b.PublicId, b.BookingNumber, services[b.ServiceId].Name, b.Status));
    }

    private async Task<CaseRaised> RaisedAsync(SupportCase supportCase, string language, CancellationToken ct)
    {
        var bookings = await BookingRefsAsync([supportCase], language, ct).ConfigureAwait(false);
        return new CaseRaised(supportCase.PublicId, supportCase.CaseNumber, supportCase.Type, supportCase.Status,
            supportCase.FirstResponseDueAt, supportCase.BookingId is { } b ? bookings[b] : null);
    }

    private async Task<ReasonCode> CategoryAsync(string list, string code, CancellationToken ct) =>
        await db.Set<ReasonCode>().AsNoTracking()
            .FirstOrDefaultAsync(r => r.ListCode == list && r.Code == code && r.IsActive, ct)
            .ConfigureAwait(false)
        ?? throw FieldErrors.Invalid("categoryCode", "INVALID_VALUE", "Please choose a topic from the list.");

    private Task<bool> IsSuspendedAsync(long userId, CancellationToken ct) =>
        db.Set<User>().AnyAsync(u => u.Id == userId && u.Status == UserStatus.Suspended, ct);
}

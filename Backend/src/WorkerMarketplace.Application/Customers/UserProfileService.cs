using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Customers.Contracts;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Customers;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Customers;

/// <summary>
/// GET and PUT /me/profile: name, email, language and photo. Saving a name can finish a new account
/// (see <see cref="AccountActivation"/>).
/// </summary>
public sealed class UserProfileService(
    IAppDbContext db,
    ICurrentUser currentUser,
    FileService files,
    AccountActivation activation)
{
    public const string EmailAlreadyUsed = "EMAIL_ALREADY_USED";

    public async Task<UserProfileView> GetAsync(CancellationToken ct)
    {
        var user = await FindMeAsync(ct).ConfigureAwait(false);
        var profile = await db.Set<CustomerProfile>().AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == user.Id, ct).ConfigureAwait(false);
        return await ViewOfAsync(user, profile, ct).ConfigureAwait(false);
    }

    public async Task<UserProfileView> UpdateAsync(UserProfileInput input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var user = await FindMeAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(user.RowVersion));

        var email = InputText.TrimOrNull(input.Email);
        await EnsureEmailFreeAsync(email, user.Id, ct).ConfigureAwait(false);

        var profile = await FindOrAddProfileAsync(user.Id, ct).ConfigureAwait(false);
        await UpdatePhotoAsync(profile, input, ct).ConfigureAwait(false);

        user.FullName = input.FullName!.Trim();
        user.Email = email;
        user.PreferredLanguage = input.PreferredLanguage!;
        await activation.ActivateIfReadyAsync(user, ct).ConfigureAwait(false);

        // The ETag comes from the user row, so mark it changed even when only the photo changed.
        db.Entry(user).Property(u => u.FullName).IsModified = true;
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
        return await ViewOfAsync(user, profile, ct).ConfigureAwait(false);
    }

    private async Task<User> FindMeAsync(CancellationToken ct) =>
        await db.Set<User>().FirstOrDefaultAsync(u => u.Id == currentUser.RequireUserId(), ct).ConfigureAwait(false)
        ?? throw IdentityErrors.SignInRequired();

    private async Task EnsureEmailFreeAsync(string? email, long myUserId, CancellationToken ct)
    {
        if (email is null)
        {
            return;
        }

        var taken = await db.Set<User>().AnyAsync(u => u.Email == email && u.Id != myUserId, ct).ConfigureAwait(false);
        if (taken)
        {
            throw new AppException(ErrorKind.Conflict, EmailAlreadyUsed,
                "This email is already used by another account.");
        }
    }

    /// <summary>Accounts made before customer profiles existed get their row the first time they save.</summary>
    private async Task<CustomerProfile> FindOrAddProfileAsync(long userId, CancellationToken ct)
    {
        var profile = await db.Set<CustomerProfile>().FirstOrDefaultAsync(p => p.UserId == userId, ct)
            .ConfigureAwait(false);
        if (profile is null)
        {
            profile = new CustomerProfile { UserId = userId };
            db.Set<CustomerProfile>().Add(profile);
        }

        return profile;
    }

    private async Task UpdatePhotoAsync(CustomerProfile profile, UserProfileInput input, CancellationToken ct)
    {
        if (input.PhotoUploadId is { } uploadId)
        {
            var photo = await files.ClaimUploadAsync(uploadId, FilePurpose.ProfilePhoto, profile.UserId,
                profile.ProfilePhotoFileId, "photoUploadId", ct).ConfigureAwait(false);
            profile.ProfilePhotoFileId = photo.Id;
        }
        else if (input.RemovePhoto == true)
        {
            profile.ProfilePhotoFileId = null;
        }
    }

    private async Task<UserProfileView> ViewOfAsync(User user, CustomerProfile? profile, CancellationToken ct)
    {
        var photo = await db.FindCleanFileAsync(profile?.ProfilePhotoFileId, ct).ConfigureAwait(false);
        return new UserProfileView(user.PublicId, user.FullName, user.Email, user.PhoneNumber, user.PreferredLanguage,
            photo is null ? null : files.Link(photo), user.Status)
        {
            Etag = Concurrency.ETag(user.RowVersion),
        };
    }
}

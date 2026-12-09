using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>Which provider-side caller someone is, from their company membership (none = individual worker).</summary>
internal static class BookingCallers
{
    public static BookingCaller Of(CompanyMember? membership, ICurrentUser currentUser) =>
        membership is null ? BookingCaller.IndividualWorker
        : currentUser.Role == nameof(RoleId.CompanyAdmin) ? BookingCaller.CompanyAdmin
        : BookingCaller.CompanyMember;
}

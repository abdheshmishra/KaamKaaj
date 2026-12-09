namespace WorkerMarketplace.Application.Bookings;

/// <summary>Which side of a booking the caller is on. Decides the buttons they get and the details they see.</summary>
public enum BookingCaller
{
    Customer,
    IndividualWorker,
    CompanyAdmin,
    CompanyMember,
}

using Rise.Shared.Bookings;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Bookings;

/// <summary>
/// Returns a paginated list of the bookings for the admin overview, optionally filtered on cancellation.
/// </summary>
public class Index(IBookingAdminService bookingAdminService)
    : Endpoint<BookingRequest.Index, Result<BookingResponse.Index>>
{
    public override void Configure()
    {
        Get("/api/bookings");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<BookingResponse.Index>> ExecuteAsync(BookingRequest.Index req, CancellationToken ct)
        => bookingAdminService.GetIndexAsync(req, ct);
}

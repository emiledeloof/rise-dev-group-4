using Rise.Shared.Bookings;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Bookings;

/// <summary>
/// Returns the short version of one booking for the popup of the booking matrix, still private guest data so admins only.
/// </summary>
public sealed class Summary(IBookingAdminService bookingAdminService)
    : EndpointWithoutRequest<Result<BookingDto.Summary>>
{
    public override void Configure()
    {
        Get("/api/bookings/{bookingId:int}/summary");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<BookingDto.Summary>> ExecuteAsync(CancellationToken ct)
        => bookingAdminService.GetSummaryAsync(Route<int>("bookingId"), ct);
}

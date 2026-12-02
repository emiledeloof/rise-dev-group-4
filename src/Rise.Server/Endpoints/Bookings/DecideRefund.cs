using Rise.Shared.Bookings;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Bookings;

/// <summary>
/// Decides the refund of a room the guest cancelled online, from the admin booking detail page.
/// </summary>
public sealed class DecideRefund(IBookingAdminService bookingAdminService)
    : Endpoint<BookingRequest.DecideRefund, Result<BookingResponse.Refund>>
{
    public override void Configure()
    {
        Put("/api/bookings/{BookingId}/rooms/{BookingRoomId}/refund-decision");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<BookingResponse.Refund>> ExecuteAsync(
        BookingRequest.DecideRefund req,
        CancellationToken ctx)
    {
        return bookingAdminService.DecideRefundAsync(req, ctx);
    }
}

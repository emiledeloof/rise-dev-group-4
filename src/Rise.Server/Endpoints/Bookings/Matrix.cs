using Rise.Shared.Bookings;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Bookings;

/// <summary>
/// Returns the booking matrix (rooms × date window) for the admin calendar view.
/// </summary>
public class Matrix(IBookingAdminService bookingAdminService)
    : Endpoint<BookingRequest.Matrix, Result<BookingResponse.Matrix>>
{
    public override void Configure()
    {
        Get("/api/bookings/matrix");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<BookingResponse.Matrix>> ExecuteAsync(
        BookingRequest.Matrix req, CancellationToken ct)
        => bookingAdminService.GetMatrixAsync(req, ct);
}
using Rise.Services.Bookings;
using Rise.Shared.Bookings;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Bookings;

/// <summary>
/// returns the booking matrix of a period as an excel file, ?from=2026-12-01&amp;to=2026-12-31, both days included,
/// with only the sheets and the statuses ticked by the admin (?includeGrid=…, see the request)
/// the dates are checked by <see cref="BookingRequest.MatrixExport.Validator"/> before this runs
/// </summary>
public sealed class MatrixExcel(IBookingAdminService bookingAdminService) : Endpoint<BookingRequest.MatrixExport>
{
    public override void Configure()
    {
        Get("/api/bookings/matrix/excel");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override async Task HandleAsync(BookingRequest.MatrixExport req, CancellationToken ct)
    {
        // the same matrix as the page, so the file and the screen never disagree
        var result = await bookingAdminService.GetMatrixAsync(new BookingRequest.Matrix
        {
            WindowStart = req.From,
            WindowDays = req.Days,
        }, ct);

        if (!result.IsSuccess)
        {
            await Send.ErrorsAsync(cancellation: ct);
            return;
        }

        // a file name makes the browser download the file instead of trying to open it
        await Send.BytesAsync(
            BookingMatrixExcel.Create(result.Value, req),
            fileName: $"booking-matrix_{req.From:yyyy-MM-dd}_{req.To:yyyy-MM-dd}.xlsx",
            contentType: BookingMatrixExcel.ContentType,
            cancellation: ct);
    }
}

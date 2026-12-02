namespace Rise.Shared.Bookings;

/// <summary>
/// Provides admin-only booking operations (listing, calendar matrix, detail view, cancellation, and refund handling).
/// Kept apart from <see cref="IBookingService"/> so public guest flows do not require authentication cookies.
/// </summary>
public interface IBookingAdminService
{
    /// <summary>
    /// Returns everything about one booking for the admin detail page, including private guest data.
    /// </summary>
    Task<Result<BookingDto.AdminDetail>> GetDetailAsync(int bookingId, CancellationToken ctx = default);

    /// <summary>
    /// The short version of a booking for the popup of the matrix, NotFound when it does not exist or is deleted.
    /// </summary>
    Task<Result<BookingDto.Summary>> GetSummaryAsync(int bookingId, CancellationToken ctx = default);

    /// <summary>
    /// Returns a paginated list of all bookings for the admin overview.
    /// </summary>
    Task<Result<BookingResponse.Index>> GetIndexAsync(BookingRequest.Index request, CancellationToken ctx = default);

    /// <summary>
    /// Returns all rooms with their bookings that overlap the given date window, for the admin calendar.
    /// </summary>
    Task<Result<BookingResponse.Matrix>> GetMatrixAsync(BookingRequest.Matrix request, CancellationToken ctx = default);

    /// <summary>
    /// Cancels a booking and records the refund decision, the booking stays visible to the admin.
    /// </summary>
    Task<Result<BookingResponse.Cancel>> CancelAsync(BookingRequest.Cancel request, CancellationToken ctx = default);

    /// <summary>
    /// Decides the refund of a room the guest cancelled online, the policy only recommends an amount.
    /// </summary>
    Task<Result<BookingResponse.Refund>> DecideRefundAsync(BookingRequest.DecideRefund request, CancellationToken ctx = default);

    /// <summary>
    /// Records that the refund of a cancelled room was paid back by hand.
    /// </summary>
    Task<Result<BookingResponse.Refund>> RecordRefundAsync(BookingRequest.RecordRefund request, CancellationToken ctx = default);

    /// <summary>
    /// Undoes a refund payment recorded by mistake, the refund is open again.
    /// </summary>
    Task<Result<BookingResponse.Refund>> UndoRefundAsync(BookingRequest.UndoRefund request, CancellationToken ctx = default);
}

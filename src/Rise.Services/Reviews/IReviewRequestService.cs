namespace Rise.Services.Reviews;

/// <summary>
/// Asks the guests to review their stay by e-mail, run once a day by the ReviewRequestWorker of the server.
/// Not in Rise.Shared, there is no endpoint for it.
/// </summary>
public interface IReviewRequestService
{
    /// <summary>
    /// Sends the review e-mail to every guest whose booking is due, see <see cref="Domain.Bookings.Booking.IsDueForReviewRequest"/>.
    /// Never twice for a booking, even when several servers run it at the same time.
    /// </summary>
    /// <param name="today">today in estate time</param>
    /// <returns>nb of e-mails sent</returns>
    Task<int> SendDueAsync(DateOnly today, CancellationToken ct = default);
}

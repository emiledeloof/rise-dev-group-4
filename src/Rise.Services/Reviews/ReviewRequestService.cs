using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Rise.Domain.Bookings;
using Rise.Persistence;
using Rise.Services.Email;
using Rise.Shared.Email;

namespace Rise.Services.Reviews;

/// <summary>
/// Sends the review e-mail with the template the admin can edit, in the language of the booking,
/// with the link to the booking page where the guest writes the review.
/// </summary>
public sealed class ReviewRequestService(
    ApplicationDbContext dbContext,
    StoredEmailTemplateRenderer renderer,
    IEmailSender emailSender,
    IConfiguration configuration) : IReviewRequestService
{
    // a mail server that hangs must not hold up the e-mails of the other guests
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public async Task<int> SendDueAsync(DateOnly today, CancellationToken ct = default)
    {
        // ! without the link the guest can't reach the form, so nothing is sent and nothing is marked as sent
        if (GuestBookingLink.Create(configuration, "check") is null)
        {
            Log.Warning("Stripe:SuccessUrl is not a valid url, the review e-mails are not sent.");
            return 0;
        }

        // * a first selection in SQL, Booking.IsDueForReviewRequest decides with the payments and the bill loaded
        // ! only settled bills: a stay settled late is still due for a week after the settlement
        var firstDay = today.AddDays(-Booking.ReviewRequestDays);
        var firstSettledAt = firstDay.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var bookingIds = await dbContext.Bookings
            .AsNoTracking()
            .Where(b => !b.IsDeleted
                        && b.ReviewRequestSentAt == null
                        && b.SettledAt != null
                        && b.CheckOut < today
                        && (b.CheckOut >= firstDay || b.SettledAt >= firstSettledAt)
                        && b.Guest.AnonymizedAt == null
                        // a deleted review counts too, the guest can't review the stay again
                        && !dbContext.Reviews.Any(r => r.BookingId == b.Id))
            .OrderBy(b => b.Id)
            .Select(b => b.Id)
            .ToListAsync(ct);

        var sent = 0;
        foreach (var bookingId in bookingIds)
        {
            ct.ThrowIfCancellationRequested();
            if (await SendAsync(bookingId, today, ct))
                sent++;
        }

        return sent;
    }

    private async Task<bool> SendAsync(int bookingId, DateOnly today, CancellationToken ct)
    {
        // one booking at a time, what an earlier booking left tracked must not be saved with this one
        dbContext.ChangeTracker.Clear();

        var booking = await dbContext.Bookings
            .Include(b => b.Guest)
            .Include(b => b.Rooms)
            .Include(b => b.Payments)
            .Include(b => b.BillLines)
            .AsSplitQuery()
            .SingleAsync(b => b.Id == bookingId, ct);

        if (!booking.IsDueForReviewRequest(today))
            return false;

        // ! claim the booking before sending: the sent time is a concurrency token, so when servers run the job
        // side by side only the first one saves it, the others get a concurrency exception and leave the booking
        booking.MarkReviewRequestSent(DateTime.UtcNow);
        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(Timeout);

            var email = await renderer.RenderAsync(
                EmailTemplateKeys.ReviewRequest,
                booking.Language,
                ReviewRequestEmailContent.SubjectValues(booking),
                ReviewRequestEmailContent.BodyValues(booking, GuestBookingLink.Create(configuration, booking.AccessToken)!),
                timeout.Token);

            await emailSender.SendAsync(booking.Guest.Email, booking.ContactName, email.Subject, email.HtmlBody, timeout.Token);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // the server stops: a send cut off mid-way almost never reached the guest, so it is tried again after the restart
            Log.Information("The review e-mail of booking {BookingNumber} was cut off by the shutdown, it is tried again on the next run.", booking.BookingNumber);
            await ReleaseAsync(booking);
            throw;
        }
        catch (Exception ex)
        {
            // the next run tries again, the e-mail was not sent
            Log.Error(ex, "The review e-mail of booking {BookingNumber} was not sent, it is tried again on the next run.", booking.BookingNumber);
            await ReleaseAsync(booking);
            return false;
        }

        Log.Information("Review e-mail of booking {BookingNumber} sent in {Language}.", booking.BookingNumber, booking.Language);
        return true;
    }

    /// <summary>
    /// Clears the sent time of an e-mail that didn't go out, so the next run sends it.
    /// ! never throws: one booking's failure must not stop the e-mails of the others
    /// </summary>
    private async Task ReleaseAsync(Booking booking)
    {
        try
        {
            booking.UndoReviewRequestSent();
            await dbContext.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            // the booking stays marked as sent, so this guest gets no review e-mail unless the column is cleared by hand
            Log.Error(ex, "The review e-mail of booking {BookingNumber} was not sent and could not be released, it is not tried again.", booking.BookingNumber);
        }
    }
}

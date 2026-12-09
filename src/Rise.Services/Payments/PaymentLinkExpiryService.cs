using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Rise.Domain.Bookings;
using Rise.Persistence;

namespace Rise.Services.Payments;

/// <summary>
/// Ends the e-mailed payment links that ran out: the Stripe session is stopped, the unpaid payment removed
/// and a booking with nothing paid gives its rooms back, see <see cref="Booking.ExpirePaymentLink"/>.
/// The PaymentLinkExpiryWorker of the server calls it every minute.
/// </summary>
public sealed class PaymentLinkExpiryService(ApplicationDbContext dbContext, IServiceProvider services)
{
    /// <returns>nb of links that were ended</returns>
    public async Task<int> ExpireDueLinksAsync(DateTime now, CancellationToken ct = default)
    {
        var due = await dbContext.Payments
            .AsSplitQuery()
            .Include(x => x.Booking)
                .ThenInclude(x => x.Payments)
            .Include(x => x.Booking)
                .ThenInclude(x => x.Rooms)
                    .ThenInclude(x => x.Room)
                        .ThenInclude(x => x.RoomType)
            .Where(x => !x.IsDeleted
                && !x.Booking.IsDeleted
                && x.PaidAt == null
                && x.LinkExpiresAt != null
                && x.LinkExpiresAt <= now)
            .ToListAsync(ct);

        if (due.Count == 0)
            return 0;

        // ! resolved only when there is work, the gateway refuses to start without a Stripe key (eg in a test setup)
        var gateway = services.GetRequiredService<IStripePaymentGateway>();
        var ended = 0;

        // one save per link, so the links done before a failure stay done
        foreach (var payment in due)
        {
            try
            {
                if (payment.StripeCheckoutSession is { } session
                    && !await gateway.ExpireCheckoutSessionAsync(session, ct))
                {
                    // ! without this the complete session is tried again every minute, forever if the webhook never comes
                    payment.StopLinkExpiry();
                    await dbContext.SaveChangesAsync(ct);
                    Log.Warning("Payment link {PaymentId} was completed on Stripe just before it expired, the webhook has to record it, the link no longer expires.", payment.Id);
                    continue;
                }

                var booking = payment.Booking;
                var released = booking.ExpirePaymentLink(payment, now);
                dbContext.Payments.Remove(payment);
                await dbContext.SaveChangesAsync(ct);
                ended++;

                if (released)
                    Log.Information("Payment link {PaymentId} of booking {BookingNumber} expired, its rooms are free again.", payment.Id, booking.BookingNumber);
                else
                    Log.Information("Payment link {PaymentId} of booking {BookingNumber} expired, the booking keeps its rooms.", payment.Id, booking.BookingNumber);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // ! stop here, a half saved change must not go out with the next link, the next run starts clean
                Log.Error(ex, "Payment link {PaymentId} could not be expired, the open links are tried again on the next run.", payment.Id);
                dbContext.ChangeTracker.Clear();
                break;
            }
        }

        return ended;
    }
}

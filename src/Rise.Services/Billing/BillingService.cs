using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Rise.Domain.Bookings;
using Rise.Domain.ExtraServices;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Services.Bookings;
using Rise.Services.Email;
using Rise.Services.Payments;
using Rise.Services.Pricing;
using Rise.Shared.Billing;
using ExtraServicePricing = Rise.Shared.ExtraServices.ExtraServicePricing;
using SharedCadence = Rise.Shared.ExtraServices.ChargeCadence;
using Rise.Services.VatRates;

namespace Rise.Services.Billing;

/// <summary>
/// The final bill of a booking: the rooms, extra services and free lines the guest used, the payments and the open balance.
/// Nothing is stored on the bill itself, it is worked out from the booking every time,
/// the VAT comes from the pct saved on each line.
/// </summary>
public class BillingService(
    ApplicationDbContext dbContext,
    IStripePaymentGateway? stripePaymentGateway = null,
    IConfiguration? configuration = null,
    PaymentLinkMailer? paymentLinkMailer = null) : IBillingService
{
    /// <summary>
    /// A deleted booking is treated as not found, a cancelled one still has its bill.
    /// </summary>
    public async Task<Result<BillingDto.Bill>> GetBillAsync(int bookingId, CancellationToken ctx = default)
    {
        var booking = await BookingsWithBill()
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == bookingId && !x.IsDeleted, ctx);

        if (booking is null)
        {
            return Result.NotFound($"Booking with ID '{bookingId}' was not found.");
        }

        var bill = ToBill(booking);
        // the current setting, not the one at booking time, it only picks how the bill is printed by default
        bill.IsVatEnabled = await dbContext.GeneralSettings
            .AsNoTracking()
            .Where(x => x.Id == GeneralSettings.SingletonId)
            .Select(x => x.IsVatEnabled)
            .SingleOrDefaultAsync(ctx);

        return Result.Success(bill);
    }

    public async Task<Result<BillingDto.Bill>> AddLineAsync(BillingRequest.AddLine request, CancellationToken ctx = default)
    {
        // ! the rooms are needed, IsCancelled is derived from them
        var booking = await dbContext.Bookings
            .Include(x => x.Rooms)
            .SingleOrDefaultAsync(x => x.Id == request.BookingId && !x.IsDeleted, ctx);

        if (booking is null)
        {
            return Result.NotFound($"Booking with ID '{request.BookingId}' was not found.");
        }

        if (booking.IsCancelled)
        {
            return Result.Conflict($"Booking {booking.BookingNumber} is cancelled, its bill can't be changed.");
        }

        if (booking.IsSettled)
        {
            return Result.Conflict($"Booking {booking.BookingNumber} is settled, its bill can't be changed.");
        }

        if (await VatRateGuard.EnsureManagedAsync(dbContext, request.VatPercentage, nameof(request.VatPercentage), ctx) is { } invalidVat)
        {
            return invalidVat;
        }

        booking.AddBillLine(request.Description, request.Quantity, request.UnitPrice, request.VatPercentage);
        await dbContext.SaveChangesAsync(ctx);

        return await GetBillAsync(booking.Id, ctx);
    }

    /// <summary>
    /// The extra is saved as a bill line with its name and price of today, like the guest extras of the booking flow,
    /// so a later price change in the catalogue doesn't change this bill.
    /// </summary>
    public async Task<Result<BillingDto.Bill>> AddExtraServiceAsync(BillingRequest.AddExtraService request, CancellationToken ctx = default)
    {
        // ! the whole bill is loaded: the lines to see if the extra is already on it, the rest to return the bill without a second query
        var booking = await BookingsWithBill()
            .SingleOrDefaultAsync(x => x.Id == request.BookingId && !x.IsDeleted, ctx);

        if (booking is null)
        {
            return Result.NotFound($"Booking with ID '{request.BookingId}' was not found.");
        }

        if (booking.IsCancelled)
        {
            return Result.Conflict($"Booking {booking.BookingNumber} is cancelled, its bill can't be changed.");
        }

        if (booking.IsSettled)
        {
            return Result.Conflict($"Booking {booking.BookingNumber} is settled, its bill can't be changed.");
        }

        var extra = await dbContext.ExtraServices
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == request.ExtraServiceId && !x.IsDeleted && x.IsActive, ctx);

        if (extra is null)
        {
            return Result.Invalid(new ValidationError(nameof(request.ExtraServiceId),
                "This extra service doesn't exist or is not active anymore."));
        }

        // same rule as the booking flow, an extra is added once, delete it to change the quantity
        if (booking.BillLines.Any(x => !x.IsDeleted && x.ExtraServiceId == extra.Id))
        {
            return Result.Invalid(new ValidationError(nameof(request.ExtraServiceId),
                $"{extra.Name} is already on this bill, delete it first to change the quantity."));
        }

        var nights = booking.CheckOut.DayNumber - booking.CheckIn.DayNumber;
        var cadence = (SharedCadence)extra.Cadence;
        var max = ExtraServicePricing.MaxQuantity(cadence, extra.IsPerPerson, nights, booking.Adults);
        if (request.Quantity > max)
        {
            return Result.Invalid(new ValidationError(nameof(request.Quantity),
                $"{extra.Name} can be added at most {max} times for this stay."));
        }

        // the catalogue price is without VAT, like the rates, the bill lines hold the price incl. VAT
        var settings = await dbContext.GeneralSettings
            .AsNoTracking()
            .SingleAsync(x => x.Id == GeneralSettings.SingletonId, ctx);
        // each extra has its own VAT pct, the global setting only says if VAT is charged at all
        var unitPrice = PriceCalculator.InclusiveOfVat(extra.Price, settings.IsVatEnabled, extra.VatPercentage);
        if (unitPrice <= 0m)
        {
            return Result.Invalid(new ValidationError(nameof(request.ExtraServiceId),
                $"{extra.Name} is free, a free extra service can't go on the bill."));
        }

        booking.AddBillLine(
            DescribeExtra(extra, request.Quantity, booking.Adults),
            ExtraServicePricing.Units(cadence, extra.IsPerPerson, request.Quantity, booking.Adults),
            unitPrice,
            settings.IsVatEnabled ? extra.VatPercentage : 0m,
            extra.Id);
        await dbContext.SaveChangesAsync(ctx);

        // the booking already holds the new line, so the bill is built from it instead of loading it again
        var bill = ToBill(booking);
        bill.IsVatEnabled = settings.IsVatEnabled;
        return Result.Success(bill);
    }

    // eg "Breakfast · 3 nights × 2 guests", same text as the guest extras of the booking flow
    private static string DescribeExtra(ExtraService extra, int quantity, int adults)
    {
        static string Count(int n, string word) => $"{n} {word}{(n == 1 ? "" : "s")}";

        return (extra.Cadence, extra.IsPerPerson) switch
        {
            (ChargeCadence.PerNight, true) => $"{extra.Name} · {Count(quantity, "night")} × {Count(adults, "guest")}",
            (ChargeCadence.PerNight, false) => $"{extra.Name} · {Count(quantity, "night")}",
            (_, true) => $"{extra.Name} · {Count(quantity, "guest")}",
            _ => extra.Name,
        };
    }

    public async Task<Result<BillingDto.Bill>> EditLineAsync(BillingRequest.EditLine request, CancellationToken ctx = default)
    {
        var line = await FindLineAsync(request.BookingId, request.LineId, ctx);

        if (line is null)
        {
            return Result.NotFound($"Line with ID '{request.LineId}' was not found on this bill.");
        }

        if (line.Booking.IsCancelled)
        {
            return CancelledConflict(line.Booking);
        }

        if (line.Booking.IsSettled)
        {
            return SettledConflict(line.Booking);
        }

        // a line keeps its old pct when it isn't changed, even if that rate was removed since
        if (line.VatPercentage != request.VatPercentage
            && await VatRateGuard.EnsureManagedAsync(dbContext, request.VatPercentage, nameof(request.VatPercentage), ctx) is { } invalidVat)
        {
            return invalidVat;
        }

        line.Update(request.Description, request.Quantity, request.UnitPrice, request.VatPercentage);
        await dbContext.SaveChangesAsync(ctx);

        return await GetBillAsync(request.BookingId, ctx);
    }

    /// <summary>
    /// Soft deletes the line, the EntityBeforeSaveTrigger turns the remove into IsDeleted.
    /// </summary>
    public async Task<Result<BillingDto.Bill>> DeleteLineAsync(BillingRequest.DeleteLine request, CancellationToken ctx = default)
    {
        var line = await FindLineAsync(request.BookingId, request.LineId, ctx);

        if (line is null)
        {
            return Result.NotFound($"Line with ID '{request.LineId}' was not found on this bill.");
        }

        if (line.Booking.IsCancelled)
        {
            return CancelledConflict(line.Booking);
        }

        if (line.Booking.IsSettled)
        {
            return SettledConflict(line.Booking);
        }

        dbContext.BillLines.Remove(line);
        await dbContext.SaveChangesAsync(ctx);

        return await GetBillAsync(request.BookingId, ctx);
    }

    /// <summary>closes the bill, no payment is added, the balance stays as it is</summary>
    public async Task<Result<BillingDto.Bill>> SettleAsync(BillingRequest.Settle request, CancellationToken ctx = default)
    {
        // tracked, the rooms are needed because a booking is cancelled when all its rooms are
        // ! the guest too, settling copies his name and address on the bill
        var booking = await dbContext.Bookings
            .Include(x => x.Rooms)
            .Include(x => x.Guest)
            .SingleOrDefaultAsync(x => x.Id == request.BookingId && !x.IsDeleted, ctx);

        if (booking is null)
        {
            return Result.NotFound($"Booking with ID '{request.BookingId}' was not found.");
        }

        if (booking.IsCancelled)
        {
            return Result.Conflict($"Booking {booking.BookingNumber} is cancelled, it can't be settled.");
        }

        // ! a booking is never settled twice
        if (booking.IsSettled)
        {
            return Result.Conflict($"Booking {booking.BookingNumber} is already settled.");
        }

        // ! the decision changes what the guest pays for the cancelled room, so it comes before the bill is closed
        if (booking.Rooms.Any(x => !x.IsDeleted && x.NeedsRefundDecision))
        {
            return Result.Conflict($"Decide the refund of the cancelled rooms of booking {booking.BookingNumber} before settling it.");
        }

        booking.Settle(DateTime.UtcNow);
        await dbContext.SaveChangesAsync(ctx);

        return await GetBillAsync(booking.Id, ctx);
    }

    public async Task<Result<BillingDto.Bill>> UndoSettlementAsync(BillingRequest.UndoSettlement request, CancellationToken ctx = default)
    {
        var booking = await dbContext.Bookings
            .SingleOrDefaultAsync(x => x.Id == request.BookingId && !x.IsDeleted, ctx);

        if (booking is null)
        {
            return Result.NotFound($"Booking with ID '{request.BookingId}' was not found.");
        }

        if (!booking.IsSettled)
        {
            return Result.Conflict($"Booking {booking.BookingNumber} is not settled, there is no settlement to undo.");
        }

        // * the payments stay as they are, only the bill is open again
        booking.UndoSettlement();
        await dbContext.SaveChangesAsync(ctx);

        return await GetBillAsync(booking.Id, ctx);
    }

    /// <summary>
    /// The payment is checked against the bill as it is now, so the outstanding balance can't go below 0 by a typo.
    /// </summary>
    public async Task<Result<BillingDto.Bill>> RecordPaymentAsync(BillingRequest.RecordPayment request, CancellationToken ctx = default)
    {
        // ! the whole bill is needed to know the outstanding balance
        var booking = await BookingsWithBill()
            .SingleOrDefaultAsync(x => x.Id == request.BookingId && !x.IsDeleted, ctx);

        if (booking is null)
        {
            return Result.NotFound($"Booking with ID '{request.BookingId}' was not found.");
        }

        if (booking.IsCancelled)
        {
            return Result.Conflict($"Booking {booking.BookingNumber} is cancelled, its bill can't be changed.");
        }

        if (booking.IsSettled)
        {
            return Result.Conflict($"Booking {booking.BookingNumber} is settled, its bill can't be changed.");
        }

        var outstanding = ToBill(booking).OutstandingBalance;
        if (outstanding <= 0)
        {
            return Result.Invalid(new ValidationError(nameof(request.Amount), "Nothing is outstanding on this bill."));
        }

        if (request.Amount > outstanding)
        {
            return Result.Invalid(new ValidationError(nameof(request.Amount),
                $"The guest only owes {outstanding.ToString("0.00", CultureInfo.InvariantCulture)} EUR."));
        }

        var method = Enum.Parse<PaymentMethod>(request.Method);
        booking.RecordPayment(request.Amount, method, DateTime.UtcNow, request.Reference);
        await dbContext.SaveChangesAsync(ctx);

        return await GetBillAsync(booking.Id, ctx);
    }

    /// <summary>
    /// Soft deletes the payment, the EntityBeforeSaveTrigger turns the remove into IsDeleted.
    /// </summary>
    public async Task<Result<BillingDto.Bill>> DeletePaymentAsync(BillingRequest.DeletePayment request, CancellationToken ctx = default)
    {
        var payment = await dbContext.Payments
            .Include(x => x.Booking)
                .ThenInclude(x => x.Rooms)
            .SingleOrDefaultAsync(x => x.Id == request.PaymentId
                && !x.IsDeleted
                && x.Booking.Id == request.BookingId
                && !x.Booking.IsDeleted, ctx);

        if (payment is null)
        {
            return Result.NotFound($"Payment with ID '{request.PaymentId}' was not found on this bill.");
        }

        if (!payment.IsOnSite)
        {
            return Result.Conflict("An online payment went through Stripe, it can't be deleted here.");
        }

        if (payment.Booking.IsCancelled)
        {
            return CancelledConflict(payment.Booking);
        }

        if (payment.Booking.IsSettled)
        {
            return SettledConflict(payment.Booking);
        }

        dbContext.Payments.Remove(payment);
        await dbContext.SaveChangesAsync(ctx);

        return await GetBillAsync(request.BookingId, ctx);
    }

    public async Task<Result<BillingDto.PaymentLinkResult>> CreatePaymentLinkAsync(
        BillingRequest.CreatePaymentLink request,
        CancellationToken ctx = default)
    {
        var booking = await BookingsWithBill()
            .SingleOrDefaultAsync(x => x.Id == request.BookingId && !x.IsDeleted, ctx);

        if (booking is null)
        {
            return Result.NotFound($"Booking with ID '{request.BookingId}' was not found.");
        }

        if (booking.IsCancelled)
        {
            return Result.Conflict($"Booking {booking.BookingNumber} is cancelled, its bill can't be changed.");
        }

        if (booking.IsSettled)
        {
            return Result.Conflict($"Booking {booking.BookingNumber} is settled, its bill can't be changed.");
        }

        var outstanding = ToBill(booking).OutstandingBalance;
        if (outstanding <= 0)
        {
            return Result.Invalid(new ValidationError(nameof(request.Amount), "Nothing is outstanding on this bill."));
        }

        if (request.Amount > outstanding)
        {
            return Result.Invalid(new ValidationError(nameof(request.Amount),
                $"The guest only owes {outstanding.ToString("0.00", CultureInfo.InvariantCulture)} EUR."));
        }

        if (stripePaymentGateway is null || configuration is null)
        {
            throw new InvalidOperationException("Stripe is not configured for payment links.");
        }

        var payment = booking.AddPayment(request.Amount);
        await dbContext.SaveChangesAsync(ctx);

        var cancelUrl = configuration["Stripe:CancelUrl"]
            ?? throw new InvalidOperationException("Stripe:CancelUrl is not configured.");
        if (!cancelUrl.Contains("{CHECKOUT_SESSION_ID}"))
        {
            var separator = cancelUrl.Contains('?') ? "&" : "?";
            cancelUrl = $"{cancelUrl}{separator}session_id={{CHECKOUT_SESSION_ID}}";
        }

        StripeCheckoutSession stripeSession;
        try
        {
            stripeSession = await stripePaymentGateway.CreateCheckoutSessionAsync(
                new StripeCheckoutSessionRequest(
                    booking.Id.ToString(),
                    payment.Id.ToString(),
                    booking.BookingNumber,
                    request.Amount,
                    configuration["Stripe:Currency"] ?? "eur",
                    configuration["Stripe:SuccessUrl"]
                        ?? throw new InvalidOperationException("Stripe:SuccessUrl is not configured."),
                    cancelUrl,
                    booking.Guest.Email,
                    booking.Language),
                ctx);

            payment.SetStripeCheckoutSession(stripeSession.SessionId, stripeSession.CheckoutUrl);
            await dbContext.SaveChangesAsync(ctx);
        }
        catch
        {
            dbContext.Payments.Remove(payment);
            await dbContext.SaveChangesAsync(CancellationToken.None);
            throw;
        }

        var bill = ToBill(booking);
        bill.IsVatEnabled = await dbContext.GeneralSettings
            .AsNoTracking()
            .Where(x => x.Id == GeneralSettings.SingletonId)
            .Select(x => x.IsVatEnabled)
            .SingleOrDefaultAsync(ctx);

        return Result.Success(new BillingDto.PaymentLinkResult
        {
            PaymentId = payment.Id,
            PaymentLinkUrl = stripeSession.CheckoutUrl,
            Bill = bill
        });
    }

    /// <summary>
    /// The e-mail goes out first, the link only starts to run out once the guest really got it.
    /// </summary>
    public async Task<Result<BillingDto.Bill>> SendPaymentLinkAsync(
        BillingRequest.SendPaymentLink request,
        CancellationToken ctx = default)
    {
        var booking = await BookingsWithBill()
            .SingleOrDefaultAsync(x => x.Id == request.BookingId && !x.IsDeleted, ctx);

        if (booking is null)
        {
            return Result.NotFound($"Booking with ID '{request.BookingId}' was not found.");
        }

        var payment = booking.Payments.SingleOrDefault(x => x.Id == request.PaymentId && !x.IsDeleted);
        if (payment is null)
        {
            return Result.NotFound($"Payment with ID '{request.PaymentId}' was not found on this bill.");
        }

        if (booking.IsCancelled)
        {
            return Result.Conflict($"Booking {booking.BookingNumber} is cancelled, no payment link can be sent.");
        }

        if (booking.IsSettled)
        {
            return Result.Conflict($"Booking {booking.BookingNumber} is settled, no payment link can be sent.");
        }

        if (!payment.HasOpenLink)
        {
            return Result.Conflict("This payment has no open link to send, it is paid or was taken on site.");
        }

        if (paymentLinkMailer is null)
        {
            throw new InvalidOperationException("E-mail is not configured for payment links.");
        }

        if (!await paymentLinkMailer.SendAsync(booking, payment, ctx))
        {
            return Result.Error("The e-mail could not be sent, the rooms are not held. Please try again later.");
        }

        payment.MarkLinkSent(DateTime.UtcNow);
        await dbContext.SaveChangesAsync(ctx);

        return await GetBillAsync(booking.Id, ctx);
    }

    /// <summary>
    /// Everything ToBill reads. Tracked, so a caller that changes the booking can save it;
    /// a read-only caller adds AsNoTracking.
    /// </summary>
    private IQueryable<Booking> BookingsWithBill()
        => dbContext.Bookings
            .AsSplitQuery()
            .Include(x => x.Guest)
            .Include(x => x.Rooms)
                .ThenInclude(x => x.Room)
                    .ThenInclude(x => x.RoomType)
            .Include(x => x.Payments)
            .Include(x => x.BillLines);

    /// <summary>
    /// The line only counts when it belongs to the booking from the route, a line of another booking is not found.
    /// ! the rooms are needed, IsCancelled is derived from them
    /// </summary>
    private Task<BillLine?> FindLineAsync(int bookingId, int lineId, CancellationToken ctx)
        => dbContext.BillLines
            .Include(x => x.Booking)
                .ThenInclude(x => x.Rooms)
            .SingleOrDefaultAsync(x => x.Id == lineId
                && !x.IsDeleted
                && x.Booking.Id == bookingId
                && !x.Booking.IsDeleted, ctx);

    private static Result<BillingDto.Bill> CancelledConflict(Booking booking)
        => Result.Conflict($"Booking {booking.BookingNumber} is cancelled, its bill can't be changed.");

    private static Result<BillingDto.Bill> SettledConflict(Booking booking)
        => Result.Conflict($"Booking {booking.BookingNumber} is settled, its bill can't be changed.");

    private static BillingDto.Bill ToBill(Booking booking)
    {
        var nights = booking.CheckOut.DayNumber - booking.CheckIn.DayNumber;

        var accommodation = ToAccommodationLines(booking, nights);

        // the extra services of the catalogue and the free lines are both bill lines, the catalogue id tells them apart
        var lines = booking.BillLines
            .Where(x => !x.IsDeleted)
            .OrderBy(x => x.Id)
            .Select(x => (x.ExtraServiceId, Line: new BillingDto.OtherServiceLine
            {
                Id = x.Id,
                Description = x.Description,
                Quantity = x.Quantity,
                UnitPrice = x.UnitPrice,
                VatPercentage = x.VatPercentage,
                Total = x.Total,
            }))
            .ToList();
        var extraServices = lines.Where(x => x.ExtraServiceId is not null).Select(x => x.Line).ToList();
        var otherServices = lines.Where(x => x.ExtraServiceId is null).Select(x => x.Line).ToList();

        var payments = booking.Payments.Where(x => !x.IsDeleted).ToList();
        var accommodationTotal = accommodation.Where(x => !x.IsCancelled).Sum(x => x.Total);
        var cancellationFeesTotal = accommodation.Sum(x => x.CancellationFee);
        var otherServicesTotal = otherServices.Sum(x => x.Total);
        var extraServicesTotal = extraServices.Sum(x => x.Total);
        var promotionDiscount = booking.ActivePromotionDiscount;
        var total = Math.Max(0m, accommodationTotal + cancellationFeesTotal + extraServicesTotal + otherServicesTotal - promotionDiscount);

        // VAT per pct on the sum of its lines, so rounding happens once per group and not once per line
        // a cancelled room only carries VAT on its fee, one without a fee adds nothing
        var vatGroups = accommodation.Where(x => x.ChargedAmount > 0).Select(x => (x.VatPercentage, Total: x.ChargedAmount))
            .Concat(lines.Select(x => (x.Line.VatPercentage, x.Line.Total)))
            .GroupBy(x => x.VatPercentage)
            .OrderBy(x => x.Key)
            .Select(group =>
            {
                var gross = group.Sum(x => x.Total);
                if (promotionDiscount > 0 && accommodation.Any(x => x.VatPercentage == group.Key))
                {
                    gross = Math.Max(0m, gross - promotionDiscount);
                }
                var vat = PriceCalculator.VatIncluded(gross, group.Key);
                return new BillingDto.VatGroup
                {
                    VatPercentage = group.Key,
                    GrossAmount = gross,
                    NetAmount = gross - vat,
                    VatAmount = vat,
                };
            })
            .ToList();

        var vatAmount = vatGroups.Sum(x => x.VatAmount);
        var paidAmount = booking.PaidAmount;
        var refundedAmount = booking.RefundedAmount;

        return new BillingDto.Bill
        {
            BookingId = booking.Id,
            BookingNumber = booking.BookingNumber,
            Status = BookingStatusRule.For(booking),
            // the copy taken when the bill was settled, it outlives the erasure of the guest
            GuestName = booking.BilledName ?? booking.Guest.Name,
            CheckIn = booking.CheckIn,
            CheckOut = booking.CheckOut,
            Nights = nights,
            Adults = booking.Adults,
            Accommodation = accommodation,
            ExtraServices = extraServices,
            OtherServices = otherServices,
            AccommodationTotal = accommodationTotal,
            CancellationFeesTotal = cancellationFeesTotal,
            ExtraServicesTotal = extraServicesTotal,
            OtherServicesTotal = otherServicesTotal,
            PromotionCode = booking.AppliedPromotionCode,
            PromotionDiscount = promotionDiscount,
            VatGroups = vatGroups,
            NetAmount = total - vatAmount,
            VatAmount = vatAmount,
            Total = total,
            Payments = payments
                .OrderBy(x => x.Id)
                .Select(x => new BillingDto.Payment
                {
                    Id = x.Id,
                    Amount = x.Amount,
                    CreatedAt = x.CreatedAt,
                    PaidAt = x.PaidAt,
                    InvoiceNumber = x.InvoiceNumber,
                    CardBrand = x.CardBrand,
                    CardLast4 = x.CardLast4,
                    StripeReceiptUrl = x.StripeReceiptUrl,
                    Method = x.Method.ToString(),
                    Reference = x.Reference,
                    CheckoutUrl = x.StripeCheckoutUrl,
                    LinkExpiresAt = x.LinkExpiresAt,
                })
                .ToList(),
            PaidAmount = paidAmount,
            RefundedAmount = refundedAmount,
            // a fully cancelled booking owes nothing, the refund decision is shown instead
            OutstandingBalance = booking.IsCancelled ? 0m : total - (paidAmount - refundedAmount),
            SettledAt = booking.SettledAt,
            LinkHoldsRooms = booking.LinkHoldsRooms(DateTime.UtcNow),
        };
    }

    /// <summary>
    /// The rooms with what each one costs. The fee of a cancelled room is what the hotel keeps of it:
    /// its price minus the refund, but never more than what was paid on top of the rooms still booked.
    /// So an unpaid room or a deposit that goes to the remaining rooms gives no fee, like checkout doesn't charge cancelled rooms.
    /// The free lines stay out of this, adding a minibar line must not lower the fee.
    /// On-site payments go to the free lines first, cash for the minibar must not turn into a fee,
    /// only what they pay on top of the free lines counts for the rooms.
    /// </summary>
    private static List<BillingDto.AccommodationLine> ToAccommodationLines(Booking booking, int nights)
    {
        var rooms = booking.Rooms.Where(x => !x.IsDeleted).OrderBy(x => x.Room.RoomNumber).ToList();
        var activeTotal = rooms.Where(x => !x.IsCancelled).Sum(x => x.DiscountedTotal);
        var otherServicesTotal = booking.BillLines.Where(x => !x.IsDeleted).Sum(x => x.Total);
        var paidForRooms = booking.PaidAmount - Math.Min(booking.OnSitePaidAmount, otherServicesTotal);
        var paidAboveActiveRooms = Math.Max(paidForRooms - booking.RefundedAmount - activeTotal, 0m);

        var lines = new List<BillingDto.AccommodationLine>();
        foreach (var room in rooms)
        {
            var total = PriceCalculator.Total(room.PricePerNight, nights);
            // a refund paid back with another amount counts with what was really paid
            var refund = room.EffectiveRefund;
            var fee = room.IsCancelled ? Math.Min(room.DiscountedTotal - refund, paidAboveActiveRooms) : 0m;
            paidAboveActiveRooms -= fee;

            lines.Add(new BillingDto.AccommodationLine
            {
                RoomNumber = room.Room.RoomNumber,
                RoomName = room.Room.RoomType.Name,
                RateName = room.RateName,
                Nights = nights,
                PricePerNight = room.PricePerNight,
                VatPercentage = room.VatPercentage,
                Total = total,
                CancellationFee = fee,
                Cancellation = room.CancelledAt is { } cancelledAt
                    ? new BillingDto.Cancellation
                    {
                        CancelledAt = cancelledAt,
                        Reason = room.CancellationReason!,
                        RefundAmount = refund,
                        NeedsRefundDecision = room.NeedsRefundDecision,
                    }
                    : null,
            });
        }

        return lines;
    }
}

using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Bookings;
using Rise.Domain.ExtraServices;
using Rise.Domain.Guests;
using Rise.Domain.Promotions;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Services.Common;
using Rise.Services.Email;
using Rise.Services.Identity;
using Rise.Services.Payments;
using Rise.Services.Pricing;
using Rise.Services.Guests;
using Rise.Shared.Bookings;
using Rise.Shared.Common;
using Rise.Shared.Guests;
using Rise.Shared.Identity;
using Rise.Shared.PromotionCodes;
using Rise.Shared.Reviews;
using ExtraServicePricing = Rise.Shared.ExtraServices.ExtraServicePricing;
using SharedCadence = Rise.Shared.ExtraServices.ChargeCadence;

namespace Rise.Services.Bookings;

/// <summary>
/// Handles public guest booking, checkout, confirmation, and self-service operations.
/// </summary>
public sealed class BookingService(
    ApplicationDbContext dbContext,
    IStripePaymentGateway stripePaymentGateway,
    IConfiguration configuration,
    ILanguageProvider languageProvider,
    ISessionContextProvider? sessionContextProvider = null,
    BookingCancellationMailer? cancellationMailer = null,
    BookingConfirmationMailer? confirmationMailer = null) : IBookingService
{

    public async Task<Result<BookingResponse.CheckoutSession>> CreateCheckoutSessionAsync(
        BookingRequest.CreateCheckoutSession request,
        CancellationToken cancellationToken = default)
    {
        var booking = await dbContext.Bookings
            .AsSplitQuery()
            .Include(x => x.Guest)
            .Include(x => x.Rooms)
            .ThenInclude(x => x.Rate)
            .Include(x => x.Payments)
            .Include(x => x.BillLines)
            // ! by the link token and the email like the booking page, an id can be guessed and would let anyone
            // start a payment and read the booking with its session
            .ForGuest(request)
            .SingleOrDefaultAsync(cancellationToken);

        // the same answer for a wrong token and a wrong email, nothing tells which bookings exist
        if (booking is null)
            return Result.NotFound("Booking was not found.");

        if (booking.Rooms.Count == 0)
            return Result.Invalid(new ValidationError("The booking has no rooms."));

        if (booking.IsCancelled)
            return Result.Conflict("The booking has been cancelled.");

        // cancelled rooms are not charged, the extras booked with the rooms are
        if (booking.AmountDue <= 0)
            return Result.Invalid(new ValidationError("The booking amount must be greater than zero."));

        var amount = Math.Max(0m, booking.AmountDue - booking.PaidAmount);

        if (amount <= 0)
            return Result.Conflict("The booking has already been paid.");

        var payment = booking.Payments
            .SingleOrDefault(x => !x.IsPaid && string.IsNullOrWhiteSpace(x.StripeCheckoutSession));

        if (payment is null)
            payment = booking.AddPayment(amount);
        else
            // ! a room can be cancelled since this payment was made, Stripe charges the new amount so the payment must match
            payment.ChangeAmount(amount);

        if (payment.Id == 0)
            await dbContext.SaveChangesAsync(cancellationToken);

        var cancelUrl = configuration["Stripe:CancelUrl"]
            ?? throw new InvalidOperationException("Stripe:CancelUrl is not configured.");
        if (!cancelUrl.Contains("{CHECKOUT_SESSION_ID}"))
        {
            var separator = cancelUrl.Contains('?') ? "&" : "?";
            cancelUrl = $"{cancelUrl}{separator}session_id={{CHECKOUT_SESSION_ID}}";
        }

        var stripeSession = await stripePaymentGateway.CreateCheckoutSessionAsync(
            new StripeCheckoutSessionRequest(
                booking.Id.ToString(),
                payment.Id.ToString(),
                booking.BookingNumber,
                amount,
                configuration["Stripe:Currency"] ?? "eur",
                configuration["Stripe:SuccessUrl"]
                    ?? throw new InvalidOperationException("Stripe:SuccessUrl is not configured."),
                cancelUrl,
                booking.Guest.Email,
                // the checkout page is shown in the language the guest booked in
                booking.Language),
            cancellationToken);

        payment.SetStripeCheckoutSession(stripeSession.SessionId, stripeSession.CheckoutUrl);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(new BookingResponse.CheckoutSession
        {
            CheckoutUrl = stripeSession.CheckoutUrl,
            SessionId = stripeSession.SessionId
        });
    }

    /// <summary>
    /// Saves the booking when the guest clicks "Pay now": checks the rooms and rates, checks availability,
    /// creates or updates the guest and stores everything in one SaveChanges.
    /// </summary>
    public async Task<Result<BookingResponse.Create>> CreateAsync(BookingRequest.Create request, CancellationToken ctx = default)
    {
        var isAdmin = sessionContextProvider?.User?.IsInRole(AppRoles.Administrator) == true;

        // a guest may pick Stripe, or pay on site when the admin allowed their email, the rest is for manual bookings
        var isPayOnSite = string.Equals(request.PaymentOption, BookingPaymentOptions.PayOnSite, StringComparison.Ordinal);
        var isManualBookingRequest = !string.IsNullOrWhiteSpace(request.Source)
            || !(isPayOnSite || string.Equals(request.PaymentOption, BookingPaymentOptions.Stripe, StringComparison.Ordinal));
        if (isManualBookingRequest && !isAdmin)
        {
            return Result.Forbidden("Only administrators can create manual bookings.");
        }

        if (isPayOnSite && !isAdmin && !await GuestService.IsOnSitePaymentEligibleAsync(dbContext, request.Guest.Email, ctx))
        {
            return Result.Forbidden("Paying on site is not available for this e-mail address.");
        }

        var hasPriceOverride = request.Rooms.Any(x => x.CustomNetPricePerNight.HasValue);
        if (hasPriceOverride && !isAdmin)
        {
            return Result.Forbidden("Only administrators can override the calculated price.");
        }

        if (request.Rooms.Any(x => x.CustomNetPricePerNight is <= 0m))
        {
            return Result.Invalid(new ValidationError("The custom net price must be greater than zero."));
        }

        if (!Enum.TryParse<BookingPaymentOption>(request.PaymentOption, ignoreCase: false, out var paymentOption)
            || !Enum.IsDefined(paymentOption))
        {
            return Result.Invalid(new ValidationError("Please choose a valid payment option."));
        }

        var settings = await dbContext.GeneralSettings
            .AsNoTracking()
            .SingleAsync(item => item.Id == GeneralSettings.SingletonId, ctx);

        if (StayLimit.Check(settings, request.CheckIn, request.CheckOut, sessionContextProvider?.User) is { } tooLong)
        {
            return tooLong;
        }

        var roomIds = request.Rooms.Select(x => x.RoomId).ToList();

        var rooms = await dbContext.Rooms
            .Include(x => x.RoomType)
                .ThenInclude(x => x.Rates)
                    .ThenInclude(x => x.IncludedServices)
            // ! the booked room copies the refund rules of the policy
            .Include(x => x.RoomType)
                .ThenInclude(x => x.Rates)
                    .ThenInclude(x => x.RefundPolicy)
            .Where(x => !x.IsDeleted && roomIds.Contains(x.Id))
            .ToListAsync(ctx);

        if (rooms.Count != roomIds.Count)
        {
            return Result.NotFound("One or more selected rooms were not found.");
        }

        // ! the admin can close a type while the guest is still on the booking page
        var closedRoom = rooms.FirstOrDefault(x => !x.RoomType.IsActive);
        if (closedRoom is not null)
        {
            return Result.Conflict($"'{closedRoom.RoomType.Name}' is no longer available for booking.");
        }

        // pair every room with the rate the guest chose, the rate must belong to the type of that room
        var selections = new List<(Room Room, Rate Rate, decimal? CustomNetPricePerNight)>();
        foreach (var selection in request.Rooms)
        {
            var room = rooms.Single(x => x.Id == selection.RoomId);
            var rate = room.RoomType.Rates.SingleOrDefault(x => x.Id == selection.RateId && !x.IsDeleted && x.IsActive);
            if (rate is null)
            {
                return Result.Invalid(new ValidationError(
                    $"The selected rate is not available for room '{room.RoomType.Name}'."));
            }

            // server side check of the min nb of nights, the search already hides these rates but it can be bypassed
            if (request.CheckOut.DayNumber - request.CheckIn.DayNumber < rate.MinNights)
            {
                return Result.Invalid(new ValidationError(
                    $"Room '{room.RoomType.Name}' needs at least {rate.MinNights} nights."));
            }

            var lastNight = request.CheckOut.AddDays(-1);
            if ((rate.StartDate is not null && rate.StartDate > request.CheckIn)
                || (rate.EndDate is not null && rate.EndDate < lastNight))
            {
                return Result.Invalid(new ValidationError(
                    $"The selected rate is not available for room '{room.RoomType.Name}' on these dates."));
            }

            selections.Add((room, rate, selection.CustomNetPricePerNight));
        }

        // server side check of the nb of guests, the search already hides rooms that are too small but it can be bypassed
        var capacity = selections.Sum(x => x.Room.RoomType.MaxGuests);
        if (request.Adults > capacity)
        {
            return Result.Invalid(new ValidationError(
                $"The selected rooms fit at most {capacity} guests."));
        }

        var nights = request.CheckOut.DayNumber - request.CheckIn.DayNumber;
        var extras = await LoadExtrasAsync(request, selections.Select(x => x.Rate).ToList(), nights, ctx);
        if (!extras.IsSuccess)
            return Result.Invalid(extras.ValidationErrors);

        // TODO: two simultaneous requests can both pass this check, add a Postgres exclusion constraint
        // or a serializable transaction (the tests run on postgres, so BookingServiceConcurrencyShould can cover it)
        var takenRoomIds = await dbContext.BookingRooms
            .Overlapping(request.CheckIn, request.CheckOut)
            .Where(br => roomIds.Contains(br.Room.Id))
            .Select(br => br.Room.Id)
            .Distinct()
            .ToListAsync(ctx);

        if (takenRoomIds.Count > 0)
        {
            var takenNames = rooms.Where(x => takenRoomIds.Contains(x.Id)).Select(x => x.RoomType.Name);
            return Result.Conflict(
                $"{string.Join(", ", takenNames)} is no longer available for these dates.");
        }

        var closedRoomIds = await dbContext.RoomClosures
            .Where(d => !d.IsDeleted && d.IsActive
                     && roomIds.Contains(d.Room.Id)
                     && d.From < request.CheckOut && d.To >= request.CheckIn)
            .Select(d => d.Room.Id)
            .Distinct()
            .ToListAsync(ctx);

        if (closedRoomIds.Count > 0)
        {
            var closedNames = rooms
                .Where(x => closedRoomIds.Contains(x.Id))
                .Select(x => x.RoomType.Name);
            return Result.Conflict(
                $"{string.Join(", ", closedNames)} is not available for these dates.");
        }

        var guest = await GetOrCreateGuestAsync(request.Guest, ctx);

        var bookingNumber = await GenerateBookingNumberAsync(ctx);
        // the site language of the guest, from the Accept-Language header the client sends
        var booking = new Booking(bookingNumber, guest, request.CheckIn, request.CheckOut, request.Adults, languageProvider.Language, request.Source, paymentOption);
        booking.SetRemarks(request.Remarks);
        // what was typed is kept on this booking, the guest found by the email stays as it is (see GetOrCreateGuestAsync)
        booking.RecordBooker(BookerName(request.Guest), request.Guest.PhoneNumber, BookerAddress(request.Guest));

        var netPricePerNightByRoomId = new Dictionary<int, decimal>(selections.Count);
        foreach (var (room, rate, customNetPricePerNight) in selections)
        {
            var netPricePerNight = customNetPricePerNight.HasValue
                ? PriceCalculator.RoundToCents(customNetPricePerNight.Value)
                : rate.PricePerNight;
            netPricePerNightByRoomId[room.Id] = netPricePerNight;
            var pricePerNight = PriceCalculator.InclusiveOfVat(
                netPricePerNight,
                settings.IsVatEnabled,
                settings.VatPercentage);
            // the VAT pct is kept on the room, so the bill still shows the right VAT after the setting changes
            booking.AddRoom(room, rate, pricePerNight, settings.IsVatEnabled ? settings.VatPercentage : 0m);
        }

        // the extras go on the bill with their price at booking time, so the checkout charges them and the admin sees them
        // each extra has its own VAT pct, the rooms above use the global one
        foreach (var (extra, quantity) in extras.Value)
        {
            var vatPercentage = settings.IsVatEnabled ? extra.VatPercentage : 0m;
            var unitPrice = PriceCalculator.InclusiveOfVat(extra.Price, settings.IsVatEnabled, extra.VatPercentage);
            // ponytail: a free extra gets no line, a bill line needs a price, add a zero price line when the kitchen needs to see free extras
            if (unitPrice == 0m)
                continue;

            var cadence = (SharedCadence)extra.Cadence;
            booking.AddBillLine(
                DescribeExtra(extra, quantity, request.Adults),
                ExtraServicePricing.Units(cadence, extra.IsPerPerson, quantity, request.Adults),
                unitPrice,
                vatPercentage,
                extra.Id);
        }

        if (!string.IsNullOrWhiteSpace(request.PromotionCode))
        {
            var promoCode = request.PromotionCode.Trim().ToUpperInvariant();
            var promo = await dbContext.PromotionCodes
                .FirstOrDefaultAsync(x => !x.IsDeleted && x.Code == promoCode, ctx);

            if (promo is null)
                return Result.NotFound($"Promotion code '{request.PromotionCode}' was not found.");

            if (!promo.IsActive)
                return Result.Invalid(new ValidationError(nameof(request.PromotionCode), $"Promotion code '{promo.Code}' is not active."));

            var today = EstateClock.Today();
            if (today < promo.ValidFrom)
                return Result.Invalid(new ValidationError(nameof(request.PromotionCode), $"Promotion code '{promo.Code}' is not yet valid."));

            if (today > promo.ValidTo)
                return Result.Invalid(new ValidationError(nameof(request.PromotionCode), $"Promotion code '{promo.Code}' has expired."));

            if (!string.IsNullOrWhiteSpace(promo.EmailRestriction))
            {
                if (string.IsNullOrWhiteSpace(guest.Email) ||
                    !promo.EmailRestriction.Equals(guest.Email.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return Result.Invalid(new ValidationError(nameof(request.PromotionCode), $"Promotion code '{promo.Code}' is not valid for this email address."));
                }
            }

            var eligibleBookingRooms = booking.Rooms.Where(br =>
                promo.AppliesTo == PromotionAppliesTo.AllRates
                || (promo.AppliesTo == PromotionAppliesTo.NonRefundable && br.CancellationPolicy == CancellationPolicy.NonRefundable))
                .ToList();

            if (eligibleBookingRooms.Count == 0)
            {
                return Result.Invalid(new ValidationError(nameof(request.PromotionCode),
                    promo.AppliesTo == PromotionAppliesTo.NonRefundable
                        ? $"Promotion code '{promo.Code}' only applies to non-refundable rates."
                        : $"Promotion code '{promo.Code}' is not applicable to the selected rooms."));
            }

            var eligibleAmountsExclVat = eligibleBookingRooms
                .Select(br => netPricePerNightByRoomId[br.Room.Id] * nights)
                .ToList();

            var roomDiscounts = PriceCalculator.DistributePromotionDiscount(
                eligibleAmountsExclVat,
                promo.DiscountType,
                promo.Value,
                settings.IsVatEnabled,
                settings.VatPercentage);

            var pairs = eligibleBookingRooms.Zip(roomDiscounts, (room, discount) => (room, discount)).ToList();
            booking.ApplyPromotionCode(promo, pairs);
        }

        // guest and booking are saved together, one SaveChanges is atomic
        dbContext.Bookings.Add(booking);
        await dbContext.SaveChangesAsync(ctx);

        // pay on site through the public flow (also when an admin is logged in) gets the confirmation now,
        // a Stripe booking gets it from the webhook, a manual booking (Source set) none, like before
        if (isPayOnSite && string.IsNullOrWhiteSpace(request.Source) && confirmationMailer is not null)
            await confirmationMailer.SendAsync(booking);

        return Result.Created(new BookingResponse.Create
        {
            BookingId = booking.Id,
            BookingNumber = booking.BookingNumber,
            TotalAmount = booking.AmountDue,
            // * the guest who just booked gets the link token, a Stripe booking needs it to start its payment
            AccessToken = booking.AccessToken,
        });
    }

    /// <summary>
    /// The extras of the request with their quantity, each one must be active and fit the stay,
    /// eg breakfast for at most the nb of nights since it is never served on the arrival day.
    /// </summary>
    private async Task<Result<List<(ExtraService Extra, int Quantity)>>> LoadExtrasAsync(
        BookingRequest.Create request, List<Rate> rates, int nights, CancellationToken ctx)
    {
        if (request.Extras.Count == 0)
            return Result.Success(new List<(ExtraService, int)>());

        var ids = request.Extras.Select(x => x.ExtraServiceId).ToList();
        var extras = await dbContext.ExtraServices
            .AsNoTracking()
            .Where(x => !x.IsDeleted && x.IsActive && ids.Contains(x.Id))
            .ToListAsync(ctx);

        var picked = new List<(ExtraService, int)>();
        foreach (var selection in request.Extras)
        {
            var extra = extras.SingleOrDefault(x => x.Id == selection.ExtraServiceId);
            if (extra is null)
                return Result.Invalid(new ValidationError("One of the selected extras is no longer available."));

            // ! already in the rate of every picked room, the guest would pay it twice
            if (rates.All(r => r.IncludedServices.Any(s => s.Id == extra.Id)))
                return Result.Invalid(new ValidationError($"{extra.Name} is already included in the selected rate."));

            var max = ExtraServicePricing.MaxQuantity((SharedCadence)extra.Cadence, extra.IsPerPerson, nights, request.Adults);
            if (selection.Quantity > max)
                return Result.Invalid(new ValidationError($"{extra.Name} can be added at most {max} times for this stay."));

            picked.Add((extra, selection.Quantity));
        }

        return Result.Success(picked);
    }

    // eg "Breakfast · 3 nights × 2 guests", english like the other bill lines the admin types in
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

    /// <summary>
    /// Reuses the guest with the same email as it is, or creates a new guest with the details of the form.
    /// </summary>
    private async Task<Guest> GetOrCreateGuestAsync(GuestRequest.Create request, CancellationToken ctx)
    {
        // same form as the stored email, so Jan@Example.com finds the guest saved as jan@example.com
        var email = Guest.NormalizeEmail(request.Email);

        // ! the booking form is anonymous and proves nobody owns the email, so it never changes an existing guest,
        // else anyone could change the name, phone and address of someone else on all their bookings (gdpr accuracy)
        var guest = await dbContext.Guests.SingleOrDefaultAsync(x => x.Email == email, ctx);
        if (guest is not null)
        {
            return guest;
        }

        return new Guest(BookerName(request), email, request.PhoneNumber.Trim(), BookerAddress(request));
    }

    private static string BookerName(GuestRequest.Create request) => $"{request.FirstName.Trim()} {request.LastName.Trim()}";

    private static GuestAddress BookerAddress(GuestRequest.Create request)
        => new(request.AddressLine1, request.AddressLine2, request.Country);

    /// <summary>
    /// Loads the booking for the guest who opened the link from the confirmation, by the access token in the link.
    /// Only returned when the email matches the guest of the booking too, a wrong email and an unknown token
    /// both give the same NotFound, so nobody learns which tokens exist.
    /// </summary>
    public async Task<Result<BookingDto.GuestDetail>> GetGuestDetailAsync(BookingRequest.GuestDetail request, CancellationToken ctx = default)
    {
        var booking = await GuestBooking(request).AsNoTracking().SingleOrDefaultAsync(ctx);
        if (booking is null)
        {
            return Result.NotFound();
        }

        return Result.Success(await ToGuestDetailAsync(booking, EstateClock.Today(), ctx));
    }

    /// <summary>
    /// The guest cancels rooms of their booking. Allowed until the day before check-in in estate time, see <see cref="Booking.CanGuestCancel"/>.
    /// The refund is not decided here: the policy (<see cref="RefundCalculator"/>) only recommends an amount to the admin,
    /// who decides it with <see cref="IBookingAdminService.DecideRefundAsync"/>. An unpaid booking has nothing to decide, so it gets 0.
    /// </summary>
    public async Task<Result<BookingDto.GuestDetail>> GuestCancelAsync(BookingRequest.GuestCancel request, CancellationToken ctx = default)
    {
        // ! tracked, unlike the detail: EF only saves what it tracks
        var booking = await GuestBooking(request).SingleOrDefaultAsync(ctx);
        if (booking is null)
        {
            return Result.NotFound();
        }

        var today = EstateClock.Today();

        // ! only the rules of the guest, the ones shared with the admin are in SaveCancellationAsync
        var rooms = new List<BookingRoom>();
        foreach (var id in request.BookingRoomIds)
        {
            var bookingRoom = BookingCancellationHelper.FindRoom(booking, id);
            if (bookingRoom is null)
            {
                return Result.NotFound();
            }

            if (!booking.CanGuestCancel(bookingRoom, today))
            {
                return Result.Conflict("This room can no longer be cancelled online, please contact us.");
            }

            rooms.Add(bookingRoom);
        }

        // a guest may lower the nb of guests to make them fit, not raise it, extras per person were paid for the old nb
        if (request.Adults > booking.Adults)
        {
            return Result.Invalid(new ValidationError(nameof(request.Adults), $"Please enter at most {booking.Adults} guests."));
        }

        // null: the admin decides, also for a non-refundable room, with nothing left to refund there is nothing to decide
        decimal? refund = booking.PaidAmount > booking.RefundedAmount ? null : 0m;
        var cancellations = rooms.Select(x => new RoomCancellation(x, refund)).ToList();

        var saved = await BookingCancellationHelper.SaveCancellationAsync(
            dbContext, booking, cancellations, DateTime.UtcNow, GuestCancelReason, request.Adults, ctx);
        if (!saved.IsSuccess)
        {
            return saved;
        }

        // only after the save, so nobody gets an email about a cancellation that failed
        if (cancellationMailer is not null)
            await cancellationMailer.SendAsync(booking, rooms);

        return Result.Success(await ToGuestDetailAsync(booking, today, ctx));
    }

    /// <summary>
    /// Kept on each room the guest cancels, the admin sees it on the booking detail page.
    /// </summary>
    public const string GuestCancelReason = "Cancelled by the guest online.";

    /// <summary>
    /// the booking of the guest with what the booking page shows, see <see cref="GuestBookingQuery.ForGuest"/>
    /// </summary>
    private IQueryable<Booking> GuestBooking(BookingRequest.GuestDetail request)
    {
        return dbContext.Bookings
            .AsSplitQuery()
            .Include(x => x.Guest)
            .Include(x => x.Rooms)
                .ThenInclude(x => x.Room)
                    .ThenInclude(x => x.RoomType)
            .Include(x => x.Payments)
            .Include(x => x.BillLines)
            .ForGuest(request);
    }

    /// <summary>
    /// the booking page with the review of the stay, the review lives outside the booking so it is read on its own
    /// </summary>
    private async Task<BookingDto.GuestDetail> ToGuestDetailAsync(Booking booking, DateOnly today, CancellationToken ctx)
    {
        // * also the review an admin deleted: it is redacted, never shown, but the stay stays reviewed
        var review = await dbContext.Reviews
            .AsNoTracking()
            .Where(x => x.BookingId == booking.Id)
            .Select(x => new
            {
                x.IsDeleted,
                Dto = new ReviewDto.Guest
                {
                    Rating = x.Rating,
                    Text = x.Text,
                    AuthorName = x.AuthorName,
                    IsPublished = x.IsPublished,
                },
            })
            .SingleOrDefaultAsync(ctx);

        var detail = ToGuestDetailDto(booking, today, languageProvider.Language);
        detail.Review = review is { IsDeleted: false } ? review.Dto : null;
        // one review per booking, an existing one replaces the form, a deleted one leaves neither
        detail.CanReview = review is null && booking.CanBeReviewed(today);
        return detail;
    }

    /// <summary>
    /// The most a guest can get back, the guest page caps its expected refund with it, the admin page caps its recommendation the same way.
    /// </summary>
    private static decimal GuestRefundable(Booking booking) => Math.Max(booking.PaidAmount - booking.RefundedAmount, 0m);

    private static BookingDto.GuestDetail ToGuestDetailDto(Booking booking, DateOnly today, string language)
    {
        // same rooms and extras as the confirmation page
        var nights = booking.CheckOut.DayNumber - booking.CheckIn.DayNumber;
        return new BookingDto.GuestDetail
        {
            BookingNumber = booking.BookingNumber,
            Status = BookingStatusRule.For(booking),
            CheckIn = booking.CheckIn,
            CheckOut = booking.CheckOut,
            Adults = booking.Adults,
            Rooms = ShownRooms(booking).Select(x => new BookingDto.GuestRoomDto
            {
                Id = x.Id,
                RoomName = x.Room.RoomType.NameIn(language),
                Total = PriceCalculator.Total(x.PricePerNight, nights),
                IncludesVat = x.VatPercentage > 0m,
                MaxGuests = x.Room.RoomType.MaxGuests,
                RefundAmount = RefundCalculator.RefundAmount(x, booking.CheckIn, nights, today),
                RefundDeadlines = RefundCalculator.Deadlines(x, booking.CheckIn)
                    .Select(d => new BookingDto.RefundDeadlineDto { Until = d.Until, Percent = d.Percent })
                    .ToList(),
            }).ToList(),
            Extras = ToExtraDtos(booking),
            PaidAmount = booking.PaidAmount,
            Today = today,
            RefundableAmount = GuestRefundable(booking),
            CancellableRoomIds = booking.ActiveRooms.Where(x => booking.CanGuestCancel(x, today)).Select(x => x.Id).ToList(),
        };
    }

    public async Task<Result<BookingDto.Detail>> GetDetailByCheckoutSessionAsync(
        string checkoutSessionId,
        CancellationToken ctx = default)
    {
        if (string.IsNullOrWhiteSpace(checkoutSessionId))
        {
            return Result.Invalid(new ValidationError("A Stripe Checkout Session is required."));
        }

        var booking = await dbContext.Bookings
            .AsNoTracking()
            .Include(x => x.Guest)
            .Include(x => x.Rooms)
                .ThenInclude(x => x.Room)
                    .ThenInclude(x => x.RoomType)
            .Include(x => x.Payments)
            .Include(x => x.BillLines)
            .SingleOrDefaultAsync(
                x => x.Payments.Any(payment => payment.StripeCheckoutSession == checkoutSessionId),
                ctx);

        if (booking is null)
        {
            return Result.NotFound("No booking was found for this Stripe Checkout Session.");
        }

        return Result.Success(ToDetailDto(booking, languageProvider.Language));
    }

    /// <summary>
    /// The confirmation page of a pay on site booking, token and email must match like <see cref="GetGuestDetailAsync"/>,
    /// a wrong email and an unknown token give the same NotFound.
    /// </summary>
    public async Task<Result<BookingDto.Detail>> GetConfirmationAsync(BookingRequest.GuestDetail request, CancellationToken ctx = default)
    {
        var booking = await GuestBooking(request).AsNoTracking().SingleOrDefaultAsync(ctx);
        return booking is null ? Result.NotFound() : Result.Success(ToDetailDto(booking, languageProvider.Language));
    }

    private static BookingDto.Detail ToDetailDto(Booking booking, string language)
    {
        var nights = booking.CheckOut.DayNumber - booking.CheckIn.DayNumber;

        return new BookingDto.Detail
        {
            Id = booking.Id,
            BookingNumber = booking.BookingNumber,
            AccessToken = booking.AccessToken,
            CheckIn = booking.CheckIn,
            CheckOut = booking.CheckOut,
            Guest = new BookingDto.GuestDto
            {
                Email = booking.Guest.Email,
            },
            Rooms = ShownRooms(booking).Select(x =>
            {
                var total = PriceCalculator.Total(x.PricePerNight, nights);
                return new BookingDto.ConfirmationRoomDto
                {
                    RoomNumber = x.Room.RoomNumber,
                    // same name as on the search and room pages
                    RoomName = x.Room.RoomType.NameIn(language),
                    Total = total,
                    // from the VAT pct stored at booking time, so a later VAT change doesn't alter the breakdown
                    TotalExclVat = x.VatPercentage > 0m ? PriceCalculator.ExclusiveOfVat(total, x.VatPercentage) : null,
                };
            }).ToList(),
            IsPaid = booking.Payments.Any(x => x.PaidAt is not null),
            IsPayOnSite = booking.PaymentOption == BookingPaymentOption.PayOnSite,
            Extras = ToExtraDtos(booking),
            PromotionCode = booking.AppliedPromotionCode,
            PromotionDiscount = booking.PromotionDiscount,
        };
    }

    /// <summary>
    /// the guest sees the rooms still booked, or all of them when the whole booking is cancelled
    /// </summary>
    private static IEnumerable<BookingRoom> ShownRooms(Booking booking)
        => booking.IsCancelled ? booking.Rooms : booking.ActiveRooms;

    private static List<BookingDto.ExtraDto> ToExtraDtos(Booking booking)
        => booking.BillLines.Where(x => !x.IsDeleted).OrderBy(x => x.Id).Select(x => new BookingDto.ExtraDto
        {
            Description = x.Description,
            Total = x.Total,
            IncludesVat = x.VatPercentage > 0m,
        }).ToList();

    private async Task<string> GenerateBookingNumberAsync(CancellationToken ctx)
    {
        var datePrefix = DateTime.UtcNow.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

        while (true)
        {
            var suffix = RandomNumberGenerator.GetInt32(0, 1_000_000)
                .ToString("D6", CultureInfo.InvariantCulture);
            var bookingNumber = $"{datePrefix}-SVM-{suffix}";

            if (!await dbContext.Bookings.AnyAsync(x => x.BookingNumber == bookingNumber, ctx))
            {
                return bookingNumber;
            }
        }
    }
}

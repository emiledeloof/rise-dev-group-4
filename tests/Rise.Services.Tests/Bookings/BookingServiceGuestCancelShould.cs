using Rise.Services.Tests.Fakers;
using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Rise.Domain.Bookings;
using Rise.Domain.Email;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Services.Bookings;
using Rise.Services.Email;
using Rise.Services.Payments;
using Rise.Shared.Bookings;
using Rise.Shared.Common;
using Rise.Shared.Email;

namespace Rise.Services.Tests.Bookings;

/// <summary>
/// tests for a guest cancelling rooms from the booking page with <see cref="BookingService.GuestCancelAsync"/>
/// same booking as BookingServiceCancelRoomsShould, for 3 guests and 2 nights, starting in the given nb of days from today in estate time:
/// the flexible room (fits 2, total 200, 100 pct from 30 days, 50 pct from 7 days)
/// the saver room (fits 1, total 100, non-refundable)
/// </summary>
public class BookingServiceGuestCancelShould
{
    private const string Email = "jan@example.com";

    private sealed record Seed(ApplicationDbContext DbContext, BookingService Service, string Token, int FlexibleId, int SaverId, IEmailSender EmailSender);

    private static async Task<Seed> SeedAsync(string databaseName, int daysUntilCheckIn = 60, decimal paid = 300m, int adults = 3)
    {
        await using (var seedContext = CreateContext(databaseName))
        {
            seedContext.GeneralSettings.Add(new GeneralSettings(false, 0m));

            var flexible = new Room("201", new RoomType("Flexible Room"));
            var flexibleRate = flexible.RoomType.AddRate("Flexible", 100m);
            flexibleRate.MakeRefundable(new RefundPolicy("Flexible", 30, 7, 50));
            var saver = new Room("202", new RoomType("Saver Room", maxGuests: 1));
            // a new rate is non-refundable
            var saverRate = saver.RoomType.AddRate("Saver", 50m);

            var guest = new Guest("Jan Janssens", Email, "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium"));
            var checkIn = EstateClock.Today().AddDays(daysUntilCheckIn);
            var booking = new Booking("20261001-SVM-000001", guest, checkIn, checkIn.AddDays(2), adults);
            booking.AddRoom(flexible, flexibleRate);
            booking.AddRoom(saver, saverRate);
            if (paid > 0)
                booking.AddPayment(paid).MarkAsPaid(DateTime.UtcNow.AddDays(-1));

            seedContext.Rooms.AddRange(flexible, saver);
            seedContext.Guests.Add(guest);
            seedContext.Bookings.Add(booking);
            await seedContext.SaveChangesAsync();
        }

        var dbContext = CreateContext(databaseName);
        var rooms = await dbContext.BookingRooms.AsNoTracking().Include(x => x.Room).ThenInclude(x => x.RoomType).ToListAsync();
        var emailSender = Substitute.For<IEmailSender>();
        var service = new BookingService(dbContext, Substitute.For<IStripePaymentGateway>(), Substitute.For<IConfiguration>(), new FakeLanguageProvider(),
            cancellationMailer: new BookingCancellationMailer(new StoredEmailTemplateRenderer(dbContext), emailSender));

        return new Seed(
            dbContext,
            service,
            (await dbContext.Bookings.AsNoTracking().SingleAsync()).AccessToken,
            rooms.Single(x => x.Room.RoomType.Name == "Flexible Room").Id,
            rooms.Single(x => x.Room.RoomType.Name == "Saver Room").Id,
            emailSender);
    }

    private static ApplicationDbContext CreateContext(string databaseName)
        => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(databaseName).Options);

    private static BookingRequest.GuestCancel Request(Seed seed, int? adults = null, params int[] roomIds) => new()
    {
        Token = seed.Token,
        Email = Email,
        BookingRoomIds = [.. roomIds],
        Adults = adults,
    };

    // a fresh context, so the assert reads what was saved and not what the service still holds in memory
    private static async Task<Booking> SavedBookingAsync(string databaseName)
    {
        await using var dbContext = CreateContext(databaseName);
        return await dbContext.Bookings.Include(x => x.Rooms).Include(x => x.Payments).SingleAsync();
    }

    [Fact]
    public async Task CancelARoomAndLeaveTheRefundToTheAdmin()
    {
        // arrange, 40 days before check-in the flexible room gives everything back
        var seed = await SeedAsync(nameof(CancelARoomAndLeaveTheRefundToTheAdmin), daysUntilCheckIn: 40);

        // act, the saver room fits the 1 guest left
        var result = await seed.Service.GuestCancelAsync(Request(seed, adults: 1, seed.FlexibleId));

        // assert
        result.Status.ShouldBe(ResultStatus.Ok);
        result.Value.Rooms.ShouldHaveSingleItem().RoomName.ShouldBe("Saver Room");
        result.Value.CancellableRoomIds.ShouldBe([seed.SaverId]);
        result.Value.Adults.ShouldBe(1);
        var room = (await SavedBookingAsync(nameof(CancelARoomAndLeaveTheRefundToTheAdmin))).Rooms.Single(x => x.Id == seed.FlexibleId);
        room.IsCancelled.ShouldBeTrue();
        room.RefundAmount.ShouldBeNull();
        room.NeedsRefundDecision.ShouldBeTrue();
        room.CancellationReason.ShouldBe(BookingService.GuestCancelReason);
    }

    [Fact]
    public async Task ShowTheAdminARefundToDecide()
    {
        // arrange
        var seed = await SeedAsync(nameof(ShowTheAdminARefundToDecide), daysUntilCheckIn: 40);

        // act
        await seed.Service.GuestCancelAsync(Request(seed, adults: 1, seed.FlexibleId));

        // assert, nothing is promised to the guest yet
        var booking = await SavedBookingAsync(nameof(ShowTheAdminARefundToDecide));
        BookingStatusRule.RefundStatusFor(booking).ShouldBe(BookingRefundStatus.RefundToDecide);
        booking.RefundOpenAmount.ShouldBe(0m);
    }

    [Theory]
    [InlineData(40, 200)] // 30 days or more: everything
    [InlineData(10, 100)] // between 30 and 7 days: 50 pct of 200
    [InlineData(1, 0)]    // the day before check-in: still allowed, nothing recommended
    public async Task RecommendTheRefundOfThePolicyToTheAdmin(int daysUntilCheckIn, decimal recommended)
    {
        // arrange
        var name = $"{nameof(RecommendTheRefundOfThePolicyToTheAdmin)}{daysUntilCheckIn}";
        var seed = await SeedAsync(name, daysUntilCheckIn);

        // act
        await seed.Service.GuestCancelAsync(Request(seed, adults: 1, seed.FlexibleId));

        // assert
        var booking = await SavedBookingAsync(name);
        var adminService = new BookingAdminService(seed.DbContext, Substitute.For<IEmailService>());
        var room = (await adminService.GetDetailAsync(booking.Id)).Value.Rooms.Single(x => x.BookingRoomId == seed.FlexibleId);
        room.RefundAmount.ShouldBe(recommended);
        room.Cancellation.ShouldNotBeNull().RefundAmount.ShouldBeNull();
    }

    [Fact]
    public async Task LetTheAdminAlsoDecideForANonRefundableRoom()
    {
        // arrange
        var seed = await SeedAsync(nameof(LetTheAdminAlsoDecideForANonRefundableRoom));

        // act, the flexible room left fits 2 of the 3 guests
        var result = await seed.Service.GuestCancelAsync(Request(seed, adults: 2, seed.SaverId));

        // assert
        result.Status.ShouldBe(ResultStatus.Ok);
        var room = (await SavedBookingAsync(nameof(LetTheAdminAlsoDecideForANonRefundableRoom))).Rooms.Single(x => x.Id == seed.SaverId);
        room.IsCancelled.ShouldBeTrue();
        room.NeedsRefundDecision.ShouldBeTrue();
    }

    [Fact]
    public async Task HaveNothingToDecideForAnUnpaidBooking()
    {
        // arrange
        var seed = await SeedAsync(nameof(HaveNothingToDecideForAnUnpaidBooking), daysUntilCheckIn: 40, paid: 0m);

        // act, both rooms, so nobody has to fit anywhere
        var result = await seed.Service.GuestCancelAsync(Request(seed, null, seed.FlexibleId, seed.SaverId));

        // assert
        result.Status.ShouldBe(ResultStatus.Ok);
        result.Value.Status.ShouldBe(BookingStatus.Cancelled);
        var booking = await SavedBookingAsync(nameof(HaveNothingToDecideForAnUnpaidBooking));
        booking.IsCancelled.ShouldBeTrue();
        booking.Rooms.ShouldAllBe(x => x.RefundAmount == 0m);
        BookingStatusRule.RefundStatusFor(booking).ShouldBe(BookingRefundStatus.NoRefund);
    }

    [Fact]
    public async Task NotCancelOnTheCheckInDay()
    {
        // arrange
        var seed = await SeedAsync(nameof(NotCancelOnTheCheckInDay), daysUntilCheckIn: 0);

        // act
        var result = await seed.Service.GuestCancelAsync(Request(seed, adults: 1, seed.FlexibleId));

        // assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        (await SavedBookingAsync(nameof(NotCancelOnTheCheckInDay))).Rooms.ShouldAllBe(x => !x.IsCancelled);
    }

    [Fact]
    public async Task NotCancelWithAnotherEmail()
    {
        // arrange
        var seed = await SeedAsync(nameof(NotCancelWithAnotherEmail));
        var request = Request(seed, adults: 1, seed.FlexibleId);
        request.Email = "someone.else@example.com";

        // act
        var result = await seed.Service.GuestCancelAsync(request);

        // assert, the same answer as an unknown link, nobody learns the link is real
        result.Status.ShouldBe(ResultStatus.NotFound);
        (await SavedBookingAsync(nameof(NotCancelWithAnotherEmail))).Rooms.ShouldAllBe(x => !x.IsCancelled);
    }

    [Fact]
    public async Task AskForTheNewNumberOfGuestsWhenTheyNoLongerFit()
    {
        // arrange
        var seed = await SeedAsync(nameof(AskForTheNewNumberOfGuestsWhenTheyNoLongerFit));

        // act, the saver room alone fits 1 of the 3 guests
        var result = await seed.Service.GuestCancelAsync(Request(seed, null, seed.FlexibleId));

        // assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldHaveSingleItem().Identifier.ShouldBe(nameof(BookingRequest.GuestCancel.Adults));
        (await SavedBookingAsync(nameof(AskForTheNewNumberOfGuestsWhenTheyNoLongerFit))).Rooms.ShouldAllBe(x => !x.IsCancelled);
    }

    [Fact]
    public async Task NotLetTheGuestAddGuests()
    {
        // arrange
        var seed = await SeedAsync(nameof(NotLetTheGuestAddGuests), adults: 1);

        // act, 2 would fit in the flexible room left, but more than booked is never allowed
        var result = await seed.Service.GuestCancelAsync(Request(seed, adults: 2, seed.SaverId));

        // assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task ListTheRoomsTheGuestCanStillCancel()
    {
        // arrange
        var before = await SeedAsync(nameof(ListTheRoomsTheGuestCanStillCancel), daysUntilCheckIn: 1);
        var onTheDay = await SeedAsync($"{nameof(ListTheRoomsTheGuestCanStillCancel)}OnTheDay", daysUntilCheckIn: 0);

        // act
        var detailBefore = await before.Service.GetGuestDetailAsync(new BookingRequest.GuestDetail { Token = before.Token, Email = Email });
        var detailOnTheDay = await onTheDay.Service.GetGuestDetailAsync(new BookingRequest.GuestDetail { Token = onTheDay.Token, Email = Email });

        // assert
        detailBefore.Value.CancellableRoomIds.ShouldBe([before.FlexibleId, before.SaverId], ignoreOrder: true);
        detailBefore.Value.Rooms.Single(x => x.Id == before.SaverId).MaxGuests.ShouldBe(1);
        detailOnTheDay.Value.CancellableRoomIds.ShouldBeEmpty();
    }

    // ── refund info ─────────────────────────────────────────────────────────

    [Theory]
    [InlineData(40, 300, 200)]
    [InlineData(10, 300, 100)]
    [InlineData(1, 300, 0)]
    [InlineData(40, 120, 120)] // capped by what was paid
    [InlineData(40, 0, 0)]
    public async Task ShowTheExpectedRefundButLeaveTheDecisionToTheAdmin(int daysUntilCheckIn, int paid, int refund)
    {
        // arrange
        var name = $"{nameof(ShowTheExpectedRefundButLeaveTheDecisionToTheAdmin)}{daysUntilCheckIn}-{paid}";
        var seed = await SeedAsync(name, daysUntilCheckIn, paid);

        // act
        var detail = (await seed.Service.GetGuestDetailAsync(new BookingRequest.GuestDetail { Token = seed.Token, Email = Email })).Value;
        await seed.Service.GuestCancelAsync(Request(seed, adults: 1, seed.FlexibleId));

        // assert, the page shows min(policy, refundable), the cancellation leaves it to the admin (null), 0 when nothing was paid
        Math.Min(detail.Rooms.Single(x => x.Id == seed.FlexibleId).RefundAmount, detail.RefundableAmount).ShouldBe(refund);
        (await SavedBookingAsync(name)).Rooms.Single(x => x.Id == seed.FlexibleId).RefundAmount.ShouldBe(paid > 0 ? null : 0m);
    }

    [Fact]
    public async Task ShowAllRefundDeadlines()
    {
        // arrange, the full refund deadline has passed
        var seed = await SeedAsync(nameof(ShowAllRefundDeadlines), daysUntilCheckIn: 10);

        // act
        var detail = (await seed.Service.GetGuestDetailAsync(new BookingRequest.GuestDetail { Token = seed.Token, Email = Email })).Value;

        // assert
        detail.Today.ShouldBe(EstateClock.Today());
        detail.Rooms.Single(x => x.Id == seed.FlexibleId).RefundDeadlines.Select(x => (x.Until, x.Percent))
            .ShouldBe([(detail.CheckIn.AddDays(-30), 100), (detail.CheckIn.AddDays(-7), 50)]);
        detail.Rooms.Single(x => x.Id == seed.SaverId).RefundDeadlines.ShouldBeEmpty();
    }

    // ── email ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task ConfirmTheCancellationByEmail()
    {
        // arrange, no template in the database so the default text is sent
        var seed = await SeedAsync(nameof(ConfirmTheCancellationByEmail));

        // act
        await seed.Service.GuestCancelAsync(Request(seed, adults: 1, seed.FlexibleId));

        // assert, the cancelled room first, then the one that stays, no refund amount and no placeholder left
        await seed.EmailSender.Received(1).SendAsync(
            Email,
            "Jan Janssens",
            "Cancellation confirmed – 20261001-SVM-000001",
            Arg.Is<string>(x => x.Contains("Dear Jan Janssens")
                && x.IndexOf("<li>Flexible Room</li>") > 0
                && x.IndexOf("<li>Flexible Room</li>") < x.IndexOf("<li>Saver Room</li>")
                && !x.Contains('€') && !x.Contains('{')),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TellTheGuestWhenNoRoomIsLeft()
    {
        // arrange
        var seed = await SeedAsync(nameof(TellTheGuestWhenNoRoomIsLeft));

        // act
        await seed.Service.GuestCancelAsync(Request(seed, null, seed.FlexibleId, seed.SaverId));

        // assert
        await seed.EmailSender.Received(1).SendAsync(Email, Arg.Any<string>(), Arg.Any<string>(),
            Arg.Is<string>(x => x.Contains("the whole booking is cancelled")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendTheTextTheAdminEdited()
    {
        // arrange
        var seed = await SeedAsync(nameof(SendTheTextTheAdminEdited));
        seed.DbContext.EmailTemplates.Add(new EmailTemplate("BookingCancellation", "Cancellation", "Bye {GuestName}", "<p>{CancelledRooms}</p>", "test"));
        await seed.DbContext.SaveChangesAsync();

        // act
        await seed.Service.GuestCancelAsync(Request(seed, adults: 1, seed.FlexibleId));

        // assert
        await seed.EmailSender.Received(1).SendAsync(Email, "Jan Janssens", "Bye Jan Janssens",
            "<p><ul><li>Flexible Room</li></ul></p>", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task KeepTheCancellationWhenTheEmailFails()
    {
        // arrange
        var seed = await SeedAsync(nameof(KeepTheCancellationWhenTheEmailFails));
        seed.EmailSender.SendAsync(default!, default!, default!, default!)
            .ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("mail server down")));

        // act
        var result = await seed.Service.GuestCancelAsync(Request(seed, adults: 1, seed.FlexibleId));

        // assert
        seed.EmailSender.ReceivedCalls().ShouldHaveSingleItem();
        result.Status.ShouldBe(ResultStatus.Ok);
        (await SavedBookingAsync(nameof(KeepTheCancellationWhenTheEmailFails))).Rooms.Single(x => x.Id == seed.FlexibleId).IsCancelled.ShouldBeTrue();
    }

    [Fact]
    public async Task NotEmailWhenNothingWasCancelled()
    {
        // arrange, check-in day
        var seed = await SeedAsync(nameof(NotEmailWhenNothingWasCancelled), daysUntilCheckIn: 0);

        // act
        await seed.Service.GuestCancelAsync(Request(seed, adults: 1, seed.FlexibleId));

        // assert
        seed.EmailSender.ReceivedCalls().ShouldBeEmpty();
    }
}

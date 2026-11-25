using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Services.Bookings;
using Rise.Services.Payments;
using Rise.Services.Tests.Fakers;
using Rise.Shared.Bookings;
using Rise.Shared.Email;

namespace Rise.Services.Tests.Bookings;

/// <summary>
/// tests for the admin deciding the refund of rooms the guest cancelled
/// the booking is for 2 nights: room 301 (total 200) and room 302 (total 100), both cancelled without a decision
/// </summary>
public class BookingServiceDecideRefundShould
{
    private sealed record Seed(ApplicationDbContext DbContext, BookingService Service, int BookingId, int FirstId, int SecondId, IEmailService EmailService);

    private static async Task<Seed> SeedAsync(string databaseName, decimal paid = 300m, bool cancel = true)
    {
        await using (var seedContext = CreateContext(databaseName))
        {
            seedContext.GeneralSettings.Add(new GeneralSettings(false, 0m));

            var first = new Room("301", new RoomType("Deluxe Room"));
            var second = new Room("302", new RoomType("Single Room", maxGuests: 1));
            var guest = new Guest("Jan Janssens", "jan@example.com", "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium"));
            var checkIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(60);
            var booking = new Booking("20261001-SVM-000001", guest, checkIn, checkIn.AddDays(2), 1);
            var a = booking.AddRoom(first, first.RoomType.AddRate("Flexible", 100m));
            var b = booking.AddRoom(second, second.RoomType.AddRate("Flexible", 50m));
            booking.AddPayment(paid).MarkAsPaid(DateTime.UtcNow.AddDays(-1));
            if (cancel)
                booking.CancelRooms([new RoomCancellation(a, null), new RoomCancellation(b, null)], DateTime.UtcNow, BookingService.GuestCancelReason);

            seedContext.Rooms.AddRange(first, second);
            seedContext.Guests.Add(guest);
            seedContext.Bookings.Add(booking);
            await seedContext.SaveChangesAsync();
        }

        var dbContext = CreateContext(databaseName);
        var rooms = await dbContext.BookingRooms.AsNoTracking().Include(x => x.Room).ToListAsync();
        var emailService = Substitute.For<IEmailService>();
        var service = new BookingService(dbContext, Substitute.For<IStripePaymentGateway>(), Substitute.For<IConfiguration>(), new FakeLanguageProvider(), emailService);

        return new Seed(
            dbContext,
            service,
            (await dbContext.Bookings.AsNoTracking().SingleAsync()).Id,
            rooms.Single(x => x.Room.RoomNumber == "301").Id,
            rooms.Single(x => x.Room.RoomNumber == "302").Id,
            emailService);
    }

    private static ApplicationDbContext CreateContext(string databaseName)
        => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(databaseName).Options);

    private static BookingRequest.DecideRefund Request(Seed seed, decimal amount, int? bookingRoomId = null, bool notify = true) => new()
    {
        BookingId = seed.BookingId,
        BookingRoomId = bookingRoomId ?? seed.FirstId,
        RefundAmount = amount,
        NotifyGuest = notify,
    };

    private static async Task<decimal?> StoredRefundAsync(string databaseName, int bookingRoomId)
    {
        await using var dbContext = CreateContext(databaseName);
        return (await dbContext.BookingRooms.AsNoTracking().SingleAsync(x => x.Id == bookingRoomId)).RefundAmount;
    }

    [Theory]
    [InlineData(150)]
    [InlineData(0)]
    public async Task SaveTheAmountOfTheAdmin(decimal amount)
    {
        var databaseName = Guid.NewGuid().ToString();
        var seed = await SeedAsync(databaseName);

        var result = await seed.Service.DecideRefundAsync(Request(seed, amount));

        result.IsSuccess.ShouldBeTrue();
        result.Value.RefundOpenAmount.ShouldBe(amount);
        (await StoredRefundAsync(databaseName, seed.FirstId)).ShouldBe(amount);
        // the other room still waits
        (await StoredRefundAsync(databaseName, seed.SecondId)).ShouldBeNull();
        result.Value.RefundStatus.ShouldBe(BookingRefundStatus.RefundToDecide);
    }

    [Fact]
    public async Task ShowTheRefundAsPendingOnceEveryRoomIsDecided()
    {
        var seed = await SeedAsync(Guid.NewGuid().ToString());
        await seed.Service.DecideRefundAsync(Request(seed, 0m));

        var result = await seed.Service.DecideRefundAsync(Request(seed, 100m, seed.SecondId));

        result.Value.RefundStatus.ShouldBe(BookingRefundStatus.RefundPending);
    }

    [Fact]
    public async Task EmailTheDecisionToTheGuest()
    {
        var seed = await SeedAsync(Guid.NewGuid().ToString());

        var result = await seed.Service.DecideRefundAsync(Request(seed, 150m));

        result.Value.GuestNotified.ShouldBeTrue();
        await seed.EmailService.Received(1).SendRefundDecisionAsync(
            Arg.Is<RefundDecisionEmail>(x => x.GuestEmail == "jan@example.com" && x.TotalRefund == 150m && x.Rooms.Single().RoomNumber == "301"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task NotEmailWhenTheAdminDoesNotWantIt()
    {
        var seed = await SeedAsync(Guid.NewGuid().ToString());

        var result = await seed.Service.DecideRefundAsync(Request(seed, 150m, notify: false));

        result.Value.GuestNotified.ShouldBeFalse();
        await seed.EmailService.DidNotReceiveWithAnyArgs().SendRefundDecisionAsync(default!, default);
    }

    [Fact]
    public async Task KeepTheDecisionWhenTheEmailFails()
    {
        var databaseName = Guid.NewGuid().ToString();
        var seed = await SeedAsync(databaseName);
        seed.EmailService.SendRefundDecisionAsync(default!, default).ThrowsAsyncForAnyArgs(new InvalidOperationException("smtp down"));

        var result = await seed.Service.DecideRefundAsync(Request(seed, 150m));

        result.IsSuccess.ShouldBeTrue();
        result.Value.GuestNotified.ShouldBeFalse();
        (await StoredRefundAsync(databaseName, seed.FirstId)).ShouldBe(150m);
    }

    [Fact]
    public async Task RefuseMoreThanThePriceOfTheRoom()
    {
        var databaseName = Guid.NewGuid().ToString();
        var seed = await SeedAsync(databaseName);

        var result = await seed.Service.DecideRefundAsync(Request(seed, 200.01m));

        result.Status.ShouldBe(ResultStatus.Invalid);
        (await StoredRefundAsync(databaseName, seed.FirstId)).ShouldBeNull();
    }

    /// <summary>
    /// 250 paid for 300, the 1st decision takes 200, so only 50 is left for the 2nd room
    /// </summary>
    [Fact]
    public async Task RefuseMoreThanWhatIsLeftToRefund()
    {
        var databaseName = Guid.NewGuid().ToString();
        var seed = await SeedAsync(databaseName, paid: 250m);
        (await seed.Service.DecideRefundAsync(Request(seed, 200m))).IsSuccess.ShouldBeTrue();

        (await seed.Service.DecideRefundAsync(Request(seed, 50.01m, seed.SecondId))).Status.ShouldBe(ResultStatus.Invalid);
        (await seed.Service.DecideRefundAsync(Request(seed, 50m, seed.SecondId))).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task NotDecideTwice()
    {
        var databaseName = Guid.NewGuid().ToString();
        var seed = await SeedAsync(databaseName);
        await seed.Service.DecideRefundAsync(Request(seed, 150m));

        var result = await seed.Service.DecideRefundAsync(Request(seed, 10m));

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await StoredRefundAsync(databaseName, seed.FirstId)).ShouldBe(150m);
    }

    [Fact]
    public async Task RefuseARoomThatIsNotCancelled()
    {
        var seed = await SeedAsync(Guid.NewGuid().ToString(), cancel: false);

        (await seed.Service.DecideRefundAsync(Request(seed, 10m))).Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task NotFindAnUnknownRoomOrBooking()
    {
        var seed = await SeedAsync(Guid.NewGuid().ToString());

        (await seed.Service.DecideRefundAsync(Request(seed, 10m, 999))).Status.ShouldBe(ResultStatus.NotFound);
        (await seed.Service.DecideRefundAsync(new BookingRequest.DecideRefund { BookingId = 999, BookingRoomId = seed.FirstId })).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Theory]
    [InlineData(BookingStatusFilters.RefundToDecide, true)]
    [InlineData(BookingStatusFilters.RefundPending, false)]
    [InlineData(BookingStatusFilters.Refunded, false)]
    [InlineData(BookingStatusFilters.Cancelled, true)]
    public async Task FilterABookingWithARefundToDecide(string filter, bool listed)
    {
        var seed = await SeedAsync(Guid.NewGuid().ToString());

        var page = await seed.Service.GetIndexAsync(new BookingRequest.Index { Skip = 0, Take = 50, Status = filter });

        page.Value.Bookings.Any(x => x.Id == seed.BookingId && x.RefundStatus == BookingRefundStatus.RefundToDecide).ShouldBe(listed);
    }

    /// <summary>
    /// one refund paid back, the other one not decided: not done yet, so not in the refunded list
    /// </summary>
    [Fact]
    public async Task NotCountAsRefundedWhileARoomWaits()
    {
        var seed = await SeedAsync(Guid.NewGuid().ToString());
        await seed.Service.DecideRefundAsync(Request(seed, 150m));
        await seed.Service.RecordRefundAsync(new BookingRequest.RecordRefund
        {
            BookingId = seed.BookingId,
            BookingRoomId = seed.FirstId,
            PaidOn = DateOnly.FromDateTime(DateTime.UtcNow),
            Amount = 150m,
        });

        var page = await seed.Service.GetIndexAsync(new BookingRequest.Index { Skip = 0, Take = 50, Status = BookingStatusFilters.Refunded });

        page.Value.Bookings.ShouldBeEmpty();
    }
}

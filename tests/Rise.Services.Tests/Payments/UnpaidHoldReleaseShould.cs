using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;
using Rise.Persistence;
using Rise.Services.Payments;
using Rise.Services.Tests.Fakers;
using Rise.Services.Tests.Infrastructure;

namespace Rise.Services.Tests.Payments;

/// <summary>
/// freeing the rooms of a website booking not paid within 30 minutes (<see cref="PaymentLinkExpiryService.ReleaseUnpaidHoldsAsync"/>)
/// </summary>
[Collection(DatabaseCollection.Name)]
public class UnpaidHoldReleaseShould(PostgresFixture database) : IAsyncLifetime
{
    private readonly IStripePaymentGateway _stripe = Substitute.For<IStripePaymentGateway>();

    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>
    /// 1 website booking of 2 nights in room 101, made <paramref name="minutesAgo"/> ago, with an unpaid Stripe session
    /// </summary>
    private async Task<int> SeedAsync(int minutesAgo, Action<Booking, Payment>? tweak = null)
    {
        await using var dbContext = database.CreateDbContext();

        var room = new Room("101", new RoomType("Single Room", maxGuests: 2));
        var rate = room.RoomType.AddRate("Standard", 100m);
        var guest = new Guest("Jeanne Dupont", "jeanne@example.com", "+33 6 12 34 56 78",
            new GuestAddress("Rue de Rivoli 1", null, "France"));
        var checkIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);
        var booking = new Booking("20261001-SVM-000001", guest, checkIn, checkIn.AddDays(2), 2);
        booking.AddRoom(room, rate, 110m, vatPercentage: 10m);
        var payment = booking.AddPayment(220m, "cs_test_hold", "https://checkout.stripe.com/c/pay/cs_test_hold");

        tweak?.Invoke(booking, payment);

        dbContext.Rooms.Add(room);
        dbContext.Bookings.Add(booking);
        dbContext.AddItalianVatRates();
        await dbContext.SaveChangesAsync();

        // the trigger stamps CreatedAt on insert
        var createdAt = DateTime.UtcNow.AddMinutes(-minutesAgo);
        await dbContext.Bookings.Where(x => x.Id == booking.Id)
            .ExecuteUpdateAsync(x => x.SetProperty(b => b.CreatedAt, createdAt));

        return booking.Id;
    }

    private PaymentLinkExpiryService Expiry(ApplicationDbContext dbContext)
        => new(dbContext, new ServiceCollection().AddSingleton(_stripe).BuildServiceProvider());

    private async Task<Booking> LoadBookingAsync(int bookingId)
    {
        await using var dbContext = database.CreateDbContext();
        return await dbContext.Bookings.AsNoTracking()
            .Include(x => x.Rooms)
            .Include(x => x.Payments)
            .SingleAsync(x => x.Id == bookingId);
    }

    [Fact]
    public async Task FreeTheRoomsAndStopTheStripeSessionAfter30Minutes()
    {
        var bookingId = await SeedAsync(minutesAgo: 31);
        _stripe.ExpireCheckoutSessionAsync("cs_test_hold", Arg.Any<CancellationToken>()).Returns(true);

        await using var dbContext = database.CreateDbContext();
        var released = await Expiry(dbContext).ReleaseUnpaidHoldsAsync(DateTime.UtcNow);

        released.ShouldBe(1);
        await _stripe.Received(1).ExpireCheckoutSessionAsync("cs_test_hold", Arg.Any<CancellationToken>());
        var booking = await LoadBookingAsync(bookingId);
        booking.Rooms.ShouldHaveSingleItem().IsCancelled.ShouldBeTrue();
        booking.Payments.ShouldHaveSingleItem().IsDeleted.ShouldBeTrue();
    }

    [Fact]
    public async Task HoldTheRoomsDuringThe30Minutes()
    {
        var bookingId = await SeedAsync(minutesAgo: 10);

        await using var dbContext = database.CreateDbContext();
        var released = await Expiry(dbContext).ReleaseUnpaidHoldsAsync(DateTime.UtcNow);

        released.ShouldBe(0);
        (await LoadBookingAsync(bookingId)).Rooms.ShouldHaveSingleItem().IsCancelled.ShouldBeFalse();
    }

    [Fact]
    public async Task KeepThePaidBookings()
    {
        var bookingId = await SeedAsync(minutesAgo: 31, (_, payment) => payment.MarkAsPaid(DateTime.UtcNow));

        await using var dbContext = database.CreateDbContext();
        var released = await Expiry(dbContext).ReleaseUnpaidHoldsAsync(DateTime.UtcNow);

        released.ShouldBe(0);
        (await LoadBookingAsync(bookingId)).Rooms.ShouldHaveSingleItem().IsCancelled.ShouldBeFalse();
    }

    [Fact]
    public async Task LeaveASessionPaidInTheLastSecondsToTheWebhook()
    {
        var bookingId = await SeedAsync(minutesAgo: 31);
        _stripe.ExpireCheckoutSessionAsync("cs_test_hold", Arg.Any<CancellationToken>()).Returns(false);

        await using var dbContext = database.CreateDbContext();
        var released = await Expiry(dbContext).ReleaseUnpaidHoldsAsync(DateTime.UtcNow);

        released.ShouldBe(0);
        var booking = await LoadBookingAsync(bookingId);
        booking.Rooms.ShouldHaveSingleItem().IsCancelled.ShouldBeFalse();
        booking.Payments.ShouldHaveSingleItem().IsDeleted.ShouldBeFalse();
    }
}

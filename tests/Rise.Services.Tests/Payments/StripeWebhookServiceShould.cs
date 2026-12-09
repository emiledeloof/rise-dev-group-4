using Rise.Services.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;
using Rise.Persistence;
using Rise.Services.Payments;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Email;
using Stripe;

namespace Rise.Services.Tests.Payments;

[Collection(DatabaseCollection.Name)]
public class StripeWebhookServiceShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private const string SessionId = "cs_test_1";
    private static readonly DateTime SessionCreated = new(2026, 10, 1, 14, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ChargeCreated = new(2026, 10, 1, 14, 5, 0, DateTimeKind.Utc);

    private readonly IStripePaymentGateway paymentGateway = Substitute.For<IStripePaymentGateway>();
    private readonly IEmailService emailService = Substitute.For<IEmailService>();

    /// <summary>
    /// seeds in its own context, so the service loads the guest, rooms and rates itself like in production
    /// and a missing Include fails a test, the returned payment is detached, only use its ids and token
    /// </summary>
    private async Task<Payment> SeedAsync(Action<Payment>? tweak = null)
    {
        await using var dbContext = database.CreateDbContext();

        var guest = new Guest("Jan Janssens", "jan.janssens@example.com", "+32 470 12 34 56",
            new GuestAddress("Koningstraat 12", null, "Belgium"));
        var booking = new Booking("20261001-0001", guest, new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 12), 2);
        var doubleRoom = new Room("102", new RoomType("Double Room"));
        var singleRoom = new Room("101", new RoomType("Single Room", maxGuests: 1));
        booking.AddRoom(doubleRoom, doubleRoom.RoomType.AddRate("Flexible", 30m));
        booking.AddRoom(singleRoom, singleRoom.RoomType.AddRate("Flexible", 20m));
        var payment = booking.AddPayment(100m, SessionId);
        tweak?.Invoke(payment);

        dbContext.Rooms.AddRange(doubleRoom, singleRoom);
        dbContext.Guests.Add(guest);
        dbContext.Bookings.Add(booking);
        await dbContext.SaveChangesAsync();

        return payment;
    }

    private async Task<Payment> ReadPaymentAsync(int paymentId)
    {
        await using var dbContext = database.CreateDbContext();
        return await dbContext.Payments.AsNoTracking().SingleAsync(x => x.Id == paymentId);
    }

    private StripeWebhookService CreateService(ApplicationDbContext dbContext, string? successUrl = null)
        => new(dbContext, paymentGateway, new BookingConfirmationMailer(emailService, new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>("Stripe:SuccessUrl", successUrl)])
            .Build()));

    [Fact]
    public async Task StoreStripePaymentDetails()
    {
        // Arrange
        var payment = await SeedAsync();
        await using var dbContext = database.CreateDbContext();
        paymentGateway.GetPaymentDetailsAsync(SessionId, Arg.Any<CancellationToken>())
            .Returns(new StripePaymentDetails("pi_test_1", "https://pay.stripe.com/receipts/test_1", "visa", "4242", ChargeCreated));
        var service = CreateService(dbContext);

        // Act
        var result = await service.HandleCheckoutSessionCompletedAsync(
            new StripeCheckoutSessionCompleted(SessionId, payment.Id, SessionCreated));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var saved = await ReadPaymentAsync(payment.Id);
        saved.IsPaid.ShouldBeTrue();
        saved.PaidAt.ShouldBe(ChargeCreated);
        saved.StripePaymentIntent.ShouldBe("pi_test_1");
        saved.StripeReceiptUrl.ShouldBe("https://pay.stripe.com/receipts/test_1");
        saved.CardBrand.ShouldBe("visa");
        saved.CardLast4.ShouldBe("4242");
    }

    [Fact]
    public async Task MarkAsPaidWhenStripeDetailsCannotBeLoaded()
    {
        // Arrange
        var payment = await SeedAsync();
        await using var dbContext = database.CreateDbContext();
        paymentGateway.GetPaymentDetailsAsync(SessionId, Arg.Any<CancellationToken>())
            .ThrowsAsync(new StripeException("Stripe is unreachable."));
        var service = CreateService(dbContext);

        // Act
        var result = await service.HandleCheckoutSessionCompletedAsync(
            new StripeCheckoutSessionCompleted(SessionId, payment.Id, SessionCreated));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var saved = await ReadPaymentAsync(payment.Id);
        saved.IsPaid.ShouldBeTrue();
        saved.PaidAt.ShouldBe(SessionCreated);
        saved.StripePaymentIntent.ShouldBeNull();
    }

    /// <summary>
    /// ! without the rooms included a cancelled booking looks active and the warning for the admin is skipped
    /// </summary>
    [Theory]
    [InlineData(1, false, true)]
    [InlineData(2, true, false)]
    public async Task MarkPaymentAsPaidAfterRoomsWereCancelled(int cancelledRooms, bool expectedCancelled, bool expectedPartial)
    {
        // Arrange
        var seeded = await SeedAsync(payment => payment.Booking.CancelRooms(
            payment.Booking.Rooms.OrderBy(x => x.Room.RoomType.MaxGuests).Take(cancelledRooms).Select(x => new RoomCancellation(x, 0m)).ToList(),
            SessionCreated,
            "Guest asked to cancel by phone"));
        await using var dbContext = database.CreateDbContext();
        var service = CreateService(dbContext);

        // Act
        var result = await service.HandleCheckoutSessionCompletedAsync(
            new StripeCheckoutSessionCompleted(SessionId, seeded.Id, ChargeCreated));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var payment = dbContext.ChangeTracker.Entries<Payment>().Single().Entity;
        payment.IsPaid.ShouldBeTrue();
        payment.Booking.IsCancelled.ShouldBe(expectedCancelled);
        payment.Booking.IsPartiallyCancelled.ShouldBe(expectedPartial);
    }

    [Fact]
    public async Task NotLoadStripeDetailsWhenAlreadyPaid()
    {
        // Arrange
        var payment = await SeedAsync(x => x.MarkAsPaid(SessionCreated));
        await using var dbContext = database.CreateDbContext();
        var service = CreateService(dbContext);

        // Act
        var result = await service.HandleCheckoutSessionCompletedAsync(
            new StripeCheckoutSessionCompleted(SessionId, payment.Id, SessionCreated));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        await paymentGateway.DidNotReceiveWithAnyArgs().GetPaymentDetailsAsync(default!, default);
    }

    // ── Email confirmation ─────────────────────────────────────────────────────

    [Fact]
    public async Task SendConfirmationEmailWhenPaymentSucceeds()
    {
        // Arrange
        var payment = await SeedAsync();
        await using var dbContext = database.CreateDbContext();
        var service = CreateService(dbContext);

        // Act
        var result = await service.HandleCheckoutSessionCompletedAsync(
            new StripeCheckoutSessionCompleted(SessionId, payment.Id, SessionCreated));

        // Assert — payment succeeded and one confirmation email was sent
        result.IsSuccess.ShouldBeTrue();
        await emailService.Received(1).SendBookingConfirmationAsync(
            Arg.Is<BookingConfirmationEmail>(e => e.BookingNumber == "20261001-0001"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendConfirmationEmailWithCorrectGuestAndRoomData()
    {
        // Arrange
        var payment = await SeedAsync();
        await using var dbContext = database.CreateDbContext();
        var service = CreateService(dbContext);

        // Act
        await service.HandleCheckoutSessionCompletedAsync(
            new StripeCheckoutSessionCompleted(SessionId, payment.Id, SessionCreated));

        // Assert the DTO fields passed to the email service
        await emailService.Received(1).SendBookingConfirmationAsync(
            Arg.Is<BookingConfirmationEmail>(e =>
                e.GuestName == "Jan Janssens" &&
                e.GuestEmail == "jan.janssens@example.com" &&
                e.CheckIn == new DateOnly(2026, 10, 10) &&
                e.CheckOut == new DateOnly(2026, 10, 12) &&
                e.Nights == 2 &&
                e.Adults == 2 &&
                e.TotalAmount == 100m &&
                e.Rooms.Count == 2 &&
                e.Rooms.Any(r =>
                    r.RoomNumber == "101" &&
                    r.RoomName == "Single Room" &&
                    r.RateName == "Flexible" &&
                    r.PricePerNight == 20m &&
                    r.Total == 40m)),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// the link uses the site of the Stripe success url, without a valid one the email still goes out, only without the link
    /// </summary>
    [Theory]
    [InlineData("https://rise.example.com/booking/confirmation?session_id={CHECKOUT_SESSION_ID}", "https://rise.example.com/booking/details/")]
    [InlineData("http://localhost:8080/booking/confirmation", "http://localhost:8080/booking/details/")]
    [InlineData("/booking/confirmation", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public async Task LinkToTheGuestBookingPageInTheEmail(string? successUrl, string? expectedPage)
    {
        // Arrange
        var payment = await SeedAsync();
        await using var dbContext = database.CreateDbContext();
        var service = CreateService(dbContext, successUrl);
        var expectedUrl = expectedPage is null ? null : expectedPage + payment.Booking.AccessToken;

        // Act
        await service.HandleCheckoutSessionCompletedAsync(
            new StripeCheckoutSessionCompleted(SessionId, payment.Id, SessionCreated));

        // Assert
        await emailService.Received(1).SendBookingConfirmationAsync(
            Arg.Is<BookingConfirmationEmail>(e => e.BookingUrl == expectedUrl),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task NotSendEmailWhenPaymentWasAlreadyPaid()
    {
        // Arrange — the payment is already paid (idempotency path returns early)
        var payment = await SeedAsync(x => x.MarkAsPaid(SessionCreated));
        await using var dbContext = database.CreateDbContext();
        var service = CreateService(dbContext);

        // Act
        var result = await service.HandleCheckoutSessionCompletedAsync(
            new StripeCheckoutSessionCompleted(SessionId, payment.Id, SessionCreated));

        // Assert — early return means no email
        result.IsSuccess.ShouldBeTrue();
        await emailService.DidNotReceiveWithAnyArgs().SendBookingConfirmationAsync(default!, default);
    }

    [Fact]
    public async Task NotFailWebhookWhenEmailServiceThrows()
    {
        // Arrange — the email service throws a transient error
        var payment = await SeedAsync();
        await using var dbContext = database.CreateDbContext();
        emailService
            .SendBookingConfirmationAsync(Arg.Any<BookingConfirmationEmail>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("SMTP server unreachable."));
        var service = CreateService(dbContext);

        // Act — must not throw
        var result = await service.HandleCheckoutSessionCompletedAsync(
            new StripeCheckoutSessionCompleted(SessionId, payment.Id, SessionCreated));

        // Assert — the payment is still marked as paid, the webhook returns success
        result.IsSuccess.ShouldBeTrue();
        (await ReadPaymentAsync(payment.Id)).IsPaid.ShouldBeTrue();
    }
}

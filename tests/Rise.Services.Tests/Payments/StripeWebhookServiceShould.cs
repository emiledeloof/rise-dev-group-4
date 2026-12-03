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
using Rise.Shared.Email;
using Stripe;

namespace Rise.Services.Tests.Payments;

public class StripeWebhookServiceShould
{
    private const string SessionId = "cs_test_1";
    private static readonly DateTime SessionCreated = new(2026, 10, 1, 14, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ChargeCreated = new(2026, 10, 1, 14, 5, 0, DateTimeKind.Utc);

    private readonly IStripePaymentGateway paymentGateway = Substitute.For<IStripePaymentGateway>();
    private readonly IEmailService emailService = Substitute.For<IEmailService>();

    private static async Task<(ApplicationDbContext DbContext, Payment Payment)> CreateSeededDbContextAsync(string databaseName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: databaseName) // Do NOT use InMemoryDatabase... it's not reliable. Use a real database and come up with a strategy to clean up the database between tests.
            .Options;

        var dbContext = new ApplicationDbContext(options);

        var guest = new Guest("Jan Janssens", "jan.janssens@example.com", "+32 470 12 34 56",
            new GuestAddress("Koningstraat 12", null, "Belgium"));
        var booking = new Booking("20261001-0001", guest, new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 12), 2);
        var doubleRoom = new Room("102", new RoomType("Double Room"));
        var singleRoom = new Room("101", new RoomType("Single Room", maxGuests: 1));
        booking.AddRoom(doubleRoom, doubleRoom.RoomType.AddRate("Flexible", 30m));
        booking.AddRoom(singleRoom, singleRoom.RoomType.AddRate("Flexible", 20m));
        var payment = booking.AddPayment(100m, SessionId);

        dbContext.Rooms.AddRange(doubleRoom, singleRoom);
        dbContext.Guests.Add(guest);
        dbContext.Bookings.Add(booking);
        await dbContext.SaveChangesAsync();

        return (dbContext, payment);
    }

    private StripeWebhookService CreateService(ApplicationDbContext dbContext, string? successUrl = null)
        => new(dbContext, paymentGateway, new BookingConfirmationMailer(emailService, new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>("Stripe:SuccessUrl", successUrl)])
            .Build()));

    [Fact]
    public async Task StoreStripePaymentDetails()
    {
        // Arrange
        var (dbContext, payment) = await CreateSeededDbContextAsync(nameof(StoreStripePaymentDetails));
        await using var _ = dbContext;
        paymentGateway.GetPaymentDetailsAsync(SessionId, Arg.Any<CancellationToken>())
            .Returns(new StripePaymentDetails("pi_test_1", "https://pay.stripe.com/receipts/test_1", "visa", "4242", ChargeCreated));
        var service = CreateService(dbContext);

        // Act
        var result = await service.HandleCheckoutSessionCompletedAsync(
            new StripeCheckoutSessionCompleted(SessionId, payment.Id, SessionCreated));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        payment.IsPaid.ShouldBeTrue();
        payment.PaidAt.ShouldBe(ChargeCreated);
        payment.StripePaymentIntent.ShouldBe("pi_test_1");
        payment.StripeReceiptUrl.ShouldBe("https://pay.stripe.com/receipts/test_1");
        payment.CardBrand.ShouldBe("visa");
        payment.CardLast4.ShouldBe("4242");
    }

    [Fact]
    public async Task MarkAsPaidWhenStripeDetailsCannotBeLoaded()
    {
        // Arrange
        var (dbContext, payment) = await CreateSeededDbContextAsync(nameof(MarkAsPaidWhenStripeDetailsCannotBeLoaded));
        await using var _ = dbContext;
        paymentGateway.GetPaymentDetailsAsync(SessionId, Arg.Any<CancellationToken>())
            .ThrowsAsync(new StripeException("Stripe is unreachable."));
        var service = CreateService(dbContext);

        // Act
        var result = await service.HandleCheckoutSessionCompletedAsync(
            new StripeCheckoutSessionCompleted(SessionId, payment.Id, SessionCreated));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        payment.IsPaid.ShouldBeTrue();
        payment.PaidAt.ShouldBe(SessionCreated);
        payment.StripePaymentIntent.ShouldBeNull();
    }

    /// <summary>
    /// ! the webhook runs in a fresh DbContext like in production, the shared one of the seed would hide a missing Include of the rooms,
    /// without them a cancelled booking looks active and the warning for the admin is skipped
    /// </summary>
    [Theory]
    [InlineData(1, false, true)]
    [InlineData(2, true, false)]
    public async Task MarkPaymentAsPaidAfterRoomsWereCancelled(int cancelledRooms, bool expectedCancelled, bool expectedPartial)
    {
        // Arrange
        var databaseName = $"{nameof(MarkPaymentAsPaidAfterRoomsWereCancelled)}-{cancelledRooms}";
        var (seedContext, seededPayment) = await CreateSeededDbContextAsync(databaseName);
        var paymentId = seededPayment.Id;
        await using (seedContext)
        {
            var booking = seededPayment.Booking;
            booking.CancelRooms(
                booking.Rooms.OrderBy(x => x.Room.RoomType.MaxGuests).Take(cancelledRooms).Select(x => new RoomCancellation(x, 0m)).ToList(),
                SessionCreated,
                "Guest asked to cancel by phone");
            await seedContext.SaveChangesAsync();
        }

        await using var dbContext = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options);
        var service = CreateService(dbContext);

        // Act
        var result = await service.HandleCheckoutSessionCompletedAsync(
            new StripeCheckoutSessionCompleted(SessionId, paymentId, ChargeCreated));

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
        var (dbContext, payment) = await CreateSeededDbContextAsync(nameof(NotLoadStripeDetailsWhenAlreadyPaid));
        await using var _ = dbContext;
        payment.MarkAsPaid(SessionCreated);
        await dbContext.SaveChangesAsync();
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
        var (dbContext, payment) = await CreateSeededDbContextAsync(nameof(SendConfirmationEmailWhenPaymentSucceeds));
        await using var _ = dbContext;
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
        var (dbContext, payment) = await CreateSeededDbContextAsync(nameof(SendConfirmationEmailWithCorrectGuestAndRoomData));
        await using var _ = dbContext;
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
        var (dbContext, payment) = await CreateSeededDbContextAsync($"{nameof(LinkToTheGuestBookingPageInTheEmail)}-{successUrl ?? "null"}");
        await using var _ = dbContext;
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
        var (dbContext, payment) = await CreateSeededDbContextAsync(nameof(NotSendEmailWhenPaymentWasAlreadyPaid));
        await using var _ = dbContext;
        payment.MarkAsPaid(SessionCreated);
        await dbContext.SaveChangesAsync();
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
        var (dbContext, payment) = await CreateSeededDbContextAsync(nameof(NotFailWebhookWhenEmailServiceThrows));
        await using var _ = dbContext;
        emailService
            .SendBookingConfirmationAsync(Arg.Any<BookingConfirmationEmail>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("SMTP server unreachable."));
        var service = CreateService(dbContext);

        // Act — must not throw
        var result = await service.HandleCheckoutSessionCompletedAsync(
            new StripeCheckoutSessionCompleted(SessionId, payment.Id, SessionCreated));

        // Assert — the payment is still marked as paid, the webhook returns success
        result.IsSuccess.ShouldBeTrue();
        payment.IsPaid.ShouldBeTrue();
    }
}

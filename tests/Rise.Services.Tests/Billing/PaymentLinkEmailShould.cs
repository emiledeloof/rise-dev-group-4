using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Rooms;
using Rise.Persistence;
using Rise.Services.Billing;
using Rise.Services.Email;
using Rise.Services.Payments;
using Rise.Services.Tests.Fakers;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Billing;

namespace Rise.Services.Tests.Billing;

/// <summary>
/// e-mailing a payment link from the bill (<see cref="BillingService.SendPaymentLinkAsync"/>)
/// and ending it after 15 minutes (<see cref="PaymentLinkExpiryService"/>)
/// </summary>
[Collection(DatabaseCollection.Name)]
public class PaymentLinkEmailShould(PostgresFixture database) : IAsyncLifetime
{
    private const string CheckoutUrl = "https://checkout.stripe.com/c/pay/cs_test_link";

    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly IStripePaymentGateway _stripe = Substitute.For<IStripePaymentGateway>();

    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>
    /// 1 booking in french of 2 nights in room 101 with an unpaid Stripe link of €50, nothing paid unless the tweak pays
    /// </summary>
    private async Task<(int BookingId, int PaymentId)> SeedAsync(Action<Booking, Payment>? tweak = null)
    {
        await using var dbContext = database.CreateDbContext();

        var room = new Room("101", new RoomType("Single Room", maxGuests: 2));
        var rate = room.RoomType.AddRate("Standard", 100m);
        var guest = new Guest("Jeanne Dupont", "jeanne@example.com", "+33 6 12 34 56 78",
            new GuestAddress("Rue de Rivoli 1", null, "France"));
        var booking = new Booking("20261001-SVM-000001", guest, new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 12), 2, "fr");
        booking.AddRoom(room, rate, 110m, vatPercentage: 10m);
        var payment = booking.AddPayment(50m, "cs_test_link", CheckoutUrl);

        tweak?.Invoke(booking, payment);

        dbContext.Rooms.Add(room);
        dbContext.Bookings.Add(booking);
        dbContext.AddItalianVatRates();
        await dbContext.SaveChangesAsync();

        return (booking.Id, payment.Id);
    }

    private BillingService Billing(ApplicationDbContext dbContext)
        => new(dbContext, paymentLinkMailer: new PaymentLinkMailer(new StoredEmailTemplateRenderer(dbContext), _emailSender));

    private PaymentLinkExpiryService Expiry(ApplicationDbContext dbContext)
        => new(dbContext, new ServiceCollection().AddSingleton(_stripe).BuildServiceProvider());

    private async Task<Payment> LoadPaymentAsync(int paymentId)
    {
        await using var dbContext = database.CreateDbContext();
        return await dbContext.Payments.AsNoTracking().SingleAsync(x => x.Id == paymentId);
    }

    private async Task<Booking> LoadBookingAsync(int bookingId)
    {
        await using var dbContext = database.CreateDbContext();
        return await dbContext.Bookings.AsNoTracking().Include(x => x.Rooms).SingleAsync(x => x.Id == bookingId);
    }

    [Fact]
    public async Task SendTheLinkInTheLanguageOfTheBookingAndHoldItFor15Minutes()
    {
        var (bookingId, paymentId) = await SeedAsync();
        await using var dbContext = database.CreateDbContext();
        var before = DateTime.UtcNow;

        var result = await Billing(dbContext).SendPaymentLinkAsync(new BillingRequest.SendPaymentLink { BookingId = bookingId, PaymentId = paymentId });

        result.IsSuccess.ShouldBeTrue();
        await _emailSender.Received(1).SendAsync(
            "jeanne@example.com",
            "Jeanne Dupont",
            "Votre lien de paiement – 20261001-SVM-000001",
            Arg.Is<string>(x => x.Contains(CheckoutUrl) && x.Contains("€50.00") && x.Contains("15 minutes")),
            Arg.Any<CancellationToken>());

        var sent = result.Value.Payments.ShouldHaveSingleItem();
        sent.LinkExpiresAt.ShouldNotBeNull();
        sent.LinkExpiresAt.Value.ShouldBeInRange(before.AddMinutes(15), DateTime.UtcNow.AddMinutes(15));
        (await LoadPaymentAsync(paymentId)).LinkExpiresAt.ShouldBe(sent.LinkExpiresAt);
    }

    [Fact]
    public async Task NotHoldTheRoomsWhenTheEmailFails()
    {
        var (bookingId, paymentId) = await SeedAsync();
        _emailSender.SendAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("SMTP down")));
        await using var dbContext = database.CreateDbContext();

        var result = await Billing(dbContext).SendPaymentLinkAsync(new BillingRequest.SendPaymentLink { BookingId = bookingId, PaymentId = paymentId });

        result.Status.ShouldBe(ResultStatus.Error);
        (await LoadPaymentAsync(paymentId)).LinkExpiresAt.ShouldBeNull();
    }

    [Fact]
    public async Task RefuseToSendAPaidLink()
    {
        var (bookingId, paymentId) = await SeedAsync((_, payment) => payment.MarkAsPaid(DateTime.UtcNow));
        await using var dbContext = database.CreateDbContext();

        var result = await Billing(dbContext).SendPaymentLinkAsync(new BillingRequest.SendPaymentLink { BookingId = bookingId, PaymentId = paymentId });

        result.Status.ShouldBe(ResultStatus.Conflict);
        await _emailSender.DidNotReceiveWithAnyArgs().SendAsync(default!, default!, default!, default!, default);
    }

    [Fact]
    public async Task ReturnNotFoundForAPaymentOfAnotherBooking()
    {
        var (bookingId, paymentId) = await SeedAsync();
        await using var dbContext = database.CreateDbContext();

        var result = await Billing(dbContext).SendPaymentLinkAsync(new BillingRequest.SendPaymentLink { BookingId = bookingId, PaymentId = paymentId + 1 });

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReleaseTheRoomsOfAnUnpaidBookingWhenTheLinkRunsOut()
    {
        var (bookingId, paymentId) = await SeedAsync((_, payment) => payment.MarkLinkSent(DateTime.UtcNow.AddMinutes(-16)));
        _stripe.ExpireCheckoutSessionAsync("cs_test_link", Arg.Any<CancellationToken>()).Returns(true);
        await using var dbContext = database.CreateDbContext();

        var ended = await Expiry(dbContext).ExpireDueLinksAsync(DateTime.UtcNow);

        ended.ShouldBe(1);
        await _stripe.Received(1).ExpireCheckoutSessionAsync("cs_test_link", Arg.Any<CancellationToken>());
        (await LoadPaymentAsync(paymentId)).IsDeleted.ShouldBeTrue();
        var room = (await LoadBookingAsync(bookingId)).Rooms.ShouldHaveSingleItem();
        room.IsCancelled.ShouldBeTrue();
        room.CancellationReason.ShouldBe(Booking.PaymentLinkExpiredReason);
        room.RefundAmount.ShouldBe(0m);
    }

    [Fact]
    public async Task KeepTheRoomsOfAPaidBookingWhenTheLinkRunsOut()
    {
        var (bookingId, paymentId) = await SeedAsync((booking, payment) =>
        {
            booking.RecordPayment(100m, PaymentMethod.Cash, DateTime.UtcNow);
            payment.MarkLinkSent(DateTime.UtcNow.AddMinutes(-16));
        });
        _stripe.ExpireCheckoutSessionAsync("cs_test_link", Arg.Any<CancellationToken>()).Returns(true);
        await using var dbContext = database.CreateDbContext();

        await Expiry(dbContext).ExpireDueLinksAsync(DateTime.UtcNow);

        (await LoadPaymentAsync(paymentId)).IsDeleted.ShouldBeTrue();
        (await LoadBookingAsync(bookingId)).Rooms.ShouldHaveSingleItem().IsCancelled.ShouldBeFalse();
    }

    [Fact]
    public async Task LeaveALinkPaidAtTheLastSecondToTheWebhook()
    {
        var (bookingId, paymentId) = await SeedAsync((_, payment) => payment.MarkLinkSent(DateTime.UtcNow.AddMinutes(-16)));
        _stripe.ExpireCheckoutSessionAsync("cs_test_link", Arg.Any<CancellationToken>()).Returns(false);
        await using var dbContext = database.CreateDbContext();

        var ended = await Expiry(dbContext).ExpireDueLinksAsync(DateTime.UtcNow);

        ended.ShouldBe(0);
        (await LoadPaymentAsync(paymentId)).IsDeleted.ShouldBeFalse();
        (await LoadBookingAsync(bookingId)).Rooms.ShouldHaveSingleItem().IsCancelled.ShouldBeFalse();
    }

    [Fact]
    public async Task KeepALinkThatIsStillValid()
    {
        var (bookingId, paymentId) = await SeedAsync((_, payment) => payment.MarkLinkSent(DateTime.UtcNow.AddMinutes(-5)));
        await using var dbContext = database.CreateDbContext();

        var ended = await Expiry(dbContext).ExpireDueLinksAsync(DateTime.UtcNow);

        ended.ShouldBe(0);
        await _stripe.DidNotReceiveWithAnyArgs().ExpireCheckoutSessionAsync(default!, default);
        (await LoadPaymentAsync(paymentId)).IsDeleted.ShouldBeFalse();
        (await LoadBookingAsync(bookingId)).Rooms.ShouldHaveSingleItem().IsCancelled.ShouldBeFalse();
    }

    [Fact]
    public async Task KeepTheLinkForTheNextRunWhenStripeFails()
    {
        var (bookingId, paymentId) = await SeedAsync((_, payment) => payment.MarkLinkSent(DateTime.UtcNow.AddMinutes(-16)));
        _stripe.ExpireCheckoutSessionAsync("cs_test_link", Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Stripe down"));
        await using var dbContext = database.CreateDbContext();

        var ended = await Expiry(dbContext).ExpireDueLinksAsync(DateTime.UtcNow);

        ended.ShouldBe(0);
        (await LoadPaymentAsync(paymentId)).IsDeleted.ShouldBeFalse();
        (await LoadBookingAsync(bookingId)).Rooms.ShouldHaveSingleItem().IsCancelled.ShouldBeFalse();
    }
}

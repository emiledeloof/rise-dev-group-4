using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Rise.Domain.Bookings;
using Rise.Domain.Email;
using Rise.Domain.Guests;
using Rise.Domain.Reviews;
using Rise.Domain.Rooms;
using Rise.Persistence.Seeding.EmailTemplates;
using Rise.Services.Email;
using Rise.Services.Reviews;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Email;

namespace Rise.Services.Tests.Reviews;

/// <summary>
/// the review e-mail the day after the stay, on a real postgres for the concurrency token that keeps it to one e-mail
/// </summary>
[Collection(DatabaseCollection.Name)]
public class ReviewRequestShould(PostgresFixture database) : IAsyncLifetime
{
    private static readonly DateOnly Today = new(2026, 10, 20);
    private static readonly DateOnly Yesterday = Today.AddDays(-1);
    private const string Site = "https://rise.example.com";

    private readonly CapturingEmailSender _sender = new();

    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private sealed record SentEmail(string To, string Subject, string HtmlBody);

    /// <summary>
    /// keeps the e-mails instead of sending them, can fail the first ones like a mail server that is down
    /// </summary>
    private sealed class CapturingEmailSender : IEmailSender
    {
        public ConcurrentQueue<SentEmail> Sent { get; } = new();
        public int FailuresLeft { get; set; }

        /// <summary>
        /// runs before the e-mail is handed over, eg to stop the server mid-send
        /// </summary>
        public Func<CancellationToken, Task>? BeforeSend { get; set; }

        public async Task SendAsync(string toEmail, string toName, string subject, string htmlBody, CancellationToken ct = default)
        {
            if (BeforeSend is not null)
                await BeforeSend(ct);

            // * gives a second server the time to try the same booking
            await Task.Delay(50, ct);
            if (FailuresLeft > 0)
            {
                FailuresLeft--;
                throw new InvalidOperationException("The mail server is down.");
            }

            Sent.Enqueue(new SentEmail(toEmail, subject, htmlBody));
        }
    }

    private static int _number;

    /// <summary>
    /// a stay of 2 nights at 100 that ends on <paramref name="checkOut"/>, paid and settled on the check-out day unless told otherwise
    /// </summary>
    private async Task<Booking> ArrangeStayAsync(DateOnly checkOut, string language = "en", decimal paid = 200m, bool settled = true, bool reviewed = false, DateOnly? settledOn = null)
    {
        var nr = Interlocked.Increment(ref _number);
        var type = new RoomType("Double Room");
        var rate = type.AddRate("Standard", 100m);
        var room = new Room($"1{nr:00}", type);
        var guest = new Guest("Marie Dubois", $"guest{nr}@example.com", "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium"));
        var booking = new Booking($"20261001-SVM-{nr:000000}", guest, checkOut.AddDays(-2), checkOut, 2, language: language);
        booking.AddRoom(room, rate);
        if (paid > 0)
            booking.AddPayment(paid).MarkAsPaid(checkOut.AddDays(-10).ToDateTime(new TimeOnly(10, 0), DateTimeKind.Utc));
        if (settled)
            booking.Settle((settledOn ?? checkOut).ToDateTime(new TimeOnly(11, 0), DateTimeKind.Utc));

        await using var dbContext = database.CreateDbContext();
        dbContext.Rooms.Add(room);
        dbContext.Bookings.Add(booking);
        if (reviewed)
            dbContext.Reviews.Add(Review.ForStay(booking, checkOut, "Marie", 5, "Wonderful.", DateTime.UtcNow));
        await dbContext.SaveChangesAsync();
        return booking;
    }

    private async Task<int> RunAsync(DateOnly? today = null, string? site = Site, CancellationToken ct = default)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Stripe:SuccessUrl"] = site is null ? null : $"{site}/payment/success" })
            .Build();

        await using var dbContext = database.CreateDbContext();
        var service = new ReviewRequestService(dbContext, new StoredEmailTemplateRenderer(dbContext), _sender, configuration);
        return await service.SendDueAsync(today ?? Today, ct);
    }

    private async Task<DateTime?> SentAtAsync(Booking booking)
    {
        await using var dbContext = database.CreateDbContext();
        return await dbContext.Bookings.Where(b => b.Id == booking.Id).Select(b => b.ReviewRequestSentAt).SingleAsync();
    }

    [Fact]
    public async Task SendOneEmailWithTheLinkToTheBookingPageTheDayAfterTheStay()
    {
        var booking = await ArrangeStayAsync(checkOut: Yesterday);

        var sent = await RunAsync();

        sent.ShouldBe(1);
        var email = _sender.Sent.ShouldHaveSingleItem();
        email.To.ShouldBe(booking.Guest.Email);
        email.HtmlBody.ShouldContain($"href='{Site}/booking/details/{booking.AccessToken}'");
        email.Subject.ShouldContain(booking.BookingNumber);
        (await SentAtAsync(booking)).ShouldNotBeNull();
    }

    [Fact]
    public async Task NotSendItTwice()
    {
        await ArrangeStayAsync(checkOut: Yesterday);

        await RunAsync();
        var second = await RunAsync();
        var nextDay = await RunAsync(Today.AddDays(1));

        second.ShouldBe(0);
        nextDay.ShouldBe(0);
        _sender.Sent.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task SendItOnceWhenServersRunTheJobAtTheSameTime()
    {
        await ArrangeStayAsync(checkOut: Yesterday);

        var counts = await Task.WhenAll(RunAsync(), RunAsync(), RunAsync());

        counts.Sum().ShouldBe(1);
        _sender.Sent.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task NotSendItOnTheCheckOutDayNorForAnOlderStay()
    {
        await ArrangeStayAsync(checkOut: Today);
        await ArrangeStayAsync(checkOut: Today.AddDays(-Booking.ReviewRequestDays - 1));

        (await RunAsync()).ShouldBe(0);
        _sender.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task CatchUpADayTheJobDidNotRun()
    {
        await ArrangeStayAsync(checkOut: Today.AddDays(-3));

        (await RunAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task WaitUntilTheBillIsSettled()
    {
        var booking = await ArrangeStayAsync(checkOut: Yesterday, settled: false);

        (await RunAsync()).ShouldBe(0);

        await using (var dbContext = database.CreateDbContext())
        {
            var stored = await dbContext.Bookings
                .Include(b => b.Guest).Include(b => b.Rooms).Include(b => b.Payments).Include(b => b.BillLines)
                .SingleAsync(b => b.Id == booking.Id);
            stored.Settle(Today.ToDateTime(new TimeOnly(11, 0), DateTimeKind.Utc));
            await dbContext.SaveChangesAsync();
        }

        (await RunAsync(Today.AddDays(1))).ShouldBe(1);
    }

    [Fact]
    public async Task SendItForAnOlderStayWhoseBillWasSettledLate()
    {
        var checkOut = Today.AddDays(-Booking.ReviewRequestDays - 10);
        await ArrangeStayAsync(checkOut, settledOn: Yesterday);

        (await RunAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task NotSendItForAStaySettledMoreThanAWeekAgo()
    {
        var checkOut = Today.AddDays(-Booking.ReviewRequestDays - 10);
        await ArrangeStayAsync(checkOut, settledOn: checkOut.AddDays(2));

        (await RunAsync()).ShouldBe(0);
        _sender.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task NotSendItForAnUnpaidOrReviewedStay()
    {
        await ArrangeStayAsync(checkOut: Yesterday, paid: 50m);
        await ArrangeStayAsync(checkOut: Yesterday, reviewed: true);

        (await RunAsync()).ShouldBe(0);
        _sender.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task NotSendItToAnErasedGuest()
    {
        var booking = await ArrangeStayAsync(checkOut: Yesterday);
        await using (var dbContext = database.CreateDbContext())
        {
            var guest = await dbContext.Guests.SingleAsync(g => g.Id == booking.Guest.Id);
            guest.Anonymize(DateTime.UtcNow);
            await dbContext.SaveChangesAsync();
        }

        (await RunAsync()).ShouldBe(0);
        _sender.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task UseTheTemplateTheAdminEdited()
    {
        var booking = await ArrangeStayAsync(checkOut: Yesterday);
        await using (var dbContext = database.CreateDbContext())
        {
            dbContext.EmailTemplates.Add(new EmailTemplate(EmailTemplateKeys.ReviewRequest, "Review Request",
                "Edited subject {BookingNumber}", "<p>Edited text for {GuestName}</p>{ReviewLink}", "Edited"));
            await dbContext.SaveChangesAsync();
        }

        await RunAsync();

        var email = _sender.Sent.ShouldHaveSingleItem();
        email.Subject.ShouldBe($"Edited subject {booking.BookingNumber}");
        email.HtmlBody.ShouldContain("Edited text for Marie Dubois");
        email.HtmlBody.ShouldContain($"href='{Site}/booking/details/{booking.AccessToken}'");
    }

    [Theory]
    [InlineData("nl")]
    [InlineData("fr")]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("it")]
    [InlineData("pl")]
    public async Task WriteItInTheLanguageOfTheBooking(string language)
    {
        var booking = await ArrangeStayAsync(checkOut: Yesterday, language: language);
        var expected = DefaultEmailTemplates.All().Single(t => t.Key == EmailTemplateKeys.ReviewRequest).TranslationIn(language);

        await RunAsync();

        var email = _sender.Sent.ShouldHaveSingleItem();
        email.Subject.ShouldBe(expected.Subject.Replace("{BookingNumber}", booking.BookingNumber));
        email.HtmlBody.ShouldContain($"<html lang=\"{language}\">");
    }

    [Fact]
    public async Task TryAgainOnTheNextRunWhenSendingFailed()
    {
        var booking = await ArrangeStayAsync(checkOut: Yesterday);
        _sender.FailuresLeft = 1;

        (await RunAsync()).ShouldBe(0);
        (await SentAtAsync(booking)).ShouldBeNull();

        (await RunAsync()).ShouldBe(1);
        _sender.Sent.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task SendNothingWithoutTheLinkToTheSite()
    {
        var booking = await ArrangeStayAsync(checkOut: Yesterday);

        (await RunAsync(site: null)).ShouldBe(0);

        _sender.Sent.ShouldBeEmpty();
        (await SentAtAsync(booking)).ShouldBeNull();
    }

    [Fact]
    public async Task GoOnWithTheOtherGuestsWhenAFailedEmailCanNotBeReleased()
    {
        var first = await ArrangeStayAsync(checkOut: Yesterday);
        var second = await ArrangeStayAsync(checkOut: Yesterday);
        var changedSentAt = Today.ToDateTime(new TimeOnly(9, 0), DateTimeKind.Utc);
        var calls = 0;
        _sender.BeforeSend = async _ =>
        {
            if (Interlocked.Increment(ref calls) > 1)
                return;

            // another server changed the row meanwhile, so the release of the first booking hits the concurrency token
            await using var other = database.CreateDbContext();
            await other.Bookings.Where(b => b.Id == first.Id)
                .ExecuteUpdateAsync(x => x.SetProperty(b => b.ReviewRequestSentAt, changedSentAt));
            throw new InvalidOperationException("The mail server is down.");
        };

        var sent = await RunAsync();

        sent.ShouldBe(1);
        _sender.Sent.ShouldHaveSingleItem().To.ShouldBe(second.Guest.Email);
    }

    [Fact]
    public async Task TryAgainAfterTheServerStoppedMidSend()
    {
        var booking = await ArrangeStayAsync(checkOut: Yesterday);
        using var shutdown = new CancellationTokenSource();
        _sender.BeforeSend = ct =>
        {
            shutdown.Cancel();
            ct.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        };

        await Should.ThrowAsync<OperationCanceledException>(() => RunAsync(ct: shutdown.Token));
        (await SentAtAsync(booking)).ShouldBeNull();

        _sender.BeforeSend = null;
        (await RunAsync()).ShouldBe(1);
    }
}

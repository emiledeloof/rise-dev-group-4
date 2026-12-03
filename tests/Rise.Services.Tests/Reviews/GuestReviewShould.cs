using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Rise.Domain.Bookings;
using Rise.Domain.Guests;
using Rise.Domain.Reviews;
using Rise.Domain.Rooms;
using Rise.Services.Bookings;
using Rise.Services.Guests;
using Rise.Services.Tests.Fakers;
using Rise.Services.Tests.Infrastructure;
using Rise.Services.Reviews;
using Rise.Shared.Bookings;
using Rise.Shared.Common;
using Rise.Shared.Reviews;

namespace Rise.Services.Tests.Reviews;

/// <summary>
/// the guest reviews their stay from the booking page, on a real postgres for the unique index and the case of the email
/// </summary>
[Collection(DatabaseCollection.Name)]
public class GuestReviewShould(PostgresFixture database) : IAsyncLifetime
{
    // * the service decides with the estate clock, so the stays are placed around today
    private static readonly DateOnly Today = EstateClock.Today();

    private const string Email = "marie@example.com";

    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>
    /// a stay of 2 nights at 100 that ends on <paramref name="checkOut"/>, paid with <paramref name="paid"/>
    /// </summary>
    private async Task<(int BookingId, int GuestId, string Token)> ArrangeStayAsync(DateOnly checkOut, decimal paid = 200m)
    {
        var type = new RoomType("Double Room");
        var rate = type.AddRate("Standard", 100m);
        var room = new Room("101", type);
        var guest = new Guest("Marie Dubois", Email, "+32 470 12 34 56", new GuestAddress("Koningstraat 12", null, "Belgium"));
        var booking = new Booking("20261101-SVM-000001", guest, checkOut.AddDays(-2), checkOut, 2, language: "fr");
        booking.AddRoom(room, rate);
        if (paid > 0)
            booking.AddPayment(paid).MarkAsPaid(DateTime.UtcNow.AddDays(-10));

        await using var dbContext = database.CreateDbContext();
        dbContext.Rooms.Add(room);
        dbContext.Bookings.Add(booking);
        await dbContext.SaveChangesAsync();
        return (booking.Id, guest.Id, booking.AccessToken);
    }

    private static ReviewRequest.GuestCreate Request(string token, string email = Email) => new()
    {
        Token = token,
        Email = email,
        Rating = 5,
        Text = "Un rêve au milieu des vignes.",
        AuthorName = "Marie",
        ConsentToPublish = true,
    };

    private async Task<Result<ReviewDto.Guest>> CreateAsync(ReviewRequest.GuestCreate request)
    {
        await using var dbContext = database.CreateDbContext();
        return await new ReviewService(dbContext).CreateGuestReviewAsync(request);
    }

    [Fact]
    public async Task SaveAHiddenReviewOfAStayThatIsOverAndPaid()
    {
        var (bookingId, _, token) = await ArrangeStayAsync(checkOut: Today);

        var result = await CreateAsync(Request(token));

        result.IsSuccess.ShouldBeTrue();
        result.Value.IsPublished.ShouldBeFalse();

        await using var check = database.CreateDbContext();
        var review = await check.Reviews.SingleAsync();
        review.BookingId.ShouldBe(bookingId);
        review.Source.ShouldBe(ReviewSource.Direct);
        review.IsPublished.ShouldBeFalse();
        review.AuthorName.ShouldBe("Marie");
        review.Text.ShouldBe("Un rêve au milieu des vignes.");
        review.LanguageCode.ShouldBe("fr");
    }

    [Fact]
    public async Task AcceptTheEmailWrittenWithCapitals()
    {
        var (_, _, token) = await ArrangeStayAsync(checkOut: Today.AddDays(-3));

        var result = await CreateAsync(Request(token.ToUpperInvariant(), "Marie@Example.com"));

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task AnswerNotFoundForAWrongEmailOrToken()
    {
        var (_, _, token) = await ArrangeStayAsync(checkOut: Today);

        (await CreateAsync(Request(token, "someone@example.com"))).Status.ShouldBe(ResultStatus.NotFound);
        (await CreateAsync(Request(new string('a', 32)))).Status.ShouldBe(ResultStatus.NotFound);

        await using var check = database.CreateDbContext();
        (await check.Reviews.AnyAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task RefuseAReviewBeforeTheCheckOutDay()
    {
        var (_, _, token) = await ArrangeStayAsync(checkOut: Today.AddDays(1));

        var result = await CreateAsync(Request(token));

        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task RefuseAReviewOfAStayThatIsNotFullyPaid()
    {
        var (_, _, token) = await ArrangeStayAsync(checkOut: Today, paid: 50m);

        var result = await CreateAsync(Request(token));

        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task RefuseASecondReviewOfTheSameStay()
    {
        var (_, _, token) = await ArrangeStayAsync(checkOut: Today);
        (await CreateAsync(Request(token))).IsSuccess.ShouldBeTrue();

        var changedMind = Request(token);
        changedMind.Rating = 1;
        changedMind.Text = "Changed my mind.";
        var second = await CreateAsync(changedMind);

        second.Status.ShouldBe(ResultStatus.Conflict);
        await using var check = database.CreateDbContext();
        (await check.Reviews.SingleAsync()).Rating.ShouldBe(5);
    }

    [Fact]
    public async Task KeepOneReviewPerBookingInTheDatabase()
    {
        // the unique index is what stops 2 requests sent at the same time
        var (bookingId, _, _) = await ArrangeStayAsync(checkOut: Today);

        await using var dbContext = database.CreateDbContext();
        var booking = await dbContext.Bookings
            .Include(x => x.Rooms).Include(x => x.Payments).Include(x => x.BillLines)
            .SingleAsync(x => x.Id == bookingId);
        dbContext.Reviews.AddRange(
            Review.ForStay(booking, Today, "Marie", 5, "First.", DateTime.UtcNow),
            Review.ForStay(booking, Today, "Marie", 4, "Second.", DateTime.UtcNow));

        await Should.ThrowAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
    }

    [Fact]
    public async Task ShowTheReviewOnTheWebsiteOnlyOnceAnAdminPublishedIt()
    {
        var (_, _, token) = await ArrangeStayAsync(checkOut: Today);
        (await CreateAsync(Request(token))).IsSuccess.ShouldBeTrue();

        await using (var dbContext = database.CreateDbContext())
        {
            var list = await new ReviewService(dbContext).GetListAsync(new ReviewRequest.List { Take = 20 });
            list.Value.Reviews.ShouldBeEmpty();
        }

        int reviewId;
        await using (var dbContext = database.CreateDbContext())
        {
            var admin = await new ReviewService(dbContext).GetAdminListAsync(new ReviewRequest.AdminList());
            var review = admin.Value.Reviews.ShouldHaveSingleItem();
            review.IsPublished.ShouldBeFalse();
            review.BookingNumber.ShouldBe("20261101-SVM-000001");
            reviewId = review.Id;
        }

        await using (var dbContext = database.CreateDbContext())
        {
            (await new ReviewService(dbContext).PublishAsync(reviewId)).IsSuccess.ShouldBeTrue();
        }

        await using (var dbContext = database.CreateDbContext())
        {
            var list = await new ReviewService(dbContext).GetListAsync(new ReviewRequest.List { Take = 20 });
            list.Value.Reviews.ShouldHaveSingleItem().AuthorName.ShouldBe("Marie");
        }
    }

    [Fact]
    public async Task LetTheBookingPageOfferTheFormAndThenShowTheReview()
    {
        var (_, _, token) = await ArrangeStayAsync(checkOut: Today);
        var proof = new BookingRequest.GuestDetail { Token = token, Email = Email };

        (await GuestDetailAsync(proof)).ShouldSatisfyAllConditions(
            x => x.CanReview.ShouldBeTrue(),
            x => x.Review.ShouldBeNull());

        (await CreateAsync(Request(token))).IsSuccess.ShouldBeTrue();

        (await GuestDetailAsync(proof)).ShouldSatisfyAllConditions(
            x => x.CanReview.ShouldBeFalse(),
            x => x.Review.ShouldNotBeNull().Text.ShouldBe("Un rêve au milieu des vignes."),
            x => x.Review!.IsPublished.ShouldBeFalse());
    }

    [Fact]
    public async Task NotLetTheGuestReviewTheStayAgainOnceAnAdminDeletedTheReview()
    {
        // eg an abusive review: the admin deletes it and the guest must not send a new one
        var (_, _, token) = await ArrangeStayAsync(checkOut: Today);
        (await CreateAsync(Request(token))).IsSuccess.ShouldBeTrue();
        await DeleteAsAdminAsync();

        (await GuestDetailAsync(new BookingRequest.GuestDetail { Token = token, Email = Email })).ShouldSatisfyAllConditions(
            x => x.CanReview.ShouldBeFalse(),
            x => x.Review.ShouldBeNull());
        (await CreateAsync(Request(token))).Status.ShouldBe(ResultStatus.Conflict);

        await using var check = database.CreateDbContext();
        // ! only the booking stays, not the name and the text the guest wrote
        var saved = await check.Reviews.SingleAsync();
        saved.IsDeleted.ShouldBeTrue();
        saved.IsRedacted.ShouldBeTrue();
        saved.BookingId.ShouldNotBeNull();
    }

    [Fact]
    public async Task NotOfferTheFormBeforeTheCheckOutDay()
    {
        var (_, _, token) = await ArrangeStayAsync(checkOut: Today.AddDays(1));

        var detail = await GuestDetailAsync(new BookingRequest.GuestDetail { Token = token, Email = Email });

        detail.CanReview.ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteTheReviewsWhenTheGuestIsErased()
    {
        var (_, guestId, token) = await ArrangeStayAsync(checkOut: Today.AddDays(-2));
        (await CreateAsync(Request(token))).IsSuccess.ShouldBeTrue();

        await using (var dbContext = database.CreateDbContext())
        {
            (await new GuestService(dbContext).DeletePersonalDataAsync(guestId)).IsSuccess.ShouldBeTrue();
        }

        await using var check = database.CreateDbContext();
        // ! gone for real, not a soft deleted row that still holds the text
        (await check.Reviews.IgnoreQueryFilters().AnyAsync()).ShouldBeFalse();
        (await check.Guests.SingleAsync()).AnonymizedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task AlsoDeleteTheReviewAnAdminDeletedWhenTheGuestIsErased()
    {
        var (_, guestId, token) = await ArrangeStayAsync(checkOut: Today.AddDays(-2));
        (await CreateAsync(Request(token))).IsSuccess.ShouldBeTrue();
        await DeleteAsAdminAsync();

        await using (var dbContext = database.CreateDbContext())
        {
            (await new GuestService(dbContext).DeletePersonalDataAsync(guestId)).IsSuccess.ShouldBeTrue();
        }

        await using var check = database.CreateDbContext();
        (await check.Reviews.IgnoreQueryFilters().AnyAsync()).ShouldBeFalse();
    }

    private async Task DeleteAsAdminAsync()
    {
        await using var dbContext = database.CreateDbContext();
        var reviewId = await dbContext.Reviews.Select(x => x.Id).SingleAsync();
        (await new ReviewService(dbContext).DeleteAsync(reviewId)).IsSuccess.ShouldBeTrue();
    }

    private async Task<BookingDto.GuestDetail> GuestDetailAsync(BookingRequest.GuestDetail request)
    {
        await using var dbContext = database.CreateDbContext();
        var service = new BookingService(dbContext, null!, new ConfigurationBuilder().Build(), new FakeLanguageProvider());
        var result = await service.GetGuestDetailAsync(request);
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }
}

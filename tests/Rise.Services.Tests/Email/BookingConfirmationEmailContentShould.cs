using Microsoft.EntityFrameworkCore;
using Rise.Persistence;
using Rise.Persistence.Seeding.EmailTemplates;
using Rise.Services.Email;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Email;
using Shouldly;
using Xunit;

namespace Rise.Services.Tests.Email;

[Collection(DatabaseCollection.Name)]
public class BookingConfirmationEmailContentShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private static BookingConfirmationEmail Email(decimal discount = 0m) => new()
    {
        GuestName = "John <Doe>",
        GuestEmail = "john@example.com",
        BookingNumber = "BK-1",
        CheckIn = new DateOnly(2026, 12, 20),
        CheckOut = new DateOnly(2026, 12, 23),
        Nights = 3,
        Adults = 2,
        TotalAmount = 327m,
        Discount = discount,
        Rooms =
        [
            new() { RoomNumber = "101", RoomName = "Deluxe Suite", RateName = "Flexible", PricePerNight = 100m, Total = 300m },
        ],
        Extras =
        [
            new() { Description = "Breakfast", Quantity = 3, UnitPrice = 9m, Total = 27m },
        ],
    };

    [Fact]
    public void HtmlEncodeGuestInputInBody()
    {
        var values = BookingConfirmationEmailContent.BodyValues(Email());

        values[BookingConfirmationPlaceholders.GuestName].ShouldBe("John &lt;Doe&gt;");
    }

    [Fact]
    public void KeepPlainTextInSubject()
    {
        var values = BookingConfirmationEmailContent.SubjectValues(Email());

        values[BookingConfirmationPlaceholders.GuestName].ShouldBe("John <Doe>");
        values[BookingConfirmationPlaceholders.BookingNumber].ShouldBe("BK-1");
    }

    [Fact]
    public void ListRoomsExtrasAndTotalInTheTable()
    {
        var values = BookingConfirmationEmailContent.BodyValues(Email());

        var table = values[BookingConfirmationPlaceholders.RoomsTable];
        table.ShouldContain("101 – Deluxe Suite");
        table.ShouldContain("Breakfast × 3");
        table.ShouldContain("€327.00");
        table.ShouldNotContain("Discount");
        values[BookingConfirmationPlaceholders.TotalAmount].ShouldBe("€327.00");
        values[BookingConfirmationPlaceholders.Nights].ShouldBe("3");
    }

    [Fact]
    public void ShowTheDiscountWhenThereIsOne()
    {
        var table = BookingConfirmationEmailContent.BodyValues(Email(discount: 30m))[BookingConfirmationPlaceholders.RoomsTable];

        table.ShouldContain("Discount");
        table.ShouldContain("−€30.00");
    }

    /// <summary>
    /// every placeholder the edit page offers gets a value, so none stays visible in the sent email
    /// </summary>
    [Fact]
    public async Task FillEveryPlaceholderOfTheDefaultTemplate()
    {
        await using var db = database.CreateDbContext();

        var rendered = await new StoredEmailTemplateRenderer(db).RenderAsync(
            DefaultEmailTemplates.BookingConfirmationKey,
            "en",
            BookingConfirmationEmailContent.SubjectValues(Email()),
            BookingConfirmationEmailContent.BodyValues(Email()));

        rendered.Subject.ShouldBe("Booking Confirmation – BK-1");
        foreach (var placeholder in BookingConfirmationPlaceholders.All)
            rendered.HtmlBody.ShouldNotContain(placeholder.Tag);
        rendered.HtmlBody.ShouldContain("Dear John &lt;Doe&gt;");
    }
}

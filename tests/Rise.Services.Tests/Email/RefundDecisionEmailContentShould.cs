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
public class RefundDecisionEmailContentShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private static RefundDecisionEmail Email(decimal refund, int remainingRooms = 0, string reason = "Change of plans") => new()
    {
        GuestName = "John <Doe>",
        GuestEmail = "john@example.com",
        BookingNumber = "BK-1",
        CheckIn = new DateOnly(2026, 12, 20),
        CheckOut = new DateOnly(2026, 12, 23),
        CancelledAt = new DateTime(2026, 11, 25, 10, 0, 0, DateTimeKind.Utc),
        Reason = reason,
        RemainingRoomCount = remainingRooms,
        Rooms =
        [
            new() { RoomNumber = "101", RoomName = "Deluxe Suite", IsRefundable = refund > 0, RefundAmount = refund },
        ],
    };

    [Fact]
    public void HtmlEncodeGuestInputInBody()
    {
        var values = RefundDecisionEmailContent.BodyValues(Email(100m, reason: "<script>x</script>"));

        values[RefundDecisionPlaceholders.GuestName].ShouldBe("John &lt;Doe&gt;");
        values[RefundDecisionPlaceholders.CancellationReason].ShouldNotContain("<script>");
    }

    [Fact]
    public void KeepPlainTextInSubject()
    {
        var values = RefundDecisionEmailContent.SubjectValues(Email(100m));

        values[RefundDecisionPlaceholders.GuestName].ShouldBe("John <Doe>");
    }

    [Fact]
    public void ShowRefundAmountWhenRefunded()
    {
        var values = RefundDecisionEmailContent.BodyValues(Email(225m));

        values[RefundDecisionPlaceholders.TotalRefund].ShouldBe("€225.00");
        values[RefundDecisionPlaceholders.RefundMessage].ShouldContain("€225.00");
        values[RefundDecisionPlaceholders.RoomsTable].ShouldContain("101 – Deluxe Suite");
    }

    [Fact]
    public void SayNoRefundWhenTotalIsZero()
    {
        var values = RefundDecisionEmailContent.BodyValues(Email(0m));

        values[RefundDecisionPlaceholders.RefundMessage].ShouldContain("no refund is due");
        values[RefundDecisionPlaceholders.RoomsTable].ShouldContain("No refund");
        values[RefundDecisionPlaceholders.RoomsTable].ShouldContain("Non-refundable");
    }

    [Fact]
    public void TellWhenOnlySomeRoomsAreCancelled()
    {
        RefundDecisionEmailContent.BodyValues(Email(0m, remainingRooms: 2))[RefundDecisionPlaceholders.CancellationScope]
            .ShouldStartWith("1 of the 3 rooms");
        RefundDecisionEmailContent.BodyValues(Email(0m))[RefundDecisionPlaceholders.CancellationScope]
            .ShouldBe("Your booking has been cancelled.");
    }

    /// <summary>
    /// every placeholder the edit page offers gets a value, so none stays visible in the sent email
    /// </summary>
    [Fact]
    public async Task FillEveryPlaceholderOfTheDefaultTemplate()
    {
        await using var db = database.CreateDbContext();

        var rendered = await new StoredEmailTemplateRenderer(db).RenderAsync(
            DefaultEmailTemplates.RefundDecisionKey,
            "en",
            RefundDecisionEmailContent.SubjectValues(Email(100m)),
            RefundDecisionEmailContent.BodyValues(Email(100m)));

        rendered.Subject.ShouldBe("Your cancellation – BK-1");
        foreach (var placeholder in RefundDecisionPlaceholders.All)
            rendered.HtmlBody.ShouldNotContain(placeholder.Tag);
    }
}

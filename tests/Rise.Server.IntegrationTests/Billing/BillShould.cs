using System.Net;
using System.Net.Http.Json;
using Rise.Server.IntegrationTests.Infrastructure;
using Rise.Shared.Billing;
using Rise.Shared.Bookings;

namespace Rise.Server.IntegrationTests.Billing;

/// <summary>The bill of a stay: extra lines, payments, settling and the pdf the guest gets.</summary>
[Collection(ApiCollection.Name)]
public class BillShould(RiseApiFactory factory)
{
    [Fact]
    public async Task AddALineAndRecordAPayment()
    {
        var (admin, bookingId) = await ArrangeBookingAsync();
        var before = await BillAsync(admin, bookingId);

        var withLine = await (await AddLineAsync(admin, bookingId)).ReadValueAsync<BillingDto.Bill>();

        var line = withLine.OtherServices.ShouldHaveSingleItem();
        line.Description.ShouldBe("Minibar");
        line.Total.ShouldBe(15m);
        withLine.Total.ShouldBe(before.Total + 15m);

        var paid = await (await admin.PostAsJsonAsync($"/api/bookings/{bookingId}/bill/payments", new BillingRequest.RecordPayment
        {
            BookingId = bookingId,
            Amount = 20m,
            Method = PaymentMethods.Cash,
        })).ReadValueAsync<BillingDto.Bill>();

        paid.PaidAmount.ShouldBe(20m);
        paid.OutstandingBalance.ShouldBe(paid.Total - 20m);
    }

    /// <summary>
    /// a settled bill is closed for changes until the admin undoes the settlement
    /// </summary>
    [Fact]
    public async Task RefuseChangesWhileTheBillIsSettled()
    {
        var (admin, bookingId) = await ArrangeBookingAsync();

        var settled = await (await admin.PostAsJsonAsync($"/api/bookings/{bookingId}/bill/settle",
            new BillingRequest.Settle { BookingId = bookingId })).ReadValueAsync<BillingDto.Bill>();
        settled.SettledAt.ShouldNotBeNull();
        (await AddLineAsync(admin, bookingId)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var reopened = await (await admin.PostAsJsonAsync($"/api/bookings/{bookingId}/bill/settle/undo",
            new BillingRequest.UndoSettlement { BookingId = bookingId })).ReadValueAsync<BillingDto.Bill>();
        reopened.SettledAt.ShouldBeNull();
        (await AddLineAsync(admin, bookingId)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task RefuseAVatRateThatIsNotManaged()
    {
        var (admin, bookingId) = await ArrangeBookingAsync();

        var response = await AddLineAsync(admin, bookingId, vatPercentage: 7m);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await BillAsync(admin, bookingId)).OtherServices.ShouldBeEmpty();
    }

    [Fact]
    public async Task RefuseChangesOnACancelledBooking()
    {
        var (admin, bookingId) = await ArrangeBookingAsync();
        var detail = await (await admin.GetAsync($"/api/bookings/{bookingId}")).ReadValueAsync<BookingDto.AdminDetail>();
        (await admin.PostAsJsonAsync($"/api/bookings/{bookingId}/cancel", new BookingRequest.Cancel
        {
            BookingId = bookingId,
            Reason = "No show",
            NotifyGuest = false,
            Rooms = [.. detail.Rooms.Select(x => new BookingRequest.Cancel.RoomSelection { BookingRoomId = x.BookingRoomId })],
        })).EnsureSuccessStatusCode();

        var response = await AddLineAsync(admin, bookingId);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task SendTheBillAsAPdf()
    {
        var (admin, bookingId) = await ArrangeBookingAsync();

        var response = await admin.GetAsync($"/api/bookings/{bookingId}/bill/pdf");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        System.Text.Encoding.ASCII.GetString(bytes, 0, 4).ShouldBe("%PDF");
    }

    // a new room booked by a guest, the admin client is logged in
    private async Task<(HttpClient Admin, int BookingId)> ArrangeBookingAsync()
    {
        var admin = await factory.GetAdminClientAsync();
        var (checkIn, checkOut) = AdminApi.NextStay();
        var room = await admin.CreateRoomWithRateAsync();
        var booking = await factory.CreateApiClient().BookAsync(checkIn, checkOut, room);
        return (admin, booking.BookingId);
    }

    // 2 drinks of the minibar, 10% is one of the vat rates the migrations add
    private static Task<HttpResponseMessage> AddLineAsync(HttpClient admin, int bookingId, decimal vatPercentage = 10m)
        => admin.PostAsJsonAsync($"/api/bookings/{bookingId}/bill/lines", new BillingRequest.AddLine
        {
            BookingId = bookingId,
            Description = "Minibar",
            Quantity = 2,
            UnitPrice = 7.50m,
            VatPercentage = vatPercentage,
        });

    private static async Task<BillingDto.Bill> BillAsync(HttpClient admin, int bookingId)
        => await (await admin.GetAsync($"/api/bookings/{bookingId}/bill")).ReadValueAsync<BillingDto.Bill>();
}

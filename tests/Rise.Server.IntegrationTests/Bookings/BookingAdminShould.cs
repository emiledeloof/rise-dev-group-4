using System.Net;
using System.Net.Http.Json;
using Rise.Server.IntegrationTests.Infrastructure;
using Rise.Shared.Billing;
using Rise.Shared.Bookings;
using Rise.Shared.Guests;
using Rise.Shared.RefundPolicies;

namespace Rise.Server.IntegrationTests.Bookings;

/// <summary>What the admin does with a booking after the guest made it: find it, plan it, cancel it, refund it.</summary>
[Collection(ApiCollection.Name)]
public class BookingAdminShould(RiseApiFactory factory)
{
    /// <summary>
    /// the guest page lists the bookings of one guest with the GuestId filter of the booking list
    /// </summary>
    [Fact]
    public async Task ListTheBookingUnderItsGuest()
    {
        var admin = await factory.GetAdminClientAsync();
        var (checkIn, checkOut) = AdminApi.NextStay();
        var room = await admin.CreateRoomWithRateAsync();
        var booking = await factory.CreateApiClient().BookAsync(checkIn, checkOut, room);
        var guestId = (await DetailAsync(admin, booking.BookingId)).Guest.Id;

        var list = await (await admin.GetAsync($"/api/bookings?GuestId={guestId}&Skip=0&Take=20"))
            .ReadValueAsync<BookingResponse.Index>();

        var row = list.Bookings.ShouldHaveSingleItem();
        row.Id.ShouldBe(booking.BookingId);
        row.CheckIn.ShouldBe(checkIn);
        row.TotalAmount.ShouldBe(booking.TotalAmount);
    }

    [Fact]
    public async Task ShowTheBookingOnItsRoomInTheMatrix()
    {
        var admin = await factory.GetAdminClientAsync();
        var (checkIn, checkOut) = AdminApi.NextStay();
        var room = await admin.CreateRoomWithRateAsync();
        var booking = await factory.CreateApiClient().BookAsync(checkIn, checkOut, room);

        var matrix = await (await admin.GetAsync($"/api/bookings/matrix?WindowStart={checkIn.AddDays(-1):yyyy-MM-dd}&WindowDays=7"))
            .ReadValueAsync<BookingResponse.Matrix>();

        var cell = matrix.Rows.Single(x => x.RoomId == room.RoomId).Bookings.ShouldHaveSingleItem();
        cell.Id.ShouldBe(booking.BookingId);
        cell.CheckIn.ShouldBe(checkIn);
        cell.CheckOut.ShouldBe(checkOut);
    }

    [Fact]
    public async Task CancelOneRoomAndKeepTheOtherBooked()
    {
        var admin = await factory.GetAdminClientAsync();
        var guest = factory.CreateApiClient();
        var (checkIn, checkOut) = AdminApi.NextStay();
        var cancelled = await admin.CreateRoomWithRateAsync();
        var kept = await admin.CreateRoomWithRateAsync();
        var booking = await guest.BookAsync(checkIn, checkOut, cancelled, kept);
        var detail = await DetailAsync(admin, booking.BookingId);

        var response = await admin.PostAsJsonAsync($"/api/bookings/{booking.BookingId}/cancel", new BookingRequest.Cancel
        {
            BookingId = booking.BookingId,
            Reason = "Guest asked by phone",
            NotifyGuest = false,
            Rooms = [new() { BookingRoomId = detail.Rooms.Single(x => x.RoomId == cancelled.RoomId).BookingRoomId }],
        });

        var result = await response.ReadValueAsync<BookingResponse.Cancel>();
        result.CancelledRoomCount.ShouldBe(1);
        result.RemainingRoomCount.ShouldBe(1);
        var free = await guest.FreeRoomIdsAsync(checkIn, checkOut);
        free.ShouldContain(cancelled.RoomId);
        free.ShouldNotContain(kept.RoomId);
    }

    /// <summary>
    /// the guest may pay on site, pays at the desk, cancels online and the admin decides how much goes back
    /// </summary>
    [Fact]
    public async Task LetTheAdminDecideTheRefundOfARoomTheGuestCancelled()
    {
        var admin = await factory.GetAdminClientAsync();
        var guest = factory.CreateApiClient();
        var (checkIn, checkOut) = AdminApi.NextStay();
        var policy = await (await admin.PostAsJsonAsync("/api/refund-policies", new RefundPolicyRequest.Create
        {
            Name = AdminApi.UniqueName("Policy"),
        })).ReadValueAsync<RefundPolicyResponse.Create>();
        var room = await admin.CreateRoomWithRateAsync(pricePerNight: 100m, refundPolicyId: policy.Id);
        var email = AdminApi.UniqueEmail();

        // * only a pay on site booking gets its access token back right away, a stripe one gets it after the payment
        var guestId = await (await admin.PostAsJsonAsync("/api/guests", AdminApi.GuestFor(email)))
            .ReadValueAsync<GuestResponse.Create>();
        (await admin.PutAsJsonAsync($"/api/guests/{guestId.GuestId}/on-site-payment", new GuestRequest.SetOnSitePayment
        {
            GuestId = guestId.GuestId,
            CanPayOnSite = true,
        })).EnsureSuccessStatusCode();
        var request = AdminApi.BookingRequestFor(checkIn, checkOut, email, room);
        request.PaymentOption = BookingPaymentOptions.PayOnSite;
        var booking = await (await guest.PostAsJsonAsync("/api/bookings", request)).ReadValueAsync<BookingResponse.Create>();
        booking.AccessToken.ShouldNotBeNull();

        // the guest pays at the desk, so there is money to refund
        await (await admin.PostAsJsonAsync($"/api/bookings/{booking.BookingId}/bill/payments", new BillingRequest.RecordPayment
        {
            BookingId = booking.BookingId,
            Amount = booking.TotalAmount,
            Method = PaymentMethods.Cash,
        })).ReadValueAsync<BillingDto.Bill>();

        var bookingRoomId = (await DetailAsync(admin, booking.BookingId)).Rooms.Single().BookingRoomId;
        (await guest.PostAsJsonAsync("/api/bookings/guest-cancel", new BookingRequest.GuestCancel
        {
            Token = booking.AccessToken,
            Email = email,
            BookingRoomIds = [bookingRoomId],
        })).EnsureSuccessStatusCode();
        (await DetailAsync(admin, booking.BookingId)).RefundStatus.ShouldBe(BookingRefundStatus.RefundToDecide);

        var decision = await (await admin.PutAsJsonAsync($"/api/bookings/{booking.BookingId}/rooms/{bookingRoomId}/refund-decision",
            new BookingRequest.DecideRefund
            {
                BookingId = booking.BookingId,
                BookingRoomId = bookingRoomId,
                RefundAmount = 50m,
                NotifyGuest = false,
            })).ReadValueAsync<BookingResponse.Refund>();

        decision.RefundStatus.ShouldBe(BookingRefundStatus.RefundPending);
        decision.RefundOpenAmount.ShouldBe(50m);
        (await DetailAsync(admin, booking.BookingId)).RefundStatus.ShouldBe(BookingRefundStatus.RefundPending);
    }

    [Fact]
    public async Task AnswerNotFoundForAnUnknownBooking()
    {
        var admin = await factory.GetAdminClientAsync();

        var response = await admin.GetAsync("/api/bookings/999999");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static async Task<BookingDto.AdminDetail> DetailAsync(HttpClient admin, int bookingId)
        => await (await admin.GetAsync($"/api/bookings/{bookingId}")).ReadValueAsync<BookingDto.AdminDetail>();
}

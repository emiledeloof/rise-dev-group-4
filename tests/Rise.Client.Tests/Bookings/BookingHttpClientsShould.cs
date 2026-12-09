using System.Net;
using System.Net.Http.Json;
using System.Text;
using Ardalis.Result;
using Rise.Shared.Bookings;
using Shouldly;

namespace Rise.Client.Bookings;

public class BookingHttpClientsShould
{
    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(responder(request));
        }
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, object body) => new(status)
    {
        Content = JsonContent.Create(body),
    };

    private static HttpClient CreateClient(RecordingHandler handler)
        => new(handler) { BaseAddress = new Uri("https://localhost/") };

    [Fact]
    public async Task SendPublicCheckoutSessionRequest()
    {
        var handler = new RecordingHandler(_ => JsonResponse(HttpStatusCode.OK, new
        {
            status = ResultStatus.Ok,
            value = new BookingResponse.CheckoutSession { CheckoutUrl = "https://stripe.test/pay", SessionId = "cs_1" },
        }));
        var sut = new BookingService(CreateClient(handler), null!);

        var result = await sut.CreateCheckoutSessionAsync(new BookingRequest.CreateCheckoutSession { AccessToken = "0123456789abcdef0123456789abcdef", Email = "marie@example.com" });

        result.IsSuccess.ShouldBeTrue();
        result.Value.SessionId.ShouldBe("cs_1");
        handler.LastRequest!.Method.ShouldBe(HttpMethod.Post);
        // ! the token goes in the body, an url ends up in the logs and the traces
        handler.LastRequest.RequestUri!.PathAndQuery.ShouldBe("/api/bookings/checkout-session");
        (await handler.LastRequest.Content!.ReadAsStringAsync()).ShouldContain("0123456789abcdef0123456789abcdef");
    }

    [Fact]
    public async Task EscapeCheckoutSessionIdWhenLoadingPublicDetail()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent(string.Empty, Encoding.UTF8, "application/json"),
        });
        var sut = new BookingService(CreateClient(handler), null!);

        var result = await sut.GetDetailByCheckoutSessionAsync("cs/test?1");

        result.IsSuccess.ShouldBeFalse();
        handler.LastRequest!.Method.ShouldBe(HttpMethod.Get);
        handler.LastRequest.RequestUri!.AbsolutePath.ShouldBe("/api/bookings/checkout-session/cs%2Ftest%3F1");
    }

    [Fact]
    public async Task PostGuestDetailAndGuestCancelRequests()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = JsonContent.Create(new { status = ResultStatus.NotFound, errors = new[] { "Not found" } }),
        });
        var sut = new BookingService(CreateClient(handler), null!);

        var detailResult = await sut.GetGuestDetailAsync(new BookingRequest.GuestDetail { Token = "abc", Email = "g@example.com" });
        detailResult.Status.ShouldBe(ResultStatus.NotFound);
        handler.LastRequest!.Method.ShouldBe(HttpMethod.Post);
        handler.LastRequest.RequestUri!.PathAndQuery.ShouldBe("/api/bookings/guest-detail");

        var cancelResult = await sut.GuestCancelAsync(new BookingRequest.GuestCancel
        {
            Token = "abc",
            Email = "g@example.com",
            BookingRoomIds = [1],
        });
        cancelResult.Status.ShouldBe(ResultStatus.NotFound);
        handler.LastRequest!.Method.ShouldBe(HttpMethod.Post);
        handler.LastRequest.RequestUri!.PathAndQuery.ShouldBe("/api/bookings/guest-cancel");
    }

    [Fact]
    public async Task CallAdminEndpointsFromBookingAdminService()
    {
        var handler = new RecordingHandler(req =>
        {
            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/bookings/7")
            {
                return JsonResponse(HttpStatusCode.Unauthorized, new { });
            }

            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/bookings/7/summary")
            {
                return JsonResponse(HttpStatusCode.NotFound, new { status = ResultStatus.NotFound });
            }

            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath == "/api/bookings/matrix")
            {
                return JsonResponse(HttpStatusCode.OK, new
                {
                    status = ResultStatus.Ok,
                    value = new BookingResponse.Matrix
                    {
                        WindowStart = new DateOnly(2026, 12, 1),
                        WindowDays = 7,
                        Rows = [],
                    },
                });
            }

            return JsonResponse(HttpStatusCode.OK, new { status = ResultStatus.Ok });
        });

        var sut = new BookingAdminService(CreateClient(handler));

        var detailResult = await sut.GetDetailAsync(7);
        detailResult.IsSuccess.ShouldBeFalse();
        detailResult.Errors.ShouldContain("The server answered 401.");

        var summaryResult = await sut.GetSummaryAsync(7);
        summaryResult.Status.ShouldBe(ResultStatus.NotFound);

        var matrixResult = await sut.GetMatrixAsync(new BookingRequest.Matrix
        {
            WindowStart = new DateOnly(2026, 12, 1),
            WindowDays = 7,
        });
        matrixResult.IsSuccess.ShouldBeTrue();
        handler.LastRequest!.RequestUri!.PathAndQuery.ShouldBe("/api/bookings/matrix?windowStart=2026-12-01&windowDays=7");

        await sut.GetIndexAsync(new BookingRequest.Index());
        handler.LastRequest!.Method.ShouldBe(HttpMethod.Get);
        handler.LastRequest.RequestUri!.AbsolutePath.ShouldBe("/api/bookings");

        await sut.CancelAsync(new BookingRequest.Cancel { BookingId = 7, Reason = "Test", Rooms = [] });
        handler.LastRequest!.Method.ShouldBe(HttpMethod.Post);
        handler.LastRequest.RequestUri!.PathAndQuery.ShouldBe("/api/bookings/7/cancel");

        await sut.DecideRefundAsync(new BookingRequest.DecideRefund { BookingId = 7, BookingRoomId = 3, RefundAmount = 50m });
        handler.LastRequest!.Method.ShouldBe(HttpMethod.Put);
        handler.LastRequest.RequestUri!.PathAndQuery.ShouldBe("/api/bookings/7/rooms/3/refund-decision");

        await sut.RecordRefundAsync(new BookingRequest.RecordRefund
        {
            BookingId = 7,
            BookingRoomId = 3,
            PaidOn = new DateOnly(2026, 12, 1),
            Amount = 50m,
        });
        handler.LastRequest!.Method.ShouldBe(HttpMethod.Post);
        handler.LastRequest.RequestUri!.PathAndQuery.ShouldBe("/api/bookings/7/rooms/3/refund");

        await sut.UndoRefundAsync(new BookingRequest.UndoRefund { BookingId = 7, BookingRoomId = 3 });
        handler.LastRequest!.Method.ShouldBe(HttpMethod.Delete);
        handler.LastRequest.RequestUri!.PathAndQuery.ShouldBe("/api/bookings/7/rooms/3/refund");
    }
}

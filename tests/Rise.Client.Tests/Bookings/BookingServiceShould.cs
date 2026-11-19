using System.Net.Http.Json;
using Ardalis.Result;
using Rise.Shared.Bookings;
using Shouldly;

namespace Rise.Client.Bookings;

/// <summary>
/// Tests for the HttpClient implementation of the booking service, see Bookings/BookingService.cs.
/// Each test follows 3 steps: arrange, act, assert.
/// </summary>
public class BookingServiceShould
{
    /// <summary>
    /// keeps the request the service sends and answers with a created booking
    /// </summary>
    private sealed class CapturingHandler : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = JsonContent.Create(Result.Success(new BookingResponse.Create { BookingId = 1 })),
            });
        }
    }

    [Fact]
    public async Task SendLanguageOfGuestWhenCreating()
    {
        // arrange, the guest uses the site in French
        var handler = new CapturingHandler();
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://localhost") };
        var textProvider = new TestAppTextProvider { CurrentLanguage = "fr" };
        var service = new BookingService(httpClient, textProvider);

        // act
        await service.CreateAsync(new BookingRequest.Create());

        // assert
        handler.Request.ShouldNotBeNull();
        handler.Request.Headers.AcceptLanguage.Single().Value.ShouldBe("fr");
    }
}

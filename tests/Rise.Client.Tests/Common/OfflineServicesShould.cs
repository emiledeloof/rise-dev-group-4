using Ardalis.Result;
using Rise.Client.Bookings;
using Rise.Client.Invoice;
using Rise.Client.RatePricing;
using Rise.Client.Rates;
using Rise.Shared.Bookings;
using Rise.Shared.Common;
using Rise.Shared.Rates;
using Shouldly;

namespace Rise.Client.Common;

/// <summary>
/// the client services that load a page must give an unavailable result when offline, not throw
/// they go through the real <see cref="OfflineHandler"/> over a network that has no connection
/// </summary>
public class OfflineServicesShould
{
    // stands for the network, throws like the browser fetch does when there is no connection
    private sealed class NoConnection : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException("TypeError: Failed to fetch");
    }

    private static HttpClient OfflineClient()
        => new(new OfflineHandler { InnerHandler = new NoConnection() }) { BaseAddress = new Uri("https://localhost/") };

    // * one entry per service call that used GetFromJsonAsync, the name shows up in the test explorer
    // the i18n text of the booking service is only used to create a booking, so null here
    private static readonly Dictionary<string, Func<HttpClient, Task<IResult>>> Calls = new()
    {
        ["booking of a checkout session"] = async http =>
            await new BookingService(http, null!).GetDetailByCheckoutSessionAsync("cs_test_123"),
        ["booking list"] = async http =>
            await new BookingService(http, null!).GetIndexAsync(new BookingRequest.Index()),
        ["booking matrix"] = async http =>
            await new BookingService(http, null!).GetMatrixAsync(new BookingRequest.Matrix()),
        ["invoice list"] = async http =>
            await new InvoiceService(http).GetIndexAsync(new QueryRequest.SkipTake()),
        ["rate list"] = async http =>
            await new RateService(http).GetIndexAsync(new RateRequest.Index()),
        ["rate pricing settings"] = async http =>
            await new RatePricingService(http).GetGeneralSettingsAsync(),
    };

    public static TheoryData<string> CallNames => new(Calls.Keys);

    [Theory]
    [MemberData(nameof(CallNames))]
    public async Task GiveAnUnavailableResultInsteadOfThrowing(string call)
    {
        // act
        var result = await Calls[call](OfflineClient());

        // assert
        result.Status.ShouldBe(ResultStatus.Unavailable);
        result.Errors.ShouldContain(OfflineHandler.OfflineMessage);
    }
}

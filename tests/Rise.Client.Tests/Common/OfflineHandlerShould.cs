using System.Net;
using System.Net.Http.Json;
using Ardalis.Result;
using Shouldly;

namespace Rise.Client.Common;

/// <summary>
/// tests for <see cref="OfflineHandler"/>, the pwa opens offline so a lost connection must give a result instead of an exception
/// </summary>
public class OfflineHandlerShould
{
    // stands for the network, throws like the browser fetch does when there is no connection
    private sealed class FakeNetwork(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(answer(request));
    }

    private static HttpClient ClientOver(Func<HttpRequestMessage, HttpResponseMessage> network)
        => new(new OfflineHandler { InnerHandler = new FakeNetwork(network) }) { BaseAddress = new Uri("https://localhost/") };

    private static HttpResponseMessage NoConnection(HttpRequestMessage _) => throw new HttpRequestException("TypeError: Failed to fetch");

    [Fact]
    public async Task AnswerServiceUnavailableWhenTheNetworkIsGone()
    {
        var response = await ClientOver(NoConnection).GetAsync("/api/rooms");

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task GiveAnUnavailableResultWithTheOfflineMessage()
    {
        var response = await ClientOver(NoConnection).GetAsync("/api/rooms");

        var result = await ResultReader.ReadAsync<int>(response);

        result.Status.ShouldBe(ResultStatus.Unavailable);
        result.Errors.ShouldHaveSingleItem().ShouldBe(OfflineHandler.OfflineMessage);
    }

    [Fact]
    public async Task LetAServiceThatReadsTheJsonItselfGetTheResultToo()
    {
        var response = await ClientOver(NoConnection).GetAsync("/api/bookings");

        var result = await response.Content.ReadFromJsonAsync<Result<int>>();

        result.ShouldNotBeNull();
        result.IsSuccess.ShouldBeFalse();
        result.Errors.ShouldContain(OfflineHandler.OfflineMessage);
    }

    [Fact]
    public async Task PassTheAnswerOfTheServerThrough()
    {
        var response = await ClientOver(_ => new HttpResponseMessage(HttpStatusCode.NotFound)).GetAsync("/api/rooms/9");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task KeepACancelledRequestCancelled()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var client = ClientOver(_ => throw new HttpRequestException("aborted"));

        await Should.ThrowAsync<Exception>(() => client.GetAsync("/api/rooms", cancelled.Token));
    }
}

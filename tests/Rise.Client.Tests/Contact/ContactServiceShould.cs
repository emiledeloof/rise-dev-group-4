using System.Net;
using System.Net.Http.Json;
using Ardalis.Result;
using Rise.Shared.Contact;
using Shouldly;

namespace Rise.Client.Contact;

/// <summary>
/// HTTP client tests for <see cref="ContactService"/>.
/// </summary>
public class ContactServiceShould
{
    [Fact]
    public async Task ReturnCreatedResultWhenEndpointReturnsHttp201Created()
    {
        using var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.Created)
        {
            Content = JsonContent.Create(new
            {
                value = new ContactFormResponse.Create { Id = 42 },
                status = ResultStatus.Created,
            }),
        });
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://localhost:5001/") };
        var service = new ContactService(httpClient);

        var result = await service.SubmitAsync(new ContactFormRequest.Create
        {
            Name = "Marie",
            Email = "marie@example.com",
            Subject = "Availability",
            Message = "Hello!",
        });

        result.IsSuccess.ShouldBeTrue();
        result.Status.ShouldBe(ResultStatus.Created);
        result.Value.Id.ShouldBe(42);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}

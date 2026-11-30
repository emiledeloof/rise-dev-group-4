using System.Net;
using Shouldly;

namespace Rise.Client.Identity;

public class CookieHandlerShould
{
    private sealed class CapturingHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            LastRequest = request;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }

    [Fact]
    public async Task AddXmlHttpRequestHeaderOnFirstSend()
    {
        var inner = new CapturingHandler();
        using var invoker = new HttpMessageInvoker(new CookieHandler { InnerHandler = inner });
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://localhost/api/identity/accounts/info");

        await invoker.SendAsync(request, CancellationToken.None);

        inner.Calls.ShouldBe(1);
        request.Headers.TryGetValues("X-Requested-With", out var values).ShouldBeTrue();
        values.ShouldHaveSingleItem().ShouldBe("XMLHttpRequest");
    }

    [Fact]
    public async Task NotDuplicateXmlHttpRequestHeaderOnRetry()
    {
        var inner = new CapturingHandler();
        using var invoker = new HttpMessageInvoker(new CookieHandler { InnerHandler = inner });
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://localhost/api/identity/accounts/logout");

        await invoker.SendAsync(request, CancellationToken.None);
        await invoker.SendAsync(request, CancellationToken.None);

        inner.Calls.ShouldBe(2);
        request.Headers.TryGetValues("X-Requested-With", out var values).ShouldBeTrue();
        values.ShouldHaveSingleItem().ShouldBe("XMLHttpRequest");
    }
}

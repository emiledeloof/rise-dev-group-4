using Microsoft.AspNetCore.Components.WebAssembly.Http;

namespace Rise.Client.Identity;

/// <summary>
/// Handler to ensure cookie credentials are automatically sent over with each request.
/// </summary>
public class CookieHandler : DelegatingHandler
{
    private const string RequestedWithHeader = "X-Requested-With";
    private const string XmlHttpRequestValue = "XMLHttpRequest";

    /// <summary>
    /// Main method to override for the handler.
    /// </summary>
    /// <param name="request">The original request.</param>
    /// <param name="cancellationToken">The token to handle cancellations.</param>
    /// <returns>The <see cref="HttpResponseMessage"/>.</returns>
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // Include cookies for same-origin/credentialed API requests.
        request.SetBrowserRequestCredentials(BrowserRequestCredentials.Include);

        // Guard against duplicate header values when a request is retried.
        if (!request.Headers.Contains(RequestedWithHeader))
        {
            request.Headers.TryAddWithoutValidation(RequestedWithHeader, XmlHttpRequestValue);
        }

        return base.SendAsync(request, cancellationToken);
    }
}

using System.Net;
using System.Text;

namespace Rise.Client.Common;

/// <summary>
/// turns a request that cannot reach the server into a 503 with an error result
/// since the pwa the app also opens offline, without this every page that calls the api would crash
/// instead the services get an unavailable result and the page shows its own error msg
/// </summary>
public class OfflineHandler : DelegatingHandler
{
    /// <summary>shown by the pages that display the error of the result</summary>
    public const string OfflineMessage = "You seem to be offline. Please check your connection and try again.";

    // ! written by hand, serializing a Result would also serialize its Value, which is the result itself for a Result without value
    // same shape as the results the api sends, the status is a number in their json
    private static readonly string OfflineBody =
        $$"""{"status":{{(int)ResultStatus.Unavailable}},"isSuccess":false,"errors":["{{OfflineMessage}}"],"validationErrors":[]}""";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            return await base.SendAsync(request, cancellationToken);
        }
        // * a cancelled request stays cancelled, only a network failure becomes the offline answer
        catch (HttpRequestException) when (!cancellationToken.IsCancellationRequested)
        {
            Log.Warning("No connection to the server for {Method} {Url}", request.Method, request.RequestUri);
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                RequestMessage = request,
                Content = new StringContent(OfflineBody, Encoding.UTF8, "application/json"),
            };
        }
    }
}

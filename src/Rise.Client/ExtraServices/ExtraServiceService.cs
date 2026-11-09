using System.Net.Http.Json;
using Rise.Shared.ExtraServices;

namespace Rise.Client.ExtraServices;

/// <summary>
/// Client-side implementation of IExtraServiceService invoking API endpoints via HttpClient.
/// </summary>
public class ExtraServiceService(HttpClient httpClient) : IExtraServiceService
{
    public async Task<Result<ExtraServiceResponse.Index>> GetAvailableAsync(CancellationToken ctx = default)
    {
        var response = await httpClient.GetAsync("/api/extra-services/available", ctx);

        try
        {
            var result = await response.Content.ReadFromJsonAsync<Result<ExtraServiceResponse.Index>>(cancellationToken: ctx);
            // the body must agree with the http status, eg a 500 html page or an empty body is not a valid answer
            if (result is not null && (result.Status == ResultStatus.Ok) == response.IsSuccessStatusCode)
                return result;
        }
        catch (System.Text.Json.JsonException)
        {
        }

        Log.Warning("Extra service request failed with http status {StatusCode}", (int)response.StatusCode);
        return Result<ExtraServiceResponse.Index>.Error("The server could not handle the request, please try again.");
    }
}

using System.Net.Http.Json;
using Rise.Shared.ExtraServices;

namespace Rise.Client.ExtraServices;

/// <summary>
/// Client-side implementation of IExtraServiceService invoking API endpoints via HttpClient.
/// </summary>
public class ExtraServiceService(HttpClient httpClient) : IExtraServiceService
{
    private const string Url = "/api/extra-services";

    public async Task<Result<ExtraServiceResponse.Index>> GetIndexAsync(bool onlyActive = false, CancellationToken ctx = default)
    {
        var endpoint = onlyActive ? $"{Url}?onlyActive=true" : Url;
        var response = await httpClient.GetAsync(endpoint, ctx);
        return await ReadAsync<Result<ExtraServiceResponse.Index>>(response, ctx) ?? FailedRequest<ExtraServiceResponse.Index>(response);
    }

    private static async Task<TResult?> ReadAsync<TResult>(HttpResponseMessage response, CancellationToken ctx)
        where TResult : class, Ardalis.Result.IResult
    {
        try
        {
            var result = await response.Content.ReadFromJsonAsync<TResult>(cancellationToken: ctx);
            var statusMatches = result is not null && (result.Status == ResultStatus.Ok) == response.IsSuccessStatusCode;
            return statusMatches ? result : null;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private static Result<T> FailedRequest<T>(HttpResponseMessage response)
    {
        Log.Warning("Extra service request failed with http status {StatusCode}", (int)response.StatusCode);
        return Result<T>.Error("The server could not handle the request, please try again.");
    }
}

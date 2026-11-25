using System.Net.Http.Json;
using Rise.Shared.RefundPolicies;

namespace Rise.Client.RefundPolicies;

/// <summary>
/// client side IRefundPolicyService, calls the api with HttpClient
/// </summary>
public class RefundPolicyService(HttpClient httpClient) : IRefundPolicyService
{
    private const string Url = "/api/refund-policies";

    public async Task<Result<RefundPolicyResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
    {
        var response = await httpClient.GetAsync(Url, ctx);
        return await ReadAsync<Result<RefundPolicyResponse.Index>>(response, ctx) ?? FailedRequest<RefundPolicyResponse.Index>(response);
    }

    public async Task<Result<RefundPolicyResponse.Create>> CreateAsync(RefundPolicyRequest.Create request, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync(Url, request, ctx);
        return await ReadAsync<Result<RefundPolicyResponse.Create>>(response, ctx) ?? FailedRequest<RefundPolicyResponse.Create>(response);
    }

    public async Task<Result> EditAsync(RefundPolicyRequest.Edit request, CancellationToken ctx = default)
    {
        var response = await httpClient.PutAsJsonAsync(Url, request, ctx);
        return await ReadAsync<Result>(response, ctx) ?? FailedRequest(response);
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ctx = default)
    {
        var response = await httpClient.DeleteAsync($"{Url}/{id}", ctx);
        return await ReadAsync<Result>(response, ctx) ?? FailedRequest(response);
    }

    /// <summary>
    /// the body as Result, null when it is missing or doesn't match the http status
    /// </summary>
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

    private static Result FailedRequest(HttpResponseMessage response)
    {
        Log.Warning("Refund policy request failed with http status {StatusCode}", (int)response.StatusCode);
        return Result.Error("The server could not handle the request, please try again.");
    }

    private static Result<T> FailedRequest<T>(HttpResponseMessage response)
    {
        Log.Warning("Refund policy request failed with http status {StatusCode}", (int)response.StatusCode);
        return Result<T>.Error("The server could not handle the request, please try again.");
    }
}

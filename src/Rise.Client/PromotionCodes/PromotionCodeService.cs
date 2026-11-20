using System.Net.Http.Json;
using Rise.Client.Common;
using Rise.Shared.PromotionCodes;

namespace Rise.Client.PromotionCodes;

public class PromotionCodeService(HttpClient httpClient) : IPromotionCodeService
{
    public async Task<Result<PromotionCodeResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
    {
        var response = await httpClient.GetAsync("/api/promotion-codes", ctx);

        try
        {
            var result = await response.Content.ReadFromJsonAsync<Result<PromotionCodeResponse.Index>>(
                cancellationToken: ctx);
            if (result is not null && (result.Status == ResultStatus.Ok) == response.IsSuccessStatusCode)
                return result;
        }
        catch (System.Text.Json.JsonException)
        {
        }

        Log.Warning("Promotion codes request failed with http status {StatusCode}", (int)response.StatusCode);
        return Result.Error("The server could not load the promotion codes, please try again.");
    }

    public async Task<Result<PromotionCodeResponse.Create>> CreateAsync(
        PromotionCodeRequest.Create request,
        CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync("/api/promotion-codes", request, ctx);

        try
        {
            var result = await response.Content.ReadFromJsonAsync<Result<PromotionCodeResponse.Create>>(
                cancellationToken: ctx);
            if (result is not null && (result.Status == ResultStatus.Ok) == response.IsSuccessStatusCode)
                return result;
        }
        catch (System.Text.Json.JsonException)
        {
        }

        Log.Warning("Promotion code request failed with http status {StatusCode}", (int)response.StatusCode);
        return Result.Error("The server could not save the promotion code, please try again.");
    }

    public async Task<Result> EditAsync(
        PromotionCodeRequest.Edit request,
        CancellationToken ctx = default)
    {
        var response = await httpClient.PutAsJsonAsync("/api/promotion-codes", request, ctx);

        try
        {
            var result = await response.Content.ReadFromJsonAsync<Result>(cancellationToken: ctx);
            if (result is not null && (result.Status == ResultStatus.Ok) == response.IsSuccessStatusCode)
                return result;
        }
        catch (System.Text.Json.JsonException)
        {
        }

        Log.Warning("Promotion code edit request failed with http status {StatusCode}", (int)response.StatusCode);
        return Result.Error("The server could not update the promotion code, please try again.");
    }

    public async Task<Result> ActivateAsync(int id, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsync($"/api/promotion-codes/{id}/activate", null, ctx);
        return await ResultReader.ReadAsync(response, ctx);
    }

    public async Task<Result> DeactivateAsync(int id, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsync($"/api/promotion-codes/{id}/deactivate", null, ctx);
        return await ResultReader.ReadAsync(response, ctx);
    }

    public async Task<Result<PromotionCodeResponse.Validate>> ValidateAsync(
        PromotionCodeRequest.Validate request,
        CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsJsonAsync("/api/promotion-codes/validate", request, ctx);
        return await ResultReader.ReadAsync<PromotionCodeResponse.Validate>(response, ctx);
    }
}

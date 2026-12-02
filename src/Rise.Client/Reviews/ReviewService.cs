using System.Net;
using System.Net.Http.Json;
using Rise.Client.Common;
using Rise.Shared.Reviews;

namespace Rise.Client.Reviews;

/// <summary>
/// client side of IReviewService, calls the review endpoints of the server
/// </summary>
public class ReviewService(HttpClient httpClient) : IReviewService
{
    /// <summary>
    /// asks the server for one page of the published reviews, eg /api/reviews?skip=0&amp;take=3
    /// </summary>
    public async Task<Result<ReviewResponse.List>> GetListAsync(ReviewRequest.List request, CancellationToken ctx = default)
    {
        try
        {
            // GetAsync and not GetFromJsonAsync, a 400 would make GetFromJsonAsync throw but its body holds the Result we want
            var response = await httpClient.GetAsync($"/api/reviews{request}", ctx);

            // any other error, eg a 503 while the server starts, has no Result body, so the page shows its error msg instead of crashing
            if (!response.IsSuccessStatusCode && response.StatusCode is not HttpStatusCode.BadRequest)
                return Result.Error($"The server answered {(int)response.StatusCode}.");

            return (await response.Content.ReadFromJsonAsync<Result<ReviewResponse.List>>(cancellationToken: ctx))!;
        }
        catch (HttpRequestException)
        {
            // offline, the page shows its error msg
            return Result.Error("The server could not be reached.");
        }
    }

    /// <summary>
    /// asks the server for one page of all the reviews, eg /api/admin/reviews?skip=0&amp;take=20&amp;visibility=All
    /// </summary>
    public async Task<Result<ReviewResponse.AdminList>> GetAdminListAsync(ReviewRequest.AdminList request, CancellationToken ctx = default)
    {
        var response = await httpClient.GetAsync($"/api/admin/reviews{request}", ctx);
        return await ResultReader.ReadAsync<ReviewResponse.AdminList>(response, ctx);
    }

    /// <summary>
    /// post on the publish url of the review
    /// </summary>
    public async Task<Result> PublishAsync(int reviewId, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsync($"/api/reviews/{reviewId}/publish", null, ctx);
        return await ResultReader.ReadAsync(response, ctx);
    }

    /// <summary>
    /// post on the unpublish url of the review
    /// </summary>
    public async Task<Result> UnpublishAsync(int reviewId, CancellationToken ctx = default)
    {
        var response = await httpClient.PostAsync($"/api/reviews/{reviewId}/unpublish", null, ctx);
        return await ResultReader.ReadAsync(response, ctx);
    }

    /// <summary>
    /// delete on the url of the review
    /// </summary>
    public async Task<Result> DeleteAsync(int reviewId, CancellationToken ctx = default)
    {
        var response = await httpClient.DeleteAsync($"/api/reviews/{reviewId}", ctx);
        return await ResultReader.ReadAsync(response, ctx);
    }
}

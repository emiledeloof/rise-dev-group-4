using System.Net;
using System.Net.Http.Json;
using Rise.Shared.Reviews;

namespace Rise.Client.Reviews;

/// <summary>
/// client side of IReviewService, calls the review endpoint of the server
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
}

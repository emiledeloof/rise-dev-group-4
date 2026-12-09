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
        // offline the OfflineHandler answers a 503 with an error result, the page shows its error msg
        var response = await httpClient.GetAsync($"/api/reviews{request}", ctx);
        return await ResultReader.ReadAsync<ReviewResponse.List>(response, ctx);
    }

    /// <summary>
    /// asks the server for one page of all the reviews, shown and hidden, eg /api/admin/reviews?skip=0&amp;take=20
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

    /// <summary>
    /// post of the review the guest wrote on their booking page
    /// </summary>
    public async Task<Result<ReviewDto.Guest>> CreateGuestReviewAsync(ReviewRequest.GuestCreate request, CancellationToken ctx = default)
    {
        // POST, the token and the email address stay out of the url
        var response = await httpClient.PostAsJsonAsync("/api/reviews/guest", request, ctx);
        return await ResultReader.ReadAsync<ReviewDto.Guest>(response, ctx);
    }
}

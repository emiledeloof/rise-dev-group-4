using System.Globalization;
using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.Reviews;

namespace Rise.Client.Reviews;

/// <summary>
/// all the published guest reviews, a page at a time, with the overall Google rating
/// </summary>
public partial class Reviews : LocalizedComponentBase
{
    // 3 rows of 3 cards on big screens
    public const int PageSize = 9;

    [Inject] public required IReviewService ReviewService { get; set; }

    // the cards loaded so far
    private readonly List<ReviewDto.Summary> _reviews = [];

    // answer of the first page, holds the totals and the Google rating
    private ReviewResponse.List? _response;

    private bool _isLoading = true;
    private bool _isLoadingMore;
    private bool _loadMoreFailed;

    // msg shown instead of the cards when the first page could not be loaded
    private string? _errorMessage;

    // more published reviews in the db than the cards
    private bool HasMore => _response is not null && _reviews.Count < _response.TotalCount;

    protected override async Task OnInitializedAsync()
    {
        await LoadTextAsync();

        var result = await ReviewService.GetListAsync(new ReviewRequest.List { Skip = 0, Take = PageSize });
        if (result.IsSuccess)
        {
            _response = result.Value;
            _reviews.AddRange(result.Value.Reviews);
        }
        else
        {
            _errorMessage = Text["ReviewsCouldNotBeLoaded"];
        }

        _isLoading = false;
    }

    /// <summary>
    /// adds the next page of reviews under the cards
    /// </summary>
    private async Task LoadMoreAsync()
    {
        _isLoadingMore = true;
        _loadMoreFailed = false;

        var result = await ReviewService.GetListAsync(new ReviewRequest.List { Skip = _reviews.Count, Take = PageSize });
        if (result.IsSuccess)
        {
            // * by id, a review synced between two clicks could shift the pages
            _reviews.AddRange(result.Value.Reviews.Where(r => _reviews.All(x => x.Id != r.Id)));
            _response!.TotalCount = result.Value.TotalCount;

            // nothing new means the list is complete, eg reviews removed in the meantime
            if (result.Value.Reviews.Count == 0)
                _response.TotalCount = _reviews.Count;
        }
        else
        {
            _loadMoreFailed = true;
        }

        _isLoadingMore = false;
    }

    // eg "4.8 out of 5 stars"
    private string StarsLabel(decimal rating) =>
        string.Format(CultureInfo.InvariantCulture, Text["StarsOutOfFive"], rating.ToString("0.0", CultureInfo.InvariantCulture));

    // eg "112 reviews on Google"
    private string RatingCountLabel(int count) =>
        string.Format(CultureInfo.InvariantCulture, Text["ReviewsOnGoogle"], count);
}

using System.Globalization;
using Microsoft.AspNetCore.Components;
using Rise.Shared.Reviews;

namespace Rise.Client.Reviews;

/// <summary>
/// admin page with all the reviews in one list, to show, hide or delete them,
/// the hidden reviews are at the back of the same list
/// </summary>
public partial class AdminReviews : ComponentBase
{
    private const int PageSize = 20;

    // longer texts are folded to a few lines, with a show more btn
    private const int LongTextLength = 220;

    // null while loading
    private List<ReviewDto.Admin>? _reviews;
    private int _totalCount;
    private bool _loadFailed;
    private bool _isLoadingMore;

    // feedback above the list, after a change
    private string? _message;
    private bool _messageIsError;

    // reviews whose long text is unfolded
    private readonly HashSet<int> _expanded = [];

    // reviews whose switch waits for the server, a second click is ignored meanwhile
    private readonly HashSet<int> _pendingChanges = [];

    // raised when the server refuses a change, the switches render again with the saved state
    private int _switchVersion;

    // switch of each card, the moved review gets the focus so the browser scrolls to its new place
    private readonly Dictionary<int, ElementReference> _switches = [];

    // review switched last, highlighted at its new place, and the one whose switch still has to get the focus
    private int? _movedId;
    private int? _focusId;

    // review of the open delete dialog, null when it is closed
    private ReviewDto.Admin? _reviewToDelete;
    private string? _deleteError;
    private bool _isDeleting;

    /// <summary>
    /// reads and changes the reviews through the api
    /// </summary>
    [Inject] public required IReviewService ReviewService { get; set; }

    /// <summary>
    /// loads the first page when the page opens
    /// </summary>
    protected override Task OnInitializedAsync() => LoadAsync();

    /// <summary>
    /// after a switch, puts the focus on the switch of the moved review, the browser scrolls to it
    /// </summary>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusId is not { } reviewId || !_switches.TryGetValue(reviewId, out var input))
            return;

        _focusId = null;
        await input.FocusAsync();
    }

    private async Task LoadAsync()
    {
        var result = await ReviewService.GetAdminListAsync(new ReviewRequest.AdminList
        {
            Skip = 0,
            Take = PageSize,
        });
        _loadFailed = !result.IsSuccess;

        if (_loadFailed)
        {
            ShowMessage("The reviews could not be loaded.", isError: true);
            _reviews = [];
            _totalCount = 0;
            return;
        }

        _reviews = result.Value.Reviews.ToList();
        _totalCount = result.Value.TotalCount;
    }

    private async Task LoadMoreAsync()
    {
        if (_reviews is null || _isLoadingMore)
            return;

        _isLoadingMore = true;
        try
        {
            var result = await ReviewService.GetAdminListAsync(new ReviewRequest.AdminList
            {
                Skip = _reviews.Count,
                Take = PageSize,
            });

            if (!result.IsSuccess)
            {
                ShowMessage("More reviews could not be loaded.", isError: true);
                return;
            }

            // * a review can move between two pages when one was deleted meanwhile, no doubles
            _reviews.AddRange(result.Value.Reviews.Where(r => _reviews.All(existing => existing.Id != r.Id)));
            _totalCount = result.Value.TotalCount;
        }
        finally
        {
            _isLoadingMore = false;
        }
    }

    /// <summary>
    /// reads again as many reviews as the admin already loaded, in the order of the server,
    /// so a review switched off moves to the back and load more goes on from the right place
    /// </summary>
    private async Task ReloadLoadedAsync()
    {
        var target = Math.Max(_reviews?.Count ?? 0, PageSize);
        var reloaded = new List<ReviewDto.Admin>();

        // * in steps of the max take of the validator, the admin may have loaded more than one request can hold
        while (reloaded.Count < target)
        {
            var result = await ReviewService.GetAdminListAsync(new ReviewRequest.AdminList
            {
                Skip = reloaded.Count,
                Take = Math.Min(ReviewRequest.AdminList.Validator.MaxTake, target - reloaded.Count),
            });

            // ? the change itself is saved, the list just keeps the old order until the next load
            if (!result.IsSuccess)
                return;

            reloaded.AddRange(result.Value.Reviews);
            _totalCount = result.Value.TotalCount;

            if (result.Value.Reviews.Count == 0)
                break;
        }

        _reviews = reloaded;

        // * cards that left the list must not keep their switch
        foreach (var id in _switches.Keys.Where(id => reloaded.All(r => r.Id != id)).ToList())
            _switches.Remove(id);
    }

    private void ToggleExpanded(int reviewId)
    {
        if (!_expanded.Remove(reviewId))
            _expanded.Add(reviewId);
    }

    private async Task SetPublishedAsync(ReviewDto.Admin review, ChangeEventArgs args)
    {
        if (args.Value is not bool isPublished || isPublished == review.IsPublished || !_pendingChanges.Add(review.Id))
            return;

        try
        {
            var result = isPublished
                ? await ReviewService.PublishAsync(review.Id)
                : await ReviewService.UnpublishAsync(review.Id);

            if (!result.IsSuccess)
            {
                _switchVersion++;
                ShowMessage(FirstError(result, "The review could not be changed."), isError: true);
                return;
            }

            review.IsPublished = isPublished;
            await ReloadLoadedAsync();

            // ? a hidden review can move past the loaded reviews, its card is then only back after load more
            var isStillLoaded = _reviews?.Any(r => r.Id == review.Id) ?? false;
            ShowMessage(isPublished
                ? $"The review of {review.AuthorName} is shown on the website again."
                : isStillLoaded
                    ? $"The review of {review.AuthorName} is hidden from the website and moved to the back of the list."
                    : $"The review of {review.AuthorName} is hidden from the website and moved to the end of the list, load more to see it.", isError: false);

            // the card moved, the admin follows it to its new place
            _movedId = isStillLoaded ? review.Id : null;
            _focusId = _movedId;
        }
        finally
        {
            _pendingChanges.Remove(review.Id);
        }
    }

    private void AskDelete(ReviewDto.Admin review)
    {
        _deleteError = null;
        _reviewToDelete = review;
    }

    private void CancelDelete()
    {
        if (_isDeleting)
            return;

        _reviewToDelete = null;
        _deleteError = null;
    }

    private async Task DeleteAsync()
    {
        if (_reviewToDelete is not { } review || _isDeleting)
            return;

        _isDeleting = true;
        _deleteError = null;
        try
        {
            var result = await ReviewService.DeleteAsync(review.Id);
            if (!result.IsSuccess)
            {
                _deleteError = FirstError(result, "The review could not be deleted.");
                return;
            }

            // ! by id, a reload while the dialog was open replaced the objects of the list
            _reviews?.RemoveAll(r => r.Id == review.Id);
            _switches.Remove(review.Id);
            _totalCount = Math.Max(0, _totalCount - 1);
            _reviewToDelete = null;
            ShowMessage($"The review of {review.AuthorName} is deleted.", isError: false);
        }
        finally
        {
            _isDeleting = false;
        }
    }

    private void ShowMessage(string message, bool isError)
    {
        _message = message;
        _messageIsError = isError;
    }

    // eg 12 May 2026, the admin pages are in english
    private static string FormatDate(DateTime publishedAt)
        => publishedAt.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>
    /// message of the server, or the fallback when there is none
    /// </summary>
    private static string FirstError(Ardalis.Result.IResult result, string fallback)
        => result.Errors.FirstOrDefault(error => !string.IsNullOrWhiteSpace(error)) ?? fallback;
}

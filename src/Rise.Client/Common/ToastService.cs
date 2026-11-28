namespace Rise.Client.Common;

/// <summary>
/// one short message in the toast stack
/// </summary>
public sealed record Toast(Guid Id, string Message, FeedbackKind Kind);

/// <summary>
/// short messages after an action, eg "Amenity saved", shown by the ToastHost of the layout
/// </summary>
/// <example>
/// <code>
/// Toasts.Success("Amenity saved.");
/// if (!Toasts.FromResult(result, "Amenity saved.", "The amenity could not be saved.")) return;
/// </code>
/// </example>
public class ToastService
{
    // more would cover the page on a phone, the oldest makes room for a new one
    private const int MaxVisible = 3;

    private readonly List<Toast> _items = [];

    /// <summary>
    /// raised when a toast comes or goes, the host renders again
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// the toasts on screen, oldest first
    /// </summary>
    public IReadOnlyList<Toast> Items => _items;

    /// <summary>
    /// how long a success stays on screen
    /// </summary>
    public TimeSpan SuccessDuration { get; set; } = TimeSpan.FromSeconds(4);

    /// <summary>
    /// how long an error stays on screen, longer so there is time to read it
    /// </summary>
    public TimeSpan ErrorDuration { get; set; } = TimeSpan.FromSeconds(8);

    /// <summary>
    /// shows a message that an action worked
    /// </summary>
    public void Success(string message) => Show(message, FeedbackKind.Success);

    /// <summary>
    /// shows a message that an action failed
    /// </summary>
    public void Error(string message) => Show(message, FeedbackKind.Error);

    /// <summary>
    /// the success text when the result is a success, else the message of the server or the fallback
    /// </summary>
    /// <returns>true when the result is a success</returns>
    public bool FromResult(Ardalis.Result.IResult result, string success, string fallback)
    {
        var isSuccess = result.Status is ResultStatus.Ok or ResultStatus.Created or ResultStatus.NoContent;

        if (isSuccess)
            Success(success);
        else
            Error(result.FirstError(fallback));

        return isSuccess;
    }

    /// <summary>
    /// removes a toast, eg with its close btn
    /// </summary>
    public void Dismiss(Guid id)
    {
        if (_items.RemoveAll(toast => toast.Id == id) > 0)
            Changed?.Invoke();
    }

    private void Show(string message, FeedbackKind kind)
    {
        var toast = new Toast(Guid.NewGuid(), message, kind);
        _items.Add(toast);

        if (_items.Count > MaxVisible)
            _items.RemoveAt(0);

        Changed?.Invoke();
        _ = DismissLaterAsync(toast.Id, kind == FeedbackKind.Error ? ErrorDuration : SuccessDuration);
    }

    private async Task DismissLaterAsync(Guid id, TimeSpan delay)
    {
        await Task.Delay(delay);
        Dismiss(id);
    }
}

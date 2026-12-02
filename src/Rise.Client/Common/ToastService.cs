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

    // auto close of each toast on screen, cancelled when it goes earlier
    private readonly Dictionary<Guid, CancellationTokenSource> _timers = [];

    // ! the timers end outside the render of a page, eg on another thread in the tests
    private readonly Lock _lock = new();

    /// <summary>
    /// raised when a toast comes or goes, the host renders again
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// a copy of the toasts on screen, oldest first, safe to loop over while a toast closes
    /// </summary>
    public IReadOnlyList<Toast> Items
    {
        get
        {
            lock (_lock)
                return _items.ToArray();
        }
    }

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
        bool removed;
        lock (_lock)
        {
            removed = _items.RemoveAll(toast => toast.Id == id) > 0;
            StopTimer(id);
        }

        if (removed)
            Changed?.Invoke();
    }

    private void Show(string message, FeedbackKind kind)
    {
        // * a blank toast shows nothing but would push a real one out
        if (string.IsNullOrWhiteSpace(message))
            return;

        var toast = new Toast(Guid.NewGuid(), message, kind);
        var timer = new CancellationTokenSource();

        lock (_lock)
        {
            _items.Add(toast);
            _timers[toast.Id] = timer;

            if (_items.Count > MaxVisible)
            {
                StopTimer(_items[0].Id);
                _items.RemoveAt(0);
            }
        }

        Changed?.Invoke();
        _ = DismissLaterAsync(toast.Id, kind == FeedbackKind.Error ? ErrorDuration : SuccessDuration, timer.Token);
    }

    private async Task DismissLaterAsync(Guid id, TimeSpan delay, CancellationToken token)
    {
        try
        {
            await Task.Delay(delay, token);
        }
        catch (OperationCanceledException)
        {
            // closed or pushed out before, nothing left to do
            return;
        }

        Dismiss(id);
    }

    // call inside the lock
    private void StopTimer(Guid id)
    {
        if (!_timers.Remove(id, out var timer))
            return;

        timer.Cancel();
        timer.Dispose();
    }
}

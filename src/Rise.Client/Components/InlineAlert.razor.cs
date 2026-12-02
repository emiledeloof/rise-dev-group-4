using Microsoft.AspNetCore.Components;
using Rise.Client.Common;

namespace Rise.Client.Components;

/// <summary>
/// shared message card, use it instead of writing bulma notifications by hand
/// </summary>
/// <example>
/// <code>
/// &lt;InlineAlert Message="_formError" /&gt;
/// &lt;InlineAlert Message="Your password has been changed." Kind="FeedbackKind.Success" /&gt;
/// &lt;InlineAlert Message="Please correct the fields."&gt;&lt;ValidationSummary /&gt;&lt;/InlineAlert&gt;
/// </code>
/// </example>
public partial class InlineAlert
{
    /// <summary>
    /// text of the message, nothing is rendered while it is null or empty
    /// </summary>
    [Parameter] public string? Message { get; set; }

    /// <summary>
    /// color and icon, error by default
    /// </summary>
    [Parameter] public FeedbackKind Kind { get; set; } = FeedbackKind.Error;

    /// <summary>
    /// when set a close btn is shown, eg for the toasts
    /// </summary>
    [Parameter] public EventCallback OnClose { get; set; }

    /// <summary>
    /// shown under the message, eg the ValidationSummary of a form
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string KindClass => Kind == FeedbackKind.Success ? "is-success" : "is-error";

    private string Icon => Kind == FeedbackKind.Success ? "fa-check" : "fa-exclamation";

    // * an error is read out at once by screen readers, a success when they are idle
    private string Role => Kind == FeedbackKind.Success ? "status" : "alert";
}

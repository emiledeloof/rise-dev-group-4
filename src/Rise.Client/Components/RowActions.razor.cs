using Microsoft.AspNetCore.Components;

namespace Rise.Client.Components;

/// <summary>
/// shared edit and delete btns of the admin tables, delete asks a second time with confirm delete and cancel
/// </summary>
/// <example>
/// <code>
/// &lt;RowActions Name="@rate.Name" OnEdit="() =&gt; OpenEditForm(rate)" OnDelete="() =&gt; DeleteAsync(rate)" /&gt;
/// &lt;RowActions Name="@template.Name" EditHref="/admin/email-templates/x/edit" /&gt;
/// </code>
/// </example>
public partial class RowActions
{
    // true after the first click on delete
    private bool _isConfirming;

    // true while OnDelete runs, blocks a second confirm on a double click
    private bool _isDeleting;

    /// <summary>
    /// name of the row, used in the aria labels, eg Edit Standard
    /// </summary>
    [Parameter] public string? Name { get; set; }

    /// <summary>
    /// called on edit, no edit btn without it or <see cref="EditHref"/>
    /// </summary>
    [Parameter] public EventCallback OnEdit { get; set; }

    /// <summary>
    /// renders the edit btn as a link to this url
    /// </summary>
    [Parameter] public string? EditHref { get; set; }

    /// <summary>
    /// called after confirm delete, no delete btn without it
    /// </summary>
    [Parameter] public EventCallback OnDelete { get; set; }

    /// <summary>
    /// called on the first click on delete, returns false to stay, eg unsaved changes the admin keeps
    /// </summary>
    [Parameter] public Func<Task<bool>>? OnAskDelete { get; set; }

    /// <summary>
    /// greys out delete, eg a policy still used by a rate
    /// </summary>
    [Parameter] public bool IsDeleteDisabled { get; set; }

    /// <summary>
    /// hovercard of delete, eg why it is disabled
    /// </summary>
    [Parameter] public string? DeleteDisabledTitle { get; set; }

    /// <summary>
    /// an api call of the row is running, the btns are blocked and confirm shows a spinner
    /// </summary>
    [Parameter] public bool IsBusy { get; set; }

    private string? AriaLabel(string action) => string.IsNullOrWhiteSpace(Name) ? null : $"{action} {Name}";

    private async Task AskAsync()
    {
        if (OnAskDelete is not null && !await OnAskDelete())
            return;

        _isConfirming = true;
    }

    private void Cancel() => _isConfirming = false;

    private async Task ConfirmAsync()
    {
        if (_isDeleting)
            return;

        _isDeleting = true;
        try
        {
            await OnDelete.InvokeAsync();
        }
        finally
        {
            // back to edit and delete, eg the server refused and the row stays
            _isConfirming = false;
            _isDeleting = false;
        }
    }
}

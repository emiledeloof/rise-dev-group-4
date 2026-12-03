using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.Contact;

namespace Rise.Client.Contact;

/// <summary>
/// Admin page displaying incoming guest contact requests with read status and permanent deletion.
/// </summary>
public partial class ContactRequests : ComponentBase
{
    private IReadOnlyList<ContactRequestDto.Index>? _requests;
    private bool _loadFailed;

    private int? _markingReadId;
    private int? _confirmDeleteId;
    private bool _isDeleting;

    [Inject] public required IContactAdminService ContactAdminService { get; set; }

    /// <summary>
    /// feedback after a request was marked as read or deleted
    /// </summary>
    [Inject] public required ToastService Toasts { get; set; }

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        var result = await ContactAdminService.GetIndexAsync();
        _loadFailed = !result.IsSuccess;

        if (_loadFailed)
        {
            _requests = [];
            return;
        }

        _requests = result.Value.ContactRequests;
    }

    private async Task MarkAsReadAsync(ContactRequestDto.Index request)
    {
        _markingReadId = request.Id;

        try
        {
            var result = await ContactAdminService.MarkAsReadAsync(request.Id);

            if (!result.IsSuccess)
            {
                Toasts.Error(result.FirstError("The contact request could not be marked as read."));
                return;
            }

            await LoadAsync();
        }
        finally
        {
            _markingReadId = null;
        }
    }

    private void AskDelete(ContactRequestDto.Index request)
    {
        _confirmDeleteId = request.Id;
    }

    private void CancelDelete() => _confirmDeleteId = null;

    private async Task DeleteAsync(ContactRequestDto.Index request)
    {
        _isDeleting = true;

        try
        {
            var result = await ContactAdminService.DeleteAsync(request.Id);
            _confirmDeleteId = null;

            if (Toasts.FromResult(result, "Contact request deleted.", "The contact request could not be deleted."))
                await LoadAsync();
        }
        finally
        {
            _isDeleting = false;
        }
    }
}

using Microsoft.AspNetCore.Components;
using Rise.Shared.Contact;

namespace Rise.Client.Contact;

/// <summary>
/// Admin page displaying incoming guest contact requests with read status and permanent deletion.
/// </summary>
public partial class ContactRequests : ComponentBase
{
    private IReadOnlyList<ContactRequestDto.Index>? _requests;
    private bool _loadFailed;

    private string? _message;
    private bool _messageIsError;

    private int? _markingReadId;
    private int? _confirmDeleteId;
    private bool _isDeleting;

    [Inject] public required IContactAdminService ContactAdminService { get; set; }

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        var result = await ContactAdminService.GetIndexAsync();
        _loadFailed = !result.IsSuccess;

        if (_loadFailed)
        {
            ShowMessage("The contact requests could not be loaded.", isError: true);
            _requests = [];
            return;
        }

        _requests = result.Value.ContactRequests;
    }

    private async Task MarkAsReadAsync(ContactRequestDto.Index request)
    {
        _message = null;
        _markingReadId = request.Id;

        try
        {
            var result = await ContactAdminService.MarkAsReadAsync(request.Id);

            if (!result.IsSuccess)
            {
                ShowMessage(FirstError(result, "The contact request could not be marked as read."), isError: true);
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
        _message = null;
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

            if (!result.IsSuccess)
            {
                ShowMessage(FirstError(result, "The contact request could not be deleted."), isError: true);
                return;
            }

            ShowMessage("Contact request deleted.", isError: false);
            await LoadAsync();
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

    private static string FirstError(Ardalis.Result.IResult result, string fallback)
        => result.Errors.FirstOrDefault(error => !string.IsNullOrWhiteSpace(error))
           ?? result.ValidationErrors.Select(error => error.ErrorMessage).FirstOrDefault(message => !string.IsNullOrWhiteSpace(message))
           ?? fallback;
}

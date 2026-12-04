using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Rise.Client.Common;
using Rise.Client.Components;
using Rise.Shared.SocialLinks;

namespace Rise.Client.SocialLinks;

/// <summary>
/// social media part of the content manager: the links of the footer, each with a name, a link and a logo
/// </summary>
public partial class SocialLinksManager : ComponentBase
{
    [Inject] public required ISocialLinkService SocialLinkService { get; set; }

    [Inject] public required ToastService Toasts { get; set; }

    // null while loading
    private IReadOnlyList<SocialLinkDto.Index>? _links;
    private bool _loadFailed;

    // create or edit model, null when the form is closed
    private SocialLinkRequest.Form? _formModel;
    private EditContext? _editContext;
    // msgs of the server under their field, eg a name another link already uses
    private ValidationMessageStore? _serverErrors;
    private string? _formSnapshot;
    private string? _formError;
    private bool _isSaving;

    // name of the preview, follows every key typed, the model only gets it when the input loses the focus
    private string? _previewName;

    private string PreviewName => _previewName ?? _formModel?.Name ?? string.Empty;

    private UnsavedChangesGuard _guard = default!;

    // the form differs from what it was when it opened
    private bool IsDirty => _formModel is not null && Snapshot(_formModel) != _formSnapshot;

    // the footer is full, the server refuses a new link too
    private bool IsFull => _links is not null && _links.Count >= SocialLinkRequest.MaxLinks;

    private bool CanAdd => _links is not null && !_loadFailed && !IsFull;

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        var result = await SocialLinkService.GetIndexAsync();
        _loadFailed = !result.IsSuccess;
        _links = result.IsSuccess ? result.Value.Links : [];
    }

    private Task OpenCreateFormAsync() => OpenFormAsync(new SocialLinkRequest.Create());

    private Task OpenEditFormAsync(SocialLinkDto.Index link)
        // * a copy, typing in the form does not change the table before the save
        => OpenFormAsync(new SocialLinkRequest.Edit
        {
            SocialLinkId = link.Id,
            Name = link.Name,
            Url = link.Url,
            LogoUrl = link.LogoUrl,
        });

    private async Task OpenFormAsync(SocialLinkRequest.Form form)
    {
        if (!await _guard.ConfirmDiscardAsync())
            return;

        _formError = null;
        _formModel = form;
        _formSnapshot = Snapshot(form);
        _previewName = null;
        _editContext = new EditContext(form);
        _serverErrors = new ValidationMessageStore(_editContext);

        // ! subscribed before the fluent validator, so an old msg of the server never blocks a new submit
        _editContext.OnValidationRequested += (_, _) => _serverErrors.Clear();
        // the msg of the server goes as soon as the admin changes that field
        _editContext.OnFieldChanged += (_, e) => _serverErrors.Clear(e.FieldIdentifier);
    }

    private async Task CancelFormAsync()
    {
        if (await _guard.ConfirmDiscardAsync())
            CloseForm();
    }

    private void CloseForm()
    {
        _formModel = null;
        _editContext = null;
        _serverErrors = null;
        _formSnapshot = null;
        _formError = null;
    }

    private void OnNameInput(ChangeEventArgs e) => _previewName = e.Value?.ToString();

    // the logo comes from the media picker, not from an input, so the validator is told by hand
    private void SetLogo(string? url)
    {
        if (_formModel is null || _editContext is null)
            return;

        _formModel.LogoUrl = url ?? string.Empty;
        _editContext.NotifyFieldChanged(FieldIdentifier.Create(() => _formModel.LogoUrl));
    }

    /// <summary>
    /// only called when the validator accepts the form, the server checks the name, the logo and the limit
    /// </summary>
    private async Task SaveAsync()
    {
        if (_formModel is null || _editContext is null || _serverErrors is null || _isSaving)
            return;

        _isSaving = true;
        _formError = null;

        try
        {
            Ardalis.Result.IResult result = _formModel switch
            {
                SocialLinkRequest.Edit edit => await SocialLinkService.EditAsync(edit),
                SocialLinkRequest.Create create => await SocialLinkService.CreateAsync(create),
                _ => throw new InvalidOperationException("The form has no model."),
            };

            if (result.Status == ResultStatus.Ok)
            {
                var name = _formModel.Name.Trim();
                CloseForm();
                Toasts.Success($"Social media link '{name}' saved.");
                await LoadAsync();
                return;
            }

            // * the form stays open so the admin can fix it
            if (result.Status == ResultStatus.Invalid)
            {
                ShowServerErrors(result.ValidationErrors);
                return;
            }

            if (result.Status == ResultStatus.NotFound)
            {
                _formError = "This link no longer exists, it may have been deleted meanwhile. Cancel to see the current links.";
                await LoadAsync();
                return;
            }

            _formError = result.FirstError("The link could not be saved, please try again.");
        }
        finally
        {
            _isSaving = false;
        }
    }

    // each msg under its field, a rule of the whole form (eg the footer is full) in the alert of the form
    private void ShowServerErrors(IEnumerable<ValidationError> errors)
    {
        var general = new List<string>();
        foreach (var error in errors)
        {
            if (error.Identifier is nameof(SocialLinkRequest.Form.Name) or nameof(SocialLinkRequest.Form.Url) or nameof(SocialLinkRequest.Form.LogoUrl))
                _serverErrors!.Add(new FieldIdentifier(_formModel!, error.Identifier), error.ErrorMessage);
            else
                general.Add(error.ErrorMessage);
        }

        _editContext!.NotifyValidationStateChanged();
        _formError = general.Count > 0 ? string.Join(" ", general) : "Please correct the highlighted fields.";
    }

    // first click on delete, unsaved changes in the form are confirmed first
    private async Task<bool> AskDeleteAsync()
    {
        if (!await _guard.ConfirmDiscardAsync())
            return false;

        CloseForm();
        return true;
    }

    private async Task DeleteAsync(SocialLinkDto.Index link)
    {
        var result = await SocialLinkService.DeleteAsync(link.Id);

        if (Toasts.FromResult(result, $"Social media link '{link.Name}' deleted.", "The link could not be deleted, please try again."))
        {
            await LoadAsync();
            return;
        }

        // already deleted by someone else, the list shows the truth again
        if (result.Status == ResultStatus.NotFound)
            await LoadAsync();
    }

    // json of the form, compared to know if the admin changed something
    private static string Snapshot(SocialLinkRequest.Form form) => JsonSerializer.Serialize(form, form.GetType());
}

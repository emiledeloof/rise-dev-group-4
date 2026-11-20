using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Rise.Client.Components;
using Rise.Shared.Email;

namespace Rise.Client.Email;

public partial class EmailTemplateEdit : ComponentBase, IDisposable
{
    [Parameter]
    public string Key { get; set; } = string.Empty;

    [Inject] public required IEmailTemplateService TemplateService { get; set; }
    [Inject] public required NavigationManager Navigation { get; set; }
    [Inject] public required IJSRuntime JS { get; set; }

    private EmailTemplateDto? _template;
    private EmailTemplateRequest.Edit _model = new();
    private string? _initialSubject;
    private string? _initialBody;
    private bool _loading = true;
    private bool _saving;
    private string? _loadError;
    private string? _saveError;
    private string? _successMessage;
    private string? _copiedTag;
    private CancellationTokenSource? _copyCts;
    private UnsavedChangesGuard _guard = default!;

    private bool IsDirty =>
        _template is not null &&
        (_model.Subject != _initialSubject || _model.Body != _initialBody);

    protected override async Task OnInitializedAsync()
    {
        await LoadTemplateAsync();
    }

    private async Task LoadTemplateAsync()
    {
        _loading = true;
        _loadError = null;

        var result = await TemplateService.GetByKeyAsync(Key);
        if (result.IsSuccess && result.Value is not null)
        {
            _template = result.Value;
            _initialSubject = _template.Subject;
            _initialBody = _template.Body;
            _model = new EmailTemplateRequest.Edit
            {
                Id = _template.Id,
                Subject = _template.Subject,
                Body = _template.Body
            };
        }
        else
        {
            _loadError = result.Errors?.FirstOrDefault() ?? "Email template not found.";
        }

        _loading = false;
    }

    private async Task HandleSubmit()
    {
        _saving = true;
        _saveError = null;
        _successMessage = null;

        var result = await TemplateService.EditAsync(_model);
        if (result.IsSuccess)
        {
            _successMessage = "Email template saved successfully!";
            _initialSubject = _model.Subject;
            _initialBody = _model.Body;
            if (_template is not null)
            {
                _template.Subject = _model.Subject;
                _template.Body = _model.Body;
            }
        }
        else
        {
            _saveError = result.Errors?.FirstOrDefault() ?? "Failed to save email template.";
        }

        _saving = false;
    }

    private async Task CopyTag(string tag)
    {
        _copyCts?.Cancel();
        _copyCts?.Dispose();
        _copyCts = new CancellationTokenSource();

        _copiedTag = tag;
        try
        {
            await JS.InvokeVoidAsync("navigator.clipboard.writeText", tag);
        }
        catch
        {
            // Fallback gracefully if clipboard API not permitted
        }

        try
        {
            await Task.Delay(2000, _copyCts.Token);
            _copiedTag = null;
            await InvokeAsync(StateHasChanged);
        }
        catch (OperationCanceledException)
        {
            // Expected when a new tag is copied before the previous timer elapses
        }
    }

    public void Dispose()
    {
        _copyCts?.Cancel();
        _copyCts?.Dispose();
        _copyCts = null;
    }
}

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;
using Rise.Client.Common;
using Rise.Client.Components;
using Rise.Shared.Common;
using Rise.Shared.Email;
using Rise.Shared.Identity;

namespace Rise.Client.Email;

public partial class EmailTemplateEdit : ComponentBase, IDisposable
{
    [Parameter]
    public string Key { get; set; } = string.Empty;

    [Inject] public required IEmailTemplateService TemplateService { get; set; }
    [Inject] public required NavigationManager Navigation { get; set; }
    [Inject] public required IJSRuntime JS { get; set; }
    [Inject] public required AuthenticationStateProvider AuthenticationState { get; set; }
    [Inject] public required ToastService Toasts { get; set; }

    private EmailTemplateDto? _template;
    private string _selectedLanguage = Languages.Default;
    private EmailTemplateRequest.Edit _model = new();
    private string? _initialSubject;
    private string? _initialBody;
    private bool _loading = true;
    private bool _saving;
    private string? _loadError;
    private string? _saveError;
    private string? _copiedTag;
    private CancellationTokenSource? _copyCts;
    private UnsavedChangesGuard _guard = default!;
    private EmailTemplateRequest.SendTest? _testModel;
    private string? _testBookingNumber;
    private string? _testRecipient;
    private bool _testDefaultsLoaded;
    private bool _sendingTest;
    private string? _testError;
    private bool _confirmTranslate;
    private bool _translating;
    private string? _translateError;

    private enum EditorMode { Edit, Html, Preview }

    private EditorMode _mode = EditorMode.Edit;

    // the visual editor only gets the body, the head and body styles of the template stay as they are
    private string BodyContent => EmailHtmlDocument.GetBody(_model.Body);

    private void SetBodyContent(string body) => _model.Body = EmailHtmlDocument.SetBody(_model.Body, body);

    private string PreviewHtml =>
        (_template?.Placeholders ?? []).Aggregate(_model.Body ?? string.Empty,
            (html, placeholder) => html.Replace(placeholder.Tag, placeholder.Example));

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

        var result = await TemplateService.GetByKeyAsync(Key, _selectedLanguage);
        if (result.IsSuccess && result.Value is not null)
        {
            _template = result.Value;
            _initialSubject = _template.Subject;
            _initialBody = _template.Body;
            _model = new EmailTemplateRequest.Edit
            {
                Id = _template.Id,
                Language = _selectedLanguage,
                Subject = _template.Subject,
                Body = _template.Body
            };
        }
        else
        {
            _loadError = result.FirstError("Email template not found.");
        }

        _loading = false;
    }

    private async Task SelectLanguageAsync(string language)
    {
        // the buttons are disabled while dirty, the check keeps an edit from being thrown away anyway
        if (language == _selectedLanguage || IsDirty)
            return;

        _selectedLanguage = language;
        _saveError = null;
        await LoadTemplateAsync();
    }

    private async Task HandleSubmit()
    {
        _saving = true;
        _saveError = null;

        var result = await TemplateService.EditAsync(_model);
        if (result.IsSuccess)
        {
            Toasts.Success("Email template saved successfully!");
            _initialSubject = _model.Subject;
            _initialBody = _model.Body;
            if (_template is not null)
            {
                _template.Subject = _model.Subject;
                _template.Body = _model.Body;
                _template.IsFallback = false;
            }
        }
        else
        {
            _saveError = result.FirstError("Failed to save email template.");
        }

        _saving = false;
    }

    private async Task OpenTestDialog()
    {
        // the defaults are loaded once, what the admin typed last stays for the next test
        if (!_testDefaultsLoaded)
        {
            var defaults = await TemplateService.GetTestDefaultsAsync();
            _testBookingNumber = defaults.IsSuccess ? defaults.Value?.BookingNumber : null;
            var state = await AuthenticationState.GetAuthenticationStateAsync();
            _testRecipient = state.User.GetEmail();
            _testDefaultsLoaded = true;
        }

        _testError = null;
        _testModel = new EmailTemplateRequest.SendTest
        {
            Key = Key,
            Language = _selectedLanguage,
            BookingNumber = _testBookingNumber ?? string.Empty,
            RecipientEmail = _testRecipient ?? string.Empty
        };
    }

    private void CloseTestDialog()
    {
        _testModel = null;
        _testError = null;
    }

    private async Task SendTestAsync()
    {
        if (_testModel is null)
            return;

        _sendingTest = true;
        _testError = null;
        _saveError = null;

        var result = await TemplateService.SendTestAsync(_testModel);
        _sendingTest = false;

        _testBookingNumber = _testModel.BookingNumber;
        _testRecipient = _testModel.RecipientEmail;

        if (result.IsSuccess)
        {
            Toasts.Success($"Test email sent to {_testModel.RecipientEmail}.");
            _testModel = null;
        }
        else
        {
            _testError = result.FirstError("The test email could not be sent.");
        }
    }

    private IEnumerable<string> OtherLanguageNames =>
        Languages.Supported.Where(l => l != _selectedLanguage).Select(l => Languages.Names[l]);

    private void OpenTranslateDialog()
    {
        _translateError = null;
        _confirmTranslate = true;
    }

    private void CloseTranslateDialog()
    {
        // the request keeps running on the server, closing while it runs would hide its outcome
        if (_translating)
            return;

        _confirmTranslate = false;
        _translateError = null;
    }

    private async Task TranslateAsync()
    {
        if (_template is null || _translating)
            return;

        _translating = true;
        _translateError = null;

        var result = await TemplateService.TranslateAsync(new EmailTemplateRequest.Translate
        {
            Id = _template.Id,
            Language = _selectedLanguage
        });
        _translating = false;

        if (result.IsSuccess)
        {
            Toasts.Success($"Translated into {string.Join(", ", OtherLanguageNames)}.");
            _confirmTranslate = false;
        }
        else
        {
            // ! the server saves nothing when a translation fails, the texts of the other languages are unchanged
            _translateError = result.FirstError("The translation failed, no text was changed.");
        }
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

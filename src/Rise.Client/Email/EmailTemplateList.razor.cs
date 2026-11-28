using Microsoft.AspNetCore.Components;
using Rise.Client.Common;
using Rise.Shared.Email;

namespace Rise.Client.Email;

public partial class EmailTemplateList : ComponentBase
{
    [Inject] public required IEmailTemplateService TemplateService { get; set; }
    [Inject] public required NavigationManager Navigation { get; set; }

    private IEnumerable<EmailTemplateSummaryDto>? _templates;
    private bool _loading = true;
    private string? _errorMessage;

    protected override async Task OnInitializedAsync()
    {
        var result = await TemplateService.GetAllAsync();
        if (result.IsSuccess)
        {
            _templates = result.Value;
        }
        else
        {
            _errorMessage = result.FirstError("Failed to load email templates.");
        }

        _loading = false;
    }
}

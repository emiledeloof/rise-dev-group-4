using Rise.Shared.Email;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.EmailTemplates;

public class Detail(IEmailTemplateService templateService) : EndpointWithoutRequest<Result<EmailTemplateDto>>
{
    public override void Configure()
    {
        Get("/api/email-templates/{key}");
        Roles(AppRoles.Administrator);
    }

    public override Task<Result<EmailTemplateDto>> ExecuteAsync(CancellationToken ct)
    {
        var key = Route<string>("key") ?? string.Empty;
        return templateService.GetByKeyAsync(key, ct);
    }
}

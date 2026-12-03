using Rise.Shared.Email;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.EmailTemplates;

public class Detail(IEmailTemplateService templateService) : Endpoint<EmailTemplateRequest.GetByKey, Result<EmailTemplateDto>>
{
    public override void Configure()
    {
        Get("/api/email-templates/{key}");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<EmailTemplateDto>> ExecuteAsync(EmailTemplateRequest.GetByKey req, CancellationToken ct)
        => templateService.GetByKeyAsync(req.Key, req.Language, ct);
}

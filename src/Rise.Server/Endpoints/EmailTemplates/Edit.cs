using Rise.Shared.Email;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.EmailTemplates;

public class Edit(IEmailTemplateService templateService) : Endpoint<EmailTemplateRequest.Edit, Result>
{
    public override void Configure()
    {
        Put("/api/email-templates");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result> ExecuteAsync(EmailTemplateRequest.Edit req, CancellationToken ct)
        => templateService.EditAsync(req, ct);
}

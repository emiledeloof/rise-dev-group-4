using Rise.Shared.Email;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.EmailTemplates;

public class Translate(IEmailTemplateService templateService) : Endpoint<EmailTemplateRequest.Translate, Result<IEnumerable<string>>>
{
    public override void Configure()
    {
        Post("/api/email-templates/{id}/translate");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<IEnumerable<string>>> ExecuteAsync(EmailTemplateRequest.Translate req, CancellationToken ct)
        => templateService.TranslateAsync(req, ct);
}

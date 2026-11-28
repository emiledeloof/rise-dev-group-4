using Rise.Shared.Email;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.EmailTemplates;

public class SendTest(IEmailTemplateService templateService) : Endpoint<EmailTemplateRequest.SendTest, Result>
{
    public override void Configure()
    {
        Post("/api/email-templates/{key}/test-email");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result> ExecuteAsync(EmailTemplateRequest.SendTest req, CancellationToken ct)
        => templateService.SendTestAsync(req, ct);
}

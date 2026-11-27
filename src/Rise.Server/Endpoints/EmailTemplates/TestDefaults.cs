using Rise.Shared.Email;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.EmailTemplates;

public class TestDefaults(IEmailTemplateService templateService) : EndpointWithoutRequest<Result<EmailTemplateTestDefaultsDto>>
{
    public override void Configure()
    {
        // a literal segment wins over /api/email-templates/{key}
        Get("/api/email-templates/test-defaults");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<EmailTemplateTestDefaultsDto>> ExecuteAsync(CancellationToken ct)
        => templateService.GetTestDefaultsAsync(ct);
}

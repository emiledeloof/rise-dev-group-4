using Rise.Shared.Email;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.EmailTemplates;

public class Index(IEmailTemplateService templateService) : EndpointWithoutRequest<Result<IEnumerable<EmailTemplateSummaryDto>>>
{
    public override void Configure()
    {
        Get("/api/email-templates");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override Task<Result<IEnumerable<EmailTemplateSummaryDto>>> ExecuteAsync(CancellationToken ct)
        => templateService.GetAllAsync(ct);
}

namespace Rise.Shared.Email;

public interface IEmailTemplateService
{
    Task<Result<IEnumerable<EmailTemplateSummaryDto>>> GetAllAsync(CancellationToken ct = default);
    Task<Result<EmailTemplateDto>> GetByKeyAsync(string key, CancellationToken ct = default);
    Task<Result> EditAsync(EmailTemplateRequest.Edit request, CancellationToken ct = default);
}

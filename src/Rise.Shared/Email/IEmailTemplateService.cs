namespace Rise.Shared.Email;

public interface IEmailTemplateService
{
    Task<Result<IEnumerable<EmailTemplateSummaryDto>>> GetAllAsync(CancellationToken ct = default);
    /// <summary>
    /// the template in the asked language, the English version with <see cref="EmailTemplateDto.IsFallback"/> when it has none
    /// </summary>
    Task<Result<EmailTemplateDto>> GetByKeyAsync(string key, string language, CancellationToken ct = default);
    Task<Result> EditAsync(EmailTemplateRequest.Edit request, CancellationToken ct = default);
    Task<Result<EmailTemplateTestDefaultsDto>> GetTestDefaultsAsync(CancellationToken ct = default);
    Task<Result> SendTestAsync(EmailTemplateRequest.SendTest request, CancellationToken ct = default);
    /// <summary>
    /// translates the saved version of one language into all other languages and saves them, the codes of the languages written
    /// nothing is saved when one translation fails
    /// </summary>
    Task<Result<IEnumerable<string>>> TranslateAsync(EmailTemplateRequest.Translate request, CancellationToken ct = default);
}

using Microsoft.EntityFrameworkCore;
using Rise.Persistence;
using Rise.Shared.Email;

namespace Rise.Services.Email;

public class EmailTemplateService(ApplicationDbContext dbContext) : IEmailTemplateService
{
    public async Task<Result<IEnumerable<EmailTemplateSummaryDto>>> GetAllAsync(CancellationToken ct = default)
    {
        var templates = await dbContext.EmailTemplates
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new EmailTemplateSummaryDto
            {
                Id = t.Id,
                Key = t.Key,
                Name = t.Name,
                Description = t.Description,
                Subject = t.Subject
            })
            .ToListAsync(ct);

        return Result.Success<IEnumerable<EmailTemplateSummaryDto>>(templates);
    }

    public async Task<Result<EmailTemplateDto>> GetByKeyAsync(string key, CancellationToken ct = default)
    {
        var template = await dbContext.EmailTemplates
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Key == key, ct);

        if (template is null)
            return Result.NotFound($"Email template with key '{key}' was not found.");

        var placeholders = key switch
        {
            EmailTemplateKeys.BookingConfirmation => BookingConfirmationPlaceholders.All.ToList(),
            EmailTemplateKeys.RefundDecision => RefundDecisionPlaceholders.All.ToList(),
            EmailTemplateKeys.BookingCancellation => BookingCancellationPlaceholders.All.ToList(),
            _ => new List<EmailPlaceholderDto>()
        };

        var dto = new EmailTemplateDto
        {
            Id = template.Id,
            Key = template.Key,
            Name = template.Name,
            Subject = template.Subject,
            Body = template.Body,
            Description = template.Description,
            Placeholders = placeholders
        };

        return Result.Success(dto);
    }

    public async Task<Result> EditAsync(EmailTemplateRequest.Edit request, CancellationToken ct = default)
    {
        var template = await dbContext.EmailTemplates
            .FirstOrDefaultAsync(t => t.Id == request.Id, ct);

        if (template is null)
            return Result.NotFound($"Email template with id {request.Id} was not found.");

        template.Update(request.Subject, request.Body);
        await dbContext.SaveChangesAsync(ct);

        return Result.Success();
    }
}

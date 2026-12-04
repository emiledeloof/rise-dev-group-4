using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rise.Domain.Common;
using Rise.Persistence;
using Rise.Shared.Email;

namespace Rise.Services.Email;

public class EmailTemplateService(
    ApplicationDbContext dbContext,
    StoredEmailTemplateRenderer renderer,
    IEmailSender emailSender,
    IEnumerable<IBookingEmailValues> emailValues,
    IOptions<EmailOptions> emailOptions) : IEmailTemplateService
{
    public const string TestSubjectPrefix = "[TEST] ";

    // the admin waits for the answer, a mail server that hangs must not hold the dialog up
    private static readonly TimeSpan TestEmailTimeout = TimeSpan.FromSeconds(10);

    public async Task<Result<IEnumerable<EmailTemplateSummaryDto>>> GetAllAsync(CancellationToken ct = default)
    {
        var templates = await dbContext.EmailTemplates
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .ToListAsync(ct);

        // the list shows the English subject, every template has it
        return Result.Success<IEnumerable<EmailTemplateSummaryDto>>(templates.Select(t => new EmailTemplateSummaryDto
        {
            Id = t.Id,
            Key = t.Key,
            Name = t.Name,
            Description = t.Description,
            Subject = t.TranslationIn(Language.Default).Subject
        }).ToList());
    }

    public async Task<Result<EmailTemplateDto>> GetByKeyAsync(string key, string language, CancellationToken ct = default)
    {
        var code = language?.Trim().ToLowerInvariant();
        if (code is null || !Language.Supported.Contains(code))
            return Result.Invalid(new ValidationError(nameof(language), $"Unsupported language '{language}'."));

        var template = await dbContext.EmailTemplates
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Key == key, ct);

        if (template is null)
            return Result.NotFound($"Email template with key '{key}' was not found.");

        var placeholders = key switch
        {
            EmailTemplateKeys.BookingConfirmation or EmailTemplateKeys.BookingConfirmationPayOnSite => BookingConfirmationPlaceholders.All.ToList(),
            EmailTemplateKeys.RefundDecision => RefundDecisionPlaceholders.All.ToList(),
            EmailTemplateKeys.BookingCancellation => BookingCancellationPlaceholders.All.ToList(),
            EmailTemplateKeys.PaymentLink => PaymentLinkPlaceholders.All.ToList(),
            EmailTemplateKeys.ReviewRequest => ReviewRequestPlaceholders.All.ToList(),
            _ => new List<EmailPlaceholderDto>()
        };

        // a language without its own version shows the English one, saving it creates the version
        var translation = template.TranslationIn(code);

        var dto = new EmailTemplateDto
        {
            Id = template.Id,
            Key = template.Key,
            Name = template.Name,
            Language = code,
            IsFallback = translation.Language != code,
            Subject = translation.Subject,
            Body = translation.Body,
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

        // ! the button is the only way from the review e-mail to the review form, the e-mail is useless without it
        if (template.Key == EmailTemplateKeys.ReviewRequest && !request.Body.Contains(ReviewRequestPlaceholders.ReviewLink, StringComparison.Ordinal))
            return Result.Invalid(new ValidationError(nameof(request.Body),
                $"Keep the placeholder {ReviewRequestPlaceholders.ReviewLink} in the email, it is the link to the review form."));

        template.SetTranslation(request.Language, request.Subject, request.Body);
        await dbContext.SaveChangesAsync(ct);

        return Result.Success();
    }

    public async Task<Result<EmailTemplateTestDefaultsDto>> GetTestDefaultsAsync(CancellationToken ct = default)
    {
        var bookingNumber = await dbContext.Bookings
            .AsNoTracking()
            .Where(b => !b.IsDeleted)
            .OrderBy(b => b.Id)
            .Select(b => b.BookingNumber)
            .FirstOrDefaultAsync(ct);

        return Result.Success(new EmailTemplateTestDefaultsDto { BookingNumber = bookingNumber });
    }

    public async Task<Result> SendTestAsync(EmailTemplateRequest.SendTest request, CancellationToken ct = default)
    {
        var values = emailValues.SingleOrDefault(x => x.TemplateKey == request.Key);
        if (values is null)
            return Result.NotFound($"Test emails are not available for template '{request.Key}'.");

        // without SMTP the null sender drops the email, the admin would be told it was sent
        if (string.IsNullOrWhiteSpace(emailOptions.Value.SmtpHost))
            return Result.Error("Email sending is not configured on this server.");

        var bookingNumber = request.BookingNumber.Trim();
        var booking = await dbContext.Bookings
            .AsNoTracking()
            .Include(b => b.Guest)
            .Include(b => b.BillLines)
            .Include(b => b.Payments)
            .Include(b => b.Rooms)
                .ThenInclude(br => br.Room)
                    .ThenInclude(r => r.RoomType)
            .SingleOrDefaultAsync(b => b.BookingNumber == bookingNumber && !b.IsDeleted, ct);

        if (booking is null)
            return Result.NotFound($"Booking '{bookingNumber}' was not found.");

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TestEmailTimeout);

            var filled = values.Build(booking);
            var email = await renderer.RenderAsync(request.Key, request.Language, filled.Subject, filled.Body, timeout.Token);

            // ! to the address of the admin, never to the guest of the booking
            await emailSender.SendAsync(
                request.RecipientEmail.Trim(), "Test recipient", TestSubjectPrefix + email.Subject, email.HtmlBody, timeout.Token);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "The test email of template {TemplateKey} with booking {BookingNumber} was not sent.",
                request.Key, booking.BookingNumber);
            return Result.Error("The test email could not be sent, please try again later.");
        }

        Log.Information("Test email of template {TemplateKey} in {Language} sent with booking {BookingNumber}.",
            request.Key, request.Language, booking.BookingNumber);
        return Result.Success();
    }
}

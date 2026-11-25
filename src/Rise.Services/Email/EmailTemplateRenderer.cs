using Microsoft.EntityFrameworkCore;
using Rise.Domain.Email;
using Rise.Persistence;

namespace Rise.Services.Email;

/// <summary>
/// Renders an email from the template the admin can edit on the Email Templates page, so their changes are used when sending.
/// </summary>
public sealed class EmailTemplateRenderer(ApplicationDbContext dbContext)
{
    /// <summary>
    /// Subject and HTML body of the template with every placeholder replaced.
    /// </summary>
    /// <param name="key">key of the template, eg <see cref="DefaultEmailTemplates.RefundDecisionKey"/></param>
    /// <param name="subjectValues">placeholder tag, eg "{GuestName}", to its plain-text value for the subject</param>
    /// <param name="bodyValues">placeholder tag to its value for the HTML body
    /// ! these go into the HTML as they are, the caller HTML-encodes everything that comes from users</param>
    public async Task<RenderedEmail> RenderAsync(
        string key,
        IReadOnlyDictionary<string, string> subjectValues,
        IReadOnlyDictionary<string, string> bodyValues,
        CancellationToken ct = default)
    {
        var template = await dbContext.EmailTemplates
            .AsNoTracking()
            .Where(t => t.Key == key && !t.IsDeleted)
            .Select(t => new { t.Subject, t.Body })
            .FirstOrDefaultAsync(ct);

        string subject;
        string body;
        if (template is null)
        {
            // * the email still goes out, the seeder adds the template again on the next start
            (subject, body) = Default(key);
            Log.Warning("Email template {TemplateKey} was not found, the default template is used.", key);
        }
        else
        {
            (subject, body) = (template.Subject, template.Body);
        }

        return new RenderedEmail(Replace(subject, subjectValues), Replace(body, bodyValues));
    }

    private static (string Subject, string Body) Default(string key) => key switch
    {
        DefaultEmailTemplates.BookingConfirmationKey =>
            (DefaultEmailTemplates.BookingConfirmationSubject, DefaultEmailTemplates.BookingConfirmationBody),
        DefaultEmailTemplates.RefundDecisionKey =>
            (DefaultEmailTemplates.RefundDecisionSubject, DefaultEmailTemplates.RefundDecisionBody),
        _ => throw new ArgumentException($"There is no default email template with key '{key}'.", nameof(key)),
    };

    private static string Replace(string text, IReadOnlyDictionary<string, string> values)
    {
        foreach (var (tag, value) in values)
            text = text.Replace(tag, value, StringComparison.Ordinal);
        return text;
    }
}

/// <summary>
/// An email ready to send, see <see cref="EmailTemplateRenderer"/>.
/// </summary>
public sealed record RenderedEmail(string Subject, string HtmlBody);

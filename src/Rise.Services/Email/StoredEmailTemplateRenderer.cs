using Microsoft.EntityFrameworkCore;
using Rise.Persistence.Seeding.EmailTemplates;
using Rise.Persistence;

namespace Rise.Services.Email;

/// <summary>
/// Renders an email from the template the admin can edit on the Email Templates page, so their changes are used when sending.
/// </summary>
public sealed class StoredEmailTemplateRenderer(ApplicationDbContext dbContext)
{
    /// <summary>
    /// Subject and HTML body of the template with every placeholder replaced, see <see cref="EmailTemplateRenderer"/>.
    /// </summary>
    /// <param name="key">key of the template, eg <see cref="DefaultEmailTemplates.RefundDecisionKey"/></param>
    /// <param name="language">language of the guest, eg the booking language, English when the template has no translation in it</param>
    /// <param name="subjectValues">placeholder tag, eg "{GuestName}", to its plain-text value for the subject</param>
    /// <param name="bodyValues">placeholder tag to its value for the HTML body
    /// ! these go into the HTML as they are, the caller HTML-encodes everything that comes from users</param>
    public async Task<RenderedEmail> RenderAsync(
        string key,
        string language,
        IReadOnlyDictionary<string, string> subjectValues,
        IReadOnlyDictionary<string, string> bodyValues,
        CancellationToken ct = default)
    {
        var template = await dbContext.EmailTemplates
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Key == key && !t.IsDeleted, ct);

        if (template is null)
        {
            // * the email still goes out, the seeder adds the template again on the next start
            template = DefaultEmailTemplates.All().SingleOrDefault(t => t.Key == key)
                ?? throw new ArgumentException($"There is no default email template with key '{key}'.", nameof(key));
            Log.Warning("Email template {TemplateKey} was not found, the default template is used.", key);
        }

        var translation = template.TranslationIn(language);

        return new RenderedEmail(
            EmailTemplateRenderer.Subject(translation.Subject, subjectValues),
            EmailTemplateRenderer.Body(translation.Body, new Dictionary<string, string>(), bodyValues));
    }
}

/// <summary>
/// An email ready to send, see <see cref="StoredEmailTemplateRenderer"/>.
/// </summary>
public sealed record RenderedEmail(string Subject, string HtmlBody);

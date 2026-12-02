using System.Net;
using Microsoft.Extensions.Options;
using Rise.Domain.Contact;
using Rise.Persistence;
using Rise.Services.Email;
using Rise.Shared.Contact;

namespace Rise.Services.Contact;

/// <summary>
/// Persists guest contact enquiries and sends an email notification to the admin.
/// </summary>
public class ContactService(
    ApplicationDbContext dbContext,
    IEmailSender emailSender,
    IOptions<EmailOptions> emailOptions) : IContactService
{
    private const string AdminDisplayName = "Stazzu La Vigna di Maria";

    public async Task<Result<ContactFormResponse.Create>> SubmitAsync(
        ContactFormRequest.Create request,
        CancellationToken ctx = default)
    {
        var entity = new ContactRequest(
            request.Name,
            request.Email,
            request.Subject,
            request.Message,
            request.PhoneNumber);

        dbContext.ContactRequests.Add(entity);
        await dbContext.SaveChangesAsync(ctx);

        // Keep guest personal data out of application logs.
        Log.Information("Contact request {ContactRequestId} saved.", entity.Id);

        await TrySendAdminNotificationAsync(entity, ctx);

        return Result.Created(new ContactFormResponse.Create { Id = entity.Id });
    }

    private async Task TrySendAdminNotificationAsync(ContactRequest entity, CancellationToken ctx)
    {
        var recipient = emailOptions.Value.AdminNotificationEmail?.Trim();
        if (string.IsNullOrWhiteSpace(recipient))
        {
            Log.Information(
                "AdminNotificationEmail is not configured; skipping email notification for contact request {ContactRequestId}",
                entity.Id);
            return;
        }

        var subject = $"New contact request: {entity.Subject}"
            .Replace('\r', ' ')
            .Replace('\n', ' ');

        var encodedPhone = string.IsNullOrWhiteSpace(entity.PhoneNumber)
            ? "—"
            : WebUtility.HtmlEncode(entity.PhoneNumber);

        var encodedMessage = WebUtility.HtmlEncode(entity.Message)
            .Replace("\r\n", "<br />")
            .Replace("\n", "<br />")
            .Replace("\r", "<br />");

        var htmlBody = $"""
            <h2>New contact request (#{entity.Id})</h2>
            <p><strong>Name:</strong> {WebUtility.HtmlEncode(entity.Name)}</p>
            <p><strong>Email:</strong> {WebUtility.HtmlEncode(entity.Email)}</p>
            <p><strong>Phone:</strong> {encodedPhone}</p>
            <p><strong>Subject:</strong> {WebUtility.HtmlEncode(entity.Subject)}</p>
            <p><strong>Message:</strong></p>
            <p>{encodedMessage}</p>
            """;

        try
        {
            await emailSender.SendAsync(recipient, AdminDisplayName, subject, htmlBody, ctx);
        }
        catch (Exception ex)
        {
            // Keeping the saved request is more important than failing the guest submission when SMTP is unreachable.
            Log.Warning(ex, "Failed to send admin notification email for contact request {ContactRequestId}.", entity.Id);
        }
    }
}

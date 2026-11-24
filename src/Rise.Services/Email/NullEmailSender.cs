namespace Rise.Services.Email;

/// <summary>
/// Sends nothing, used until an SMTP server is configured (CI, local development).
/// </summary>
public sealed class NullEmailSender : IEmailSender
{
    public Task SendAsync(string toEmail, string toName, string subject, string htmlBody, CancellationToken ct = default)
    {
        // no address, name or subject here (the admin can put the guest's name in the subject), personal data stays out of the logs
        Log.Warning("Email sending is disabled, an email was not sent.");
        return Task.CompletedTask;
    }
}

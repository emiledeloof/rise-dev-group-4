namespace Rise.Services.Email;

/// <summary>
/// Sends one email, whatever it is about. The text is made by the caller, so every kind of email can reuse it.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(string toEmail, string toName, string subject, string htmlBody, CancellationToken ct = default);
}

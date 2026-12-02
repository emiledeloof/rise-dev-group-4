using Rise.Domain.Guests;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using MimeKit.Text;
using Rise.Shared.Email;

namespace Rise.Services.Email;

/// <summary>
/// Sends transactional emails via SMTP using MailKit.
/// Connection details are read from <see cref="EmailOptions"/> (bound from the <c>Email</c> configuration section).
/// Only registered when <see cref="EmailOptions.SmtpHost"/> is configured;
/// otherwise <see cref="NullEmailService"/> and <see cref="NullEmailSender"/> are used.
/// </summary>
public sealed class SmtpEmailService : IEmailService, IEmailSender
{
    private readonly EmailOptions _options;
    private readonly StoredEmailTemplateRenderer _renderer;

    public SmtpEmailService(IOptions<EmailOptions> options, StoredEmailTemplateRenderer renderer)
    {
        _options = options.Value;
        _renderer = renderer;
        if (string.IsNullOrWhiteSpace(_options.SmtpHost))
            throw new InvalidOperationException("Cannot initialize SmtpEmailService without a configured SmtpHost.");
    }

    public async Task SendBookingConfirmationAsync(BookingConfirmationEmail email, CancellationToken ct = default)
    {
        await SendTemplateAsync(
            email.IsPayOnSite ? EmailTemplateKeys.BookingConfirmationPayOnSite : EmailTemplateKeys.BookingConfirmation,
            email.Language,
            email.GuestName,
            email.GuestEmail,
            BookingConfirmationEmailContent.SubjectValues(email),
            BookingConfirmationEmailContent.BodyValues(email),
            ct);

        // ! no email address in the logs (GDPR), the booking number leads to the guest
        Log.Information("Confirmation email sent for booking {BookingNumber}.", email.BookingNumber);
    }

    public async Task SendRefundDecisionAsync(RefundDecisionEmail email, CancellationToken ct = default)
    {
        await SendTemplateAsync(
            EmailTemplateKeys.RefundDecision,
            email.Language,
            email.GuestName,
            email.GuestEmail,
            RefundDecisionEmailContent.SubjectValues(email),
            RefundDecisionEmailContent.BodyValues(email),
            ct);

        Log.Information("Refund decision email sent for booking {BookingNumber}.", email.BookingNumber);
    }

    /// <summary>
    /// Renders the template the admin can edit, in the language of the booking, and sends it to the guest.
    /// </summary>
    private async Task SendTemplateAsync(
        string templateKey,
        string language,
        string toName,
        string toAddress,
        IReadOnlyDictionary<string, string> subjectValues,
        IReadOnlyDictionary<string, string> bodyValues,
        CancellationToken ct)
    {
        var rendered = await _renderer.RenderAsync(templateKey, language, subjectValues, bodyValues, ct);
        await SendAsync(toAddress, toName, rendered.Subject, rendered.HtmlBody, ct);
    }

    public async Task SendAsync(string toEmail, string toName, string subject, string htmlBody, CancellationToken ct = default)
    {
        // ! an erased guest can still have an old booking, its address goes nowhere and would only fail the send
        if (Guest.IsAnonymizedEmail(toEmail))
        {
            Log.Information("No email sent, the guest of this email was erased.");
            return;
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_options.FromName, _options.FromAddress));
        message.To.Add(new MailboxAddress(toName, toEmail));
        message.Subject = subject;
        message.Body = new TextPart(TextFormat.Html) { Text = htmlBody };

        using var client = new SmtpClient
        {
            // Revocation lists are often unreachable (notably on macOS), which makes the handshake fail
            // with "incomplete revocation check". The certificate chain and host name are still validated.
            CheckCertificateRevocation = false,
        };

        // UseSsl = true  → port 465, SSL on connect
        // UseSsl = false → port 587, STARTTLS when available (default for most providers)
        var socketOptions = _options.UseSsl
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTlsWhenAvailable;

        await client.ConnectAsync(_options.SmtpHost!, _options.SmtpPort, socketOptions, ct);

        if (!string.IsNullOrWhiteSpace(_options.Username))
            await client.AuthenticateAsync(_options.Username, _options.Password ?? string.Empty, ct);

        await client.SendAsync(message, ct);
        await client.DisconnectAsync(quit: true, ct);
    }
}

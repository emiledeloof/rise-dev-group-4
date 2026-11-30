namespace Rise.Domain.Contact;

/// <summary>
/// A guest contact enquiry submitted through the public contact form.
/// </summary>
public class ContactRequest : Entity
{
    public const int MaxNameLength = 150;
    public const int MaxEmailLength = 254;
    public const int MaxPhoneLength = 50;
    public const int MaxSubjectLength = 200;
    public const int MaxMessageLength = 4000;

    public string Name { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string? PhoneNumber { get; private set; }
    public string Subject { get; private set; } = string.Empty;
    public string Message { get; private set; } = string.Empty;
    public DateTime? ReadAt { get; private set; }

    private ContactRequest()
    {
    }

    public ContactRequest(string name, string email, string subject, string message, string? phoneNumber = null)
    {
        Guard.Against.NullOrWhiteSpace(name, nameof(name));
        Guard.Against.NullOrWhiteSpace(email, nameof(email));
        Guard.Against.NullOrWhiteSpace(subject, nameof(subject));
        Guard.Against.NullOrWhiteSpace(message, nameof(message));

        var trimmedName = name.Trim();
        var trimmedEmail = email.Trim();
        var trimmedSubject = subject.Trim();
        var trimmedMessage = message.Trim();
        var trimmedPhone = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();

        ValidateMaxLength(trimmedName, MaxNameLength, "Name", nameof(name));
        ValidateEmail(trimmedEmail);
        if (trimmedPhone is not null)
            ValidateMaxLength(trimmedPhone, MaxPhoneLength, "Phone number", nameof(phoneNumber));
        ValidateMaxLength(trimmedSubject, MaxSubjectLength, "Subject", nameof(subject));
        ValidateMaxLength(trimmedMessage, MaxMessageLength, "Message", nameof(message));

        Name = trimmedName;
        Email = trimmedEmail;
        PhoneNumber = trimmedPhone;
        Subject = trimmedSubject;
        Message = trimmedMessage;
    }

    /// <summary>
    /// Marks the enquiry as read by an administrator, preserving the first read timestamp.
    /// </summary>
    public void MarkAsRead(DateTime readAtUtc)
    {
        ReadAt ??= readAtUtc;
    }

    private static void ValidateEmail(string email)
    {
        ValidateMaxLength(email, MaxEmailLength, "Email", nameof(email));

        var atIndex = email.IndexOf('@');
        if (atIndex <= 0 || atIndex == email.Length - 1 || email.Any(char.IsWhiteSpace))
            throw new ArgumentException("Email address is invalid.", nameof(email));
    }

    private static void ValidateMaxLength(string value, int maxLength, string label, string paramName)
    {
        if (value.Length > maxLength)
            throw new ArgumentException($"{label} cannot exceed {maxLength} characters.", paramName);
    }
}


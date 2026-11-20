using Ardalis.GuardClauses;
using Rise.Domain.Common;

namespace Rise.Domain.Email;

/// <summary>
/// Represents an editable email template, such as the booking confirmation email.
/// </summary>
public class EmailTemplate : Entity
{
    public string Key { get; private set; } = default!;
    public string Name { get; private set; } = default!;
    public string Subject { get; private set; } = default!;
    public string Body { get; private set; } = default!;
    public string Description { get; private set; } = default!;

    private EmailTemplate() { }

    public EmailTemplate(string key, string name, string subject, string body, string description)
    {
        Key = Guard.Against.NullOrWhiteSpace(key, nameof(key));
        Name = Guard.Against.NullOrWhiteSpace(name, nameof(name));
        Description = Guard.Against.NullOrWhiteSpace(description, nameof(description));
        Update(subject, body);
    }

    public void Update(string subject, string body)
    {
        Subject = Guard.Against.NullOrWhiteSpace(subject, nameof(subject));
        Body = Guard.Against.NullOrWhiteSpace(body, nameof(body));
    }
}

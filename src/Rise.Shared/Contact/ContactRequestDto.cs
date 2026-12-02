using Destructurama.Attributed;

namespace Rise.Shared.Contact;

/// <summary>
/// Data transfer objects for admin contact request management.
/// </summary>
public static class ContactRequestDto
{
    public class Index
    {
        public required int Id { get; set; }

        [LogMasked]
        public required string Name { get; set; }

        [LogMasked]
        public required string Email { get; set; }

        [LogMasked]
        public string? PhoneNumber { get; set; }

        public required string Subject { get; set; }

        [LogMasked]
        public required string Message { get; set; }

        public required DateTime CreatedAt { get; set; }
        public DateTime? ReadAt { get; set; }
    }
}

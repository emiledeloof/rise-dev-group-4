namespace Rise.Shared.Contact;

/// <summary>
/// Data transfer objects for admin contact request management.
/// </summary>
public static class ContactRequestDto
{
    public class Index
    {
        public required int Id { get; set; }
        public required string Name { get; set; }
        public required string Email { get; set; }
        public string? PhoneNumber { get; set; }
        public required string Subject { get; set; }
        public required string Message { get; set; }
        public required DateTime CreatedAt { get; set; }
    }
}

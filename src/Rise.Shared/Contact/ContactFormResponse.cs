namespace Rise.Shared.Contact;

/// <summary>
/// Responses returned when submitting a public contact enquiry.
/// </summary>
public static class ContactFormResponse
{
    public class Create
    {
        public required int Id { get; set; }
    }
}

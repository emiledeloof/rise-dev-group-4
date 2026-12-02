namespace Rise.Shared.Contact;

/// <summary>
/// Public contract for submitting guest contact enquiries.
/// </summary>
public interface IContactService
{
    Task<Result<ContactFormResponse.Create>> SubmitAsync(ContactFormRequest.Create request, CancellationToken ctx = default);
}

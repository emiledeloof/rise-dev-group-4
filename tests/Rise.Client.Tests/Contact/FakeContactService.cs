using Ardalis.Result;
using Rise.Shared.Contact;

namespace Rise.Client.Contact;

/// <summary>
/// In-memory <see cref="IContactService"/> for bUnit tests.
/// </summary>
public class FakeContactService : IContactService
{
    public Result<ContactFormResponse.Create> SubmitAnswer { get; set; } =
        Result.Created(new ContactFormResponse.Create { Id = 1 });

    public ContactFormRequest.Create? LastRequest { get; private set; }

    public Task<Result<ContactFormResponse.Create>> SubmitAsync(
        ContactFormRequest.Create request,
        CancellationToken ctx = default)
    {
        LastRequest = new ContactFormRequest.Create
        {
            Name = request.Name,
            Email = request.Email,
            PhoneNumber = request.PhoneNumber,
            Subject = request.Subject,
            Message = request.Message,
        };

        return Task.FromResult(SubmitAnswer);
    }
}

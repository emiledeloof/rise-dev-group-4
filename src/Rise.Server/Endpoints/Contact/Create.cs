using Rise.Shared.Contact;

namespace Rise.Server.Endpoints.Contact;

/// <summary>
/// Public endpoint for submitting a guest contact request.
/// </summary>
public class Create(IContactService contactService)
    : Endpoint<ContactFormRequest.Create, Result<ContactFormResponse.Create>>
{
    public override void Configure()
    {
        Post("/api/contact-requests");
        AllowAnonymous();
        Options(x => x.RequireRateLimiting("anonymous-write"));
    }

    public override Task<Result<ContactFormResponse.Create>> ExecuteAsync(
        ContactFormRequest.Create req,
        CancellationToken ct)
        => contactService.SubmitAsync(req, ct);
}

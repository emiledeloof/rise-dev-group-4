using Rise.Services.Guests;
using Rise.Shared.Guests;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Guests;

/// <summary>
/// returns the guest list as a pdf, every guest of the search and not only one page,
/// opened in the browser to print or save it
/// </summary>
public sealed class ListPdf(IGuestService guestService) : GuestFileEndpoint(guestService)
{
    public override void Configure()
    {
        Get("/api/guests/pdf");
        Policies(AppPolicies.AdministratorsOnly);
    }

    protected override Result<byte[]> CreateFile(IReadOnlyList<GuestDto.Index> guests, string searchTerm)
        => GuestListPdf.Create(guests, searchTerm);

    // no file name, so the browser shows the pdf instead of downloading it
    protected override Task SendFileAsync(byte[] file, CancellationToken ct)
        => Send.BytesAsync(file, contentType: "application/pdf", cancellation: ct);
}

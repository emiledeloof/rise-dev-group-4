using Rise.Services.Guests;
using Rise.Shared.Common;
using Rise.Shared.Guests;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Guests;

/// <summary>
/// returns the guest list as an excel file, every guest of the search and not only one page
/// </summary>
public sealed class ListExcel(IGuestService guestService) : GuestFileEndpoint(guestService)
{
    public override void Configure()
    {
        Get("/api/guests/excel");
        Policies(AppPolicies.AdministratorsOnly);
    }

    protected override Result<byte[]> CreateFile(IReadOnlyList<GuestDto.Index> guests, string searchTerm)
        => GuestListExcel.Create(guests, searchTerm);

    // a file name makes the browser download the file instead of trying to open it
    protected override Task SendFileAsync(byte[] file, CancellationToken ct)
        => Send.BytesAsync(
            file,
            fileName: $"guests_{EstateClock.Today():yyyy-MM-dd}.xlsx",
            contentType: GuestListExcel.ContentType,
            cancellation: ct);
}

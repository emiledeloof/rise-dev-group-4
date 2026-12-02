using Rise.Services.Guests;
using Rise.Shared.Guests;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Guests;

/// <summary>
/// returns the guest list as an excel file, every guest of the search and not only one page
/// </summary>
public sealed class ListExcel(IGuestService guestService) : EndpointWithoutRequest
{
    // same limit as the search of the guest list
    private const int MaxSearchLength = 100;

    public override void Configure()
    {
        Get("/api/guests/excel");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var searchTerm = Query<string>("searchTerm", isRequired: false)?.Trim() ?? string.Empty;
        // the link is a download, so every reason is sent as plain text the admin can read
        if (searchTerm.Length > MaxSearchLength)
        {
            await Send.StringAsync($"The search cannot exceed {MaxSearchLength} characters.", StatusCodes.Status400BadRequest, cancellation: ct);
            return;
        }

        // ponytail: all guests in one go, page the query if the list ever grows to thousands
        var guests = await guestService.GetIndexAsync(new GuestRequest.Index { SearchTerm = searchTerm, Skip = 0, Take = int.MaxValue }, ct);
        if (!guests.IsSuccess)
        {
            await Send.StringAsync("The guests could not be loaded.", StatusCodes.Status422UnprocessableEntity, cancellation: ct);
            return;
        }

        var file = GuestListExcel.Create(guests.Value.Guests, searchTerm);
        if (!file.IsSuccess)
        {
            await Send.StringAsync(file.Errors.First(), StatusCodes.Status409Conflict, cancellation: ct);
            return;
        }

        // ! the count only, no personal data in the logs (GDPR)
        Logger.LogInformation("Guest list exported to excel with {GuestCount} guest(s).", guests.Value.Guests.Count);

        // a file name makes the browser download the file instead of trying to open it
        await Send.BytesAsync(
            file.Value,
            fileName: $"guests_{DateTime.UtcNow:yyyy-MM-dd}.xlsx",
            contentType: GuestListExcel.ContentType,
            cancellation: ct);
    }
}

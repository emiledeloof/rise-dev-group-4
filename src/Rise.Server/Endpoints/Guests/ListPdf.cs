using Rise.Services.Guests;
using Rise.Shared.Guests;
using Rise.Shared.Identity;

namespace Rise.Server.Endpoints.Guests;

/// <summary>
/// returns the guest list as a pdf, every guest of the search and not only one page,
/// opened in the browser to print or save it
/// </summary>
public sealed class ListPdf(IGuestService guestService) : EndpointWithoutRequest
{
    // same limit as the search of the guest list
    private const int MaxSearchLength = 100;

    public override void Configure()
    {
        Get("/api/guests/pdf");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var searchTerm = Query<string>("searchTerm", isRequired: false)?.Trim() ?? string.Empty;
        // the link opens in a new tab, so every reason is sent as plain text the admin can read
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

        var pdf = GuestListPdf.Create(guests.Value.Guests, searchTerm);
        if (!pdf.IsSuccess)
        {
            await Send.StringAsync(pdf.Errors.First(), StatusCodes.Status409Conflict, cancellation: ct);
            return;
        }

        // ! the count only, no personal data in the logs (GDPR)
        Logger.LogInformation("Guest list printed with {GuestCount} guest(s).", guests.Value.Guests.Count);

        // no file name, so the browser shows the pdf instead of downloading it
        await Send.BytesAsync(pdf.Value, contentType: "application/pdf", cancellation: ct);
    }
}

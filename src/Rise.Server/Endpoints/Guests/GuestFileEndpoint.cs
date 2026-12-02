using Rise.Shared.Guests;

namespace Rise.Server.Endpoints.Guests;

/// <summary>
/// a file of every guest of a search (the pdf, the excel), ?searchTerm= like the guest list,
/// checks the search, loads the guests and answers the errors, the endpoint only makes and sends its file
/// </summary>
public abstract class GuestFileEndpoint(IGuestService guestService) : EndpointWithoutRequest
{
    /// <summary>the file of the guests, Conflict with the reason when there is nothing to put in it</summary>
    protected abstract Result<byte[]> CreateFile(IReadOnlyList<GuestDto.Index> guests, string searchTerm);

    /// <summary>sends the file, inline or as a download</summary>
    protected abstract Task SendFileAsync(byte[] file, CancellationToken ct);

    public override async Task HandleAsync(CancellationToken ct)
    {
        var searchTerm = Query<string>("searchTerm", isRequired: false)?.Trim() ?? string.Empty;
        // the link opens a tab or a download, so every reason is sent as plain text the admin can read
        if (searchTerm.Length > GuestRequest.Index.MaxSearchLength)
        {
            await Send.StringAsync(GuestRequest.Index.SearchTooLongMessage, StatusCodes.Status400BadRequest, cancellation: ct);
            return;
        }

        // ponytail: all guests in one go, page the query if the list ever grows to thousands
        var guests = await guestService.GetIndexAsync(new GuestRequest.Index { SearchTerm = searchTerm, Skip = 0, Take = int.MaxValue }, ct);
        if (!guests.IsSuccess)
        {
            await Send.StringAsync("The guests could not be loaded.", StatusCodes.Status422UnprocessableEntity, cancellation: ct);
            return;
        }

        var file = CreateFile(guests.Value.Guests, searchTerm);
        if (!file.IsSuccess)
        {
            await Send.StringAsync(file.Errors.First(), StatusCodes.Status409Conflict, cancellation: ct);
            return;
        }

        // ! the count only, no personal data in the logs (GDPR)
        Logger.LogInformation("Guest list file {Endpoint} sent with {GuestCount} guest(s).", GetType().Name, guests.Value.Guests.Count);

        await SendFileAsync(file.Value, ct);
    }
}

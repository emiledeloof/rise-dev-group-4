namespace Rise.Shared.Guests;

/// <summary>
/// Defines the service contract for guest-related operations.
/// This contract is shared across both tiers:
/// 1. Server-side: Implemented by Rise.Services.Guests.GuestService (interacts with ApplicationDbContext).
/// 2. Client-side: Implemented by Rise.Client.Guests.GuestService (interacts with the API via HttpClient).
/// </summary>
public interface IGuestService
{
    /// <summary>
    /// Creates a new guest in the system.
    /// </summary>
    /// <param name="request">The guest input data validated by <see cref="GuestRequest.Create.Validator"/>.</param>
    /// <param name="ctx">Cancellation token for aborting the asynchronous operation if needed.</param>
    /// <returns>
    /// An Ardalis.Result indicating the outcome:
    /// - Success: Result.Created with the new GuestId (mapped to HTTP 201).
    /// - Duplicate: Result.Conflict if a guest with the email already exists (mapped to HTTP 409).
    /// - Validation failure: Result.Invalid (mapped to HTTP 400).
    /// </returns>
    Task<Result<GuestResponse.Create>> CreateAsync(GuestRequest.Create request, CancellationToken ctx = default);

    /// <summary>
    /// a page of the previous and current guests for the admin, the guests staying now first, then the latest stays
    /// </summary>
    Task<Result<GuestResponse.Index>> GetIndexAsync(GuestRequest.Index request, CancellationToken ctx = default);

    /// <summary>
    /// erases the personal data of a guest for good (GDPR art. 17), the settled bills keep their copy for the legal 10 years
    /// NotFound for an unknown or already erased guest, Conflict while the guest has a stay now or later
    /// </summary>
    Task<Result> DeletePersonalDataAsync(int guestId, CancellationToken ctx = default);

    /// <summary>
    /// the admin allows or forbids the guest to pay on site, NotFound for an unknown or erased guest
    /// </summary>
    Task<Result> SetOnSitePaymentAsync(GuestRequest.SetOnSitePayment request, CancellationToken ctx = default);

    /// <summary>
    /// public, true only for a known guest the admin allowed to pay on site, an unknown email is just false
    /// </summary>
    Task<Result<GuestResponse.OnSitePaymentEligibility>> GetOnSitePaymentEligibilityAsync(GuestRequest.OnSitePaymentEligibility request, CancellationToken ctx = default);
}

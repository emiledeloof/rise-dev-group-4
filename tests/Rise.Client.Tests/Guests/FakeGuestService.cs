using Ardalis.Result;
using Rise.Shared.Guests;

namespace Rise.Client.Guests;

/// <summary>
/// in memory IGuestService for the page tests, every answer can be replaced by a test
/// </summary>
public class FakeGuestService : IGuestService
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);

    /// <summary>
    /// ann stays now, bob came twice before
    /// </summary>
    public Result<GuestResponse.Index> IndexAnswer { get; set; } = Result.Success(new GuestResponse.Index
    {
        Guests =
        [
            new GuestDto.Index
            {
                Id = 1, Name = "Ann Peeters", Email = "ann@example.com", Phone = "+32 470 12 34 56",
                StayCount = 1, LastCheckIn = Today.AddDays(-1), LastCheckOut = Today.AddDays(2), IsStaying = true,
            },
            new GuestDto.Index
            {
                Id = 2, Name = "Bob Maes", Email = "bob@example.com", Phone = "+39 333 111 2222",
                StayCount = 2, LastCheckIn = Today.AddDays(-30), LastCheckOut = Today.AddDays(-27),
            },
        ],
        TotalCount = 2,
    });

    /// <summary>the last page the list asked for</summary>
    public GuestRequest.Index? LastRequest { get; private set; }

    public Task<Result<GuestResponse.Create>> CreateAsync(GuestRequest.Create request, CancellationToken ctx = default)
        => Task.FromResult(Result.Success(new GuestResponse.Create { GuestId = 3 }));

    public Task<Result<GuestResponse.Index>> GetIndexAsync(GuestRequest.Index request, CancellationToken ctx = default)
    {
        LastRequest = request;
        return Task.FromResult(IndexAnswer);
    }

    /// <summary>the answer of the erasure, success unless a test says otherwise</summary>
    public Result DeleteAnswer { get; set; } = Result.Success();

    /// <summary>the guests the page asked to erase, in order</summary>
    public List<int> ErasedGuestIds { get; } = [];

    public Task<Result> DeletePersonalDataAsync(int guestId, CancellationToken ctx = default)
    {
        ErasedGuestIds.Add(guestId);
        return Task.FromResult(DeleteAnswer);
    }

    /// <summary>the on-site payment changes the page asked for, in order</summary>
    public List<GuestRequest.SetOnSitePayment> OnSitePaymentRequests { get; } = [];

    public Result OnSitePaymentAnswer { get; set; } = Result.Success();

    public Task<Result> SetOnSitePaymentAsync(GuestRequest.SetOnSitePayment request, CancellationToken ctx = default)
    {
        OnSitePaymentRequests.Add(request);
        return Task.FromResult(OnSitePaymentAnswer);
    }

    /// <summary>the eligibility answer, false unless a test says otherwise</summary>
    public bool IsOnSiteEligible { get; set; }

    public Task<Result<GuestResponse.OnSitePaymentEligibility>> GetOnSitePaymentEligibilityAsync(
        GuestRequest.OnSitePaymentEligibility request, CancellationToken ctx = default)
        => Task.FromResult(Result.Success(new GuestResponse.OnSitePaymentEligibility { IsEligible = IsOnSiteEligible }));
}

using Rise.Shared.Reviews;

namespace Rise.Server.Endpoints.Reviews;

/// <summary>
/// The guest reviews their stay on the booking page, guests have no account,
/// so the link and the email are the proof like in <see cref="Bookings.GuestDetail"/>.
/// </summary>
public sealed class GuestCreate(IReviewService reviewService)
    : Endpoint<ReviewRequest.GuestCreate, Result<ReviewDto.Guest>>
{
    public override void Configure()
    {
        Post("/api/reviews/guest");
        AllowAnonymous();
        Options(x => x.RequireRateLimiting("anonymous-write"));
    }

    public override Task<Result<ReviewDto.Guest>> ExecuteAsync(ReviewRequest.GuestCreate req, CancellationToken ctx)
    {
        return reviewService.CreateGuestReviewAsync(req, ctx);
    }
}

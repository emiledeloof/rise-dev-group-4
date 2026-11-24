using Microsoft.EntityFrameworkCore;
using Rise.Domain.Rooms;
using Rise.Persistence;
using Rise.Shared.RefundPolicies;

namespace Rise.Services.RefundPolicies;

/// <summary>
/// manages the refund policies of the admin policies page, the rate forms pick one of them
/// </summary>
public class RefundPolicyService(ApplicationDbContext dbContext) : IRefundPolicyService
{
    public async Task<Result<RefundPolicyResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
    {
        var policies = await dbContext.RefundPolicies
            .AsNoTracking()
            .Where(p => !p.IsDeleted)
            .OrderBy(p => p.Name)
            .Select(p => new RefundPolicyDto.Index
            {
                Id = p.Id,
                Name = p.Name,
                FullRefundDays = p.FullRefundDays,
                PartialRefundDays = p.PartialRefundDays,
                PartialRefundPercent = p.PartialRefundPercent,
                // same rule as the delete check, so the page never offers a delete the server refuses
                RateCount = dbContext.Rates.Count(r => (object?)r.RefundPolicy != null && r.RefundPolicy.Id == p.Id && !r.IsDeleted && !r.RoomType.IsDeleted),
            })
            .ToListAsync(ctx);

        return Result.Success(new RefundPolicyResponse.Index { Policies = policies });
    }

    public async Task<Result<RefundPolicyResponse.Create>> CreateAsync(RefundPolicyRequest.Create request, CancellationToken ctx = default)
    {
        if (await NameIsTakenAsync(request.Name, null, ctx))
            return Result.Conflict($"A policy named '{request.Name.Trim()}' already exists.");

        var policy = new RefundPolicy(request.Name, request.FullRefundDays, request.PartialRefundDays, request.PartialRefundPercent);

        dbContext.RefundPolicies.Add(policy);
        await dbContext.SaveChangesAsync(ctx);

        Log.Information("Refund policy {RefundPolicyId} '{Name}' created", policy.Id, policy.Name);

        return Result.Success(new RefundPolicyResponse.Create { Id = policy.Id, Name = policy.Name });
    }

    public async Task<Result> EditAsync(RefundPolicyRequest.Edit request, CancellationToken ctx = default)
    {
        var policy = await dbContext.RefundPolicies
            .FirstOrDefaultAsync(p => p.Id == request.Id && !p.IsDeleted, ctx);

        if (policy is null)
            return Result.NotFound($"Policy with ID '{request.Id}' was not found.");

        if (await NameIsTakenAsync(request.Name, request.Id, ctx))
            return Result.Conflict($"A policy named '{request.Name.Trim()}' already exists.");

        // * the rates using it follow, the booked rooms keep the copy made at booking time
        policy.Update(request.Name, request.FullRefundDays, request.PartialRefundDays, request.PartialRefundPercent);
        await dbContext.SaveChangesAsync(ctx);

        Log.Information("Refund policy {RefundPolicyId} updated", policy.Id);

        return Result.Success();
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ctx = default)
    {
        var policy = await dbContext.RefundPolicies
            .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, ctx);

        if (policy is null)
            return Result.NotFound($"Policy with ID '{id}' was not found.");

        // ! a refundable rate without its policy would refund nothing
        var rateCount = await dbContext.Rates
            .CountAsync(r => (object?)r.RefundPolicy != null && r.RefundPolicy.Id == policy.Id && !r.IsDeleted && !r.RoomType.IsDeleted, ctx);
        if (rateCount > 0)
            return Result.Conflict($"'{policy.Name}' is still used by {rateCount} rate(s) and cannot be deleted.");

        // * the before save trigger turns this remove into a soft delete
        dbContext.RefundPolicies.Remove(policy);
        await dbContext.SaveChangesAsync(ctx);

        Log.Information("Refund policy {RefundPolicyId} deleted", id);

        return Result.Success();
    }

    private async Task<bool> NameIsTakenAsync(string name, int? currentId, CancellationToken ctx)
    {
        // ! postgres compares case sensitive, Flexible and flexible are the same policy for the admin
        var trimmedName = name.Trim().ToLower();

        return await dbContext.RefundPolicies
            .AnyAsync(p => !p.IsDeleted
                && (currentId == null || p.Id != currentId)
                && p.Name.ToLower() == trimmedName, ctx);
    }
}

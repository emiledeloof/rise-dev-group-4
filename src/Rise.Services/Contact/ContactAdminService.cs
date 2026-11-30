using Microsoft.EntityFrameworkCore;
using Rise.Persistence;
using Rise.Shared.Contact;

namespace Rise.Services.Contact;

/// <summary>
/// Admin service for listing and deleting guest contact requests.
/// </summary>
public class ContactAdminService(ApplicationDbContext dbContext) : IContactAdminService
{
    public async Task<Result<ContactAdminResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
    {
        var requests = await dbContext.ContactRequests
            .AsNoTracking()
            .Where(c => !c.IsDeleted)
            .OrderByDescending(c => c.CreatedAt)
            .ThenByDescending(c => c.Id)
            .Select(c => new ContactRequestDto.Index
            {
                Id = c.Id,
                Name = c.Name,
                Email = c.Email,
                PhoneNumber = c.PhoneNumber,
                Subject = c.Subject,
                Message = c.Message,
                CreatedAt = c.CreatedAt,
            })
            .ToListAsync(ctx);

        return Result.Success(new ContactAdminResponse.Index { ContactRequests = requests });
    }

    public async Task<Result> DeleteAsync(int contactRequestId, CancellationToken ctx = default)
    {
        var request = await dbContext.ContactRequests
            .FirstOrDefaultAsync(c => c.Id == contactRequestId && !c.IsDeleted, ctx);

        if (request is null)
            return Result.NotFound($"Contact request with Id '{contactRequestId}' was not found.");

        // Soft-deleted through EntityBeforeSaveTrigger so historical audit trails stay consistent.
        dbContext.ContactRequests.Remove(request);
        await dbContext.SaveChangesAsync(ctx);

        Log.Information("Contact request {ContactRequestId} deleted.", contactRequestId);

        return Result.Success();
    }
}

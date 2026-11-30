using Microsoft.EntityFrameworkCore;
using Rise.Persistence;
using Rise.Shared.Contact;

namespace Rise.Services.Contact;

/// <summary>
/// Admin service for listing, marking as read, and permanently deleting guest contact requests.
/// </summary>
public class ContactAdminService(ApplicationDbContext dbContext) : IContactAdminService
{
    public async Task<Result<ContactAdminResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
    {
        var requests = await dbContext.ContactRequests
            .AsNoTracking()
            .Where(c => !c.IsDeleted)
            .OrderBy(c => c.ReadAt != null)
            .ThenByDescending(c => c.CreatedAt)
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
                ReadAt = c.ReadAt,
            })
            .ToListAsync(ctx);

        return Result.Success(new ContactAdminResponse.Index { ContactRequests = requests });
    }

    public async Task<Result> MarkAsReadAsync(int contactRequestId, CancellationToken ctx = default)
    {
        var request = await dbContext.ContactRequests
            .FirstOrDefaultAsync(c => c.Id == contactRequestId && !c.IsDeleted, ctx);

        if (request is null)
            return Result.NotFound($"Contact request with Id '{contactRequestId}' was not found.");

        request.MarkAsRead(DateTime.UtcNow);
        await dbContext.SaveChangesAsync(ctx);

        Log.Information("Contact request {ContactRequestId} marked as read.", contactRequestId);

        return Result.Success();
    }

    public async Task<Result> DeleteAsync(int contactRequestId, CancellationToken ctx = default)
    {
        // Hard-delete personal data to satisfy GDPR erasure: nothing references a contact request.
        if (dbContext.Database.IsRelational())
        {
            var deleted = await dbContext.ContactRequests
                .Where(c => c.Id == contactRequestId)
                .ExecuteDeleteAsync(ctx);

            if (deleted == 0)
                return Result.NotFound($"Contact request with Id '{contactRequestId}' was not found.");
        }
        else
        {
            var request = await dbContext.ContactRequests
                .FirstOrDefaultAsync(c => c.Id == contactRequestId, ctx);

            if (request is null)
                return Result.NotFound($"Contact request with Id '{contactRequestId}' was not found.");

            dbContext.ContactRequests.Remove(request);
            await dbContext.SaveChangesAsync(ctx);
        }

        Log.Information("Contact request {ContactRequestId} permanently deleted.", contactRequestId);

        return Result.Success();
    }
}

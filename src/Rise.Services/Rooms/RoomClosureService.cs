using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Rooms;
using Rise.Persistence;
using Rise.Services.Bookings;
using Rise.Shared.Rooms;

namespace Rise.Services.Rooms;

public class RoomClosureService(ApplicationDbContext dbContext) : IRoomClosureService
{
    public async Task<Result<IReadOnlyList<RoomClosureDto.Index>>> GetIndexAsync(CancellationToken ctx = default)
    {
        IReadOnlyList<RoomClosureDto.Index> closures = await dbContext.RoomClosures
            .AsNoTracking()
            .Where(d => !d.IsDeleted)
            .OrderByDescending(d => d.From)
            .Select(d => new RoomClosureDto.Index
            {
                Id = d.Id,
                RoomId = d.Room.Id,
                RoomName = d.Room.RoomType.Name,
                From = d.From,
                To = d.To,
                Reason = d.Reason,
                IsActive = d.IsActive,
            })
            .ToListAsync(ctx);

        return Result.Success(closures);
    }

    public async Task<Result<int>> CreateAsync(RoomClosureRequest.Create request, CancellationToken ctx = default)
    {
        if (request.To < request.From)
        {
            return Result.Invalid(new ValidationError("To date must be greater than or equal to From date."));
        }

        var room = await dbContext.Rooms
            .FirstOrDefaultAsync(r => r.Id == request.RoomId && !r.IsDeleted, ctx);

        if (room is null)
            return Result.NotFound("Room not found.");

        var hasOverlap = await dbContext.RoomClosures
            .AnyAsync(d => !d.IsDeleted && d.IsActive
                && d.Room.Id == request.RoomId
                && d.From <= request.To && d.To >= request.From, ctx);

        if (hasOverlap)
            return Result.Conflict("An active closure already covers part or all of these dates for this room.");

        var hasBookingOverlap = await dbContext.BookingRooms
            .Overlapping(request.From, request.To.AddDays(1))
            .AnyAsync(br => br.Room.Id == request.RoomId, ctx);

        if (hasBookingOverlap)
            return Result.Conflict("An active booking already exists for this room during the selected closure dates.");

        var closure = room.AddClosure(request.From, request.To, request.Reason);
        await dbContext.SaveChangesAsync(ctx);

        return Result.Success(closure.Id);
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ctx = default)
    {
        var closure = await dbContext.RoomClosures
            .FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted, ctx);

        if (closure is null)
            return Result.NotFound("Room closure not found.");

        closure.IsDeleted = true;
        await dbContext.SaveChangesAsync(ctx);

        return Result.Success();
    }

    public async Task<Result> ActivateAsync(int id, CancellationToken ctx = default)
    {
        var closure = await dbContext.RoomClosures
            .Include(d => d.Room)
            .FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted, ctx);

        if (closure is null)
            return Result.NotFound("Room closure not found.");

        var hasOverlap = await dbContext.RoomClosures
            .AnyAsync(d => !d.IsDeleted && d.IsActive
                && d.Id != id
                && d.Room.Id == closure.Room.Id
                && d.From <= closure.To && d.To >= closure.From, ctx);

        if (hasOverlap)
            return Result.Conflict("Activating this closure overlaps with another active closure for the same room.");

        var hasBookingOverlap = await dbContext.BookingRooms
            .Overlapping(closure.From, closure.To.AddDays(1))
            .AnyAsync(br => br.Room.Id == closure.Room.Id, ctx);

        if (hasBookingOverlap)
            return Result.Conflict("An active booking already exists for this room during the selected closure dates.");

        closure.IsActive = true;
        await dbContext.SaveChangesAsync(ctx);

        return Result.Success();
    }

    public async Task<Result> DeactivateAsync(int id, CancellationToken ctx = default)
    {
        var closure = await dbContext.RoomClosures
            .FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted, ctx);

        if (closure is null)
            return Result.NotFound("Room closure not found.");

        closure.IsActive = false;
        await dbContext.SaveChangesAsync(ctx);

        return Result.Success();
    }
}

using Ardalis.Result;
using Rise.Shared.Contact;

namespace Rise.Client.Contact;

/// <summary>
/// In-memory <see cref="IContactAdminService"/> for bUnit tests.
/// </summary>
public class FakeContactAdminService : IContactAdminService
{
    public List<ContactRequestDto.Index> Items { get; } =
    [
        new()
        {
            Id = 1,
            Name = "Claire Laurent",
            Email = "claire@example.com",
            PhoneNumber = "+33 6 45 78 90 12",
            Subject = "Late arrival possibility",
            Message = "Can we check in around 21:30?",
            CreatedAt = new DateTime(2026, 11, 29, 14, 30, 0, DateTimeKind.Utc),
            ReadAt = null,
        },
        new()
        {
            Id = 2,
            Name = "Matteo Conti",
            Email = "matteo@example.com",
            PhoneNumber = null,
            Subject = "Gluten-free breakfast",
            Message = "Do you offer gluten-free pastries?",
            CreatedAt = new DateTime(2026, 11, 28, 9, 15, 0, DateTimeKind.Utc),
            ReadAt = new DateTime(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc),
        },
    ];

    public Result<ContactAdminResponse.Index>? IndexAnswer { get; set; }
    public Result MarkReadAnswer { get; set; } = Result.Success();
    public Result DeleteAnswer { get; set; } = Result.Success();
    public List<int> MarkedRead { get; } = [];
    public List<int> Deleted { get; } = [];

    public Task<Result<ContactAdminResponse.Index>> GetIndexAsync(CancellationToken ctx = default)
        => Task.FromResult(IndexAnswer ?? Result.Success(new ContactAdminResponse.Index
        {
            ContactRequests = Items.OrderBy(x => x.ReadAt is not null).ThenByDescending(x => x.CreatedAt).ToList(),
        }));

    public Task<Result> MarkAsReadAsync(int contactRequestId, CancellationToken ctx = default)
    {
        MarkedRead.Add(contactRequestId);
        if (MarkReadAnswer.IsSuccess)
        {
            var item = Items.FirstOrDefault(x => x.Id == contactRequestId);
            item?.ReadAt ??= DateTime.UtcNow;
        }

        return Task.FromResult(MarkReadAnswer);
    }

    public Task<Result> DeleteAsync(int contactRequestId, CancellationToken ctx = default)
    {
        Deleted.Add(contactRequestId);
        if (DeleteAnswer.IsSuccess)
            Items.RemoveAll(x => x.Id == contactRequestId);

        return Task.FromResult(DeleteAnswer);
    }
}

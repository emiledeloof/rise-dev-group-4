using Ardalis.Result;
using Rise.Shared.ExtraServices;

namespace Rise.Client.Tests.ExtraServices;

public class FakeExtraServiceService : IExtraServiceService
{
    public List<ExtraServiceDto.Index> Services { get; set; } =
    [
        new()
        {
            Id = 1,
            Name = "Breakfast",
            Description = "Morning buffet",
            Price = 15m,
            Cadence = ChargeCadence.PerNight,
            IsPerPerson = true,
            IsActive = true
        },
        new()
        {
            Id = 2,
            Name = "Extra Cleaning",
            Description = "Deep cleaning",
            Price = 45m,
            Cadence = ChargeCadence.Once,
            IsPerPerson = false,
            IsActive = false
        }
    ];

    public Task<Result<ExtraServiceResponse.Index>> GetIndexAsync(bool onlyActive = false, CancellationToken ctx = default)
    {
        var list = onlyActive ? Services.Where(s => s.IsActive) : Services;
        return Task.FromResult(Result.Success(new ExtraServiceResponse.Index { Services = list.ToList() }));
    }
}

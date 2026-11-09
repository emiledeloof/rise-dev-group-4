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

    /// <summary>
    /// set to make <see cref="GetAvailableAsync"/> fail, eg to test the error message of the extras page
    /// </summary>
    public bool FailAvailable { get; set; }

    /// <summary>
    /// the active extras, like the server
    /// </summary>
    public Task<Result<ExtraServiceResponse.Index>> GetAvailableAsync(CancellationToken ctx = default)
        => Task.FromResult(FailAvailable
            ? Result<ExtraServiceResponse.Index>.Error("down")
            : Result.Success(new ExtraServiceResponse.Index { Services = Services.Where(s => s.IsActive).ToList() }));
}

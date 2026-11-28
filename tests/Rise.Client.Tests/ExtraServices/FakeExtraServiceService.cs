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
            VatPercentage = 10m,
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
            VatPercentage = 22m,
            IsActive = false
        }
    ];

    public Task<Result<ExtraServiceResponse.Index>> GetIndexAsync(bool onlyActive = false, CancellationToken ctx = default)
    {
        var list = onlyActive ? Services.Where(s => s.IsActive) : Services;
        return Task.FromResult(Result.Success(new ExtraServiceResponse.Index { Services = list.ToList() }));
    }

    /// <summary>
    /// set to make <see cref="GetAvailableAsync"/> fail, eg to test the error message of the extras page
    /// </summary>
    public bool FailAvailable { get; set; }

    public Task<Result<ExtraServiceResponse.Index>> GetAvailableAsync(CancellationToken ctx = default)
        => FailAvailable
            ? Task.FromResult(Result<ExtraServiceResponse.Index>.Error("down"))
            : GetIndexAsync(onlyActive: true, ctx);

    public ExtraServiceRequest.Create? LastCreate { get; private set; }
    public ExtraServiceRequest.Edit? LastEdit { get; private set; }

    public Task<Result<ExtraServiceResponse.Create>> CreateAsync(ExtraServiceRequest.Create request, CancellationToken ctx = default)
    {
        LastCreate = request;
        var id = Services.Count + 1;
        var created = new ExtraServiceDto.Index
        {
            Id = id,
            Name = request.Name,
            Description = request.Description,
            Price = request.Price,
            Cadence = request.Cadence,
            IsPerPerson = request.IsPerPerson,
            VatPercentage = request.VatPercentage,
            IsActive = true
        };
        Services.Add(created);

        return Task.FromResult(Result.Success(new ExtraServiceResponse.Create { Id = id, Name = request.Name }));
    }

    public Task<Result> EditAsync(ExtraServiceRequest.Edit request, CancellationToken ctx = default)
    {
        LastEdit = request;
        var item = Services.FirstOrDefault(s => s.Id == request.Id);
        if (item is null)
            return Task.FromResult(Result.NotFound());

        item.VatPercentage = request.VatPercentage;
        item.Name = request.Name;
        item.Description = request.Description;
        item.Price = request.Price;
        item.Cadence = request.Cadence;
        item.IsPerPerson = request.IsPerPerson;
        item.IsActive = request.IsActive;

        return Task.FromResult(Result.Success());
    }

    public Task<Result> ActivateAsync(int id, CancellationToken ctx = default)
    {
        var item = Services.FirstOrDefault(s => s.Id == id);
        if (item is null)
            return Task.FromResult(Result.NotFound());

        item.IsActive = true;
        return Task.FromResult(Result.Success());
    }

    public Task<Result> DeactivateAsync(int id, CancellationToken ctx = default)
    {
        var item = Services.FirstOrDefault(s => s.Id == id);
        if (item is null)
            return Task.FromResult(Result.NotFound());

        item.IsActive = false;
        return Task.FromResult(Result.Success());
    }
}

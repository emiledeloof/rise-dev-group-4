using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Rise.Domain.Rooms;
using Rise.Persistence;
using Rise.Server.Endpoints.Rates;
using Rise.Services.Rates;
using Rise.Services.Tests.Infrastructure;
using Rise.Shared.Rates;

namespace Rise.Services.Tests.Rates;

[Collection(DatabaseCollection.Name)]
public class RateCreateEndpointShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task PassTheCreateRequestToTheRateService()
    {
        var rateService = Substitute.For<IRateService>();
        var request = new RateRequest.Create
        {
            Name = "Standard",
            RoomName = "Deluxe Room",
            PricePerNight = 79m,
            Description = "Flexible cancellation",
            StartDate = new DateOnly(2026, 10, 1),
            EndDate = new DateOnly(2026, 10, 31),
        };
        rateService.CreateAsync(request, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new RateResponse.Create
            {
                Id = 3,
                Name = request.Name,
            }));

        var result = await new Create(rateService).ExecuteAsync(request, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Id.ShouldBe(3);
        result.Value.Name.ShouldBe("Standard");
        await rateService.Received(1).CreateAsync(request, CancellationToken.None);
    }

    [Fact]
    public async Task ReturnAServiceFailureWithoutHidingItsReason()
    {
        var rateService = Substitute.For<IRateService>();
        var request = new RateRequest.Create
        {
            Name = "Standard",
            RoomName = "Missing room",
            PricePerNight = 79m,
            Description = "Flexible cancellation",
        };
        rateService.CreateAsync(request, Arg.Any<CancellationToken>())
            .Returns(Result.NotFound("Room not found."));

        var result = await new Create(rateService).ExecuteAsync(request, CancellationToken.None);

        result.Status.ShouldBe(ResultStatus.NotFound);
        result.Errors.ShouldContain("Room not found.");
    }

    [Fact]
    public async Task PersistTheRateWhenTheEndpointRunsWithTheRealService()
    {
        await using var dbContext = database.CreateDbContext();
        var room = new Room("101", new RoomType("Deluxe Room"));
        dbContext.Rooms.Add(room);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var endpoint = new Create(new RateService(dbContext));
        var request = new RateRequest.Create
        {
            Name = "Standard",
            RoomName = room.RoomType.Name,
            PricePerNight = 79m,
            Description = "Flexible cancellation",
            StartDate = new DateOnly(2026, 10, 1),
            EndDate = new DateOnly(2026, 10, 31),
        };

        var result = await endpoint.ExecuteAsync(request, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        var savedRate = await dbContext.Rates.SingleAsync();
        savedRate.Name.ShouldBe("Standard");
        savedRate.PricePerNight.ShouldBe(79m);
        savedRate.Description.ShouldBe("Flexible cancellation");
        savedRate.RoomType.Id.ShouldBe(room.RoomType.Id);
        savedRate.StartDate.ShouldBe(new DateOnly(2026, 10, 1));
        savedRate.EndDate.ShouldBe(new DateOnly(2026, 10, 31));
    }
}

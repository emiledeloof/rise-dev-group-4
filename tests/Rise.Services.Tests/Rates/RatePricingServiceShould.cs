using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Services.Tests.Fakers;
using Rise.Services.Tests.Infrastructure;
using Rise.Services.RatePricing;
using Rise.Shared.RatePricing;
using Rise.Shared.Settings;

namespace Rise.Services.Tests.Rates;

/// <summary>Tests the save of the edit form of the rates page against a real postgres database.</summary>
[Collection(DatabaseCollection.Name)]
public class RatePricingServiceShould(PostgresFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // id of the Flexible policy of the seed, 30 days 100%, 7 days 50%
    private int _flexiblePolicyId;

    // 2 rooms, the deluxe one is added first on purpose, returns the id of the standard rate
    private async Task<int> SeedAsync(Action<Rate, RefundPolicy>? tweak = null)
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.GeneralSettings.Add(new GeneralSettings(false, 0m));
        dbContext.AddItalianVatRates();
        var flexible = new RefundPolicy("Flexible", 30, 7, 50);
        dbContext.RefundPolicies.Add(flexible);

        var deluxe = new Room("102", new RoomType("Deluxe Room"));
        deluxe.RoomType.AddRate("Non-refundable", 175m);

        var standard = new Room("101", new RoomType("Standard Room"));
        var standardRate = standard.RoomType.AddRate("Non-refundable", 133m);

        // lets a test change the rate before saving, for example mark it as deleted
        tweak?.Invoke(standardRate, flexible);

        dbContext.Rooms.AddRange(deluxe, standard);
        await dbContext.SaveChangesAsync();
        _flexiblePolicyId = flexible.Id;
        return standardRate.Id;
    }

    // calls the service with its own context, so the assert cannot read a tracked object
    private async Task<Result<T>> ActAsync<T>(Func<RatePricingService, Task<Result<T>>> action)
    {
        await using var dbContext = database.CreateDbContext();
        return await action(new RatePricingService(dbContext));
    }

    // EditAsync returns a result without value, so it gets its own helper
    private async Task<Result> EditAsync(RatePricingRequest.Edit request)
    {
        await using var dbContext = database.CreateDbContext();
        return await new RatePricingService(dbContext).EditAsync(request);
    }

    private async Task<Rate> ReadRateAsync(int rateId)
    {
        await using var dbContext = database.CreateDbContext();
        return await dbContext.Rates.Include(r => r.RefundPolicy).SingleAsync(r => r.Id == rateId);
    }

    // request that only changes the policy, the other values stay the same as the seed
    private RatePricingRequest.Edit PolicyRequest(int rateId, bool isRefundable) => new()
    {
        RateId = rateId,
        PricePerNight = 133m,
        MinNights = 1,
        IsRefundable = isRefundable,
        RefundPolicyId = isRefundable ? _flexiblePolicyId : null,
    };

    [Fact]
    public async Task SaveTheNewPrice()
    {
        var rateId = await SeedAsync();

        var result = await EditAsync(new RatePricingRequest.Edit { RateId = rateId, PricePerNight = 140m, MinNights = 1 });

        result.IsSuccess.ShouldBeTrue();
        (await ReadRateAsync(rateId)).PricePerNight.ShouldBe(140m);
    }

    [Fact]
    public async Task ReturnNotFoundForAnUnknownRate()
    {
        await SeedAsync();

        var result = await EditAsync(new RatePricingRequest.Edit { RateId = 999, PricePerNight = 140m, MinNights = 1 });

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    // a deleted rate cannot be edited, same answer as an unknown one
    [Fact]
    public async Task ReturnNotFoundForADeletedRate()
    {
        var rateId = await SeedAsync((rate, _) => rate.IsDeleted = true);

        var result = await EditAsync(new RatePricingRequest.Edit { RateId = rateId, PricePerNight = 140m, MinNights = 1 });

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task SaveTheNewMinNights()
    {
        var rateId = await SeedAsync();

        var result = await EditAsync(new RatePricingRequest.Edit { RateId = rateId, PricePerNight = 133m, MinNights = 3 });

        result.IsSuccess.ShouldBeTrue();
        (await ReadRateAsync(rateId)).MinNights.ShouldBe(3);
    }

    [Fact]
    public async Task SaveActiveStatus()
    {
        var rateId = await SeedAsync();

        var result = await EditAsync(new RatePricingRequest.Edit
        {
            RateId = rateId,
            PricePerNight = 133m,
            MinNights = 1,
            IsActive = false,
        });

        result.IsSuccess.ShouldBeTrue();
        (await ReadRateAsync(rateId)).IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task ReadAndUpdateGlobalVatSettings()
    {
        await SeedAsync();

        var initial = await ActAsync(s => s.GetGeneralSettingsAsync());
        initial.Value.IsVatEnabled.ShouldBeFalse();
        initial.Value.VatPercentage.ShouldBe(0m);

        var updated = await ActAsync(s => s.UpdateGeneralSettingsAsync(new GeneralSettingsRequest.Update
        {
            IsVatEnabled = true,
            VatPercentage = 10m,
        }));

        updated.IsSuccess.ShouldBeTrue();
        updated.Value.IsVatEnabled.ShouldBeTrue();
        updated.Value.VatPercentage.ShouldBe(10m);
        (await ActAsync(s => s.GetGeneralSettingsAsync())).Value.VatPercentage.ShouldBe(10m);
    }

    [Fact]
    public async Task RefuseAGlobalVatThatIsNotAManagedRate()
    {
        await SeedAsync();

        var updated = await ActAsync(s => s.UpdateGeneralSettingsAsync(new GeneralSettingsRequest.Update
        {
            IsVatEnabled = true,
            VatPercentage = 12m,
        }));

        updated.Status.ShouldBe(ResultStatus.Invalid);
        (await ActAsync(s => s.GetGeneralSettingsAsync())).Value.VatPercentage.ShouldBe(0m);
    }

    [Fact]
    public async Task SaveBookingLimitsWhenADisabledVatIsNotAManagedRate()
    {
        await SeedAsync();

        var updated = await ActAsync(s => s.UpdateGeneralSettingsAsync(new GeneralSettingsRequest.Update
        {
            IsVatEnabled = false,
            VatPercentage = 12m,
            MaxBookingNights = 7,
            BookingWindowMonths = 3,
        }));

        updated.IsSuccess.ShouldBeTrue();
        updated.Value.MaxBookingNights.ShouldBe(7);
        updated.Value.BookingWindowMonths.ShouldBe(3);
    }

    [Fact]
    public async Task SaveAvailabilityDateRange()
    {
        var rateId = await SeedAsync();
        var startDate = new DateOnly(2026, 10, 1);
        var endDate = new DateOnly(2026, 10, 31);

        var result = await EditAsync(new RatePricingRequest.Edit
        {
            RateId = rateId,
            PricePerNight = 133m,
            MinNights = 1,
            StartDate = startDate,
            EndDate = endDate,
        });

        result.IsSuccess.ShouldBeTrue();
        var saved = await ReadRateAsync(rateId);
        saved.StartDate.ShouldBe(startDate);
        saved.EndDate.ShouldBe(endDate);
    }

    [Fact]
    public async Task LinkARefundableRateToThePickedPolicy()
    {
        var rateId = await SeedAsync();

        var result = await EditAsync(PolicyRequest(rateId, isRefundable: true));

        result.IsSuccess.ShouldBeTrue();
        var saved = await ReadRateAsync(rateId);
        saved.CancellationPolicy.ShouldBe(CancellationPolicy.Refundable);
        saved.RefundPolicy.ShouldNotBeNull().Id.ShouldBe(_flexiblePolicyId);
        saved.RefundPolicy.FullRefundDays.ShouldBe(30);
    }

    [Fact]
    public async Task UnlinkThePolicyWhenARateBecomesNonRefundable()
    {
        var rateId = await SeedAsync((rate, policy) => rate.MakeRefundable(policy));

        var result = await EditAsync(PolicyRequest(rateId, isRefundable: false));

        result.IsSuccess.ShouldBeTrue();
        var saved = await ReadRateAsync(rateId);
        saved.CancellationPolicy.ShouldBe(CancellationPolicy.NonRefundable);
        saved.RefundPolicy.ShouldBeNull();
    }

    [Fact]
    public async Task NotLinkADeletedPolicy()
    {
        var rateId = await SeedAsync((_, policy) => policy.IsDeleted = true);

        var result = await EditAsync(PolicyRequest(rateId, isRefundable: true));

        result.Status.ShouldBe(ResultStatus.NotFound);
        (await ReadRateAsync(rateId)).CancellationPolicy.ShouldBe(CancellationPolicy.NonRefundable);
    }

    [Fact]
    public async Task RenameANonRefundableRateWhenItBecomesRefundable()
    {
        var rateId = await SeedAsync((rate, _) => rate.Description = "No refund after booking");

        await EditAsync(PolicyRequest(rateId, isRefundable: true));

        var saved = await ReadRateAsync(rateId);
        saved.Name.ShouldBe("Refundable");
        saved.Description.ShouldBeNull();
    }

    [Fact]
    public async Task RenameARefundableRateWhenItBecomesNonRefundable()
    {
        var rateId = await SeedAsync((rate, policy) =>
        {
            rate.Name = "Refundable";
            rate.MakeRefundable(policy);
        });

        await EditAsync(PolicyRequest(rateId, isRefundable: false));

        var saved = await ReadRateAsync(rateId);
        saved.Name.ShouldBe("Non-refundable");
        saved.Description.ShouldBe("No refund after booking");
    }

    // ! a custom name is never changed by the policy
    [Fact]
    public async Task KeepACustomNameWhenThePolicyChanges()
    {
        var rateId = await SeedAsync((rate, _) => rate.Name = "Breakfast included");

        await EditAsync(PolicyRequest(rateId, isRefundable: true));

        (await ReadRateAsync(rateId)).Name.ShouldBe("Breakfast included");
    }
}

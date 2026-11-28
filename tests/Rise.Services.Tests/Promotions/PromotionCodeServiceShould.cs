using System.Security.Claims;
using Rise.Shared.Common;
using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Rise.Domain.Promotions;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Services.Identity;
using Rise.Services.PromotionCodes;
using Rise.Shared.Identity;
using Rise.Shared.PromotionCodes;
using Shouldly;
using Xunit;

namespace Rise.Services.Tests.Promotions;

public class PromotionCodeServiceShould
{
    private static ApplicationDbContext NewDbContext(string name)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(name)
            .Options;
        return new ApplicationDbContext(options);
    }

    [Fact]
    public async Task ReturnEmptyListWhenNoPromotionCodesExist()
    {
        await using var dbContext = NewDbContext(nameof(ReturnEmptyListWhenNoPromotionCodesExist));
        var service = new PromotionCodeService(dbContext);

        var result = await service.GetIndexAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.PromotionCodes.ShouldBeEmpty();
    }

    [Fact]
    public async Task ReturnActiveAndInactivePromotionCodesExcludingDeleted()
    {
        await using var dbContext = NewDbContext(nameof(ReturnActiveAndInactivePromotionCodesExcludingDeleted));

        var promo1 = new PromotionCode(
            "SUMMER26",
            PromotionDiscountType.Percentage,
            15m,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 8, 31),
            null,
            PromotionAppliesTo.AllRates)
        {
            CreatedAt = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc)
        };

        var promo2 = new PromotionCode(
            "WINTER26",
            PromotionDiscountType.Fixed,
            50m,
            new DateOnly(2026, 12, 1),
            new DateOnly(2026, 12, 31),
            "vip@example.com",
            PromotionAppliesTo.NonRefundable)
        {
            CreatedAt = new DateTime(2026, 2, 1, 10, 0, 0, DateTimeKind.Utc)
        };
        promo2.Deactivate();

        var deletedPromo = new PromotionCode(
            "DELETED",
            PromotionDiscountType.Percentage,
            10m,
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 1, 31),
            null,
            PromotionAppliesTo.AllRates)
        {
            IsDeleted = true,
            CreatedAt = new DateTime(2026, 3, 1, 10, 0, 0, DateTimeKind.Utc)
        };

        dbContext.PromotionCodes.AddRange(promo1, promo2, deletedPromo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);

        var result = await service.GetIndexAsync();

        result.IsSuccess.ShouldBeTrue();
        var list = result.Value.PromotionCodes.ToList();
        list.Count.ShouldBe(2);

        list[0].Code.ShouldBe("WINTER26");
        list[0].DiscountType.ShouldBe(PromotionCodeDiscountType.Fixed);
        list[0].Value.ShouldBe(50m);
        list[0].EmailRestriction.ShouldBe("vip@example.com");
        list[0].AppliesTo.ShouldBe(PromotionCodeAppliesTo.NonRefundable);
        list[0].IsActive.ShouldBeFalse();

        list[1].Code.ShouldBe("SUMMER26");
        list[1].DiscountType.ShouldBe(PromotionCodeDiscountType.Percentage);
        list[1].Value.ShouldBe(15m);
        list[1].EmailRestriction.ShouldBeNull();
        list[1].AppliesTo.ShouldBe(PromotionCodeAppliesTo.AllRates);
        list[1].IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task EditExistingPromotionCodeSuccessfully()
    {
        await using var dbContext = NewDbContext(nameof(EditExistingPromotionCodeSuccessfully));
        var promo = new PromotionCode(
            "ORIGINAL",
            PromotionDiscountType.Percentage,
            10m,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 8, 31),
            null,
            PromotionAppliesTo.AllRates);
        dbContext.PromotionCodes.Add(promo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);

        var result = await service.EditAsync(new PromotionCodeRequest.Edit
        {
            Id = promo.Id,
            Code = "UPDATED",
            DiscountType = PromotionCodeDiscountType.Fixed,
            Value = 25m,
            ValidFrom = new DateOnly(2026, 7, 1),
            ValidTo = new DateOnly(2026, 9, 30),
            EmailRestriction = "test@example.com",
            AppliesTo = PromotionCodeAppliesTo.NonRefundable,
            IsActive = false
        });

        result.IsSuccess.ShouldBeTrue();

        var updated = await dbContext.PromotionCodes.FindAsync(promo.Id);
        updated.ShouldNotBeNull();
        updated.Code.ShouldBe("UPDATED");
        updated.DiscountType.ShouldBe(PromotionDiscountType.Fixed);
        updated.Value.ShouldBe(25m);
        updated.ValidFrom.ShouldBe(new DateOnly(2026, 7, 1));
        updated.ValidTo.ShouldBe(new DateOnly(2026, 9, 30));
        updated.EmailRestriction.ShouldBe("test@example.com");
        updated.AppliesTo.ShouldBe(PromotionAppliesTo.NonRefundable);
        updated.IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task ReturnNotFoundWhenEditingNonExistentPromotionCode()
    {
        await using var dbContext = NewDbContext(nameof(ReturnNotFoundWhenEditingNonExistentPromotionCode));
        var service = new PromotionCodeService(dbContext);

        var result = await service.EditAsync(new PromotionCodeRequest.Edit
        {
            Id = 999,
            Code = "NONEXISTENT",
            DiscountType = PromotionCodeDiscountType.Percentage,
            Value = 10m,
            ValidFrom = new DateOnly(2026, 6, 1),
            ValidTo = new DateOnly(2026, 8, 31),
            AppliesTo = PromotionCodeAppliesTo.AllRates,
            IsActive = true
        });

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReturnConflictWhenEditingWithCodeAlreadyUsedByAnotherPromotionCode()
    {
        await using var dbContext = NewDbContext(nameof(ReturnConflictWhenEditingWithCodeAlreadyUsedByAnotherPromotionCode));
        var promo1 = new PromotionCode("PROMO1", PromotionDiscountType.Percentage, 10m, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), null, PromotionAppliesTo.AllRates);
        var promo2 = new PromotionCode("PROMO2", PromotionDiscountType.Percentage, 10m, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), null, PromotionAppliesTo.AllRates);
        dbContext.PromotionCodes.AddRange(promo1, promo2);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);

        var result = await service.EditAsync(new PromotionCodeRequest.Edit
        {
            Id = promo2.Id,
            Code = "PROMO1",
            DiscountType = PromotionCodeDiscountType.Percentage,
            Value = 10m,
            ValidFrom = new DateOnly(2026, 1, 1),
            ValidTo = new DateOnly(2026, 1, 31),
            AppliesTo = PromotionCodeAppliesTo.AllRates,
            IsActive = true
        });

        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task AllowEditingWithSameCodeForSameEntity()
    {
        await using var dbContext = NewDbContext(nameof(AllowEditingWithSameCodeForSameEntity));
        var promo = new PromotionCode("PROMO1", PromotionDiscountType.Percentage, 10m, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), null, PromotionAppliesTo.AllRates);
        dbContext.PromotionCodes.Add(promo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);

        var result = await service.EditAsync(new PromotionCodeRequest.Edit
        {
            Id = promo.Id,
            Code = "PROMO1",
            DiscountType = PromotionCodeDiscountType.Percentage,
            Value = 15m,
            ValidFrom = new DateOnly(2026, 1, 1),
            ValidTo = new DateOnly(2026, 1, 31),
            AppliesTo = PromotionCodeAppliesTo.AllRates,
            IsActive = true
        });

        result.IsSuccess.ShouldBeTrue();
        var updated = await dbContext.PromotionCodes.FindAsync(promo.Id);
        updated!.Value.ShouldBe(15m);
    }

    [Fact]
    public async Task ActivateExistingPromotionCode()
    {
        await using var dbContext = NewDbContext(nameof(ActivateExistingPromotionCode));
        var promo = new PromotionCode("PROMO1", PromotionDiscountType.Percentage, 10m, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), null, PromotionAppliesTo.AllRates);
        promo.Deactivate();
        dbContext.PromotionCodes.Add(promo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);

        var result = await service.ActivateAsync(promo.Id);

        result.IsSuccess.ShouldBeTrue();
        var updated = await dbContext.PromotionCodes.FindAsync(promo.Id);
        updated!.IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task DeactivateExistingPromotionCode()
    {
        await using var dbContext = NewDbContext(nameof(DeactivateExistingPromotionCode));
        var promo = new PromotionCode("PROMO1", PromotionDiscountType.Percentage, 10m, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), null, PromotionAppliesTo.AllRates);
        dbContext.PromotionCodes.Add(promo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);

        var result = await service.DeactivateAsync(promo.Id);

        result.IsSuccess.ShouldBeTrue();
        var updated = await dbContext.PromotionCodes.FindAsync(promo.Id);
        updated!.IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task ReturnNotFoundWhenActivatingNonExistentOrDeletedPromotionCode()
    {
        await using var dbContext = NewDbContext(nameof(ReturnNotFoundWhenActivatingNonExistentOrDeletedPromotionCode));
        var deletedPromo = new PromotionCode("DELETED", PromotionDiscountType.Percentage, 10m, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), null, PromotionAppliesTo.AllRates)
        {
            IsDeleted = true
        };
        deletedPromo.Deactivate();
        dbContext.PromotionCodes.Add(deletedPromo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);

        var notFoundResult = await service.ActivateAsync(999);
        notFoundResult.Status.ShouldBe(ResultStatus.NotFound);

        var deletedResult = await service.ActivateAsync(deletedPromo.Id);
        deletedResult.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReturnNotFoundWhenDeactivatingNonExistentOrDeletedPromotionCode()
    {
        await using var dbContext = NewDbContext(nameof(ReturnNotFoundWhenDeactivatingNonExistentOrDeletedPromotionCode));
        var deletedPromo = new PromotionCode("DELETED", PromotionDiscountType.Percentage, 10m, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), null, PromotionAppliesTo.AllRates)
        {
            IsDeleted = true
        };
        dbContext.PromotionCodes.Add(deletedPromo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);

        var notFoundResult = await service.DeactivateAsync(999);
        notFoundResult.Status.ShouldBe(ResultStatus.NotFound);

        var deletedResult = await service.DeactivateAsync(deletedPromo.Id);
        deletedResult.Status.ShouldBe(ResultStatus.NotFound);
    }

    private static async Task<(Room Room, Rate Rate)> SeedRoomAndRateAsync(
        ApplicationDbContext dbContext,
        string roomNumber,
        decimal pricePerNight,
        CancellationPolicy policy = CancellationPolicy.Refundable)
    {
        var roomType = new RoomType("Standard");
        var room = new Room(roomNumber, roomType);
        var rate = roomType.AddRate("Standard Rate", pricePerNight);
        if (policy is CancellationPolicy.Refundable)
            rate.MakeRefundable(new RefundPolicy("Flexible", 30, 7, 50));
        dbContext.Rooms.Add(room);
        await dbContext.SaveChangesAsync();
        return (room, rate);
    }

    [Fact]
    public async Task ValidateSuccessfullyAndCalculatePercentageDiscountWithVat()
    {
        await using var dbContext = NewDbContext(nameof(ValidateSuccessfullyAndCalculatePercentageDiscountWithVat));
        dbContext.GeneralSettings.Add(new GeneralSettings(isVatEnabled: true, vatPercentage: 10m));

        var (room, rate) = await SeedRoomAndRateAsync(dbContext, "101", 100m);
        var today = EstateClock.Today();
        var promo = new PromotionCode(
            "SAVE10",
            PromotionDiscountType.Percentage,
            10m,
            today.AddDays(-5),
            today.AddDays(10),
            null,
            PromotionAppliesTo.AllRates);
        dbContext.PromotionCodes.Add(promo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);
        var result = await service.ValidateAsync(new PromotionCodeRequest.Validate
        {
            Code = "save10",
            CheckIn = today.AddDays(1),
            CheckOut = today.AddDays(3), // 2 nights
            Rooms = [new PromotionCodeRequest.Validate.RoomSelection { RoomId = room.Id, RateId = rate.Id }]
        });

        result.IsSuccess.ShouldBeTrue();
        result.Value.Code.ShouldBe("SAVE10");
        // 2 nights x 100 net = 200 net. 10% discount = 20 net discount. With 10% VAT = 22.00 gross discount.
        result.Value.DiscountAmount.ShouldBe(22.00m);
    }

    [Fact]
    public async Task ReturnNotFoundWhenValidatingNonExistentCode()
    {
        await using var dbContext = NewDbContext(nameof(ReturnNotFoundWhenValidatingNonExistentCode));
        var service = new PromotionCodeService(dbContext);

        var result = await service.ValidateAsync(new PromotionCodeRequest.Validate
        {
            Code = "UNKNOWN",
            CheckIn = new DateOnly(2026, 12, 1),
            CheckOut = new DateOnly(2026, 12, 3),
            Rooms = [new PromotionCodeRequest.Validate.RoomSelection { RoomId = 1, RateId = 1 }]
        });

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ReturnInvalidWhenValidatingInactiveCode()
    {
        await using var dbContext = NewDbContext(nameof(ReturnInvalidWhenValidatingInactiveCode));
        var today = EstateClock.Today();
        var promo = new PromotionCode(
            "INACTIVE",
            PromotionDiscountType.Percentage,
            10m,
            today.AddDays(-5),
            today.AddDays(10),
            null,
            PromotionAppliesTo.AllRates,
            isActive: false);
        dbContext.PromotionCodes.Add(promo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);
        var result = await service.ValidateAsync(new PromotionCodeRequest.Validate
        {
            Code = "INACTIVE",
            CheckIn = today.AddDays(1),
            CheckOut = today.AddDays(3),
            Rooms = [new PromotionCodeRequest.Validate.RoomSelection { RoomId = 1, RateId = 1 }]
        });

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldContain(e => e.ErrorMessage.Contains("not active"));
    }

    [Fact]
    public async Task ReturnInvalidWhenValidatingExpiredCode()
    {
        await using var dbContext = NewDbContext(nameof(ReturnInvalidWhenValidatingExpiredCode));
        var today = EstateClock.Today();
        var promo = new PromotionCode(
            "EXPIRED",
            PromotionDiscountType.Percentage,
            10m,
            today.AddDays(-30),
            today.AddDays(-1),
            null,
            PromotionAppliesTo.AllRates);
        dbContext.PromotionCodes.Add(promo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);
        var result = await service.ValidateAsync(new PromotionCodeRequest.Validate
        {
            Code = "EXPIRED",
            CheckIn = today.AddDays(1),
            CheckOut = today.AddDays(3),
            Rooms = [new PromotionCodeRequest.Validate.RoomSelection { RoomId = 1, RateId = 1 }]
        });

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldContain(e => e.ErrorMessage.Contains("expired"));
    }

    [Fact]
    public async Task ReturnInvalidWhenEmailRestrictionDoesNotMatch()
    {
        await using var dbContext = NewDbContext(nameof(ReturnInvalidWhenEmailRestrictionDoesNotMatch));
        var today = EstateClock.Today();
        var promo = new PromotionCode(
            "VIPONLY",
            PromotionDiscountType.Fixed,
            50m,
            today.AddDays(-5),
            today.AddDays(10),
            "vip@example.com",
            PromotionAppliesTo.AllRates);
        dbContext.PromotionCodes.Add(promo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);
        var result = await service.ValidateAsync(new PromotionCodeRequest.Validate
        {
            Code = "VIPONLY",
            GuestEmail = "regular@example.com",
            CheckIn = today.AddDays(1),
            CheckOut = today.AddDays(3),
            Rooms = [new PromotionCodeRequest.Validate.RoomSelection { RoomId = 1, RateId = 1 }]
        });

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldContain(e => e.ErrorMessage.Contains("not valid for this email address"));
    }

    [Fact]
    public async Task ReturnInvalidWhenCodeAppliesToNonRefundableOnlyAndRoomsAreRefundable()
    {
        await using var dbContext = NewDbContext(nameof(ReturnInvalidWhenCodeAppliesToNonRefundableOnlyAndRoomsAreRefundable));
        dbContext.GeneralSettings.Add(new GeneralSettings(isVatEnabled: false, vatPercentage: 0m));

        var (room, rate) = await SeedRoomAndRateAsync(dbContext, "101", 100m, CancellationPolicy.Refundable);
        var today = EstateClock.Today();
        var promo = new PromotionCode(
            "NONREFONLY",
            PromotionDiscountType.Percentage,
            15m,
            today.AddDays(-5),
            today.AddDays(10),
            null,
            PromotionAppliesTo.NonRefundable);
        dbContext.PromotionCodes.Add(promo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);
        var result = await service.ValidateAsync(new PromotionCodeRequest.Validate
        {
            Code = "NONREFONLY",
            CheckIn = today.AddDays(1),
            CheckOut = today.AddDays(3),
            Rooms = [new PromotionCodeRequest.Validate.RoomSelection { RoomId = room.Id, RateId = rate.Id }]
        });

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldContain(e => e.ErrorMessage.Contains("non-refundable rates"));
    }

    [Fact]
    public async Task ApplyDiscountToEligibleRoomsOnlyWhenNonRefundable()
    {
        await using var dbContext = NewDbContext(nameof(ApplyDiscountToEligibleRoomsOnlyWhenNonRefundable));
        dbContext.GeneralSettings.Add(new GeneralSettings(isVatEnabled: false, vatPercentage: 0m));

        var (room1, rate1) = await SeedRoomAndRateAsync(dbContext, "101", 100m, CancellationPolicy.NonRefundable);
        var (room2, rate2) = await SeedRoomAndRateAsync(dbContext, "102", 150m, CancellationPolicy.Refundable);
        var today = EstateClock.Today();
        var promo = new PromotionCode(
            "NONREF20",
            PromotionDiscountType.Percentage,
            20m,
            today.AddDays(-5),
            today.AddDays(10),
            null,
            PromotionAppliesTo.NonRefundable);
        dbContext.PromotionCodes.Add(promo);
        await dbContext.SaveChangesAsync();

        var service = new PromotionCodeService(dbContext);
        var result = await service.ValidateAsync(new PromotionCodeRequest.Validate
        {
            Code = "NONREF20",
            CheckIn = today.AddDays(1),
            CheckOut = today.AddDays(2), // 1 night
            Rooms =
            [
                new PromotionCodeRequest.Validate.RoomSelection { RoomId = room1.Id, RateId = rate1.Id },
                new PromotionCodeRequest.Validate.RoomSelection { RoomId = room2.Id, RateId = rate2.Id }
            ]
        });

        result.IsSuccess.ShouldBeTrue();
        // Room 1 (100 net) is NonRefundable, Room 2 (150 net) is Refundable.
        // Discount is 20% on Room 1 ONLY = 20.00m.
        result.Value.DiscountAmount.ShouldBe(20.00m);
    }

    [Fact]
    public async Task CalculatePromotionDiscountUsingCustomNetPriceOverrideForAdmin()
    {
        await using var dbContext = NewDbContext(nameof(CalculatePromotionDiscountUsingCustomNetPriceOverrideForAdmin));
        dbContext.GeneralSettings.Add(new GeneralSettings(isVatEnabled: true, vatPercentage: 10m));

        var (room, rate) = await SeedRoomAndRateAsync(dbContext, "101", 100m);
        var today = EstateClock.Today();
        dbContext.PromotionCodes.Add(new PromotionCode(
            "SAVE10",
            PromotionDiscountType.Percentage,
            10m,
            today.AddDays(-5),
            today.AddDays(10),
            null,
            PromotionAppliesTo.AllRates));
        await dbContext.SaveChangesAsync();

        var session = new FakeSessionContextProvider(new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.Role, AppRoles.Administrator)], "Test")));
        var service = new PromotionCodeService(dbContext, session);

        var result = await service.ValidateAsync(new PromotionCodeRequest.Validate
        {
            Code = "SAVE10",
            CheckIn = today.AddDays(1),
            CheckOut = today.AddDays(3), // 2 nights
            Rooms =
            [
                new PromotionCodeRequest.Validate.RoomSelection
                {
                    RoomId = room.Id,
                    RateId = rate.Id,
                    CustomNetPricePerNight = 50m,
                }
            ]
        });

        result.IsSuccess.ShouldBeTrue();
        // 2 nights x 50 net = 100 net. 10% = 10 net. With 10% VAT = 11.00 gross discount.
        result.Value.DiscountAmount.ShouldBe(11.00m);
    }

    [Fact]
    public async Task ForbidCustomNetPriceOverrideDuringPromoValidationForNonAdmin()
    {
        await using var dbContext = NewDbContext(nameof(ForbidCustomNetPriceOverrideDuringPromoValidationForNonAdmin));
        var (room, rate) = await SeedRoomAndRateAsync(dbContext, "101", 100m);
        var today = EstateClock.Today();
        dbContext.PromotionCodes.Add(new PromotionCode(
            "SAVE10",
            PromotionDiscountType.Percentage,
            10m,
            today.AddDays(-5),
            today.AddDays(10),
            null,
            PromotionAppliesTo.AllRates));
        await dbContext.SaveChangesAsync();

        var anonSession = new FakeSessionContextProvider(new ClaimsPrincipal(new ClaimsIdentity()));
        var service = new PromotionCodeService(dbContext, anonSession);

        var result = await service.ValidateAsync(new PromotionCodeRequest.Validate
        {
            Code = "SAVE10",
            CheckIn = today.AddDays(1),
            CheckOut = today.AddDays(3),
            Rooms =
            [
                new PromotionCodeRequest.Validate.RoomSelection
                {
                    RoomId = room.Id,
                    RateId = rate.Id,
                    CustomNetPricePerNight = 50m,
                }
            ]
        });

        result.Status.ShouldBe(ResultStatus.Forbidden);
    }

    private sealed class FakeSessionContextProvider(ClaimsPrincipal user) : ISessionContextProvider
    {
        public ClaimsPrincipal? User => user;
    }
}


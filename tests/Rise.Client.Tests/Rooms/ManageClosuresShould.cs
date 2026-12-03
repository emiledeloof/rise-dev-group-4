using Ardalis.Result;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Rise.Client.Common;
using Rise.Client.Rooms;
using Rise.Shared.Identity;
using Rise.Shared.Rooms;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Tests.Rooms;

public class ManageClosuresShould : BunitContext
{
    private readonly FakeRoomClosureService _closureService = new();
    private readonly FakeRoomAdminService _roomAdminService = new();
    private readonly ToastService _toasts = new();

    public ManageClosuresShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton<IRoomClosureService>(_closureService);
        Services.AddSingleton<IRoomAdminService>(_roomAdminService);
        Services.AddSingleton(_toasts);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly);
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void RendersListFromMockedService()
    {
        var cut = Render<ManageClosures>();

        var table = cut.Find(".closure-table");
        table.ShouldNotBeNull();
        cut.Markup.ShouldContain("Standard 101");
        cut.Markup.ShouldContain("Renovation");
        cut.Markup.ShouldContain("Active");
    }

    [Fact]
    public void CreateFormCallsCreateAsync()
    {
        var cut = Render<ManageClosures>();

        // Open form
        cut.Find(".closure-heading button").Click();

        // Fill form
        cut.Find("#closure-room").Change("1");
        cut.Find("#closure-from").Change("2026-08-01");
        cut.Find("#closure-to").Change("2026-08-10");
        cut.Find("#closure-reason").Change("Painting wall");

        // Submit form
        cut.Find("form").Submit();

        _closureService.LastCreate.ShouldNotBeNull();
        _closureService.LastCreate.RoomId.ShouldBe(1);
        _closureService.LastCreate.From.ShouldBe(new DateOnly(2026, 8, 1));
        _closureService.LastCreate.To.ShouldBe(new DateOnly(2026, 8, 10));
        _closureService.LastCreate.Reason.ShouldBe("Painting wall");
    }

    [Fact]
    public void DeleteCallsDeleteAsyncAfterConfirmation()
    {
        var cut = Render<ManageClosures>();

        // Find delete button
        var deleteBtn = cut.FindAll("button").First(b => b.TextContent.Trim() == "Delete");
        deleteBtn.Click();

        // Confirm button should appear
        var confirmBtn = cut.FindAll("button").First(b => b.TextContent.Trim() == "Confirm delete");
        confirmBtn.Click();

        _closureService.LastDeletedId.ShouldBe(42);
    }

    [Fact]
    public void RenderTheActiveStatusAsSwitch()
    {
        var cut = Render<ManageClosures>();

        var toggle = cut.Find(".closure-status .toggle-switch input[role='switch']");
        toggle.HasAttribute("checked").ShouldBeTrue();
        toggle.GetAttribute("aria-label").ShouldBe("Deactivate closure of Standard 101");
        cut.FindAll("button").ShouldNotContain(b => b.TextContent.Trim() == "Deactivate" || b.TextContent.Trim() == "Activate");
    }

    [Fact]
    public void DeactivateAnActiveClosure()
    {
        var cut = Render<ManageClosures>();

        cut.Find(".closure-status input").Change(false);

        _closureService.LastDeactivatedId.ShouldBe(42);
        cut.Find(".closure-status input").HasAttribute("checked").ShouldBeFalse();
        cut.Find(".closure-status").TextContent.ShouldContain("Inactive");
    }

    [Fact]
    public void ActivateAnInactiveClosure()
    {
        _closureService.IsActive = false;
        var cut = Render<ManageClosures>();

        cut.Find(".closure-status input").Change(true);

        _closureService.LastActivatedId.ShouldBe(42);
        cut.Find(".closure-status input").HasAttribute("checked").ShouldBeTrue();
    }

    [Fact]
    public void KeepTheSwitchWhenTheServerRefusesTheChange()
    {
        _closureService.RefuseStatusChange = true;
        var cut = Render<ManageClosures>();

        cut.Find(".closure-status input").Change(false);

        cut.Find(".closure-status input").HasAttribute("checked").ShouldBeTrue();
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldBe("Closure overlaps a booking.");
    }

    private class FakeRoomClosureService : IRoomClosureService
    {
        public RoomClosureRequest.Create? LastCreate { get; private set; }
        public int? LastDeletedId { get; private set; }
        public int? LastActivatedId { get; private set; }
        public int? LastDeactivatedId { get; private set; }
        public bool IsActive { get; set; } = true;
        public bool RefuseStatusChange { get; set; }

        public Task<Result<IReadOnlyList<RoomClosureDto.Index>>> GetIndexAsync(CancellationToken ctx = default)
        {
            IReadOnlyList<RoomClosureDto.Index> list =
            [
                new RoomClosureDto.Index
                {
                    Id = 42,
                    RoomId = 1,
                    RoomName = "Standard 101",
                    From = new DateOnly(2026, 7, 1),
                    To = new DateOnly(2026, 7, 5),
                    Reason = "Renovation",
                    IsActive = IsActive,
                }
            ];
            return Task.FromResult(Result.Success(list));
        }

        public Task<Result<int>> CreateAsync(RoomClosureRequest.Create request, CancellationToken ctx = default)
        {
            LastCreate = request;
            return Task.FromResult(Result.Success(100));
        }

        public Task<Result> DeleteAsync(int id, CancellationToken ctx = default)
        {
            LastDeletedId = id;
            return Task.FromResult(Result.Success());
        }

        public Task<Result> ActivateAsync(int id, CancellationToken ctx = default) => SetStatus(id, true);
        public Task<Result> DeactivateAsync(int id, CancellationToken ctx = default) => SetStatus(id, false);

        private Task<Result> SetStatus(int id, bool isActive)
        {
            if (RefuseStatusChange)
                return Task.FromResult(Result.Conflict("Closure overlaps a booking."));

            if (isActive)
                LastActivatedId = id;
            else
                LastDeactivatedId = id;
            IsActive = isActive;
            return Task.FromResult(Result.Success());
        }
    }

    private class FakeRoomAdminService : IRoomAdminService
    {
        public Task<Result<IReadOnlyList<RoomAdminDto.Index>>> GetIndexAsync(CancellationToken ctx = default)
        {
            IReadOnlyList<RoomAdminDto.Index> list =
            [
                new RoomAdminDto.Index
                {
                    Id = 1,
                    RoomNumber = "101",
                    RoomTypeName = "Standard",
                    MaxGuests = 2,
                }
            ];
            return Task.FromResult(Result.Success(list));
        }

        public Task<Result<int>> CreateAsync(RoomRequest.Create request, CancellationToken ctx = default) => Task.FromResult(Result.Success(1));
    }
}

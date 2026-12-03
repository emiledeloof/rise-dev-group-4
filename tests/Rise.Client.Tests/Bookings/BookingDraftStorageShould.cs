using Shouldly;

namespace Rise.Client.Bookings;

/// <summary>
/// the guest's booking progress kept in the browser tab (<see cref="BookingDraft"/> with an <see cref="IBookingDraftStore"/>)
/// </summary>
public class BookingDraftStorageShould
{
    private readonly FakeBookingDraftStore _tab = new();

    private static DraftExtra Breakfast => new(3, "Breakfast × 3 nights", 3, 45m);

    // the guest goes to another page and comes back: wasm starts again, a new draft reads the same tab
    private BookingDraft ComeBack() => new(_tab);

    [Fact]
    public void KeepEveryStepForWhenTheGuestComesBack()
    {
        var draft = new BookingDraft(_tab);
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoom]);
        draft.SetExtras([Breakfast]);
        draft.SetGuest(TestDrafts.Guest);
        draft.SetRemarks("Late arrival");
        draft.ApplyPromotion("WINTER", 20m);

        var back = ComeBack();

        back.CheckIn.ShouldBe(TestDrafts.CheckIn);
        back.CheckOut.ShouldBe(TestDrafts.CheckOut);
        back.Adults.ShouldBe(TestDrafts.Adults);
        back.Rooms.ShouldHaveSingleItem().ShouldBe(TestDrafts.DoubleRoom);
        back.Extras.ShouldHaveSingleItem().ShouldBe(Breakfast);
        back.Guest.ShouldNotBeNull().Email.ShouldBe("marie@example.com");
        back.Remarks.ShouldBe("Late arrival");
        back.AppliedPromotionCode.ShouldBe("WINTER");
        back.PromotionDiscount.ShouldBe(20m);
        back.IsComplete.ShouldBeTrue();
    }

    [Fact]
    public void KeepTheGuestFormBeforeItIsSubmitted()
    {
        var draft = TestDraftsInTab();
        draft.KeepGuestForm(new() { FirstName = "Marie", Email = "marie@example.com" });

        var back = ComeBack();

        back.Guest.ShouldBeNull();
        back.GuestInProgress.ShouldNotBeNull().FirstName.ShouldBe("Marie");
        back.GuestInProgress.Email.ShouldBe("marie@example.com");
    }

    [Fact]
    public void ForgetTheTypedFormOnceItIsSubmitted()
    {
        var draft = TestDraftsInTab();
        draft.KeepGuestForm(new() { FirstName = "Mar" });
        draft.SetGuest(TestDrafts.Guest);

        ComeBack().GuestInProgress.ShouldBeNull();
    }

    [Fact]
    public void RemoveTheProgressOnceTheBookingIsSaved()
    {
        var draft = TestDraftsInTab();
        draft.SetGuest(TestDrafts.Guest);

        draft.Clear();

        _tab.Stored.ShouldBeNull();
        ComeBack().HasRooms.ShouldBeFalse();
    }

    [Fact]
    public void StartEmptyInATabWithoutProgress()
    {
        var draft = ComeBack();

        draft.HasRooms.ShouldBeFalse();
        draft.Guest.ShouldBeNull();
    }

    [Fact]
    public void DropProgressOfAStayThatAlreadyStarted()
    {
        var yesterday = DateOnly.FromDateTime(DateTime.Today).AddDays(-1);
        _tab.Stored = new BookingDraftSnapshot(BookingDraftSnapshot.CurrentVersion, yesterday, yesterday.AddDays(2), 2,
            [TestDrafts.DoubleRoom], [], null, null, null, null, 0m);

        var draft = ComeBack();

        draft.HasRooms.ShouldBeFalse();
        _tab.Stored.ShouldBeNull();
    }

    [Fact]
    public void NotStoreAPriceSimulation()
    {
        var draft = new BookingDraft(_tab);
        draft.StartSimulation();
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoom]);

        _tab.Saves.ShouldBe(0);
        _tab.Stored.ShouldBeNull();
    }

    [Fact]
    public void NotStoreAManualBookingAndRemoveTheGuestProgress()
    {
        var draft = TestDraftsInTab();

        draft.StartManualBooking("Phone");
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoom]);
        draft.SetGuest(TestDrafts.Guest);

        _tab.Stored.ShouldBeNull();
    }

    [Fact]
    public void NotStoreAdminPriceOverrides()
    {
        var draft = TestDraftsInTab();
        draft.SetNetPriceOverride(TestDrafts.DoubleRoom.RoomId, 50m);
        draft.SetRemarks(null);

        ComeBack().HasPriceOverrides.ShouldBeFalse();
    }

    // AC4: an allow list, a new field of the draft or the guest form is never stored without a decision
    [Fact]
    public void OnlyStoreTheAllowedFields()
    {
        typeof(BookingDraftSnapshot).GetProperties().Select(p => p.Name).Order().ShouldBe(
        [
            "Adults", "CheckIn", "CheckOut", "Extras", "Guest", "GuestInProgress", "PromotionCode", "PromotionDiscount",
            "Remarks", "Rooms", "Version",
        ]);
        typeof(DraftGuest).GetProperties().Select(p => p.Name).Order().ShouldBe(
        [
            "AddressLine1", "AddressLine2", "Country", "Email", "FirstName", "LastName", "PhoneNumber",
        ]);
    }

    private BookingDraft TestDraftsInTab()
    {
        var draft = new BookingDraft(_tab);
        draft.SetRooms(TestDrafts.CheckIn, TestDrafts.CheckOut, TestDrafts.Adults, [TestDrafts.DoubleRoom]);
        return draft;
    }
}

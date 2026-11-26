using Rise.Shared.Bookings;
using Shouldly;

namespace Rise.Client.Bookings;

/// <summary>
/// tests for <see cref="BookingRequest.Create.Validator"/>, the same rules run on the client and on the server
/// </summary>
public class BookingCreateValidatorShould
{
    private readonly BookingRequest.Create.Validator _validator = new();

    // a valid request, each test breaks one rule
    private static BookingRequest.Create ValidRequest() => TestDrafts.WithRooms(withGuest: true).ToCreateRequest();

    [Fact]
    public void AcceptAValidRequest()
    {
        _validator.Validate(ValidRequest()).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void RejectACheckInInThePast()
    {
        var request = ValidRequest();
        request.CheckIn = DateOnly.FromDateTime(DateTime.Today).AddDays(-1);

        _validator.Validate(request).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RejectACheckOutBeforeTheCheckIn()
    {
        var request = ValidRequest();
        request.CheckOut = request.CheckIn;

        _validator.Validate(request).IsValid.ShouldBeFalse();
    }

    /// <summary>
    /// client decision 1/10: an extra can't be booked on its own
    /// </summary>
    [Fact]
    public void RejectExtrasWithoutARoom()
    {
        var request = ValidRequest();
        request.Rooms = [];
        request.Extras = [new() { ExtraServiceId = 1, Quantity = 1 }];

        var result = _validator.Validate(request);

        result.Errors.ShouldContain(e => e.ErrorMessage == "Extras can only be added together with a room.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RejectAnExtraWithoutQuantity(int quantity)
    {
        var request = ValidRequest();
        request.Extras = [new() { ExtraServiceId = 1, Quantity = quantity }];

        _validator.Validate(request).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RejectTheSameExtraTwice()
    {
        var request = ValidRequest();
        request.Extras = [new() { ExtraServiceId = 1, Quantity = 1 }, new() { ExtraServiceId = 1, Quantity = 2 }];

        _validator.Validate(request).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void TakeTheNbOfGuestsOfTheDraft()
    {
        ValidRequest().Adults.ShouldBe(TestDrafts.Adults);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RejectABookingWithoutGuests(int adults)
    {
        var request = ValidRequest();
        request.Adults = adults;

        _validator.Validate(request).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RejectABookingWithoutRooms()
    {
        var request = ValidRequest();
        request.Rooms.Clear();

        _validator.Validate(request).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RejectTheSameRoomTwice()
    {
        var request = ValidRequest();
        request.Rooms.Add(new BookingRequest.Create.RoomSelection { RoomId = 1, RateId = 2 });

        _validator.Validate(request).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void RejectInvalidGuestDetails()
    {
        var request = ValidRequest();
        request.Guest.Email = "not-an-email";

        _validator.Validate(request).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void AcceptAPositiveCustomNetPriceOverride()
    {
        var request = ValidRequest();
        request.Rooms[0].CustomNetPricePerNight = 99.50m;

        _validator.Validate(request).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void RejectCustomNetPriceWithMoreThanTwoDecimalPlaces()
    {
        var request = ValidRequest();
        request.Rooms[0].CustomNetPricePerNight = 99.555m;

        var result = _validator.Validate(request);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.ErrorMessage == "The custom net price can have at most 2 decimal places.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void RejectANonPositiveCustomNetPriceOverride(decimal customPrice)
    {
        var request = ValidRequest();
        request.Rooms[0].CustomNetPricePerNight = customPrice;

        var result = _validator.Validate(request);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.ErrorMessage == "The custom net price must be greater than zero.");
    }

    [Fact]
    public void RequireSourceWhenStartingAManualBooking()
    {
        var validator = new BookingRequest.StartManual.Validator();

        validator.Validate(new BookingRequest.StartManual { Source = "" })
            .Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("Please enter the booking source.");
        validator.Validate(new BookingRequest.StartManual { Source = "   " })
            .Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("Please enter the booking source.");
        validator.Validate(new BookingRequest.StartManual { Source = "Phone" }).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void RejectAnUnknownPaymentOption()
    {
        var request = ValidRequest();
        request.PaymentOption = "Bitcoin";

        _validator.Validate(request).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void AcceptAValidPromotionCode()
    {
        var request = ValidRequest();
        request.PromotionCode = "SUMMER2026";

        _validator.Validate(request).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void RejectAPromotionCodeExceedingFiftyCharacters()
    {
        var request = ValidRequest();
        request.PromotionCode = new string('A', 51);

        _validator.Validate(request).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void AcceptNullRemarks()
    {
        var request = ValidRequest();
        request.Remarks = null;

        _validator.Validate(request).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void AcceptMaxLengthRemarks()
    {
        var request = ValidRequest();
        request.Remarks = new string('a', 500);

        _validator.Validate(request).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void RejectRemarksTooLong()
    {
        var request = ValidRequest();
        request.Remarks = new string('a', 501);

        var result = _validator.Validate(request);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(BookingRequest.Create.Remarks));
    }
}

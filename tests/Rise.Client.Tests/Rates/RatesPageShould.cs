using Ardalis.Result;
using Rise.Client.Common;
using Rise.Client.RefundPolicies;
using Rise.Client.RoomTypes;
using Rise.Client.Tests.ExtraServices;
using Rise.Shared.ExtraServices;
using Rise.Shared.Identity;
using Rise.Shared.RatePricing;
using Rise.Shared.Rates;
using Rise.Shared.RefundPolicies;
using Rise.Shared.Rooms;
using Rise.Shared.RoomTypes;
using Rise.Shared.Settings;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Rates;

public class RatesPageShould : BunitContext
{
    private readonly FakeRateService _rateService = new();
    private readonly FakeRatePricingService _ratePricingService = new();
    private readonly FakeExtraServiceService _extraServiceService = new();
    private readonly FakeRoomTypeService _roomTypeService = new();
    private readonly FakeRefundPolicyService _refundPolicyService = new();
    private readonly ToastService _toasts = new();

    public RatesPageShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        // the calendar listens for clicks outside it through outside-click.js
        JSInterop.SetupOutsideClick();
        Services.AddSingleton<IRateService>(_rateService);
        Services.AddSingleton<IRoomTypeService>(_roomTypeService);
        Services.AddSingleton<IRatePricingService>(_ratePricingService);
        Services.AddSingleton<IExtraServiceService>(_extraServiceService);
        Services.AddSingleton<IRefundPolicyService>(_refundPolicyService);
        Services.AddSingleton(_toasts);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly);
    }

    [Fact]
    public void ShowRateDetailsAndFilterOptions()
    {
        var cut = Render<Rates>();

        var rows = cut.FindAll(".rate-table tbody tr");
        rows.Count.ShouldBe(2);
        rows[0].TextContent.ShouldContain("Non-refundable");
        rows[0].TextContent.ShouldContain("Double Room");
        rows[0].TextContent.ShouldContain("€90.00");

        var selects = cut.FindAll(".select-field select");
        selects.Count.ShouldBe(3);
        selects[0].QuerySelectorAll("option").Select(option => option.TextContent)
            .ShouldBe(["All rooms", "Double Room", "Single Room"]);
        selects[1].QuerySelectorAll("option").Select(option => option.TextContent)
            .ShouldBe(["All date ranges", "01 Oct 2026 - 31 Oct 2026"]);
        selects[2].QuerySelectorAll("option").Select(option => option.TextContent)
            .ShouldBe(["All policies", "Non-refundable", "Refundable"]);

        _rateService.IndexRequests.ShouldHaveSingleItem()
            .ShouldSatisfyAllConditions(request =>
            {
                request.Skip.ShouldBe(0);
                request.Take.ShouldBe(10);
            });
    }

    [Fact]
    public void ShowVatInclusivePriceAndOriginalPriceWhenVatIsEnabled()
    {
        _ratePricingService.GeneralSettingsAnswer = Result.Success(new GeneralSettingsDto
        {
            IsVatEnabled = true,
            VatPercentage = 20m,
        });

        var cut = Render<Rates>();

        var priceCell = cut.Find(".rate-table tbody tr:first-child .rate-price");
        priceCell.QuerySelector("span")!.TextContent.ShouldBe("€108.00");
        priceCell.QuerySelector(".rate-price-before-vat")!.TextContent.ShouldBe("€90.00");

        cut.FindButtons("Edit")[0].Click();
        cut.Find("#price").GetAttribute("value").ShouldBe("90");
    }

    [Fact]
    public void ShowOnlyOriginalPriceWhenVatIsDisabled()
    {
        _ratePricingService.GeneralSettingsAnswer = Result.Success(new GeneralSettingsDto
        {
            IsVatEnabled = false,
            VatPercentage = 20m,
        });

        var cut = Render<Rates>();

        var priceCell = cut.Find(".rate-table tbody tr:first-child .rate-price");
        priceCell.TextContent.Trim().ShouldBe("€90.00");
        priceCell.QuerySelector(".rate-price-before-vat").ShouldBeNull();
    }

    [Fact]
    public void ShowOnlyOriginalPriceWhenEnabledVatPercentageIsZero()
    {
        _ratePricingService.GeneralSettingsAnswer = Result.Success(new GeneralSettingsDto
        {
            IsVatEnabled = true,
            VatPercentage = 0m,
        });

        var cut = Render<Rates>();

        var priceCell = cut.Find(".rate-table tbody tr:first-child .rate-price");
        priceCell.TextContent.Trim().ShouldBe("€90.00");
        priceCell.QuerySelector(".rate-price-before-vat").ShouldBeNull();
    }

    [Fact]
    public async Task SendSelectedFilterAndResetToFirstPage()
    {
        _rateService.IndexAnswer = Result.Success(FakeRateService.CreateIndexAnswer(totalCount: 25));
        var cut = Render<Rates>();

        await cut.Find(".pagination-next").ClickAsync();
        _rateService.IndexRequests[^1].Skip.ShouldBe(10);

        await cut.FindAll(".select-field select")[0].ChangeAsync("Double Room");

        var filteredRequest = _rateService.IndexRequests[^1];
        filteredRequest.RoomName.ShouldBe("Double Room");
        filteredRequest.Policy.ShouldBeNull();
        filteredRequest.Skip.ShouldBe(0);

        await cut.FindAll(".select-field select")[1].ChangeAsync("2026-10-01 - 2026-10-31");
        var dateFilteredRequest = _rateService.IndexRequests[^1];
        dateFilteredRequest.StartDate.ShouldBe(new DateOnly(2026, 10, 1));
        dateFilteredRequest.EndDate.ShouldBe(new DateOnly(2026, 10, 31));
        dateFilteredRequest.FilterByDateRange.ShouldBeTrue();
    }

    [Fact]
    public void ShowEmptyMessageWhenThereAreNoRates()
    {
        _rateService.IndexAnswer = Result.Success(new RateResponse.Index
        {
            Rates = [],
            RoomNames = [],
            Policies = [],
            DateRanges = [],
            TotalCount = 0,
        });

        var cut = Render<Rates>();

        cut.Markup.ShouldContain("No rates yet.");
        cut.FindAll(".rate-table tbody tr").ShouldBeEmpty();
    }

    [Fact]
    public void ShowAnErrorWhenRatesCouldNotBeLoaded()
    {
        _rateService.IndexAnswer = Result.Error("Service unavailable");

        var cut = Render<Rates>();

        cut.Find(".inline-alert.is-error").TextContent.ShouldContain("The rates could not be loaded.");
    }

    [Fact]
    public void ShowFieldValidationForAMissingRoomAndDoNotSendTheRequest()
    {
        var cut = Render<Rates>();
        cut.Find("button").Click();
        cut.FindAll(".rate-create-fields input")[0].Change("Standard");
        cut.Find("input[type='number']").Change("79");
        cut.FindAll(".rate-create-fields")[0].QuerySelectorAll("input")[2].Change("Flexible cancellation");

        cut.Find(".rate-create-panel form").Submit();

        cut.Find(".select-field .help").TextContent.ShouldContain("Select a room type.");
        _rateService.CreateRequests.ShouldBeEmpty();
    }

    [Fact]
    public void ShowTheApiReasonWhenRateCreationFails()
    {
        _rateService.CreateAnswer = Result.NotFound("Room not found.");
        var cut = Render<Rates>();
        OpenAndFillCreateForm(cut);

        cut.Find(".rate-create-panel form").Submit();

        cut.Find(".rate-create-panel .inline-alert.is-error").TextContent
            .ShouldContain("Room not found.");
    }

    [Fact]
    public void CreateRateAndShowItInTheAdminList()
    {
        _rateService.CreateAnswer = Result.Success(new RateResponse.Create
        {
            Id = 3,
            Name = "Standard",
        });

        var cut = Render<Rates>();
        OpenAndFillCreateForm(cut);
        cut.Find(".rate-create-panel form").Submit();

        _rateService.CreateRequests.ShouldHaveSingleItem().ShouldSatisfyAllConditions(request =>
        {
            request.Name.ShouldBe("Standard");
            request.RoomName.ShouldBe("Deluxe Room");
            request.PricePerNight.ShouldBe(79m);
            request.IsActive.ShouldBeTrue();
            request.Description.ShouldBe("Flexible cancellation");
        });
        cut.Find(".rate-table tbody").TextContent.ShouldContain("Standard");
        cut.Find(".rate-table tbody").TextContent.ShouldContain("Deluxe Room");
        cut.Find(".rate-table tbody").TextContent.ShouldContain("€79.00");
        cut.FindAll(".rate-create-panel").ShouldBeEmpty();
    }

    /// <summary>
    /// the min nights and the real policy fill the columns that were empty before the merge
    /// </summary>
    [Fact]
    public void ShowTheMinNightsAndTheCancellationPolicy()
    {
        var cut = Render<Rates>();

        var rows = cut.FindAll(".rate-table tbody tr");
        rows[0].TextContent.ShouldContain("2");
        rows[0].QuerySelector(".rate-policy-non")!.TextContent.ShouldBe("Non-refundable");
        rows[1].QuerySelector(".rate-policy-fully")!.TextContent.ShouldBe("Flexible · 100% up to 30 days, 50% up to 7 days");
    }

    /// <summary>
    /// edit opens the form prefilled with the values of the rate
    /// </summary>
    [Fact]
    public void OpenTheEditFormWithTheValuesOfTheRate()
    {
        var cut = Render<Rates>();

        cut.FindButtons("Edit")[1].Click();

        cut.Find("#price").GetAttribute("value").ShouldBe("79");
        cut.Find("#min-nights").GetAttribute("value").ShouldBe("1");
        cut.Find("#is-refundable").HasAttribute("checked").ShouldBeTrue();
        cut.FindAll("#is-active").ShouldBeEmpty();
        // * the policy of the rate is picked in the list of the policies page
        cut.Find("#edit-refund-policy-1").HasAttribute("checked").ShouldBeTrue();
        cut.Find("#edit-refund-policy-2").HasAttribute("checked").ShouldBeFalse();
        cut.FindAll("#full-refund-days").ShouldBeEmpty();
        cut.Find(".rate-edit-panel .drp-value").TextContent.ShouldBe("1 Oct 2026 – 31 Oct 2026");
    }

    /// <summary>
    /// the policy list only shows for a refundable rate
    /// </summary>
    [Fact]
    public void HideThePolicyListForANonRefundableRate()
    {
        var cut = Render<Rates>();

        cut.FindButtons("Edit")[0].Click();

        cut.FindAll(".rate-policy-picker").ShouldBeEmpty();
    }

    [Fact]
    public void ShowThePolicyListWhenTheRateBecomesRefundable()
    {
        var cut = Render<Rates>();
        cut.FindButtons("Edit")[0].Click();

        cut.Find("#is-refundable").Change(true);

        cut.FindAll(".rate-policy-option").Select(option => option.QuerySelector("strong")!.TextContent)
            .ShouldBe(["Flexible", "Strict"]);
        cut.Find(".rate-policy-option").TextContent.ShouldContain("100% up to 30 days, 50% up to 7 days before arrival");
    }

    [Fact]
    public void SendThePickedPolicyWhenAnEditIsSaved()
    {
        var cut = Render<Rates>();
        cut.FindButtons("Edit")[1].Click();

        cut.Find("#edit-refund-policy-2").Change("2");
        cut.Find(".rate-edit-panel form").Submit();

        var request = _ratePricingService.EditRequests.ShouldHaveSingleItem();
        request.IsRefundable.ShouldBeTrue();
        request.RefundPolicyId.ShouldBe(2);
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldContain("refund policy");
    }

    /// <summary>
    /// save sends the edit, closes the form, reloads the list and says what changed
    /// </summary>
    [Fact]
    public void SaveTheEditAndShowWhatChanged()
    {
        var cut = Render<Rates>();
        cut.FindButtons("Edit")[1].Click();
        cut.Find("#price").Change("85");
        cut.Find("#min-nights").Change("3");

        cut.Find(".rate-edit-panel form").Submit();

        _ratePricingService.EditRequests.ShouldHaveSingleItem().ShouldSatisfyAllConditions(request =>
        {
            request.RateId.ShouldBe(2);
            request.PricePerNight.ShouldBe(85m);
            request.IsActive.ShouldBeTrue();
            request.MinNights.ShouldBe(3);
        });
        cut.FindAll(".rate-edit-panel").ShouldBeEmpty();
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldBe("Saved: price and minimum nights.");
        // 1 load on open, 1 after the save
        _rateService.IndexRequests.Count.ShouldBe(2);
    }

    [Fact]
    public void EditAvailabilityDatesUsingTheCalendar()
    {
        var cut = Render<Rates>();
        cut.FindButtons("Edit")[1].Click();
        cut.Find(".rate-edit-panel .drp-field").Click();
        cut.Find("[aria-label='3 October 2026']").Click();
        cut.Find("[aria-label='8 October 2026']").Click();

        cut.Find(".rate-edit-panel form").Submit();

        var edit = _ratePricingService.EditRequests.ShouldHaveSingleItem();
        edit.StartDate.ShouldBe(new DateOnly(2026, 10, 3));
        edit.EndDate.ShouldBe(new DateOnly(2026, 10, 8));
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldContain("availability dates");
    }

    [Fact]
    public void ClearAvailabilityDatesWhenEditingARate()
    {
        var cut = Render<Rates>();
        cut.FindButtons("Edit")[1].Click();
        cut.FindAll(".rate-edit-panel .rate-date-picker button")[1].Click();

        cut.Find(".rate-edit-panel form").Submit();

        var edit = _ratePricingService.EditRequests.ShouldHaveSingleItem();
        edit.StartDate.ShouldBeNull();
        edit.EndDate.ShouldBeNull();
    }

    /// <summary>
    /// a failed save keeps the form open with an error
    /// </summary>
    [Fact]
    public void KeepTheEditFormOpenWhenTheSaveFails()
    {
        _ratePricingService.EditAnswer = Result.Error("Server error");
        var cut = Render<Rates>();
        cut.FindButtons("Edit")[1].Click();

        cut.Find(".rate-edit-panel form").Submit();

        cut.Find(".rate-edit-panel .inline-alert.is-error").TextContent
            .ShouldContain("The changes could not be saved.");
    }

    [Fact]
    public void ToggleRateActiveStatusWithoutOpeningTheEditForm()
    {
        var cut = Render<Rates>();
        var inactiveRate = cut.Find("input[role='switch'][aria-label='Activate Non-refundable']");

        inactiveRate.Change(true);

        _ratePricingService.EditRequests.ShouldHaveSingleItem().ShouldSatisfyAllConditions(request =>
        {
            request.RateId.ShouldBe(1);
            request.IsActive.ShouldBeTrue();
            request.PricePerNight.ShouldBe(90m);
        });
        cut.Find(".rate-table tbody tr").GetAttribute("class").ShouldBeNull();
        cut.FindAll(".rate-edit-panel").ShouldBeEmpty();
    }

    [Fact]
    public void KeepInactiveRateMutedWhenItsStatusCannotBeSaved()
    {
        _ratePricingService.EditAnswer = Result.Error("Server error");
        var cut = Render<Rates>();

        cut.Find("input[role='switch'][aria-label='Activate Non-refundable']").Change(true);

        cut.Find(".rate-table tbody tr").GetAttribute("class").ShouldBe("is-inactive");
        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Error);
        // the message of the server, not a generic text
        toast.Message.ShouldBe("Server error");
    }

    /// <summary>
    /// ! a refundable rate needs a policy, the validator stops the save
    /// </summary>
    [Fact]
    public void NotSendARefundableEditWithoutAPolicy()
    {
        var cut = Render<Rates>();
        cut.FindButtons("Edit")[0].Click();
        cut.Find("#is-refundable").Change(true);

        cut.Find(".rate-edit-panel form").Submit();

        cut.Find(".rate-policy-picker .help").TextContent.ShouldContain("Select a refund policy.");
        _ratePricingService.EditRequests.ShouldBeEmpty();
    }

    [Fact]
    public void LinkToThePoliciesPageWhenThereAreNoPolicies()
    {
        _refundPolicyService.IndexAnswer = Result.Success(new RefundPolicyResponse.Index { Policies = [] });
        var cut = Render<Rates>();
        cut.FindButtons("Edit")[0].Click();

        cut.Find("#is-refundable").Change(true);

        cut.Find(".rate-policy-empty a").GetAttribute("href").ShouldBe("/admin/policies");
    }

    /// <summary>
    /// one form at a time, opening create closes edit
    /// </summary>
    [Fact]
    public void CloseTheEditFormWhenCreateIsOpened()
    {
        var cut = Render<Rates>();
        cut.FindButtons("Edit")[0].Click();

        cut.Find(".rate-page-heading button").Click();

        cut.FindAll(".rate-edit-panel").ShouldBeEmpty();
        cut.FindAll(".rate-create-panel").Count.ShouldBe(1);
    }

    /// <summary>
    /// ! a new rate is non refundable unless the admin checks the box
    /// </summary>
    [Fact]
    public void CreateANonRefundableRateByDefault()
    {
        _rateService.CreateAnswer = Result.Success(new RateResponse.Create
        {
            Id = 3,
            Name = "Standard",
        });
        var cut = Render<Rates>();
        OpenAndFillCreateForm(cut);

        cut.FindAll(".rate-policy-picker").ShouldBeEmpty();
        cut.Find(".rate-create-panel form").Submit();

        var request = _rateService.CreateRequests.ShouldHaveSingleItem();
        request.IsRefundable.ShouldBeFalse();
        request.MinNights.ShouldBe(1);
    }

    /// <summary>
    /// checking the box shows the policies of the policies page instead of the refund fields
    /// </summary>
    [Fact]
    public void CreateARefundableRateWhenTheBoxIsChecked()
    {
        _rateService.CreateAnswer = Result.Success(new RateResponse.Create
        {
            Id = 3,
            Name = "Standard",
        });
        var cut = Render<Rates>();
        OpenAndFillCreateForm(cut);

        cut.Find("#create-is-refundable").Change(true);
        cut.FindAll("#create-full-refund-days").ShouldBeEmpty();
        cut.Find("#create-refund-policy-2").Change("2");
        cut.Find(".rate-create-panel form").Submit();

        var request = _rateService.CreateRequests.ShouldHaveSingleItem();
        request.IsRefundable.ShouldBeTrue();
        request.RefundPolicyId.ShouldBe(2);
    }

    [Fact]
    public void PickTheVatOfTheRoomsFromTheManagedRates()
    {
        _ratePricingService.GeneralSettingsAnswer = Result.Success(new GeneralSettingsDto
        {
            IsVatEnabled = true,
            VatPercentage = 10m,
        });
        var cut = Render<Rates>();

        cut.FindAll(".rate-page-heading button")[1].Click();

        cut.Find("#general-vat-percentage").TagName.ShouldBe("SELECT");
        cut.FindAll("#general-vat-percentage option").Select(x => x.GetAttribute("value")).ShouldBe(["22", "10", "5", "4", "0"]);
        cut.Find("#general-vat-percentage").GetAttribute("value").ShouldBe("10");
    }

    [Fact]
    public void OpenGeneralSettingsWithSavedVatValuesAndNoVatColumn()
    {
        _ratePricingService.GeneralSettingsAnswer = Result.Success(new GeneralSettingsDto
        {
            IsVatEnabled = true,
            VatPercentage = 12m,
        });
        var cut = Render<Rates>();

        cut.FindAll(".rate-page-heading button")[1].Click();

        cut.Find("#general-vat-percentage").GetAttribute("value").ShouldBe("12");
        cut.Find("input[role='switch'][aria-label='Enable VAT']").HasAttribute("checked").ShouldBeTrue();
        cut.Find(".rate-vat-status").TextContent.ShouldBe("VAT active · 12%");
        cut.FindAll(".rate-table th").Select(header => header.TextContent).ShouldNotContain("VAT");
    }

    [Fact]
    public void SaveGlobalVatSettingsAndShowTheActiveStatus()
    {
        var cut = Render<Rates>();

        cut.FindAll(".rate-page-heading button")[1].Click();
        cut.Find("input[role='switch'][aria-label='Enable VAT']").Change(true);
        cut.Find("#general-vat-percentage").Change("10");
        cut.Find(".rate-settings-panel form").Submit();

        _ratePricingService.GeneralSettingsRequests.ShouldHaveSingleItem().ShouldSatisfyAllConditions(request =>
        {
            request.IsVatEnabled.ShouldBeTrue();
            request.VatPercentage.ShouldBe(10m);
        });
        cut.Find(".rate-vat-status").TextContent.ShouldBe("VAT active · 10%");
        cut.FindAll(".rate-settings-panel").ShouldBeEmpty();
    }

    [Fact]
    public void KeepTheBookingLimitsWhenSavingTheVat()
    {
        _ratePricingService.GeneralSettingsAnswer = Result.Success(new GeneralSettingsDto
        {
            IsVatEnabled = false,
            VatPercentage = 0m,
            MaxBookingNights = 14,
            BookingWindowMonths = 6,
        });
        var cut = Render<Rates>();

        cut.FindAll(".rate-page-heading button")[1].Click();
        cut.Find("input[role='switch'][aria-label='Enable VAT']").Change(true);
        cut.Find("#general-vat-percentage").Change("10");
        cut.Find(".rate-settings-panel form").Submit();

        // * the booking limits are edited on the general settings page, the rates page sends them back unchanged
        _ratePricingService.GeneralSettingsRequests.ShouldHaveSingleItem().ShouldSatisfyAllConditions(request =>
        {
            request.MaxBookingNights.ShouldBe(14);
            request.BookingWindowMonths.ShouldBe(6);
        });
    }

    [Fact]
    public void DisplayIncludedServicesAndAllowSelectionInCreateForm()
    {
        var cut = Render<Rates>();

        // Open create form
        cut.Find(".rate-page-heading button").Click();

        // Verify extra services are rendered as checkboxes
        var checkboxes = cut.FindAll(".rate-included-services .rate-service-checkbox input[type='checkbox']");
        checkboxes.Count.ShouldBeGreaterThan(0);

        // Check the first service (Breakfast, Id = 1 in FakeExtraServiceService)
        checkboxes[0].Change(true);

        // Fill remaining required fields
        cut.FindAll(".rate-create-fields input")[0].Change("Bed & Breakfast");
        cut.Find("input[type='number']").Change("99");
        cut.FindAll(".rate-create-fields")[0].QuerySelectorAll("input")[2].Change("Breakfast included");
        cut.Find(".rate-create-fields select").Change("Double Room");

        cut.Find(".rate-create-panel form").Submit();

        _rateService.CreateRequests.ShouldHaveSingleItem().ShouldSatisfyAllConditions(req =>
        {
            req.Name.ShouldBe("Bed & Breakfast");
            req.IncludedServiceIds.ShouldContain(1);
        });
    }

    [Fact]
    public void ToggleRateActivePreservesIncludedServices()
    {
        _rateService.IndexAnswer = Result.Success(new RateResponse.Index
        {
            Rates =
            [
                new RateDto.Index
                {
                    Id = 1,
                    Name = "Package Rate",
                    RoomName = "Double Room",
                    PricePerNight = 90m,
                    IsActive = false,
                    MinNights = 1,
                    IsRefundable = false,
                    FullRefundDays = 30,
                    PartialRefundDays = 7,
                    PartialRefundPercent = 50,
                    IncludedServices =
                    [
                        new RateDto.IncludedService { Id = 1, Name = "Breakfast", Price = 15m }
                    ]
                }
            ],
            RoomNames = ["Double Room"],
            Policies = [RatePolicies.NonRefundable],
            DateRanges = [],
            TotalCount = 1
        });

        var cut = Render<Rates>();
        var toggle = cut.Find("input[role='switch'][aria-label='Activate Package Rate']");
        toggle.Change(true);

        _ratePricingService.EditRequests.ShouldHaveSingleItem().ShouldSatisfyAllConditions(req =>
        {
            req.RateId.ShouldBe(1);
            req.IsActive.ShouldBeTrue();
            req.IncludedServiceIds.ShouldNotBeNull();
            req.IncludedServiceIds.ShouldContain(1);
        });
    }

    [Fact]
    public void ShowInactiveIncludedServicesInEditFormAndAllowUnchecking()
    {
        _rateService.IndexAnswer = Result.Success(new RateResponse.Index
        {
            Rates =
            [
                new RateDto.Index
                {
                    Id = 1,
                    Name = "Package Rate",
                    RoomName = "Double Room",
                    PricePerNight = 90m,
                    IsActive = true,
                    MinNights = 1,
                    IsRefundable = false,
                    FullRefundDays = 30,
                    PartialRefundDays = 7,
                    PartialRefundPercent = 50,
                    IncludedServices =
                    [
                        new RateDto.IncludedService { Id = 2, Name = "Extra Cleaning", Price = 45m }
                    ]
                }
            ],
            RoomNames = ["Double Room"],
            Policies = [RatePolicies.NonRefundable],
            DateRanges = [],
            TotalCount = 1
        });

        var cut = Render<Rates>();

        // Open edit form
        cut.FindButton("Edit").Click();

        // Verify inactive service has a checkbox and shows (inactive)
        var editPanel = cut.Find(".rate-edit-panel");
        editPanel.TextContent.ShouldContain("Extra Cleaning");
        editPanel.TextContent.ShouldContain("(inactive)");

        // Uncheck the inactive service (Extra Cleaning, Id = 2)
        var cleaningCheckbox = cut.FindAll(".rate-edit-panel .rate-service-checkbox")
            .First(cb => cb.TextContent.Contains("Extra Cleaning"))
            .QuerySelector("input[type='checkbox']")!;
        cleaningCheckbox.Change(false);

        // Submit form
        cut.Find(".rate-edit-panel form").Submit();

        _ratePricingService.EditRequests.ShouldHaveSingleItem().ShouldSatisfyAllConditions(req =>
        {
            req.RateId.ShouldBe(1);
            req.IncludedServiceIds.ShouldNotBeNull();
            req.IncludedServiceIds.ShouldNotContain(2);
        });
    }

    private static void OpenAndFillCreateForm(IRenderedComponent<Rates> cut)
    {
        cut.Find(".rate-page-heading button").Click();
        cut.FindAll(".rate-create-fields input")[0].Change("Standard");
        cut.Find("input[type='number']").Change("79");
        cut.FindAll(".rate-create-fields")[0].QuerySelectorAll("input")[2].Change("Flexible cancellation");
        cut.Find(".rate-create-fields select").Change("Deluxe Room");
    }

    // a type closed for sale is hidden from the guests, but the admin still prepares its rates before opening it
    [Fact]
    public void OfferARoomTypeClosedForSaleInTheCreateForm()
    {
        _roomTypeService.IndexAnswer = Result.Success(new RoomTypeResponse.Index
        {
            RoomTypes =
            [
                new RoomTypeDto.Index { Id = 7, Name = "Deluxe Room", MaxGuests = 2 },
                new RoomTypeDto.Index { Id = 8, Name = "Garden Suite", MaxGuests = 4, IsActive = false },
            ],
        });
        var cut = Render<Rates>();

        cut.Find(".rate-page-heading button").Click();

        cut.Find(".rate-create-fields select").QuerySelectorAll("option").Select(option => option.TextContent)
            .ShouldContain("Garden Suite");
    }

    // the form opens in a popup in the middle of the screen, a long list of rates no longer hides it
    [Fact]
    public void OpenTheCreateFormInAPopup()
    {
        var cut = Render<Rates>();

        cut.Find("button").Click();

        cut.Find(".admin-dialog .rate-create-panel").ShouldNotBeNull();
    }

    [Fact]
    public void CloseThePopupWhenClickingNextToIt()
    {
        var cut = Render<Rates>();
        cut.Find("button").Click();

        cut.Find(".admin-dialog .modal-background").Click();

        cut.FindAll(".admin-dialog").ShouldBeEmpty();
    }
}

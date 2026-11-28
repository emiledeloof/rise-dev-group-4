using Ardalis.Result;
using NSubstitute;
using Rise.Client.Common;
using Rise.Client.PromotionCodes;
using Rise.Shared.Identity;
using Rise.Shared.PromotionCodes;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Tests.PromotionCodes;

public class PromotionCodesPageShould : BunitContext
{
    private readonly IPromotionCodeService _promotionCodeService = Substitute.For<IPromotionCodeService>();
    private readonly ToastService _toasts = new();

    public PromotionCodesPageShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        _promotionCodeService.GetIndexAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<PromotionCodeResponse.Index>.Success(new PromotionCodeResponse.Index
            {
                PromotionCodes = []
            })));
        Services.AddSingleton(_promotionCodeService);
        Services.AddSingleton(_toasts);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetPolicies(AppPolicies.AdministratorsOnly);
    }

    [Fact]
    public void DisplayValidationErrorMessageUnderValueFieldWhenPercentageExceeds100()
    {
        var cut = Render<Rise.Client.PromotionCodes.PromotionCodes>();

        // Open create form
        cut.Find(".promotion-codes-heading button").Click();

        // Fill in 150 for Value
        cut.Find("#discount-value").Change("150");

        // Submit the form
        cut.Find("form").Submit();

        // Check error under the Value field
        var valueField = cut.Find(".promotion-code-field:has(#discount-value)");
        valueField.TextContent.ShouldContain("A percentage discount cannot exceed 100.");

        _promotionCodeService.DidNotReceive().CreateAsync(
            Arg.Any<PromotionCodeRequest.Create>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void ShowSuccessMessageAfterCreatingPromotionCode()
    {
        _promotionCodeService.CreateAsync(Arg.Any<PromotionCodeRequest.Create>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<PromotionCodeResponse.Create>.Success(new PromotionCodeResponse.Create
            {
                Id = 1,
                Code = "AUTUMN2026",
            })));

        var cut = Render<Rise.Client.PromotionCodes.PromotionCodes>();

        // Open create form
        cut.Find(".promotion-codes-heading button").Click();

        // Fill in Code
        cut.Find("#promotion-code").Change("AUTUMN2026");

        // Submit form
        cut.Find("form").Submit();

        // Verify API was called
        _promotionCodeService.Received(1).CreateAsync(
            Arg.Is<PromotionCodeRequest.Create>(r => r.Code == "AUTUMN2026"),
            Arg.Any<CancellationToken>());

        // Check success message is displayed and form is closed
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldContain("Promotion code 'AUTUMN2026' created successfully.");
        cut.FindAll(".promotion-code-form").ShouldBeEmpty();
    }

    [Fact]
    public void ShowServerValidationErrorsInNotificationWhenCreateFails()
    {
        var validationErrors = new List<ValidationError>
        {
            new() { Identifier = "Code", ErrorMessage = "Code is invalid on the server." }
        };
        _promotionCodeService.CreateAsync(Arg.Any<PromotionCodeRequest.Create>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<PromotionCodeResponse.Create>.Invalid(validationErrors)));

        var cut = Render<Rise.Client.PromotionCodes.PromotionCodes>();

        // Open create form
        cut.Find(".promotion-codes-heading button").Click();

        // Fill in Code
        cut.Find("#promotion-code").Change("SPRING26");

        // Submit form
        cut.Find("form").Submit();

        // Check the red alert in the form contains the error message and is not empty
        var errorBox = cut.Find(".inline-alert.is-error");
        errorBox.TextContent.ShouldContain("Code is invalid on the server.");
    }

    [Fact]
    public void OpenTheFormInAPopup()
    {
        var cut = Render<Rise.Client.PromotionCodes.PromotionCodes>();

        cut.Find(".promotion-codes-heading button").Click();

        cut.Find(".admin-dialog .promotion-code-form").ShouldNotBeNull();
    }

    [Fact]
    public void DisplayEmptyStateWhenNoPromotionCodesExist()
    {
        var cut = Render<Rise.Client.PromotionCodes.PromotionCodes>();

        cut.Find(".promotion-codes-empty").TextContent.ShouldBe("No promotion codes yet.");
    }

    [Fact]
    public void DisplayPromotionCodesListWhenLoaded()
    {
        _promotionCodeService.GetIndexAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<PromotionCodeResponse.Index>.Success(new PromotionCodeResponse.Index
            {
                PromotionCodes =
                [
                    new PromotionCodeDto.Index
                    {
                        Id = 1,
                        Code = "SUMMER26",
                        DiscountType = PromotionCodeDiscountType.Percentage,
                        Value = 15m,
                        ValidFrom = new DateOnly(2026, 6, 1),
                        ValidTo = new DateOnly(2026, 8, 31),
                        EmailRestriction = null,
                        AppliesTo = PromotionCodeAppliesTo.AllRates,
                        IsActive = true
                    },
                    new PromotionCodeDto.Index
                    {
                        Id = 2,
                        Code = "FIXED50",
                        DiscountType = PromotionCodeDiscountType.Fixed,
                        Value = 50m,
                        ValidFrom = new DateOnly(2026, 11, 1),
                        ValidTo = new DateOnly(2026, 11, 30),
                        EmailRestriction = "exclusive@example.com",
                        AppliesTo = PromotionCodeAppliesTo.NonRefundable,
                        IsActive = false
                    }
                ]
            })));

        var cut = Render<Rise.Client.PromotionCodes.PromotionCodes>();

        var rows = cut.FindAll(".promotion-codes-table tbody tr");
        rows.Count.ShouldBe(2);

        // Row 1
        rows[0].TextContent.ShouldContain("SUMMER26");
        rows[0].TextContent.ShouldContain("15 %");
        rows[0].TextContent.ShouldContain("Anyone");
        rows[0].TextContent.ShouldContain("All rates");
        rows[0].TextContent.ShouldContain("Active");

        // Row 2
        rows[1].TextContent.ShouldContain("FIXED50");
        rows[1].TextContent.ShouldContain("€50.00");
        rows[1].TextContent.ShouldContain("exclusive@example.com");
        rows[1].TextContent.ShouldContain("Non-refundable rate only");
        rows[1].TextContent.ShouldContain("Inactive");
        rows[1].ClassList.ShouldContain("is-inactive");
    }

    [Fact]
    public void DisplayErrorMessageWhenLoadingFails()
    {
        _promotionCodeService.GetIndexAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<PromotionCodeResponse.Index>.Error("Network failure")));

        var cut = Render<Rise.Client.PromotionCodes.PromotionCodes>();

        cut.Find(".inline-alert.is-error").TextContent.ShouldContain("The promotion codes could not be loaded.");
    }

    [Fact]
    public void ReloadPromotionCodesAfterCreatingNewOne()
    {
        _promotionCodeService.CreateAsync(Arg.Any<PromotionCodeRequest.Create>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<PromotionCodeResponse.Create>.Success(new PromotionCodeResponse.Create
            {
                Id = 1,
                Code = "AUTUMN2026",
            })));

        var cut = Render<Rise.Client.PromotionCodes.PromotionCodes>();

        cut.Find(".promotion-codes-heading button").Click();
        cut.Find("#promotion-code").Change("AUTUMN2026");
        cut.Find("form").Submit();

        // 1 on page load + 1 after creation
        _promotionCodeService.Received(2).GetIndexAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void OpenEditFormWithPreFilledDataWhenClickingEditButton()
    {
        _promotionCodeService.GetIndexAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<PromotionCodeResponse.Index>.Success(new PromotionCodeResponse.Index
            {
                PromotionCodes =
                [
                    new PromotionCodeDto.Index
                    {
                        Id = 5,
                        Code = "PREFILLED",
                        DiscountType = PromotionCodeDiscountType.Fixed,
                        Value = 30m,
                        ValidFrom = new DateOnly(2026, 7, 1),
                        ValidTo = new DateOnly(2026, 7, 31),
                        EmailRestriction = "vip@example.com",
                        AppliesTo = PromotionCodeAppliesTo.NonRefundable,
                        IsActive = true
                    }
                ]
            })));

        var cut = Render<Rise.Client.PromotionCodes.PromotionCodes>();

        // Click edit button on the row
        cut.Find(".promotion-code-edit-btn").Click();

        // Check dialog opened with prefilled values
        var dialog = cut.Find(".admin-dialog .promotion-code-form");
        dialog.ShouldNotBeNull();
        cut.Find(".admin-dialog .promotion-code-form h2").TextContent.ShouldContain("Edit promotion code: PREFILLED");

        cut.Find("#promotion-code").GetAttribute("value").ShouldBe("PREFILLED");
        cut.Find("#discount-value").GetAttribute("value").ShouldBe("30");
        cut.Find("#email-restriction").GetAttribute("value").ShouldBe("vip@example.com");
    }

    [Fact]
    public void SaveEditedPromotionCodeSuccessfully()
    {
        _promotionCodeService.GetIndexAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<PromotionCodeResponse.Index>.Success(new PromotionCodeResponse.Index
            {
                PromotionCodes =
                [
                    new PromotionCodeDto.Index
                    {
                        Id = 5,
                        Code = "PREFILLED",
                        DiscountType = PromotionCodeDiscountType.Fixed,
                        Value = 30m,
                        ValidFrom = new DateOnly(2026, 7, 1),
                        ValidTo = new DateOnly(2026, 7, 31),
                        EmailRestriction = null,
                        AppliesTo = PromotionCodeAppliesTo.AllRates,
                        IsActive = true
                    }
                ]
            })));

        _promotionCodeService.EditAsync(Arg.Any<PromotionCodeRequest.Edit>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        var cut = Render<Rise.Client.PromotionCodes.PromotionCodes>();

        // Click edit
        cut.Find(".promotion-code-edit-btn").Click();

        // Change Code and Value
        cut.Find("#promotion-code").Change("MODIFIED");
        cut.Find("#discount-value").Change("45");

        // Submit form
        cut.Find("form").Submit();

        // Verify API was called
        _promotionCodeService.Received(1).EditAsync(
            Arg.Is<PromotionCodeRequest.Edit>(r => r.Id == 5 && r.Code == "MODIFIED" && r.Value == 45m),
            Arg.Any<CancellationToken>());

        // Check success message and form is closed
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldContain("Promotion code 'MODIFIED' updated successfully.");
        cut.FindAll(".promotion-code-form").ShouldBeEmpty();
    }

    [Fact]
    public void CloseFormWhenClickingCancelButton()
    {
        var cut = Render<Rise.Client.PromotionCodes.PromotionCodes>();

        // Open create form
        cut.Find(".promotion-codes-heading button").Click();
        cut.FindAll(".promotion-code-form").ShouldNotBeEmpty();

        // Click Cancel button
        var cancelButton = cut.FindAll(".promotion-code-actions button")
            .First(b => b.TextContent.Trim() == "Cancel");
        cancelButton.Click();

        cut.FindAll(".promotion-code-form").ShouldBeEmpty();
    }

    [Fact]
    public void ActivateAnInactivePromotionCode()
    {
        var promo = new PromotionCodeDto.Index
        {
            Id = 1,
            Code = "WINTER26",
            DiscountType = PromotionCodeDiscountType.Fixed,
            Value = 50m,
            ValidFrom = new DateOnly(2026, 12, 1),
            ValidTo = new DateOnly(2026, 12, 31),
            AppliesTo = PromotionCodeAppliesTo.AllRates,
            IsActive = false
        };

        _promotionCodeService.GetIndexAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<PromotionCodeResponse.Index>.Success(new PromotionCodeResponse.Index
            {
                PromotionCodes = [promo]
            })));

        _promotionCodeService.ActivateAsync(1, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        var cut = Render<Rise.Client.PromotionCodes.PromotionCodes>();

        cut.Find(".promotion-code-switch input").Change(true);

        _promotionCodeService.Received(1).ActivateAsync(1, Arg.Any<CancellationToken>());
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldContain("Promotion code 'WINTER26' activated.");
    }

    [Fact]
    public void DeactivateAnActivePromotionCode()
    {
        var promo = new PromotionCodeDto.Index
        {
            Id = 1,
            Code = "SUMMER26",
            DiscountType = PromotionCodeDiscountType.Percentage,
            Value = 20m,
            ValidFrom = new DateOnly(2026, 6, 1),
            ValidTo = new DateOnly(2026, 8, 31),
            AppliesTo = PromotionCodeAppliesTo.AllRates,
            IsActive = true
        };

        _promotionCodeService.GetIndexAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<PromotionCodeResponse.Index>.Success(new PromotionCodeResponse.Index
            {
                PromotionCodes = [promo]
            })));

        _promotionCodeService.DeactivateAsync(1, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        var cut = Render<Rise.Client.PromotionCodes.PromotionCodes>();

        cut.Find(".promotion-code-switch input").Change(false);

        _promotionCodeService.Received(1).DeactivateAsync(1, Arg.Any<CancellationToken>());
        _toasts.Items.ShouldHaveSingleItem().Message.ShouldContain("Promotion code 'SUMMER26' deactivated.");
    }

    [Fact]
    public void ShowErrorAndRollbackSwitchWhenActivationFails()
    {
        var promo = new PromotionCodeDto.Index
        {
            Id = 1,
            Code = "SPRING26",
            DiscountType = PromotionCodeDiscountType.Percentage,
            Value = 10m,
            ValidFrom = new DateOnly(2026, 3, 1),
            ValidTo = new DateOnly(2026, 5, 31),
            AppliesTo = PromotionCodeAppliesTo.AllRates,
            IsActive = false
        };

        _promotionCodeService.GetIndexAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<PromotionCodeResponse.Index>.Success(new PromotionCodeResponse.Index
            {
                PromotionCodes = [promo]
            })));

        _promotionCodeService.ActivateAsync(1, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Error("Promotion code with ID '1' was not found.")));

        var cut = Render<Rise.Client.PromotionCodes.PromotionCodes>();

        cut.Find(".promotion-code-switch input").Change(true);

        var toast = _toasts.Items.ShouldHaveSingleItem();
        toast.Kind.ShouldBe(FeedbackKind.Error);
        toast.Message.ShouldContain("Promotion code with ID '1' was not found.");
        cut.Find(".promotion-code-switch input").HasAttribute("checked").ShouldBeFalse();
    }

    [Fact]
    public void RenderToggleSwitchInListAndCheckboxInCreateAndEditForms()
    {
        var promo = new PromotionCodeDto.Index
        {
            Id = 1,
            Code = "SUMMER26",
            DiscountType = PromotionCodeDiscountType.Percentage,
            Value = 20m,
            ValidFrom = new DateOnly(2026, 6, 1),
            ValidTo = new DateOnly(2026, 8, 31),
            AppliesTo = PromotionCodeAppliesTo.AllRates,
            IsActive = true
        };

        _promotionCodeService.GetIndexAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<PromotionCodeResponse.Index>.Success(new PromotionCodeResponse.Index
            {
                PromotionCodes = [promo]
            })));

        var cut = Render<Rise.Client.PromotionCodes.PromotionCodes>();

        // 1. Table list has a toggle switch (role="switch")
        var listSwitch = cut.Find(".promotion-code-switch input[role='switch']");
        listSwitch.ShouldNotBeNull();
        listSwitch.HasAttribute("checked").ShouldBeTrue();

        // 2. Open Create Form -> has a standard checkbox without role="switch"
        cut.Find(".promotion-codes-heading button").Click();
        var createCheckbox = cut.Find(".promotion-code-form #promotion-code-active");
        createCheckbox.GetAttribute("type").ShouldBe("checkbox");
        createCheckbox.HasAttribute("role").ShouldBeFalse();

        // Close form
        cut.FindAll(".promotion-code-actions button").First(b => b.TextContent.Trim() == "Cancel").Click();

        // 3. Open Edit Form -> has a standard checkbox without role="switch"
        cut.Find(".promotion-code-edit-btn").Click();
        var editCheckbox = cut.Find(".promotion-code-form #promotion-code-active");
        editCheckbox.GetAttribute("type").ShouldBe("checkbox");
        editCheckbox.HasAttribute("role").ShouldBeFalse();
    }

    [Fact]
    public void DisableSwitchWhileRowIsBeingEditedAndSyncFormWhenToggled()
    {
        var promo = new PromotionCodeDto.Index
        {
            Id = 1,
            Code = "SUMMER26",
            DiscountType = PromotionCodeDiscountType.Percentage,
            Value = 20m,
            ValidFrom = new DateOnly(2026, 6, 1),
            ValidTo = new DateOnly(2026, 8, 31),
            AppliesTo = PromotionCodeAppliesTo.AllRates,
            IsActive = true
        };

        _promotionCodeService.GetIndexAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<PromotionCodeResponse.Index>.Success(new PromotionCodeResponse.Index
            {
                PromotionCodes = [promo]
            })));

        _promotionCodeService.DeactivateAsync(1, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        var cut = Render<Rise.Client.PromotionCodes.PromotionCodes>();

        // Open edit form
        cut.Find(".promotion-code-edit-btn").Click();

        // Switch is disabled while row is being edited
        var switchInput = cut.Find(".promotion-code-switch input");
        switchInput.HasAttribute("disabled").ShouldBeTrue();

        // Checkbox in form starts checked
        var formCheckbox = cut.Find(".promotion-code-form #promotion-code-active");
        formCheckbox.HasAttribute("checked").ShouldBeTrue();

        // Toggling switch syncs _formModel.IsActive
        switchInput.Change(false);
        formCheckbox = cut.Find(".promotion-code-form #promotion-code-active");
        formCheckbox.HasAttribute("checked").ShouldBeFalse();
    }
}

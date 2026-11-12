using Ardalis.Result;
using NSubstitute;
using Rise.Client.PromotionCodes;
using Rise.Shared.Identity;
using Rise.Shared.PromotionCodes;
using Shouldly;
using Xunit.Abstractions;

namespace Rise.Client.Tests.PromotionCodes;

public class PromotionCodesPageShould : BunitContext
{
    private readonly IPromotionCodeService _promotionCodeService = Substitute.For<IPromotionCodeService>();

    public PromotionCodesPageShould(ITestOutputHelper outputHelper)
    {
        Services.AddXunitLogger(outputHelper);
        Services.AddSingleton(_promotionCodeService);
        this.AddAuthorization().SetAuthorized("TEST ADMIN").SetRoles(AppRoles.Administrator);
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
        cut.Find(".notification.is-success").TextContent.ShouldContain("Promotion code 'AUTUMN2026' created successfully.");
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

        // Check red notification box contains the error message and is not empty
        var errorBox = cut.Find(".notification.is-danger");
        errorBox.TextContent.ShouldContain("Code is invalid on the server.");
    }

    [Fact]
    public void OpenTheFormInAPopup()
    {
        var cut = Render<Rise.Client.PromotionCodes.PromotionCodes>();

        cut.Find(".promotion-codes-heading button").Click();

        cut.Find(".admin-dialog .promotion-code-form").ShouldNotBeNull();
    }
}

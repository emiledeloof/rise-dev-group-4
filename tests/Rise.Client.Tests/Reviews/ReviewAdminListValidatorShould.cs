using Rise.Shared.Reviews;
using Shouldly;

namespace Rise.Client.Reviews;

/// <summary>
/// tests for the validator of the admin review list, shared by the client and the server
/// </summary>
public class ReviewAdminListValidatorShould
{
    private readonly ReviewRequest.AdminList.Validator _validator = new();

    [Fact]
    public void AcceptTheDefaultRequest()
        => _validator.Validate(new ReviewRequest.AdminList()).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(-1, 20)]
    [InlineData(0, 0)]
    [InlineData(0, ReviewRequest.AdminList.Validator.MaxTake + 1)]
    public void RefuseAnInvalidPage(int skip, int take)
        => _validator.Validate(new ReviewRequest.AdminList { Skip = skip, Take = take }).IsValid.ShouldBeFalse();

    [Fact]
    public void PutThePageInTheQueryString()
        => new ReviewRequest.AdminList { Skip = 20, Take = 20 }.ToString().ShouldBe("?skip=20&take=20");
}

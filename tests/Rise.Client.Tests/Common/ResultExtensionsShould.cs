using Ardalis.Result;
using Shouldly;

namespace Rise.Client.Common;

/// <summary>
/// tests for <see cref="ResultExtensions"/>, plain c# so no rendering needed
/// </summary>
public class ResultExtensionsShould
{
    [Fact]
    public void ReturnTheMessageOfTheServer()
    {
        Result.Conflict("The name already exists.").FirstError("fallback").ShouldBe("The name already exists.");
    }

    [Fact]
    public void ReturnTheFirstValidationErrorWhenThereIsNoOtherMessage()
    {
        Result.Invalid(new ValidationError("The price must be positive."))
            .FirstError("fallback").ShouldBe("The price must be positive.");
    }

    [Fact]
    public void ReturnTheFallbackWhenTheServerSentNoMessage()
    {
        Result.NotFound().FirstError("fallback").ShouldBe("fallback");
    }
}

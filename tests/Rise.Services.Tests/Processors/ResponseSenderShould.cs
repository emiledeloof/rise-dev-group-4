using Ardalis.Result;
using FastEndpoints;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Rise.Services.Tests.Processors;

/// <summary>
/// tests for the GlobalResponseSender of the server, it turns the Result of a service into the http code the client reads
/// ! the client pages check these codes, eg a 409 shows "already booked", a wrong code shows the wrong message
/// </summary>
public class ResponseSenderShould
{
    [Theory]
    [InlineData(ResultStatus.Ok, StatusCodes.Status200OK)]
    [InlineData(ResultStatus.Created, StatusCodes.Status201Created)]
    [InlineData(ResultStatus.NoContent, StatusCodes.Status204NoContent)]
    [InlineData(ResultStatus.Invalid, StatusCodes.Status400BadRequest)]
    [InlineData(ResultStatus.Unauthorized, StatusCodes.Status401Unauthorized)]
    [InlineData(ResultStatus.Forbidden, StatusCodes.Status403Forbidden)]
    [InlineData(ResultStatus.NotFound, StatusCodes.Status404NotFound)]
    [InlineData(ResultStatus.Conflict, StatusCodes.Status409Conflict)]
    [InlineData(ResultStatus.Error, StatusCodes.Status422UnprocessableEntity)]
    [InlineData(ResultStatus.CriticalError, StatusCodes.Status500InternalServerError)]
    [InlineData(ResultStatus.Unavailable, StatusCodes.Status503ServiceUnavailable)]
    public async Task SendTheHttpCodeOfTheResult(ResultStatus status, int expected)
    {
        var httpContext = await SendAsync(ResultWith(status));

        httpContext.Response.StatusCode.ShouldBe(expected);
    }

    /// <summary>
    /// an endpoint that does not return a Result, eg a pdf file, is sent as it is with a 200
    /// </summary>
    [Fact]
    public async Task SendAnythingElseAsItIs()
    {
        var httpContext = await SendAsync(new { Name = "not a result" });

        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status200OK);
    }

    // runs the post processor on a fake request, like fastendpoints does after each endpoint
    private static async Task<HttpContext> SendAsync(object response)
    {
        var httpContext = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider(),
        };
        httpContext.Response.Body = new MemoryStream();

        var context = Substitute.For<IPostProcessorContext>();
        context.HttpContext.Returns(httpContext);
        context.Response.Returns(response);

        await CreateSender().PostProcessAsync(context, CancellationToken.None);
        return httpContext;
    }

    // ? the sender is internal to the server, so the test finds it by name instead of changing its visibility
    private static IGlobalPostProcessor CreateSender()
    {
        var type = typeof(Rise.Server.Endpoints.Payments.StripeWebhook).Assembly
            .GetType("Rise.Server.Processors.GlobalResponseSender", throwOnError: true)!;

        return (IGlobalPostProcessor)Activator.CreateInstance(type, nonPublic: true)!;
    }

    // one Result per status, built with the same factory methods the services use
    private static Ardalis.Result.IResult ResultWith(ResultStatus status) => status switch
    {
        ResultStatus.Ok => Result.Success(),
        ResultStatus.Created => Result.Created(1),
        ResultStatus.NoContent => Result.NoContent(),
        ResultStatus.Invalid => Result.Invalid(new ValidationError("wrong")),
        ResultStatus.Unauthorized => Result.Unauthorized(),
        ResultStatus.Forbidden => Result.Forbidden(),
        ResultStatus.NotFound => Result.NotFound(),
        ResultStatus.Conflict => Result.Conflict(),
        ResultStatus.Error => Result.Error("failed"),
        ResultStatus.CriticalError => Result.CriticalError("crashed"),
        ResultStatus.Unavailable => Result.Unavailable("down"),
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };
}

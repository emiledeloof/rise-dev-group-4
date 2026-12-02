using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Ardalis.Result;
using NSubstitute;
using Rise.Shared.Identity.Accounts;
using Shouldly;

namespace Rise.Client.Identity;

public class CookieAuthenticationStateProviderShould
{
    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<string> RequestedPaths { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestedPaths.Add(request.RequestUri?.PathAndQuery ?? string.Empty);
            return Task.FromResult(responder(request));
        }
    }

    private static (CookieAuthenticationStateProvider Provider, StubHttpMessageHandler Handler) CreateProvider(
        Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        var handler = new StubHttpMessageHandler(responder);
        var client = new HttpClient(handler) { BaseAddress = new Uri("https://localhost/") };
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SecureApi").Returns(client);

        return (new CookieAuthenticationStateProvider(factory), handler);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, object body) => new(status)
    {
        Content = JsonContent.Create(body),
    };

    [Fact]
    public async Task ReturnSuccessAndNotifyWhenLoginSucceeds()
    {
        var (provider, _) = CreateProvider(req => req.RequestUri?.AbsolutePath switch
        {
            "/api/identity/accounts/login" => JsonResponse(HttpStatusCode.OK, new { status = ResultStatus.Ok }),
            "/api/identity/accounts/info" => JsonResponse(HttpStatusCode.Unauthorized, new { status = ResultStatus.Unauthorized }),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        });

        var stateChanged = false;
        provider.AuthenticationStateChanged += _ => stateChanged = true;

        var result = await provider.LoginAsync("admin@example.com", "secret");

        result.IsSuccess.ShouldBeTrue();
        stateChanged.ShouldBeTrue();
    }

    [Fact]
    public async Task ReturnInvalidCredentialsWhenUnauthorizedLoginReturnsFailed()
    {
        var (provider, _) = CreateProvider(_ =>
            JsonResponse(HttpStatusCode.Unauthorized, new { status = ResultStatus.Unauthorized, errors = new[] { "Failed" } }));

        var result = await provider.LoginAsync("admin@example.com", "wrong");

        result.Status.ShouldBe(ResultStatus.Unauthorized);
        result.Errors.ShouldContain("Invalid email and/or password.");
        result.Errors.ShouldNotContain("Failed");
    }

    [Fact]
    public async Task ReturnLockoutMessageWhenUnauthorizedLoginReturnsLockedOut()
    {
        var (provider, _) = CreateProvider(_ =>
            JsonResponse(HttpStatusCode.Unauthorized, new { status = ResultStatus.Unauthorized, errors = new[] { "Lockedout" } }));

        var result = await provider.LoginAsync("admin@example.com", "wrong");

        result.Status.ShouldBe(ResultStatus.Unauthorized);
        result.Errors.ShouldContain("Your account is temporarily locked. Please try again later.");
    }

    [Fact]
    public async Task ReturnInvalidCredentialsWhenUnauthorizedLoginHasEmptyBody()
    {
        var (provider, _) = CreateProvider(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent(string.Empty, Encoding.UTF8, "application/json"),
        });

        var result = await provider.LoginAsync("admin@example.com", "wrong");

        result.Status.ShouldBe(ResultStatus.Unauthorized);
        result.Errors.ShouldContain("Invalid email and/or password.");
    }

    [Fact]
    public async Task DistinguishServerErrorFromInvalidCredentialsOnLogin()
    {
        var (provider, _) = CreateProvider(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent(string.Empty, Encoding.UTF8, "application/json"),
        });

        var result = await provider.LoginAsync("admin@example.com", "secret");

        result.IsSuccess.ShouldBeFalse();
        result.Status.ShouldBe(ResultStatus.Error);
        result.Errors.ShouldNotContain("Invalid email and/or password.");
    }

    [Fact]
    public async Task DistinguishUnexpectedExceptionFromInvalidCredentialsOnLogin()
    {
        var (provider, _) = CreateProvider(_ => throw new HttpRequestException("Network failure"));

        var result = await provider.LoginAsync("admin@example.com", "secret");

        result.IsSuccess.ShouldBeFalse();
        result.Status.ShouldBe(ResultStatus.Error);
        result.Errors.ShouldNotContain("Invalid email and/or password.");
    }

    [Fact]
    public async Task BuildAuthenticatedPrincipalWhenInfoSucceeds()
    {
        var info = new AccountResponse.Info
        {
            Email = "admin@example.com",
            IsEmailConfirmed = true,
            Claims = new Dictionary<string, string>
            {
                [ClaimTypes.Name] = "ignored-duplicate",
                ["custom_claim"] = "custom_value",
            },
            Roles = ["Administrator"],
        };

        var (provider, _) = CreateProvider(_ =>
            JsonResponse(HttpStatusCode.OK, new { value = info, status = ResultStatus.Ok }));

        var state = await provider.GetAuthenticationStateAsync();

        state.User.Identity.ShouldNotBeNull();
        state.User.Identity.IsAuthenticated.ShouldBeTrue();
        state.User.Identity.Name.ShouldBe("admin@example.com");
        state.User.IsInRole("Administrator").ShouldBeTrue();
        state.User.FindFirst("custom_claim")?.Value.ShouldBe("custom_value");
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task ReturnUnauthenticatedPrincipalWhenInfoEndpointFails(HttpStatusCode statusCode)
    {
        var (provider, _) = CreateProvider(_ => new HttpResponseMessage(statusCode)
        {
            Content = new StringContent("not json", Encoding.UTF8, "text/plain"),
        });

        var state = await provider.GetAuthenticationStateAsync();

        state.User.Identity?.IsAuthenticated.ShouldNotBe(true);
    }

    [Fact]
    public async Task HandleRequestFailuresGracefullyInLogoutAsync()
    {
        var (provider, handler) = CreateProvider(req =>
        {
            if (req.RequestUri?.AbsolutePath == "/api/identity/accounts/logout")
                throw new HttpRequestException("Network failure");

            return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        });

        var stateChanged = false;
        provider.AuthenticationStateChanged += _ => stateChanged = true;

        await Should.NotThrowAsync(() => provider.LogoutAsync());

        handler.RequestedPaths.ShouldContain("/api/identity/accounts/logout");
        stateChanged.ShouldBeTrue();
    }

    [Fact]
    public async Task ReadChangePasswordResultSafely()
    {
        var (provider, _) = CreateProvider(_ =>
            JsonResponse(HttpStatusCode.OK, new { status = ResultStatus.Ok }));

        var result = await provider.ChangePasswordAsync(new AccountRequest.ChangePassword
        {
            CurrentPassword = "OldPassword123!",
            NewPassword = "NewPassword123!",
            ConfirmPassword = "NewPassword123!",
        });

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task ReturnTrueInCheckAuthenticatedAsyncWhenUserIsAuthenticated()
    {
        var info = new AccountResponse.Info
        {
            Email = "admin@example.com",
            IsEmailConfirmed = true,
            Claims = new Dictionary<string, string>(),
            Roles = ["Administrator"],
        };

        var (provider, _) = CreateProvider(_ =>
            JsonResponse(HttpStatusCode.OK, new { value = info, status = ResultStatus.Ok }));

        var isAuthenticated = await provider.CheckAuthenticatedAsync();

        isAuthenticated.ShouldBeTrue();
    }

    [Fact]
    public async Task ReturnFalseInCheckAuthenticatedAsyncWhenInfoReturnsUnauthorized()
    {
        var (provider, _) = CreateProvider(_ =>
            JsonResponse(HttpStatusCode.Unauthorized, new { status = ResultStatus.Unauthorized }));

        var isAuthenticated = await provider.CheckAuthenticatedAsync();

        isAuthenticated.ShouldBeFalse();
    }
}

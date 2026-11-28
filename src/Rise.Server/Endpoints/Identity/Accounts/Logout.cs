using Microsoft.AspNetCore.Identity;

namespace Rise.Server.Endpoints.Identity.Accounts;

/// <summary>
/// Logout Endpoint.
/// See https://fast-endpoints.com/
/// </summary>
/// <param name="signInManager"></param>
/// <param name="logger"></param>
public class Logout(SignInManager<IdentityUser> signInManager, ILogger<Logout> logger) : EndpointWithoutRequest
{
    public override void Configure()
    {
        Post("/api/identity/accounts/logout");
    }

    public override async Task<Result> HandleAsync(CancellationToken ct)
    {
        await signInManager.SignOutAsync();
        logger.LogInformation("Admin logout for {Email} from {RemoteIp}",
            User.Identity?.Name, HttpContext.Connection.RemoteIpAddress?.ToString());
        return Result.NoContent();
    }
}
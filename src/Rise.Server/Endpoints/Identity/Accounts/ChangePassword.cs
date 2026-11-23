using Microsoft.AspNetCore.Identity;
using Rise.Shared.Identity;
using Rise.Shared.Identity.Accounts;

namespace Rise.Server.Endpoints.Identity.Accounts;

/// <summary>
/// Lets the logged in admin change their own password.
/// </summary>
public class ChangePassword(UserManager<IdentityUser> userManager, SignInManager<IdentityUser> signInManager, ILogger<ChangePassword> logger)
    : Endpoint<AccountRequest.ChangePassword, Result>
{
    public override void Configure()
    {
        Post("/api/identity/accounts/change-password");
        Policies(AppPolicies.AdministratorsOnly);
    }

    public override async Task<Result> ExecuteAsync(AccountRequest.ChangePassword req, CancellationToken ct)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
            return Result.Unauthorized();

        var result = await userManager.ChangePasswordAsync(user, req.CurrentPassword!, req.NewPassword!);
        if (!result.Succeeded)
            return Result.Invalid(result.Errors.Select(e => new ValidationError(e.Description)));

        // the security stamp changed, renew the cookie so the admin stays logged in
        await signInManager.RefreshSignInAsync(user);
        logger.LogInformation("Admin password changed for {Email} from {RemoteIp}",
            user.Email, HttpContext.Connection.RemoteIpAddress?.ToString());
        return Result.Success();
    }
}

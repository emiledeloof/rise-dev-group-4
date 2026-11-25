using Microsoft.AspNetCore.Identity;
using Rise.Shared.Identity.Accounts;

namespace Rise.Server.Endpoints.Identity.Accounts;

/// <summary>
/// Login Endpoint.
/// See https://fast-endpoints.com/
/// </summary>
/// <param name="signInManager"></param>
/// <param name="logger"></param>
public class Login(SignInManager<IdentityUser> signInManager, ILogger<Login> logger) : Endpoint<AccountRequest.Login, Result>
{
    private const bool UseCookies = true;
    private const bool UseSessionCookies = true;
    public override void Configure()
    {
        Post("/api/identity/accounts/login");
        AllowAnonymous();
        Options(x => x.RequireRateLimiting("login"));
    }

    public override async Task<Result> ExecuteAsync(AccountRequest.Login req, CancellationToken ctx)
    {
        var useCookieScheme = UseCookies || UseSessionCookies;
        var isPersistent = UseCookies && (UseSessionCookies != true);
        signInManager.AuthenticationScheme = useCookieScheme ? IdentityConstants.ApplicationScheme : IdentityConstants.BearerScheme;

        var result = await signInManager.PasswordSignInAsync(req.Email!, req.Password!, isPersistent, lockoutOnFailure: true);

        if (result.RequiresTwoFactor)
        {
            if (!string.IsNullOrEmpty(req.TwoFactorCode))
            {
                result = await signInManager.TwoFactorAuthenticatorSignInAsync(req.TwoFactorCode, isPersistent, rememberClient: isPersistent);
            }
            else if (!string.IsNullOrEmpty(req.TwoFactorRecoveryCode))
            {
                result = await signInManager.TwoFactorRecoveryCodeSignInAsync(req.TwoFactorRecoveryCode);
            }
        }

        // * security log for Loki, never log the password or 2FA codes
        var remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString();

        if (result.IsLockedOut)
        {
            logger.LogWarning("Login rejected, account locked out for {Email} from {RemoteIp}", req.Email, remoteIp);
            return Result.Unauthorized(result.ToString());
        }

        if (!result.Succeeded)
        {
            logger.LogWarning("Failed login for {Email} from {RemoteIp}: {Reason}", req.Email, remoteIp, result.ToString());
            return Result.Unauthorized(result.ToString());
        }

        // Administrator is the only role and there is no self-registration, so every login is an admin login.
        logger.LogInformation("Successful admin login for {Email} from {RemoteIp}", req.Email, remoteIp);

        // The signInManager already produced the needed response in the form of a cookie or bearer token.

        return Result.Success();
    }
}
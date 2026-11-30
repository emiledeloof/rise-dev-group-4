using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Rise.Client.Common;
using Rise.Shared.Identity.Accounts;

namespace Rise.Client.Identity;

/// <summary>
/// Handles authentication state for cookie-based auth.
/// </summary>
/// <param name="httpClientFactory">Factory to retrieve the authenticated API client.</param>
public class CookieAuthenticationStateProvider(IHttpClientFactory httpClientFactory) : AuthenticationStateProvider, IAccountManager
{
    private const string InvalidCredentialsMessage = "Invalid email and/or password.";
    private const string UnexpectedLoginErrorMessage = "An unexpected error occurred while signing in. Please try again.";
    private const string ChangePasswordErrorMessage = "Could not change the password, please try again.";

    /// <summary>
    /// Special auth client configured with cookie credentials.
    /// </summary>
    private readonly HttpClient httpClient = httpClientFactory.CreateClient("SecureApi");

    /// <summary>
    /// Authentication state.
    /// </summary>
    private bool authenticated;

    /// <summary>
    /// Default principal for anonymous (not authenticated) users.
    /// </summary>
    private readonly ClaimsPrincipal unauthenticated = new(new ClaimsIdentity());

    /// <summary>
    /// User login.
    /// </summary>
    /// <param name="email">The user's email address.</param>
    /// <param name="password">The user's password.</param>
    /// <returns>The <see cref="Result"/> of the login request.</returns>
    public async Task<Result> LoginAsync(string email, string password)
    {
        try
        {
            using var response = await httpClient.PostAsJsonAsync("/api/identity/accounts/login", new AccountRequest.Login
            {
                Email = email,
                Password = password,
            });

            var result = await ResultReader.ReadAsync(response);

            if (response.IsSuccessStatusCode && result.IsSuccess)
            {
                NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
                return result;
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                return result.Status == ResultStatus.Unauthorized && result.Errors.Any()
                    ? result
                    : Result.Unauthorized(InvalidCredentialsMessage);
            }

            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Could not log in user.");
            return Result.Error(UnexpectedLoginErrorMessage);
        }
    }

    /// <summary>
    /// Get authentication state.
    /// </summary>
    /// <remarks>
    /// Called by Blazor anytime an authentication-based decision needs to be made, then cached
    /// until the changed state notification is raised.
    /// </remarks>
    /// <returns>The authentication state asynchronous request.</returns>
    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        authenticated = false;
        // default to not authenticated
        var user = unauthenticated;

        try
        {
            using var response = await httpClient.GetAsync("/api/identity/accounts/info");
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                return new AuthenticationState(user);
            }

            var result = await ResultReader.ReadAsync<AccountResponse.Info>(response);
            if (result.IsSuccess && result.Value is { } info)
            {
                var claims = new List<Claim>
                {
                    new(ClaimTypes.Name, info.Email),
                    new(ClaimTypes.Email, info.Email),
                };

                claims.AddRange(
                    info.Claims
                        .Where(c => c.Key is not (ClaimTypes.Name or ClaimTypes.Email or ClaimTypes.Role))
                        .Select(c => new Claim(c.Key, c.Value)));

                claims.AddRange(info.Roles.Select(r => new Claim(ClaimTypes.Role, r)));

                var identity = new ClaimsIdentity(claims, nameof(CookieAuthenticationStateProvider));
                user = new ClaimsPrincipal(identity);
                authenticated = true;
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Could not retrieve authentication state.");
        }

        return new AuthenticationState(user);
    }

    public async Task LogoutAsync()
    {
        try
        {
            using var response = await httpClient.PostAsync("/api/identity/accounts/logout", null);
            if (!response.IsSuccessStatusCode)
            {
                Log.Warning("Logout request failed with HTTP status {StatusCode}.", (int)response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Could not log out user.");
        }
        finally
        {
            authenticated = false;
            NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
        }
    }

    public async Task<bool> CheckAuthenticatedAsync()
    {
        await GetAuthenticationStateAsync();
        return authenticated;
    }

    public async Task<Result> ChangePasswordAsync(AccountRequest.ChangePassword request)
    {
        try
        {
            using var response = await httpClient.PostAsJsonAsync("/api/identity/accounts/change-password", request);
            return await ResultReader.ReadAsync(response);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Could not change password.");
            return Result.Error(ChangePasswordErrorMessage);
        }
    }
}

using Rise.Shared.Identity.Accounts;

namespace Rise.Client.Identity;

/// <summary>
/// Account management services.
/// </summary>
public interface IAccountManager
{
    /// <summary>
    /// Signs an administrator in with email and password.
    /// </summary>
    /// <param name="email">User's email.</param>
    /// <param name="password">User's password.</param>
    /// <returns>The <see cref="Result"/> of the login request.</returns>
    Task<Result> LoginAsync(string email, string password);

    /// <summary>
    /// Signs out the currently logged-in user.
    /// </summary>
    /// <returns>The asynchronous task.</returns>
    Task LogoutAsync();

    /// <summary>
    /// Checks whether the current user is authenticated.
    /// </summary>
    Task<bool> CheckAuthenticatedAsync();

    /// <summary>
    /// Changes the password of the currently logged-in user.
    /// </summary>
    Task<Result> ChangePasswordAsync(AccountRequest.ChangePassword request);
}

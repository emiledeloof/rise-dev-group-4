namespace Rise.Client.Common;

/// <summary>
/// helpers to turn a result of the api into a text for the user
/// </summary>
public static class ResultExtensions
{
    /// <summary>
    /// message of the server, for example the name already exists, then the first validation error, or the fallback when there is none
    /// </summary>
    public static string FirstError(this Ardalis.Result.IResult result, string fallback)
        => result.Errors.FirstOrDefault(error => !string.IsNullOrWhiteSpace(error))
           ?? result.ValidationErrors.Select(error => error.ErrorMessage).FirstOrDefault(message => !string.IsNullOrWhiteSpace(message))
           ?? fallback;
}

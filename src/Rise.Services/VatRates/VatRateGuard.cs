using Microsoft.EntityFrameworkCore;
using Rise.Persistence;

namespace Rise.Services.VatRates;

/// <summary>
/// checks a VAT pct from a form is one of the managed VAT rates
/// the shared validators also run in the browser and can't see the database, so this check lives on the server
/// </summary>
internal static class VatRateGuard
{
    public const string Message = "Please pick one of the VAT rates.";

    /// <summary>
    /// null when the pct is a rate that is not deleted, else the invalid result to return
    /// </summary>
    public static async Task<Result?> EnsureManagedAsync(
        ApplicationDbContext dbContext,
        decimal percentage,
        string field,
        CancellationToken ctx)
    {
        // decimals compare by value, 22 equals the 22.00 of the database
        var isManaged = await dbContext.VatRates
            .AnyAsync(x => !x.IsDeleted && x.Percentage == percentage, ctx);

        return isManaged
            ? null
            : Result.Invalid(new ValidationError(field, Message));
    }
}

using Microsoft.EntityFrameworkCore;
using Rise.Domain.Rooms;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Shared.Common;
using Rise.Shared.RatePricing;
using Rise.Shared.Settings;
using Rise.Services.VatRates;

namespace Rise.Services.RatePricing;

/// <summary>
/// saves the pricing of a rate from the edit form of the admin rates page
/// same idea as RoomService
/// </summary>
public class RatePricingService(ApplicationDbContext dbContext) : IRatePricingService
{
    public async Task<Result<GeneralSettingsDto>> GetGeneralSettingsAsync(CancellationToken ctx = default)
    {
        var settings = await dbContext.GeneralSettings
            .AsNoTracking()
            .SingleAsync(item => item.Id == GeneralSettings.SingletonId, ctx);

        return Result.Success(ToDto(settings));
    }

    public async Task<Result<GeneralSettingsDto>> UpdateGeneralSettingsAsync(
        GeneralSettingsRequest.Update request,
        CancellationToken ctx = default)
    {
        // * a disabled VAT can keep a rate that was deleted since, its dropdown is locked on the page
        if (request.IsVatEnabled &&
            await VatRateGuard.EnsureManagedAsync(dbContext, request.VatPercentage, nameof(request.VatPercentage), ctx) is { } invalidVat)
            return invalidVat;

        var settings = await dbContext.GeneralSettings
            .SingleAsync(item => item.Id == GeneralSettings.SingletonId, ctx);
        settings.Update(request.IsVatEnabled, request.VatPercentage);
        settings.ChangeMaxBookingNights(request.MaxBookingNights);
        settings.ChangeBookingWindowMonths(request.BookingWindowMonths);
        await dbContext.SaveChangesAsync(ctx);

        return Result.Success(ToDto(settings));
    }

    /// <summary>
    /// saves the pricing of one rate, NotFound if the rate does not exist
    /// </summary>
    public async Task<Result> EditAsync(RatePricingRequest.Edit request, CancellationToken ctx = default)
    {
        // ! tracked on purpose, EF must follow the rate to save the changes
        // ! the policy is loaded too, EF only clears the link of a non refundable rate when it knows the old one
        var rate = await dbContext.Rates
            .Include(r => r.IncludedServices)
            .Include(r => r.RefundPolicy)
            .FirstOrDefaultAsync(r => r.Id == request.RateId && !r.IsDeleted, ctx);

        if (rate is null)
        {
            Log.Warning("Rate {RateId} not found", request.RateId);
            return Result.NotFound($"Rate with Id '{request.RateId}' was not found.");
        }

        // * the setters in Rate refuse invalid values, last safety net after the validator
        rate.PricePerNight = request.PricePerNight;
        rate.IsActive = request.IsActive;
        rate.MinNights = request.MinNights;
        rate.StartDate = request.StartDate;
        rate.EndDate = request.EndDate;

        // ! before the rename below, a rate renamed after its new policy drops the translations of its old name
        if (request.Translations is not null)
        {
            foreach (var language in Languages.Supported.Where(l => l != Languages.Default))
            {
                var texts = request.Translations.GetValueOrDefault(language);
                rate.SetTranslation(language, texts?.Name, texts?.Description);
            }
        }

        // * bool from the page back to the domain enum
        var newPolicy = request.IsRefundable ? CancellationPolicy.Refundable : CancellationPolicy.NonRefundable;

        // ! before the policy is set, the old one is needed to know if it changed
        RenameAfterPolicy(rate, newPolicy);

        if (request.IsRefundable)
        {
            // a refundable rate follows the policy picked in the form, managed on the policies page
            var refundPolicy = await dbContext.RefundPolicies
                .FirstOrDefaultAsync(p => p.Id == request.RefundPolicyId && !p.IsDeleted, ctx);

            if (refundPolicy is null)
            {
                Log.Warning("Refund policy {RefundPolicyId} not found", request.RefundPolicyId);
                return Result.NotFound($"Refund policy with Id '{request.RefundPolicyId}' was not found.");
            }

            rate.MakeRefundable(refundPolicy);
        }
        else
        {
            rate.MakeNonRefundable();
        }

        if (request.IncludedServiceIds is not null)
        {
            var ids = request.IncludedServiceIds.ToList();
            var services = ids.Count == 0
                ? []
                : await dbContext.ExtraServices
                    .Where(s => ids.Contains(s.Id) && !s.IsDeleted)
                    .ToListAsync(ctx);
            rate.SetIncludedServices(services);
        }

        await dbContext.SaveChangesAsync(ctx);

        // what is saved now, useful to debug
        Log.Information(
            "Rate {RateId} updated, price {Price}, min nights {MinNights}, dates {StartDate} - {EndDate}, refundable {IsRefundable}, policy {RefundPolicyId}",
            request.RateId,
            request.PricePerNight,
            request.MinNights,
            request.StartDate,
            request.EndDate,
            request.IsRefundable,
            request.RefundPolicyId);

        return Result.Success();
    }

    // default name and conditions of a non refundable rate, eg from the seed
    private const string NonRefundableName = "Non-refundable";
    private const string NonRefundableConditions = "No refund after booking";

    // default name of a refundable rate
    private const string RefundableName = "Refundable";

    /// <summary>
    /// a rate named after its policy follows it, eg Non-refundable becomes Refundable when the box is checked
    /// a custom name, eg Breakfast included, is never changed
    /// </summary>
    private static void RenameAfterPolicy(Rate rate, CancellationPolicy newPolicy)
    {
        // same policy, nothing to rename
        if (newPolicy == rate.CancellationPolicy)
            return;

        if (newPolicy == CancellationPolicy.Refundable && rate.Name == NonRefundableName)
        {
            rate.Name = RefundableName;
            rate.ClearTranslations();
            // * no refund after booking is wrong now, the guest sees the refund rules instead
            if (rate.Description == NonRefundableConditions)
                rate.Description = null;
        }
        else if (newPolicy == CancellationPolicy.NonRefundable && rate.Name == RefundableName)
        {
            rate.Name = NonRefundableName;
            rate.ClearTranslations();
            rate.Description ??= NonRefundableConditions;
        }
    }

    private static GeneralSettingsDto ToDto(GeneralSettings settings) => new()
    {
        IsVatEnabled = settings.IsVatEnabled,
        VatPercentage = settings.VatPercentage,
        MaxBookingNights = settings.MaxBookingNights,
        BookingWindowMonths = settings.BookingWindowMonths,
    };
}

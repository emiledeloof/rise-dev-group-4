using Microsoft.EntityFrameworkCore;
using Rise.Domain.Settings;
using Rise.Persistence;
using Rise.Services.Common;
using Rise.Shared.Common;
using Rise.Services.Pricing;
using Rise.Shared.ExtraServices;
using DomainCadence = Rise.Domain.ExtraServices.ChargeCadence;
using DomainExtraService = Rise.Domain.ExtraServices.ExtraService;
using SharedCadence = Rise.Shared.ExtraServices.ChargeCadence;
using Rise.Services.VatRates;

namespace Rise.Services.ExtraServices;

/// <summary>
/// Handles business logic and persistence for extra services.
/// </summary>
public class ExtraServiceService(ApplicationDbContext dbContext, ILanguageProvider languageProvider) : IExtraServiceService
{
    public async Task<Result<ExtraServiceResponse.Index>> GetIndexAsync(bool onlyActive = false, CancellationToken ctx = default)
    {
        var query = dbContext.ExtraServices
            .AsNoTracking()
            .Where(s => !s.IsDeleted);

        if (onlyActive)
        {
            query = query.Where(s => s.IsActive);
        }

        var rows = await query
            .OrderBy(s => s.Name)
            .Select(s => new
            {
                Dto = new ExtraServiceDto.Index
                {
                    Id = s.Id,
                    Name = s.Name,
                    Description = s.Description,
                    Price = s.Price,
                    Cadence = (SharedCadence)s.Cadence,
                    IsPerPerson = s.IsPerPerson,
                    VatPercentage = s.VatPercentage,
                    IsActive = s.IsActive
                },
                // ! entity framework cant build a dictionary in the query, so the rows are read here and mapped below
                Translations = s.Translations.Select(t => new { t.Language, t.Name, t.Description }).ToList(),
            })
            .ToListAsync(ctx);

        var services = rows.Select(row =>
        {
            row.Dto.Translations = row.Translations.ToDictionary(t => t.Language, t => new ExtraServiceDto.Texts { Name = t.Name, Description = t.Description });
            return row.Dto;
        }).ToList();

        return Result.Success(new ExtraServiceResponse.Index { Services = services });
    }

    public async Task<Result<ExtraServiceResponse.Index>> GetAvailableAsync(CancellationToken ctx = default)
    {
        var settings = await dbContext.GeneralSettings
            .AsNoTracking()
            .SingleAsync(x => x.Id == GeneralSettings.SingletonId, ctx);

        var result = await GetIndexAsync(onlyActive: true, ctx);

        var language = languageProvider.Language;
        foreach (var service in result.Value.Services)
        {
            // the admin enters the price without VAT like the rates, the guest sees what they pay, with the VAT of the extra itself
            service.Price = PriceCalculator.InclusiveOfVat(service.Price, settings.IsVatEnabled, service.VatPercentage);

            // * the texts of the guest language, each one falls back to english on its own
            var texts = service.Translations.GetValueOrDefault(language);
            service.Name = texts?.Name ?? service.Name;
            service.Description = texts?.Description ?? service.Description;
            service.Translations = new Dictionary<string, ExtraServiceDto.Texts>();
        }

        return result;
    }

    public async Task<Result<ExtraServiceResponse.Create>> CreateAsync(ExtraServiceRequest.Create request, CancellationToken ctx = default)
    {
        if (await NameIsTakenAsync(request.Name, null, ctx))
            return Result.Conflict($"An extra service named '{request.Name.Trim()}' already exists.");

        if (await VatRateGuard.EnsureManagedAsync(dbContext, request.VatPercentage, nameof(request.VatPercentage), ctx) is { } invalidVat)
            return invalidVat;

        var service = new DomainExtraService(
            request.Name,
            request.Price,
            (DomainCadence)request.Cadence,
            request.IsPerPerson,
            request.Description,
            request.VatPercentage);
        SetTranslations(service, request.Translations);

        dbContext.ExtraServices.Add(service);
        await dbContext.SaveChangesAsync(ctx);

        Log.Information("Extra service {ExtraServiceId} '{Name}' created", service.Id, service.Name);

        return Result.Success(new ExtraServiceResponse.Create
        {
            Id = service.Id,
            Name = service.Name
        });
    }

    public async Task<Result> EditAsync(ExtraServiceRequest.Edit request, CancellationToken ctx = default)
    {
        var service = await dbContext.ExtraServices
            .FirstOrDefaultAsync(s => s.Id == request.Id && !s.IsDeleted, ctx);

        if (service is null)
            return Result.NotFound($"Extra service with ID '{request.Id}' was not found.");

        if (await NameIsTakenAsync(request.Name, service.Id, ctx))
            return Result.Conflict($"An extra service named '{request.Name.Trim()}' already exists.");

        if (await VatRateGuard.EnsureManagedAsync(dbContext, request.VatPercentage, nameof(request.VatPercentage), ctx) is { } invalidVat)
            return invalidVat;

        service.Update(
            request.Name,
            request.Price,
            (DomainCadence)request.Cadence,
            request.IsPerPerson,
            request.Description,
            request.VatPercentage);

        service.IsActive = request.IsActive;
        SetTranslations(service, request.Translations);

        await dbContext.SaveChangesAsync(ctx);

        Log.Information("Extra service {ExtraServiceId} updated", service.Id);

        return Result.Success();
    }

    public Task<Result> ActivateAsync(int id, CancellationToken ctx = default)
        => ChangeActiveAsync(id, true, ctx);

    public Task<Result> DeactivateAsync(int id, CancellationToken ctx = default)
        => ChangeActiveAsync(id, false, ctx);

    private async Task<Result> ChangeActiveAsync(int id, bool isActive, CancellationToken ctx)
    {
        var service = await dbContext.ExtraServices
            .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, ctx);

        if (service is null)
            return Result.NotFound($"Extra service with ID '{id}' was not found.");

        if (isActive)
            service.Activate();
        else
            service.Deactivate();

        await dbContext.SaveChangesAsync(ctx);

        Log.Information("Extra service {ExtraServiceId} active status set to {IsActive}", service.Id, service.IsActive);

        return Result.Success();
    }

    // null leaves the translations as they are, a language missing in the dict loses its translation
    private static void SetTranslations(DomainExtraService service, Dictionary<string, ExtraServiceDto.Texts>? translations)
    {
        if (translations is null)
            return;

        foreach (var language in Languages.Supported.Where(l => l != Languages.Default))
        {
            var texts = translations.GetValueOrDefault(language);
            service.SetTranslation(language, texts?.Name, texts?.Description);
        }
    }

    private async Task<bool> NameIsTakenAsync(string name, int? currentId, CancellationToken ctx)
    {
        var trimmedName = name.Trim().ToLower();

        return await dbContext.ExtraServices
            .AnyAsync(s => !s.IsDeleted
                && (currentId == null || s.Id != currentId)
                && s.Name.ToLower() == trimmedName, ctx);
    }
}

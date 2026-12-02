using KundaliEngine.Domain.Entities;
using KundaliEngine.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace KundaliEngine.API.Services.Locations;

public sealed class LocationProviderSettingsService : ILocationProviderSettingsService
{
    private readonly KundaliDbContext _dbContext;

    public LocationProviderSettingsService(KundaliDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<LocationProviderSetting> GetAsync(CancellationToken cancellationToken)
    {
        return await _dbContext.LocationProviderSettings
            .AsNoTracking()
            .SingleAsync(setting => setting.Id == 1, cancellationToken);
    }

    public async Task<LocationProviderSetting> SetPrimaryProviderAsync(string providerId, CancellationToken cancellationToken)
    {
        var normalizedProvider = providerId.Trim().ToLowerInvariant() switch
        {
            "horalife" => LocationProviderIds.HoraLife,
            "nominatim" => LocationProviderIds.Nominatim,
            _ => throw new ArgumentException("Choose a supported location provider.", nameof(providerId))
        };

        var setting = await _dbContext.LocationProviderSettings
            .SingleAsync(item => item.Id == 1, cancellationToken);
        setting.PrimaryProviderId = normalizedProvider;
        setting.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return setting;
    }
}

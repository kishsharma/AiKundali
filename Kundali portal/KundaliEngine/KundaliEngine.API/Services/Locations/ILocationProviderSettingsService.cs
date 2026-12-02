using KundaliEngine.Domain.Entities;

namespace KundaliEngine.API.Services.Locations;

public interface ILocationProviderSettingsService
{
    Task<LocationProviderSetting> GetAsync(CancellationToken cancellationToken);

    Task<LocationProviderSetting> SetPrimaryProviderAsync(string providerId, CancellationToken cancellationToken);
}

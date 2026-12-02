using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace KundaliEngine.API.Services.Locations;

public sealed class LocationSearchService : ILocationSearchService
{
    private readonly IReadOnlyDictionary<string, ILocationSearchProvider> _providers;
    private readonly ILocationProviderSettingsService _providerSettings;
    private readonly IMemoryCache _cache;
    private readonly LocationProviderOptions _options;
    private readonly ILogger<LocationSearchService> _logger;

    public LocationSearchService(
        IEnumerable<ILocationSearchProvider> providers,
        ILocationProviderSettingsService providerSettings,
        IMemoryCache cache,
        IOptions<LocationProviderOptions> options,
        ILogger<LocationSearchService> logger)
    {
        _providers = providers.ToDictionary(provider => provider.ProviderId, StringComparer.OrdinalIgnoreCase);
        _providerSettings = providerSettings;
        _cache = cache;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<IReadOnlyList<LocationSearchResult>> SearchAsync( string query, string? countryCode,  int? limit,   CancellationToken cancellationToken)
    {
        var normalizedQuery = query.Trim();
        var normalizedCountry = string.IsNullOrWhiteSpace(countryCode)
            ? _options.DefaultCountryCode.Trim().ToUpperInvariant()
            : countryCode.Trim().ToUpperInvariant();
        var normalizedLimit = Math.Clamp(limit ?? _options.ResultLimit, 1, 10);
        var settings = await _providerSettings.GetAsync(cancellationToken);
        var primaryProvider = _providers[settings.PrimaryProviderId];
        var cacheKey = $"location:{primaryProvider.ProviderId}:{LocationProviderIds.Nominatim}:{normalizedCountry}:{normalizedLimit}:{normalizedQuery.ToLowerInvariant()}";

        if (_cache.TryGetValue(cacheKey, out IReadOnlyList<LocationSearchResult>? cached) && cached != null)
        {
            return cached;
        }

        IReadOnlyList<LocationSearchResult> results;
        if (string.Equals(primaryProvider.ProviderId, LocationProviderIds.HoraLife, StringComparison.OrdinalIgnoreCase))
        {
            if (string.Equals(normalizedCountry, "IN", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    results = await primaryProvider.SearchAsync(normalizedQuery, normalizedCountry, normalizedLimit, cancellationToken);
                    if (results.Count > 0)
                    {
                        _cache.Set(cacheKey, results, TimeSpan.FromMinutes(Math.Max(1, _options.CacheMinutes)));
                        return results;
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    _logger.LogWarning(exception, "HoraLife location catalog failed; falling back to {ProviderId}.", LocationProviderIds.Nominatim);
                }
            }

            results = await _providers[LocationProviderIds.Nominatim]
                .SearchAsync(normalizedQuery, normalizedCountry, normalizedLimit, cancellationToken);
        }
        else
        {
            results = await primaryProvider.SearchAsync(normalizedQuery, normalizedCountry, normalizedLimit, cancellationToken);
        }

        _cache.Set(cacheKey, results, TimeSpan.FromMinutes(Math.Max(1, _options.CacheMinutes)));
        return results;
    }
}

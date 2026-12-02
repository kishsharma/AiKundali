using KundaliEngine.API.Services.Locations;
using KundaliEngine.Domain.Entities;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace KundaliEngine.Location.Tests;

public sealed class LocationProviderTests
{
    [Fact]
    public async Task HoraLifeProviderSearchesPackagedCatalogWithoutNetwork()
    {
        var databasePath = FindPackagedCatalog();
        var provider = new HoraLifeLocationSearchProvider(
            Options.Create(new LocationCatalogOptions { DatabasePath = databasePath }),
            NullLogger<HoraLifeLocationSearchProvider>.Instance);

        var results = await provider.SearchAsync("umbai", "IN", 5, CancellationToken.None);

        var mumbai = Assert.Single(results, result => result.City == "Mumbai");
        Assert.Equal("IN", mumbai.CountryCode);
        Assert.Equal("India", mumbai.Country);
        Assert.Equal("Asia/Kolkata", mumbai.Timezone);
        Assert.Contains("Mumbai", mumbai.DisplayName);
        Assert.False(string.IsNullOrWhiteSpace(mumbai.State));
    }

    [Fact]
    public async Task HoraLifeProviderDoesNotAnswerNonIndiaSearches()
    {
        var provider = new HoraLifeLocationSearchProvider(
            Options.Create(new LocationCatalogOptions { DatabasePath = "missing.sqlite" }),
            NullLogger<HoraLifeLocationSearchProvider>.Instance);

        var results = await provider.SearchAsync("London", "GB", 5, CancellationToken.None);

        Assert.Empty(results);
    }

    [Fact]
    public async Task LocalMatchDoesNotCallThirdParty()
    {
        var local = new FakeProvider(LocationProviderIds.HoraLife, Result("Mumbai"));
        var thirdParty = new FakeProvider(LocationProviderIds.Nominatim, Result("Provider Mumbai"));
        var service = CreateSearchService(LocationProviderIds.HoraLife, local, thirdParty);

        var results = await service.SearchAsync("Mumbai", "IN", 5, CancellationToken.None);

        Assert.Equal("Mumbai", Assert.Single(results).Name);
        Assert.Equal(1, local.CallCount);
        Assert.Equal(0, thirdParty.CallCount);
    }

    [Fact]
    public async Task LocalNoMatchFallsBackToNominatim()
    {
        var local = new FakeProvider(LocationProviderIds.HoraLife);
        var thirdParty = new FakeProvider(LocationProviderIds.Nominatim, Result("Nominatim result"));
        var service = CreateSearchService(LocationProviderIds.HoraLife, local, thirdParty);

        var results = await service.SearchAsync("Unknown place", "IN", 5, CancellationToken.None);

        Assert.Equal("Nominatim result", Assert.Single(results).Name);
        Assert.Equal(1, local.CallCount);
        Assert.Equal(1, thirdParty.CallCount);
    }

    [Fact]
    public async Task UnsupportedCountryUsesNominatimWithoutLocalCall()
    {
        var local = new FakeProvider(LocationProviderIds.HoraLife);
        var thirdParty = new FakeProvider(LocationProviderIds.Nominatim, Result("London"));
        var service = CreateSearchService(LocationProviderIds.HoraLife, local, thirdParty);

        var results = await service.SearchAsync("London", "GB", 5, CancellationToken.None);

        Assert.Equal("London", Assert.Single(results).Name);
        Assert.Equal(0, local.CallCount);
        Assert.Equal(1, thirdParty.CallCount);
    }

    [Fact]
    public async Task LocalDatabaseFailureFallsBackToNominatim()
    {
        var local = new FakeProvider(LocationProviderIds.HoraLife) { ShouldThrow = true };
        var thirdParty = new FakeProvider(LocationProviderIds.Nominatim, Result("Nominatim result"));
        var service = CreateSearchService(LocationProviderIds.HoraLife, local, thirdParty);

        var results = await service.SearchAsync("Mumbai", "IN", 5, CancellationToken.None);

        Assert.Equal("Nominatim result", Assert.Single(results).Name);
        Assert.Equal(1, local.CallCount);
        Assert.Equal(1, thirdParty.CallCount);
    }

    [Fact]
    public async Task NominatimPrimaryDoesNotCallLocalProvider()
    {
        var local = new FakeProvider(LocationProviderIds.HoraLife);
        var thirdParty = new FakeProvider(LocationProviderIds.Nominatim, Result("Nominatim result"));
        var service = CreateSearchService(LocationProviderIds.Nominatim, local, thirdParty);

        var results = await service.SearchAsync("Mumbai", "IN", 5, CancellationToken.None);

        Assert.Equal("Nominatim result", Assert.Single(results).Name);
        Assert.Equal(0, local.CallCount);
        Assert.Equal(1, thirdParty.CallCount);
    }

    [Fact]
    public async Task ProviderSwitchUsesASeparateCacheEntry()
    {
        var settings = new FakeSettings(LocationProviderIds.HoraLife);
        var local = new FakeProvider(LocationProviderIds.HoraLife, Result("Offline Mumbai"));
        var thirdParty = new FakeProvider(LocationProviderIds.Nominatim, Result("Nominatim Mumbai"));
        var service = CreateSearchService(settings, local, thirdParty);

        var localResult = await service.SearchAsync("Mumbai", "IN", 5, CancellationToken.None);
        settings.ProviderId = LocationProviderIds.Nominatim;
        var thirdPartyResult = await service.SearchAsync("Mumbai", "IN", 5, CancellationToken.None);

        Assert.Equal("Offline Mumbai", Assert.Single(localResult).Name);
        Assert.Equal("Nominatim Mumbai", Assert.Single(thirdPartyResult).Name);
        Assert.Equal(1, local.CallCount);
        Assert.Equal(1, thirdParty.CallCount);
    }

    private static LocationSearchService CreateSearchService(
        string providerId,
        params FakeProvider[] providers) => CreateSearchService(new FakeSettings(providerId), providers);

    private static LocationSearchService CreateSearchService(
        FakeSettings settings,
        params FakeProvider[] providers)
    {
        return new LocationSearchService(
            providers,
            settings,
            new MemoryCache(new MemoryCacheOptions()),
            Options.Create(new LocationProviderOptions { CacheMinutes = 60, ResultLimit = 5, DefaultCountryCode = "IN" }),
            NullLogger<LocationSearchService>.Instance);
    }

    private static IReadOnlyList<LocationSearchResult> Result(string name) =>
    [
        new LocationSearchResult
        {
            Id = name,
            Name = name,
            DisplayName = name,
            Latitude = 19.076,
            Longitude = 72.8777,
            City = name,
            Country = "India",
            CountryCode = "IN",
            Timezone = "Asia/Kolkata"
        }
    ];

    private static string FindPackagedCatalog()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "KundaliEngine.API", "Data", "Locations", "locations-india.sqlite");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException("Packaged HoraLife location catalog was not found from the test output path.");
    }

    private sealed class FakeSettings(string providerId) : ILocationProviderSettingsService
    {
        public string ProviderId { get; set; } = providerId;

        public Task<LocationProviderSetting> GetAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new LocationProviderSetting { Id = 1, PrimaryProviderId = ProviderId });

        public Task<LocationProviderSetting> SetPrimaryProviderAsync(string providerId, CancellationToken cancellationToken)
        {
            ProviderId = providerId;
            return GetAsync(cancellationToken);
        }
    }

    private sealed class FakeProvider(string providerId, IReadOnlyList<LocationSearchResult>? results = null) : ILocationSearchProvider
    {
        public string ProviderId { get; } = providerId;
        public string DisplayName => ProviderId;
        public IReadOnlyList<LocationSearchResult> Results { get; } = results ?? [];
        public int CallCount { get; private set; }
        public bool ShouldThrow { get; init; }

        public Task<IReadOnlyList<LocationSearchResult>> SearchAsync(
            string query,
            string countryCode,
            int limit,
            CancellationToken cancellationToken)
        {
            CallCount++;
            if (ShouldThrow)
            {
                throw new IOException("Simulated local catalog failure.");
            }

            return Task.FromResult(Results);
        }
    }
}

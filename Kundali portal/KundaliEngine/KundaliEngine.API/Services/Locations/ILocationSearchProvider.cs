namespace KundaliEngine.API.Services.Locations;

public interface ILocationSearchProvider
{
    string ProviderId { get; }

    string DisplayName { get; }

    Task<IReadOnlyList<LocationSearchResult>> SearchAsync( string query, string countryCode,    int limit,     CancellationToken cancellationToken);
}

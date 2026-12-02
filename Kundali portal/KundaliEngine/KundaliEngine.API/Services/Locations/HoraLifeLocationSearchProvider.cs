using System.Data;
using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace KundaliEngine.API.Services.Locations;

public sealed class HoraLifeLocationSearchProvider : ILocationSearchProvider
{
    private readonly LocationCatalogOptions _options;
    private readonly ILogger<HoraLifeLocationSearchProvider> _logger;

    public HoraLifeLocationSearchProvider(
        IOptions<LocationCatalogOptions> options,
        ILogger<HoraLifeLocationSearchProvider> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public string ProviderId => LocationProviderIds.HoraLife;

    public string DisplayName => "HoraLife Offline";

    public async Task<IReadOnlyList<LocationSearchResult>> SearchAsync(
        string query,
        string countryCode,
        int limit,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(countryCode, "IN", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        var databasePath = Path.IsPathRooted(_options.DatabasePath)
            ? _options.DatabasePath
            : Path.Combine(AppContext.BaseDirectory, _options.DatabasePath);
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Cache = SqliteCacheMode.Shared,
            Pooling = true
        };
        var normalizedQuery = Normalize(query);
        if (normalizedQuery.Length == 0)
        {
            return [];
        }

        await using var connection = new SqliteConnection(builder.ToString());
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT "Id", "City", "State", "Country", "CountryCode", "Latitude", "Longitude", "TimezoneId"
            FROM "Locations"
            WHERE "CountryCode" = $countryCode
              AND "CityNormalized" LIKE $pattern
            ORDER BY
              CASE WHEN "CityNormalized" = $exact THEN 0
                   WHEN "CityNormalized" LIKE $prefix THEN 1
                   ELSE 2 END,
              "CityNormalized", "State", "Latitude", "Longitude"
            LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$countryCode", "IN");
        command.Parameters.AddWithValue("$pattern", $"%{normalizedQuery}%");
        command.Parameters.AddWithValue("$exact", normalizedQuery);
        command.Parameters.AddWithValue("$prefix", $"{normalizedQuery}%");
        command.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 10));

        var results = new List<LocationSearchResult>();
        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess, cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var city = reader.GetString(1);
            var state = reader.IsDBNull(2) ? null : reader.GetString(2);
            var country = reader.GetString(3);
            var countryIso = reader.GetString(4);
            var displayName = string.Join(", ", new[] { city, state, country }.Where(value => !string.IsNullOrWhiteSpace(value)));

            results.Add(new LocationSearchResult
            {
                Id = reader.GetString(0),
                Name = city,
                DisplayName = displayName,
                Latitude = reader.GetDouble(5),
                Longitude = reader.GetDouble(6),
                City = city,
                State = state,
                Country = country,
                CountryCode = countryIso,
                Timezone = reader.IsDBNull(7) ? "Asia/Kolkata" : reader.GetString(7)
            });
        }

        _logger.LogDebug("HoraLife location catalog returned {ResultCount} results for country {CountryCode}.", results.Count, countryCode);
        return results;
    }

    private static string Normalize(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(character))
            {
                builder.Append(char.ToLowerInvariant(character));
            }
        }

        return builder.ToString();
    }
}

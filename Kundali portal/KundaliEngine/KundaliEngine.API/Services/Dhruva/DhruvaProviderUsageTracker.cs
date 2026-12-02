using System.Collections.Concurrent;
using System.Globalization;

namespace KundaliEngine.API.Services.Dhruva;

public sealed record DhruvaProviderUsageSnapshot
{
    public string Provider { get; init; } = string.Empty;

    public string Model { get; init; } = string.Empty;

    public string UsagePool { get; init; } = "shared";

    public int? TokensPerMinuteLimit { get; init; }

    public int? TokensPerMinuteRemaining { get; init; }

    public string? TokensResetAfter { get; init; }

    public int? RequestsPerDayLimit { get; init; }

    public int? RequestsPerDayRemaining { get; init; }

    public string? RequestsResetAfter { get; init; }

    public DateTimeOffset ObservedAtUtc { get; init; }
}

public interface IDhruvaProviderUsageTracker
{
    void Capture(HttpResponseMessage response, string baseUrl, string model, string usagePool);

    IReadOnlyList<DhruvaProviderUsageSnapshot> GetSnapshots();
}

public sealed class DhruvaProviderUsageTracker : IDhruvaProviderUsageTracker
{
    private const string TokensLimitHeader = "x-ratelimit-limit-tokens";
    private const string TokensRemainingHeader = "x-ratelimit-remaining-tokens";
    private const string TokensResetHeader = "x-ratelimit-reset-tokens";
    private const string RequestsLimitHeader = "x-ratelimit-limit-requests";
    private const string RequestsRemainingHeader = "x-ratelimit-remaining-requests";
    private const string RequestsResetHeader = "x-ratelimit-reset-requests";

    private readonly ConcurrentDictionary<string, DhruvaProviderUsageSnapshot> _snapshots = new(StringComparer.OrdinalIgnoreCase);

    public void Capture(HttpResponseMessage response, string baseUrl, string model, string usagePool)
    {
        var pool = string.IsNullOrWhiteSpace(usagePool) ? "shared" : usagePool.Trim();
        _snapshots[pool] = new DhruvaProviderUsageSnapshot
        {
            Provider = ProviderName(baseUrl),
            Model = model,
            UsagePool = pool,
            TokensPerMinuteLimit = ReadIntHeader(response, TokensLimitHeader),
            TokensPerMinuteRemaining = ReadIntHeader(response, TokensRemainingHeader),
            TokensResetAfter = ReadHeader(response, TokensResetHeader),
            RequestsPerDayLimit = ReadIntHeader(response, RequestsLimitHeader),
            RequestsPerDayRemaining = ReadIntHeader(response, RequestsRemainingHeader),
            RequestsResetAfter = ReadHeader(response, RequestsResetHeader),
            ObservedAtUtc = DateTimeOffset.UtcNow,
        };
    }

    public IReadOnlyList<DhruvaProviderUsageSnapshot> GetSnapshots() =>
        _snapshots.Values
            .OrderBy(snapshot => snapshot.UsagePool, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private static string ProviderName(string baseUrl)
    {
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri))
        {
            return baseUrl;
        }

        var host = uri.Host;
        if (host.EndsWith("groq.com", StringComparison.OrdinalIgnoreCase))
        {
            return "Groq";
        }

        return host.StartsWith("api.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host;
    }

    private static int? ReadIntHeader(HttpResponseMessage response, string name)
    {
        var value = ReadHeader(response, name);
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null;
    }

    private static string? ReadHeader(HttpResponseMessage response, string name)
    {
        if (response.Headers.TryGetValues(name, out var responseValues))
        {
            return responseValues.FirstOrDefault();
        }

        if (response.Content?.Headers.TryGetValues(name, out var contentValues) == true)
        {
            return contentValues.FirstOrDefault();
        }

        return null;
    }
}

using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace KundaliEngine.KnowledgeBase.Services;

/// <summary>Shared localized message templates used by Kundali APIs and calculations.</summary>
public static class KundaliReportTextCatalog
{
    private sealed record Entry(string Key, string Source, string Text);
    private static readonly ConcurrentDictionary<string, IReadOnlyList<Entry>> Catalogs = new(StringComparer.Ordinal);

    public static string LocalizeText(string? text, string? language)
    {
        if (string.IsNullOrEmpty(text)) return text ?? string.Empty;
        var locale = Normalize(language);
        if (locale == "en") return text;

        foreach (var entry in GetCatalog(locale).OrderByDescending(item => item.Source.Length))
        {
            var pattern = $"(?<![\\p{{L}}]){Regex.Escape(entry.Source)}(?![\\p{{L}}])";
            text = Regex.Replace(text, pattern, _ => entry.Text, RegexOptions.CultureInvariant);
        }
        return text;
    }

    public static string Format(string key, string? language, IReadOnlyDictionary<string, string>? arguments = null)
    {
        var locale = Normalize(language);
        var entry = GetCatalog(locale).FirstOrDefault(item => item.Key.Equals(key, StringComparison.Ordinal));
        entry ??= locale == "en" ? null : GetCatalog("en").FirstOrDefault(item => item.Key.Equals(key, StringComparison.Ordinal));
        if (entry is null) return key;

        var result = entry.Text;
        if (arguments is null) return result;
        foreach (var argument in arguments)
            result = result.Replace("{" + argument.Key + "}", argument.Value, StringComparison.Ordinal);
        return result;
    }

    public static IReadOnlyList<string> GetMissingKeys(string? language)
    {
        var locale = Normalize(language);
        if (locale == "en") return Array.Empty<string>();
        var englishKeys = GetCatalog("en").Select(item => item.Key).ToHashSet(StringComparer.Ordinal);
        var localizedKeys = GetCatalog(locale).Select(item => item.Key).ToHashSet(StringComparer.Ordinal);
        return englishKeys.Except(localizedKeys, StringComparer.Ordinal).OrderBy(key => key, StringComparer.Ordinal).ToArray();
    }

    private static IReadOnlyList<Entry> GetCatalog(string locale) => Catalogs.GetOrAdd(locale, LoadCatalog);

    private static IReadOnlyList<Entry> LoadCatalog(string locale)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Data", "Localization", $"KundaliReportMessages.{locale}.json");
        if (!File.Exists(path)) return Array.Empty<Entry>();

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        if (!document.RootElement.TryGetProperty("entries", out var entries) || entries.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"Report message catalog has no entries array: {path}");

        return entries.EnumerateArray()
            .Select(entry => new Entry(
                entry.GetProperty("key").GetString() ?? string.Empty,
                entry.GetProperty("source").GetString() ?? string.Empty,
                entry.GetProperty("text").GetString() ?? string.Empty))
            .Where(entry => !string.IsNullOrWhiteSpace(entry.Key) && !string.IsNullOrWhiteSpace(entry.Source))
            .ToArray();
    }

    private static string Normalize(string? language) => language?.Trim().ToLowerInvariant() switch
    {
        "hi" => "hi",
        "kn" => "kn",
        _ => "en"
    };
}

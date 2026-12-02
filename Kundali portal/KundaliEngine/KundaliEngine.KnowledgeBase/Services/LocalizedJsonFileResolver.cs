namespace KundaliEngine.KnowledgeBase.Services;

/// <summary>Resolves locale-suffixed knowledge files while retaining compatibility with unsuffixed English data.</summary>
internal static class LocalizedJsonFileResolver
{
    public static string Resolve(string baseFilePath, string? language)
    {
        var directory = Path.GetDirectoryName(baseFilePath) ?? string.Empty;
        var extension = Path.GetExtension(baseFilePath);
        var stem = Path.GetFileNameWithoutExtension(baseFilePath);
        var locale = NormalizeLanguage(language);

        if (locale != "en")
        {
            var localizedPath = Path.Combine(directory, $"{stem}.{locale}{extension}");
            if (File.Exists(localizedPath))
            {
                return localizedPath;
            }
        }

        var englishPath = Path.Combine(directory, $"{stem}.en{extension}");
        if (File.Exists(englishPath))
        {
            return englishPath;
        }

        if (File.Exists(baseFilePath))
        {
            return baseFilePath;
        }

        throw new FileNotFoundException($"Knowledge file was not found for locale '{locale}': {baseFilePath}", baseFilePath);
    }

    public static string NormalizeLanguage(string? language) => language?.Trim().ToLowerInvariant() switch
    {
        "hi" => "hi",
        "kn" => "kn",
        _ => "en"
    };
}

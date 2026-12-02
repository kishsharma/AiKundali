using KundaliEngine.Domain.Models;
using System.Text.Json;

namespace KundaliEngine.KnowledgeBase.Services
{
    public class YogaMetadataService
    {
        private readonly string _jsonPath;
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Dictionary<string, YogaMeta>> _catalogs = new();

        public YogaMetadataService(string jsonPath)
        {
            _jsonPath = jsonPath;
            _ = GetCatalog("en");
        }

        public YogaMeta? GetYoga(string key) => GetYoga(key, "en");

        public YogaMeta? GetYoga(string key, string? language)
        {
            var locale = LocalizedJsonFileResolver.NormalizeLanguage(language);
            if (GetCatalog(locale).TryGetValue(key, out var yoga))
            {
                return yoga;
            }

            return locale == "en" || !GetCatalog("en").TryGetValue(key, out var englishYoga)
                ? null
                : englishYoga;
        }

        public IEnumerable<YogaMeta> GetAllYogas() => GetCatalog("en").Values;

        public IEnumerable<YogaMeta> GetAllYogas(string? language) => GetCatalog(language).Values;

        private Dictionary<string, YogaMeta> GetCatalog(string? language)
        {
            var locale = LocalizedJsonFileResolver.NormalizeLanguage(language);
            return _catalogs.GetOrAdd(locale, value =>
            {
                var path = LocalizedJsonFileResolver.Resolve(_jsonPath, value);
                var root = JsonSerializer.Deserialize<YogaJsonRoot>(File.ReadAllText(path));
                return root?.Items?.ToDictionary(y => y.Key, y => y, StringComparer.OrdinalIgnoreCase) ?? new();
            });
        }
    }

    // Helper for root structure in Yogas.json
    public class YogaJsonRoot
    {
        public string Version { get; set; } = string.Empty;
        public string Note { get; set; } = string.Empty;
        public List<YogaMeta> Items { get; set; } = new();
    }
}

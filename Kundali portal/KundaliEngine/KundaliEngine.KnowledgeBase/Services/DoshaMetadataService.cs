using KundaliEngine.Domain.Models;
using System.Text.Json;

namespace KundaliEngine.KnowledgeBase.Services
{
    public class DoshaMetadataService
    {
        private readonly string _jsonPath;
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Dictionary<string, DoshaMeta>> _catalogs = new();

        public DoshaMetadataService(string jsonPath)
        {
            _jsonPath = jsonPath;
            _ = GetCatalog("en");
        }

        public DoshaMeta? GetDosha(string key) => GetDosha(key, "en");

        public DoshaMeta? GetDosha(string key, string? language)
        {
            var locale = LocalizedJsonFileResolver.NormalizeLanguage(language);
            if (GetCatalog(locale).TryGetValue(key, out var dosha))
            {
                return dosha;
            }

            return locale == "en" || !GetCatalog("en").TryGetValue(key, out var englishDosha)
                ? null
                : englishDosha;
        }

        public IEnumerable<DoshaMeta> GetAllDoshas() => GetCatalog("en").Values;

        public IEnumerable<DoshaMeta> GetAllDoshas(string? language) => GetCatalog(language).Values;

        private Dictionary<string, DoshaMeta> GetCatalog(string? language)
        {
            var locale = LocalizedJsonFileResolver.NormalizeLanguage(language);
            return _catalogs.GetOrAdd(locale, value =>
            {
                var path = LocalizedJsonFileResolver.Resolve(_jsonPath, value);
                var root = JsonSerializer.Deserialize<DoshaJsonRoot>(File.ReadAllText(path));
                return root?.Items?.ToDictionary(d => d.Key, d => d, StringComparer.OrdinalIgnoreCase) ?? new();
            });
        }
    }

    public class DoshaJsonRoot
    {
        public string Version { get; set; } = string.Empty;
        public string Note { get; set; } = string.Empty;
        public List<DoshaMeta> Items { get; set; } = new();
    }
}

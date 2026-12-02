using System.Text.Json;
using System.Text.Json.Serialization;

namespace KundaliEngine.KnowledgeBase.Services
{
    public class NakshatraMetadataService
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private readonly string _nakshatraDataPath;

        public NakshatraMetadataService(string nakshatraDataPath)
        {
            _nakshatraDataPath = nakshatraDataPath;
        }

        public string GetPadaAkshara(string nakshatraName, int pada)
        {
            if (string.IsNullOrWhiteSpace(nakshatraName) || pada < 1 || pada > 4)
            {
                return string.Empty;
            }

            var path = Path.Combine(_nakshatraDataPath, $"{nakshatraName}.json");
            if (!File.Exists(path))
            {
                return string.Empty;
            }

            var json = File.ReadAllText(path);
            var root = JsonSerializer.Deserialize<NakshatraMeta>(json, JsonOptions);
            return root?.Padas.FirstOrDefault(p => p.Number == pada)?.Akshara ?? string.Empty;
        }

        public string GetPadaSyllable(string nakshatraName, int pada)
        {
            if (string.IsNullOrWhiteSpace(nakshatraName) || pada < 1 || pada > 4)
            {
                return string.Empty;
            }

            var path = Path.Combine(_nakshatraDataPath, $"{nakshatraName}.json");
            if (!File.Exists(path))
            {
                return string.Empty;
            }

            var json = File.ReadAllText(path);
            var root = JsonSerializer.Deserialize<NakshatraMeta>(json, JsonOptions);
            var padaMeta = root?.Padas.FirstOrDefault(p => p.Number == pada);
            return padaMeta?.Syllable ?? padaMeta?.Akshara ?? string.Empty;
        }

        public NakshatraMeta? GetNakshatra(string nakshatraName) => GetNakshatra(nakshatraName, "en");

        public NakshatraMeta? GetNakshatra(string nakshatraName, string? language)
        {
            if (string.IsNullOrWhiteSpace(nakshatraName))
            {
                return null;
            }

            var basePath = Path.Combine(_nakshatraDataPath, $"{nakshatraName}.json");
            string path;
            try
            {
                path = LocalizedJsonFileResolver.Resolve(basePath, language);
            }
            catch (FileNotFoundException)
            {
                return null;
            }

            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<NakshatraMeta>(json, JsonOptions);
        }

        public sealed class NakshatraMeta
        {
            public string Name { get; set; } = string.Empty;
            public List<NakshatraPadaMeta> Padas { get; set; } = new();
            public string Lord { get; set; } = string.Empty;
            public string Symbol { get; set; } = string.Empty;
            public string Nature { get; set; } = string.Empty;
            public string EmotionalNature { get; set; } = string.Empty;
            public string CommunicationStyle { get; set; } = string.Empty;
            public string DecisionMaking { get; set; } = string.Empty;
            [JsonConverter(typeof(FlexibleStringListConverter))]
            public List<string> Relationships { get; set; } = new();
            [JsonConverter(typeof(FlexibleStringListConverter))]
            public List<string> PositiveTraits { get; set; } = new();
            [JsonConverter(typeof(FlexibleStringListConverter))]
            public List<string> NegativeTraits { get; set; } = new();
            [JsonConverter(typeof(FlexibleStringListConverter))]
            public List<string> Strengths { get; set; } = new();
            [JsonConverter(typeof(FlexibleStringListConverter))]
            public List<string> Weaknesses { get; set; } = new();
            public string Gana { get; set; } = string.Empty;
            public string Yoni { get; set; } = string.Empty;
            public string Nadi { get; set; } = string.Empty;
            public string Varna { get; set; } = string.Empty;
            [JsonConverter(typeof(FlexibleStringListConverter))]
            public List<string> Vashya { get; set; } = new();
            public Dictionary<string, string?>? Dosha { get; set; } = new();
            public string FastingDay { get; set; } = string.Empty;
            public List<string> BusinessSuitability { get; set; } = new();
        }

        public sealed class NakshatraPadaMeta
        {
            public int Number { get; set; }
            public string Syllable { get; set; } = string.Empty;
            public string Akshara { get; set; } = string.Empty;
        }

        private sealed class FlexibleStringListConverter : JsonConverter<List<string>>
        {
            public override List<string> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == JsonTokenType.String)
                {
                    var value = reader.GetString();
                    return string.IsNullOrWhiteSpace(value) ? new List<string>() : new List<string> { value };
                }

                if (reader.TokenType == JsonTokenType.StartArray)
                {
                    var values = JsonSerializer.Deserialize<List<string>>(ref reader, options);
                    return values?.Where(value => !string.IsNullOrWhiteSpace(value)).ToList() ?? new List<string>();
                }

                if (reader.TokenType == JsonTokenType.Null)
                {
                    return new List<string>();
                }

                using var document = JsonDocument.ParseValue(ref reader);
                return new List<string> { document.RootElement.ToString() };
            }

            public override void Write(Utf8JsonWriter writer, List<string> value, JsonSerializerOptions options)
            {
                JsonSerializer.Serialize(writer, value, options);
            }
        }
    }
}


using System.Text.Json;

namespace KundaliEngine.KnowledgeBase.Services
{
    public class YoniCompatibilityService
    {
        private readonly YoniCompatibilityMeta _meta;

        public YoniCompatibilityService(string jsonPath)
        {
            var json = File.ReadAllText(jsonPath);
            _meta = JsonSerializer.Deserialize<YoniCompatibilityMeta>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new YoniCompatibilityMeta();
        }

        public double GetScore(string boyYoni, string girlYoni)
        {
            if (string.IsNullOrWhiteSpace(boyYoni) || string.IsNullOrWhiteSpace(girlYoni))
            {
                return _meta.NeutralScore;
            }

            var boy = NormalizeYoni(boyYoni);
            var girl = NormalizeYoni(girlYoni);
            var boyIndex = _meta.YoniOrder.FindIndex(value => value.Equals(boy, StringComparison.OrdinalIgnoreCase));
            var girlIndex = _meta.YoniOrder.FindIndex(value => value.Equals(girl, StringComparison.OrdinalIgnoreCase));
            // The configured matrix uses the bride as rows and the groom as
            // columns, preserving the directional table convention.
            if (boyIndex >= 0 && girlIndex >= 0 &&
                _meta.Scores.Count == _meta.YoniOrder.Count &&
                _meta.Scores[girlIndex].Count == _meta.YoniOrder.Count)
            {
                return _meta.Scores[girlIndex][boyIndex];
            }

            if (boy.Equals(girl, StringComparison.OrdinalIgnoreCase))
            {
                return _meta.SameScore;
            }

            if (IsPairIn(_meta.FriendlyPairs, boyYoni, girlYoni))
            {
                return _meta.FriendlyScore;
            }

            if (IsPairIn(_meta.UnfriendlyPairs, boyYoni, girlYoni))
            {
                return _meta.UnfriendlyScore;
            }

            return IsPairIn(_meta.EnemyPairs, boyYoni, girlYoni) ? _meta.EnemyScore : _meta.NeutralScore;
        }

        private static string NormalizeYoni(string value) => value.Trim().Equals("Goat", StringComparison.OrdinalIgnoreCase)
            ? "Sheep"
            : value.Trim();

        private static bool IsPairIn(List<List<string>> pairs, string first, string second)
        {
            return pairs.Any(pair =>
                pair.Count == 2 &&
                ((pair[0].Equals(first, StringComparison.OrdinalIgnoreCase) &&
                  pair[1].Equals(second, StringComparison.OrdinalIgnoreCase)) ||
                 (pair[0].Equals(second, StringComparison.OrdinalIgnoreCase) &&
                  pair[1].Equals(first, StringComparison.OrdinalIgnoreCase))));
        }

        private sealed class YoniCompatibilityMeta
        {
            public double SameScore { get; set; } = 4;
            public double FriendlyScore { get; set; } = 3;
            public double NeutralScore { get; set; } = 2;
            public double UnfriendlyScore { get; set; } = 1;
            public double EnemyScore { get; set; } = 0;
            public List<string> YoniOrder { get; set; } = new();
            public List<List<double>> Scores { get; set; } = new();
            public List<List<string>> FriendlyPairs { get; set; } = new();
            public List<List<string>> UnfriendlyPairs { get; set; } = new();
            public List<List<string>> EnemyPairs { get; set; } = new();
        }
    }
}

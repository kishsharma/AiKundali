using KundaliEngine.Domain.Enums;
using KundaliEngine.Domain.Models;
using KundaliEngine.KnowledgeBase.Services;

namespace KundaliEngine.API.Services.Compatibility;

public sealed class CompatibilityNatureProfileBuilder
{
    private readonly RashiMetadataService _rashiMetadata;
    private readonly NakshatraMetadataService _nakshatraMetadata;

    public CompatibilityNatureProfileBuilder(
        RashiMetadataService rashiMetadata,
        NakshatraMetadataService nakshatraMetadata)
    {
        _rashiMetadata = rashiMetadata;
        _nakshatraMetadata = nakshatraMetadata;
    }

    public CompatibilityPersonNature Build(string? name, KundaliChart chart, string? language)
    {
        var moon = chart.PlanetPositions.FirstOrDefault(position => position.Planet == Planet.Moon);
        var profile = Build(
            name,
            chart.AscendantSign.ToString(),
            moon?.Sign.ToString(),
            moon?.Nakshatra.ToString(),
            moon?.Pada ?? 0,
            language);
        var lagnaLordName = SignLord(chart.AscendantSign);
        var lagnaLord = chart.PlanetPositions.FirstOrDefault(position => position.Planet.ToString() == lagnaLordName);
        if (lagnaLord is not null)
        {
            profile.LagnaLord = new CompatibilityLagnaLordEvidence
            {
                Planet = lagnaLordName,
                Sign = lagnaLord.Sign.ToString(),
                House = (int)lagnaLord.House,
                Strength = Limit(lagnaLord.DetailedStrength, 100)
            };
        }

        return profile;
    }

    public CompatibilityPersonNature Build(
        string? name,
        string? lagnaSign,
        string? moonSign,
        string? nakshatraName,
        int pada,
        string? language)
    {
        var locale = NormalizeLanguage(language);
        var lagna = ReadSignNature(lagnaSign, locale);
        var moon = ReadSignNature(moonSign, locale);
        var nakshatra = string.IsNullOrWhiteSpace(nakshatraName)
            ? null
            : _nakshatraMetadata.GetNakshatra(nakshatraName, locale);

        return new CompatibilityPersonNature
        {
            Name = Limit(name, 80),
            LagnaSign = lagnaSign ?? string.Empty,
            MoonSign = moonSign ?? string.Empty,
            JanmaNakshatra = nakshatraName ?? string.Empty,
            Pada = pada is >= 1 and <= 4 ? pada : 0,
            Lagna = lagna,
            MoonRashi = moon,
            Nakshatra = new CompatibilityNakshatraNature
            {
                Name = nakshatra?.Name ?? nakshatraName ?? string.Empty,
                Nature = Limit(nakshatra?.Nature, 90),
                EmotionalNature = Limit(nakshatra?.EmotionalNature, 100),
                CommunicationStyle = Limit(nakshatra?.CommunicationStyle, 100),
                DecisionMaking = Limit(nakshatra?.DecisionMaking, 100),
                Relationships = string.Join(", ", Take(nakshatra?.Relationships, 3, 55)),
                PositiveTraits = Take(nakshatra?.PositiveTraits, 3, 70),
                GrowthAreas = Take(nakshatra?.NegativeTraits, 2, 70)
            }
        };
    }

    private CompatibilitySignNature ReadSignNature(string? sign, string language)
    {
        if (string.IsNullOrWhiteSpace(sign))
        {
            return new CompatibilitySignNature { Sign = sign ?? string.Empty };
        }

        var rashi = _rashiMetadata.GetRashiBySign(sign, language);
        if (rashi is null)
        {
            return new CompatibilitySignNature { Sign = sign };
        }

        return new CompatibilitySignNature
        {
            Sign = rashi.EnglishName.Length > 0 ? rashi.EnglishName : sign,
            Quality = Limit(rashi.Quality, 140),
            Personality = Limit(rashi.Personality, 300),
            Relationships = Limit(rashi.Relationships, 180),
            Strengths = Take(rashi.Strengths, 3, 70),
            GrowthAreas = Take(rashi.Weaknesses, 2, 70)
        };
    }

    private static string NormalizeLanguage(string? language) =>
        language?.Trim().ToLowerInvariant() switch
        {
            "hi" => "hi",
            "kn" => "kn",
            _ => "en"
        };

    private static string SignLord(ZodiacSign sign) => sign switch
    {
        ZodiacSign.Aries or ZodiacSign.Scorpio => "Mars",
        ZodiacSign.Taurus or ZodiacSign.Libra => "Venus",
        ZodiacSign.Gemini or ZodiacSign.Virgo => "Mercury",
        ZodiacSign.Cancer => "Moon",
        ZodiacSign.Leo => "Sun",
        ZodiacSign.Sagittarius or ZodiacSign.Pisces => "Jupiter",
        _ => "Saturn"
    };

    private static List<string> Take(IEnumerable<string>? values, int count, int maxLength) =>
        values?.Where(value => !string.IsNullOrWhiteSpace(value))
            .Take(count)
            .Select(value => Limit(value, maxLength))
            .ToList() ?? new List<string>();

    private static string Limit(string? value, int maxLength)
    {
        var text = value?.Trim() ?? string.Empty;
        return text.Length <= maxLength ? text : text[..maxLength].TrimEnd();
    }
}

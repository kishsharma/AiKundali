using KundaliEngine.Astrology.Services.Astrology;
using KundaliEngine.Astrology.Services.SudarshanChakra;
using KundaliEngine.Domain.Enums;
using KundaliEngine.Domain.Models;

namespace HoraLife.PredictionEngine.Tests;

public class KundaliReportLocalizationTests
{
    [Theory]
    [InlineData("hi", "सुदर्शन", "सबसे प्रमुख संकेत", "सक्रिय", @"[\u0900-\u097F]")]
    [InlineData("kn", "ಸುದರ್ಶನ", "ಪ್ರಮುಖ ಮಾದರಿಯಾಗಿದೆ", "ಸಕ್ರಿಯ", @"[\u0C80-\u0CFF]")]
    public void SudarshanOutput_UsesRequestedLocaleForGeneratedNarrative(
        string language, string titleMarker, string summaryMarker, string activationMarker, string scriptPattern)
    {
        var service = new SudarshanChakraService(new AspectService());
        var result = service.Calculate(
        [
            new PlanetPosition { Planet = Planet.Sun, Sign = ZodiacSign.Leo, House = HouseNumber.First },
            new PlanetPosition { Planet = Planet.Moon, Sign = ZodiacSign.Taurus, House = HouseNumber.Tenth },
            new PlanetPosition { Planet = Planet.Jupiter, Sign = ZodiacSign.Sagittarius, House = HouseNumber.Fifth }
        ], ZodiacSign.Aries, language);

        Assert.Contains(titleMarker, result.Name, StringComparison.Ordinal);
        Assert.Contains(titleMarker, result.Purpose, StringComparison.Ordinal);
        Assert.Contains(summaryMarker, result.OverallPrediction, StringComparison.Ordinal);
        Assert.DoesNotContain("Sudarshan Chakra combines", result.Purpose, StringComparison.Ordinal);
        Assert.DoesNotContain("is activated with", string.Join(" ", result.HouseEmphasis.Select(item => item.Prediction)), StringComparison.Ordinal);
        Assert.Contains(activationMarker, string.Join(" ", result.HouseEmphasis.Select(item => item.Prediction)), StringComparison.Ordinal);
        Assert.All(result.Interpretations, item =>
        {
            Assert.Matches(scriptPattern, item.Area);
            Assert.Matches(scriptPattern, item.Prediction);
            Assert.DoesNotMatch("[A-Za-z]", item.Area);
            Assert.DoesNotMatch("[A-Za-z]", item.Prediction);
        });
    }
}

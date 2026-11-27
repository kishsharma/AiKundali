using KundaliEngine.Astrology.Services.Astrology;
using KundaliEngine.Astrology.Services.SudarshanChakra;
using KundaliEngine.Domain.Enums;
using KundaliEngine.Domain.Models;

namespace HoraLife.PredictionEngine.Tests;

public class KundaliReportLocalizationTests
{
    [Theory]
    [InlineData("hi", "सुदर्शन", "सक्रिय")]
    [InlineData("kn", "ಸುದರ್ಶನ", "ಸಕ್ರಿಯ")]
    public void SudarshanOutput_UsesRequestedLocaleForGeneratedNarrative(string language, string scriptMarker, string activationMarker)
    {
        var service = new SudarshanChakraService(new AspectService());
        var result = service.Calculate(
        [
            new PlanetPosition { Planet = Planet.Sun, Sign = ZodiacSign.Leo, House = HouseNumber.First },
            new PlanetPosition { Planet = Planet.Moon, Sign = ZodiacSign.Taurus, House = HouseNumber.Tenth },
            new PlanetPosition { Planet = Planet.Jupiter, Sign = ZodiacSign.Sagittarius, House = HouseNumber.Fifth }
        ], ZodiacSign.Aries, language);

        Assert.Contains(scriptMarker, result.Name, StringComparison.Ordinal);
        Assert.Contains(scriptMarker, result.Purpose, StringComparison.Ordinal);
        Assert.Contains(scriptMarker, result.OverallPrediction, StringComparison.Ordinal);
        Assert.DoesNotContain("Sudarshan Chakra combines", result.Purpose, StringComparison.Ordinal);
        Assert.DoesNotContain("is activated with", string.Join(" ", result.HouseEmphasis.Select(item => item.Prediction)), StringComparison.Ordinal);
        Assert.Contains(activationMarker, string.Join(" ", result.HouseEmphasis.Select(item => item.Prediction)), StringComparison.Ordinal);
        Assert.All(result.Interpretations, item =>
        {
            Assert.Contains(scriptMarker, item.Area, StringComparison.Ordinal);
            Assert.Contains(scriptMarker, item.Prediction, StringComparison.Ordinal);
        });
    }
}

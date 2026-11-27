using KundaliEngine.Astrology.Services.Astrology;
using KundaliEngine.Domain.Enums;
using KundaliEngine.Domain.Models;
using KundaliEngine.KnowledgeBase.Services;

namespace KundaliEngine.Astrology.Services.SudarshanChakra
{
    public class SudarshanChakraService
    {
        private readonly AspectService _aspectService;

        public SudarshanChakraService(AspectService aspectService)
        {
            _aspectService = aspectService;
        }

        public SudarshanChakraResult Calculate(List<PlanetPosition> planets, ZodiacSign ascendantSign, string? language = "en")
        {
            if (planets == null || planets.Count == 0)
            {
                throw new ArgumentException("Planet positions are required.", nameof(planets));
            }

            var moon = planets.FirstOrDefault(planet => planet.Planet == Planet.Moon)
                ?? throw new ArgumentException("Moon position is required.", nameof(planets));
            var sun = planets.FirstOrDefault(planet => planet.Planet == Planet.Sun)
                ?? throw new ArgumentException("Sun position is required.", nameof(planets));

            var wheels = new List<SudarshanChakraWheel>
            {
                BuildWheel("lagna", "sudarshan.wheel.lagna.name", "Lagna", ascendantSign, "sudarshan.wheel.lagna.focus", planets, language),
                BuildWheel("chandra", "sudarshan.wheel.chandra.name", "Moon", moon.Sign, "sudarshan.wheel.chandra.focus", planets, language),
                BuildWheel("surya", "sudarshan.wheel.surya.name", "Sun", sun.Sign, "sudarshan.wheel.surya.focus", planets, language)
            };

            var emphasis = BuildHouseEmphasis(wheels, language);
            var interpretations = BuildInterpretations(planets, emphasis, language);

            return new SudarshanChakraResult
            {
                Name = Message("sudarshan.title", language),
                Purpose = Message("sudarshan.purpose", language),
                Usage = Message("sudarshan.usage", language),
                CalculationMethod = Message("sudarshan.calculation_method", language),
                OverallScore = CalculateOverallScore(interpretations, emphasis, language),
                Wheels = wheels,
                HouseEmphasis = emphasis,
                Interpretations = interpretations,
                OverallPrediction = BuildOverallPrediction(interpretations, emphasis, language)
            };
        }

        private SudarshanChakraWheel BuildWheel(
            string key,
            string nameKey,
            string reference,
            ZodiacSign referenceSign,
            string focusKey,
            List<PlanetPosition> sourcePlanets,
            string? language)
        {
            var wheelPlanets = sourcePlanets
                .Select(planet => CloneWithHouse(planet, CalculateHouseFromReference(planet.Sign, referenceSign)))
                .ToList();
            var aspectResult = _aspectService.CalculateGrahaDrishti(wheelPlanets);
            var houses = new List<SudarshanChakraHouse>();

            for (var house = 1; house <= 12; house++)
            {
                var sign = GetSignFromHouse(referenceSign, house);
                houses.Add(new SudarshanChakraHouse
                {
                    HouseNumber = house,
                    Sign = sign,
                    Theme = GetHouseTheme(house, language),
                    Planets = wheelPlanets
                        .Where(planet => (int)planet.House == house)
                        .Select(MapPlacement)
                        .ToList(),
                    AspectedBy = aspectResult.HouseAspects
                        .Where(aspect => aspect.ToHouse == house)
                        .Select(aspect => aspect.FromPlanet.ToString())
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList()
                });
            }

            return new SudarshanChakraWheel
            {
                Key = key,
                Name = Message(nameKey, language),
                Reference = reference,
                ReferenceSign = referenceSign,
                Focus = Message(focusKey, language),
                Houses = houses
            };
        }

        private static List<SudarshanHouseEmphasis> BuildHouseEmphasis(List<SudarshanChakraWheel> wheels, string? language)
        {
            var lagna = wheels.First(wheel => wheel.Key == "lagna");
            var moon = wheels.First(wheel => wheel.Key == "chandra");
            var sun = wheels.First(wheel => wheel.Key == "surya");

            return Enumerable.Range(1, 12)
                .Select(house =>
                {
                    var lagnaCount = GetPredictivePlanetCount(lagna, house);
                    var moonCount = GetPredictivePlanetCount(moon, house);
                    var sunCount = GetPredictivePlanetCount(sun, house);
                    var activeReferences = CountActiveReferences(lagnaCount, moonCount, sunCount);
                    var total = lagnaCount + moonCount + sunCount;

                    return new SudarshanHouseEmphasis
                    {
                        HouseNumber = house,
                        Theme = GetHouseTheme(house, language),
                        LagnaPlanetCount = lagnaCount,
                        MoonPlanetCount = moonCount,
                        SunPlanetCount = sunCount,
                        TotalPlanetCount = total,
                        IsRepeatedAcrossReferences = activeReferences >= 2,
                        Prediction = BuildHousePrediction(house, total, activeReferences, language)
                    };
                })
                .OrderByDescending(item => item.IsRepeatedAcrossReferences)
                .ThenByDescending(item => item.TotalPlanetCount)
                .ThenBy(item => item.HouseNumber)
                .ToList();
        }

        private static List<SudarshanChakraInterpretation> BuildInterpretations(
            List<PlanetPosition> planets,
            List<SudarshanHouseEmphasis> emphasis,
            string? language)
        {
            var interpretations = new List<SudarshanChakraInterpretation>
            {
                BuildAreaInterpretation(
                    "sudarshan.area.kendra",
                    emphasis,
                    new[] { 1, 4, 7, 10 },
                    "sudarshan.prediction.kendra",
                    language),
                BuildAreaInterpretation(
                    "sudarshan.area.trikona",
                    emphasis,
                    new[] { 1, 5, 9 },
                    "sudarshan.prediction.trikona",
                    language),
                BuildAreaInterpretation(
                    "sudarshan.area.upachaya",
                    emphasis,
                    new[] { 3, 6, 10, 11 },
                    "sudarshan.prediction.upachaya",
                    language),
                BuildAreaInterpretation(
                    "sudarshan.area.dusthana",
                    emphasis,
                    new[] { 6, 8, 12 },
                    "sudarshan.prediction.dusthana",
                    language,
                    isPressureScore: true)
            };

            var beneficCount = planets.Count(IsNaturalBenefic);
            var challengingCount = planets.Count(planet => IsNaturalMaleficOrShadow(planet) || planet.IsCombust);
            interpretations.Add(new SudarshanChakraInterpretation
            {
                Area = Message("sudarshan.area.planet_condition", language),
                Score = Math.Clamp(50 + (beneficCount * 6) - (challengingCount * 5), 0, 100),
                Tone = Message(beneficCount >= challengingCount ? "sudarshan.tone.supportive" : "sudarshan.tone.mixed", language),
                Factors = new List<string>
                {
                    Message("sudarshan.factor.benefic", language, new Dictionary<string, string> { ["count"] = beneficCount.ToString() }),
                    Message("sudarshan.factor.challenging", language, new Dictionary<string, string> { ["count"] = challengingCount.ToString() })
                },
                Prediction = beneficCount >= challengingCount
                    ? Message("sudarshan.prediction.planet_support", language)
                    : Message("sudarshan.prediction.planet_pressure", language)
            });

            return interpretations;
        }

        private static SudarshanChakraInterpretation BuildAreaInterpretation(
            string area,
            List<SudarshanHouseEmphasis> emphasis,
            int[] houses,
            string predictionKey,
            string? language,
            bool isPressureScore = false)
        {
            var selected = emphasis.Where(item => houses.Contains(item.HouseNumber)).ToList();
            var repeated = selected.Count(item => item.IsRepeatedAcrossReferences);
            var score = Math.Clamp(30 + selected.Sum(item => item.TotalPlanetCount * 5) + repeated * 8, 0, 100);

            return new SudarshanChakraInterpretation
            {
                Area = Message(area, language),
                Score = score,
                Tone = isPressureScore
                    ? Message(score >= 70 ? "sudarshan.tone.high_pressure" : score >= 50 ? "sudarshan.tone.moderate_pressure" : "sudarshan.tone.low_pressure", language)
                    : Message(score >= 70 ? "sudarshan.tone.strong" : score >= 50 ? "sudarshan.tone.moderate" : "sudarshan.tone.low", language),
                Factors = selected
                    .Where(item => item.TotalPlanetCount > 0)
                    .Select(item => Message("sudarshan.factor.house_placements", language, new Dictionary<string, string>
                    {
                        ["theme"] = item.Theme,
                        ["count"] = item.TotalPlanetCount.ToString()
                    }))
                    .ToList(),
                Prediction = Message(predictionKey, language)
            };
        }

        private static int CalculateOverallScore(
            List<SudarshanChakraInterpretation> interpretations,
            List<SudarshanHouseEmphasis> emphasis,
            string? language)
        {
            if (interpretations.Count == 0)
            {
                return 0;
            }

            var supportiveScores = interpretations
                .Where(item => !string.Equals(item.Area, Message("sudarshan.area.dusthana", language), StringComparison.OrdinalIgnoreCase))
                .Select(item => item.Score)
                .ToList();
            var interpretationAverage = supportiveScores.Count == 0
                ? interpretations.Average(item => item.Score)
                : supportiveScores.Average();
            var dusthanaPressure = interpretations
                .FirstOrDefault(item => string.Equals(item.Area, Message("sudarshan.area.dusthana", language), StringComparison.OrdinalIgnoreCase))
                ?.Score ?? 0;
            var repeatedBonus = Math.Min(15, emphasis.Count(item => item.IsRepeatedAcrossReferences) * 3);
            var pressurePenalty = Math.Max(0, dusthanaPressure - 50) / 3;
            return Math.Clamp((int)Math.Round(interpretationAverage + repeatedBonus - pressurePenalty), 0, 100);
        }
        private static string BuildOverallPrediction(
            List<SudarshanChakraInterpretation> interpretations,
            List<SudarshanHouseEmphasis> emphasis,
            string? language)
        {
            var strongestArea = interpretations
                .OrderByDescending(item => item.Score)
                .FirstOrDefault();
            var topHouse = emphasis
                .Where(item => item.TotalPlanetCount > 0)
                .OrderByDescending(item => item.IsRepeatedAcrossReferences)
                .ThenByDescending(item => item.TotalPlanetCount)
                .FirstOrDefault();

            if (strongestArea == null || topHouse == null)
            {
                return Message("sudarshan.prediction.empty", language);
            }

            return Message("sudarshan.prediction.overall", language, new Dictionary<string, string>
            {
                ["area"] = strongestArea.Area,
                ["house"] = topHouse.HouseNumber.ToString(),
                ["theme"] = topHouse.Theme
            });
        }

        private static PlanetPosition CloneWithHouse(PlanetPosition source, HouseNumber house)
        {
            return new PlanetPosition
            {
                Planet = source.Planet,
                PlanetName = source.PlanetName,
                Longitude = source.Longitude,
                Latitude = source.Latitude,
                Sign = source.Sign,
                DegreeInSign = source.DegreeInSign,
                Degree = source.Degree,
                Minute = source.Minute,
                Nakshatra = source.Nakshatra,
                Pada = source.Pada,
                House = house,
                IsRetrograde = source.IsRetrograde,
                DetailedStrength = source.DetailedStrength,
                IsCombust = source.IsCombust
            };
        }

        private static SudarshanPlanetPlacement MapPlacement(PlanetPosition planet)
        {
            return new SudarshanPlanetPlacement
            {
                Planet = planet.Planet,
                Sign = planet.Sign,
                House = (int)planet.House,
                Longitude = planet.Longitude,
                DegreeInSign = planet.DegreeInSign,
                IsRetrograde = planet.IsRetrograde,
                IsCombust = planet.IsCombust,
                DetailedStrength = planet.DetailedStrength
            };
        }

        private static HouseNumber CalculateHouseFromReference(ZodiacSign sign, ZodiacSign referenceSign)
        {
            var house = (((int)sign - (int)referenceSign + 12) % 12) + 1;
            return (HouseNumber)house;
        }

        private static ZodiacSign GetSignFromHouse(ZodiacSign referenceSign, int house)
        {
            var signIndex = (((int)referenceSign - 1) + (house - 1)) % 12;
            return (ZodiacSign)(signIndex + 1);
        }

        private static int GetPredictivePlanetCount(SudarshanChakraWheel wheel, int house)
        {
            return wheel.Houses
                .First(item => item.HouseNumber == house)
                .Planets
                .Count(planet => IsPredictivePlacement(wheel, planet));
        }

        private static bool IsPredictivePlacement(SudarshanChakraWheel wheel, SudarshanPlanetPlacement planet)
        {
            return !(
                planet.House == 1 &&
                ((string.Equals(wheel.Key, "chandra", StringComparison.OrdinalIgnoreCase) && planet.Planet == Planet.Moon) ||
                 (string.Equals(wheel.Key, "surya", StringComparison.OrdinalIgnoreCase) && planet.Planet == Planet.Sun)));
        }

        private static int CountActiveReferences(params int[] counts)
        {
            return counts.Count(count => count > 0);
        }

        private static string BuildHousePrediction(int house, int total, int activeReferences, string? language)
        {
            var theme = GetHouseTheme(house, language);
            if (total == 0)
            {
                return Message("sudarshan.prediction.no_cluster", language, new Dictionary<string, string> { ["theme"] = theme });
            }

            var confidence = Message(activeReferences >= 2 ? "sudarshan.confidence.high" : "sudarshan.confidence.moderate", language);
            return Message("sudarshan.prediction.house", language, new Dictionary<string, string>
            {
                ["theme"] = theme,
                ["confidence"] = confidence,
                ["total"] = total.ToString(),
                ["references"] = activeReferences.ToString()
            });
        }

        private static string GetHouseTheme(int house, string? language)
        {
            return house is >= 1 and <= 12 ? Message($"sudarshan.theme.{house}", language) : string.Empty;
        }

        private static string Message(string key, string? language, IReadOnlyDictionary<string, string>? arguments = null)
            => KundaliReportTextCatalog.Format(key, language, arguments);

        private static bool IsNaturalBenefic(PlanetPosition planet)
        {
            return planet.Planet is Planet.Jupiter or Planet.Venus or Planet.Mercury;
        }

        private static bool IsNaturalMaleficOrShadow(PlanetPosition planet)
        {
            return planet.Planet is Planet.Sun or Planet.Mars or Planet.Saturn or Planet.Rahu or Planet.Ketu;
        }
    }
}




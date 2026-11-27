using System.Globalization;
using System.Text.Json;
using HoraLife.PredictionEngine.Enums;
using HoraLife.PredictionEngine.Models;
using HoraLife.PredictionEngine.Services;
using KundaliEngine.API.DTOs.Responses;
using KundaliEngine.API.Prediction.DTOs;
using KundaliEngine.API.Prediction.Mappers;
using KundaliEngine.API.Services.Localization;
using KundaliEngine.API.Services.ReportPdf.Html;

namespace KundaliEngine.API.Services.ReportPdf;

public sealed class ReportPersonalityProfile
{
    public string CorePersonality { get; init; } = string.Empty;
    public string EmotionalPattern { get; init; } = string.Empty;
    public IReadOnlyList<string> NaturalStrengths { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> AwarenessAreas { get; init; } = Array.Empty<string>();
    public string PressureResponse { get; init; } = string.Empty;
    public string GrowthGuidance { get; init; } = string.Empty;
}

public sealed class ReportPdfAdditions
{
    public ReportPersonalityProfile? Personality { get; init; }
    public IReadOnlyList<ReportStorySignal> StorySignals { get; init; } = Array.Empty<ReportStorySignal>();
    public IReadOnlyList<ReportLifeAreaReading> LifeAreaReadings { get; init; } = Array.Empty<ReportLifeAreaReading>();
    public IReadOnlyList<ReportTwoYearForecast> TwoYearForecast { get; init; } = Array.Empty<ReportTwoYearForecast>();
}

public sealed class ReportLifeAreaReading
{
    public string LifeArea { get; init; } = string.Empty;
    public string Tone { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public IReadOnlyList<string> Evidence { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Windows { get; init; } = Array.Empty<string>();
}

public sealed class ReportTwoYearForecast
{
    public string LifeArea { get; init; } = string.Empty;
    public string Tone { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public IReadOnlyList<string> Windows { get; init; } = Array.Empty<string>();
}

public sealed class ReportStorySignal
{
    public string LifeArea { get; init; } = string.Empty;
    public string Tone { get; init; } = string.Empty;
    public string Finding { get; init; } = string.Empty;
    public IReadOnlyList<string> HouseConnections { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> RelatedFormations { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> PeriodEvidence { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> TimingWindows { get; init; } = Array.Empty<string>();
}

public sealed class ReportAdditionsBuilder
{
    private static readonly string[] StrengthOrder = ["leadership", "initiative", "analysis", "communication", "stability", "discipline", "empathy", "creativity", "responsibility"];

    private readonly PredictionEngineService _engine;
    private readonly PredictionContextMapper _mapper;

    public ReportAdditionsBuilder(PredictionEngineService engine, PredictionContextMapper mapper)
    {
        _engine = engine;
        _mapper = mapper;
    }

    public ReportPersonalityProfile BuildPersonality(GenerateKundaliResponse report, string language = "en")
    {
        var summary = report.Summary;
        var planets = report.Planets ?? new List<PlanetDto>();
        var ascendant = summary?.Ascendant ?? string.Empty;
        var moon = FindPlanet(planets, "Moon");
        var sun = FindPlanet(planets, "Sun");
        var mars = FindPlanet(planets, "Mars");
        var mercury = FindPlanet(planets, "Mercury");
        var saturn = FindPlanet(planets, "Saturn");
        var venus = FindPlanet(planets, "Venus");

        var fire = ContainsAny(ascendant, "Aries", "Leo", "Sagittarius");
        var earth = ContainsAny(ascendant, "Taurus", "Virgo", "Capricorn");
        var waterMoon = ContainsAny(summary?.MoonSign, "Cancer", "Scorpio", "Pisces") || ContainsAny(moon?.Sign, "Cancer", "Scorpio", "Pisces");
        var airMoon = ContainsAny(summary?.MoonSign, "Gemini", "Libra", "Aquarius") || ContainsAny(moon?.Sign, "Gemini", "Libra", "Aquarius");
        var strongSun = IsStrong(sun);
        var strongMars = IsStrong(mars) || mars?.House == 1;
        var strongMercury = IsStrong(mercury);
        var strongSaturn = IsStrong(saturn);
        var strongVenus = IsStrong(venus);
        var responsibility = strongSaturn || HasHouse(report, 10) || HasHouse(report, 6);

        var scores = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["leadership"] = (fire ? 2 : 0) + (strongSun ? 3 : 0),
            ["initiative"] = (fire ? 2 : 0) + (strongMars ? 3 : 0),
            ["analysis"] = (earth ? 2 : 0) + (strongMercury ? 3 : 0),
            ["communication"] = (airMoon ? 2 : 0) + (strongMercury ? 2 : 0),
            ["stability"] = (earth ? 3 : 0) + (strongSaturn ? 2 : 0),
            ["discipline"] = strongSaturn ? 3 : 0,
            ["empathy"] = waterMoon ? 3 : 0,
            ["creativity"] = strongVenus ? 3 : 0,
            ["responsibility"] = responsibility ? 3 : 0
        };

        var top = scores.Where(item => item.Value > 0)
            .OrderByDescending(item => item.Value)
            .ThenBy(item => Array.IndexOf(StrengthOrder, item.Key))
            .Select(item => item.Key)
            .ToArray();
        var primary = top.FirstOrDefault() ?? "balance";
        var secondary = top.Skip(1).FirstOrDefault() ?? primary;
        var sensitive = waterMoon || ContainsAny(summary?.MoonSign, "Cancer", "Scorpio", "Pisces");

        return new ReportPersonalityProfile
        {
            CorePersonality = CoreText(primary, secondary, language),
            EmotionalPattern = sensitive
                ? language switch
                {
                    "hi" => "भावनात्मक स्वभाव संवेदनशील और सुरक्षात्मक दिखाई देता है। भावनाएं प्रबल हो सकती हैं, हालांकि उन्हें तुरंत व्यक्त करना हमेशा सहज नहीं होता।",
                    "kn" => "ಭಾವನಾತ್ಮಕ ಸ್ವಭಾವವು ಸೂಕ್ಷ್ಮ ಮತ್ತು ರಕ್ಷಣಾತ್ಮಕವಾಗಿ ಕಾಣುತ್ತದೆ. ಭಾವನೆಗಳು ತೀವ್ರವಾಗಿರಬಹುದು, ಆದರೆ ಅವುಗಳನ್ನು ತಕ್ಷಣ ವ್ಯಕ್ತಪಡಿಸುವುದು ಯಾವಾಗಲೂ ಸುಲಭವಲ್ಲ.",
                    _ => "The emotional nature appears sensitive and protective. Feelings may be strong, although they may not always be expressed immediately."
                }
                : airMoon
                    ? language switch
                    {
                        "hi" => "भावनात्मक अनुभवों को विचार, बातचीत और अलग-अलग दृष्टिकोणों से समझने की प्रवृत्ति हो सकती है।",
                        "kn" => "ಭಾವನಾತ್ಮಕ ಅನುಭವಗಳನ್ನು ಆಲೋಚನೆ, ಸಂಭಾಷಣೆ ಮತ್ತು ವಿಭಿನ್ನ ದೃಷ್ಟಿಕೋನಗಳ ಮೂಲಕ ಅರ್ಥಮಾಡಿಕೊಳ್ಳುವ ಪ್ರವೃತ್ತಿ ಇರಬಹುದು.",
                        _ => "The emotional nature may process experiences through thought, conversation, and the search for perspective."
                    }
                    : language switch
                    {
                        "hi" => "भावनात्मक स्वभाव स्थिर और संतुलित दिखाई देता है, और संतुलन लौटाने के व्यावहारिक तरीकों को प्राथमिकता देता है।",
                        "kn" => "ಭಾವನಾತ್ಮಕ ಸ್ವಭಾವವು ಸ್ಥಿರ ಮತ್ತು ಸಮತೋಲನದಿಂದ ಕೂಡಿದ್ದು, ಸಮತೋಲನ ಮರಳಿ ಪಡೆಯಲು ಪ್ರಾಯೋಗಿಕ ಮಾರ್ಗಗಳನ್ನು ಇಷ್ಟಪಡುತ್ತದೆ.",
                        _ => "The emotional nature appears steady and measured, with a preference for practical ways to restore balance."
                    },
            NaturalStrengths = BuildStrengths(top, language),
            AwarenessAreas = BuildAwareness(scores, sensitive, language),
            PressureResponse = strongMars
                ? language switch
                {
                    "hi" => "दबाव में व्यक्ति जल्दी कदम उठा सकता है। प्रगति रुकने पर स्पष्ट योजना बनने से पहले निराशा बढ़ सकती है।",
                    "kn" => "ಒತ್ತಡದ ಸಂದರ್ಭಗಳಲ್ಲಿ ವ್ಯಕ್ತಿಯು ತ್ವರಿತವಾಗಿ ಕ್ರಮ ಕೈಗೊಳ್ಳಬಹುದು. ಪ್ರಗತಿ ತಡೆಯಾದರೆ ಸ್ಪಷ್ಟ ಯೋಜನೆ ರೂಪಿಸುವ ಮೊದಲು ಅಸಮಾಧಾನ ಹೆಚ್ಚಾಗಬಹುದು.",
                    _ => "Under pressure, the person may respond by taking action quickly. If progress is blocked, frustration may increase before a clearer plan is formed."
                }
                : strongSaturn
                    ? language switch
                    {
                        "hi" => "दबाव में व्यक्ति शांत होकर जिम्मेदारी अकेले निभाने पर ध्यान दे सकता है। स्पष्ट योजना और नियमित विश्राम सहायक हो सकते हैं।",
                        "kn" => "ಒತ್ತಡದಲ್ಲಿ ವ್ಯಕ್ತಿಯು ಮೌನವಾಗಿ ಜವಾಬ್ದಾರಿಯನ್ನು ಒಬ್ಬರೇ ಹೊರುವತ್ತ ಗಮನಿಸಬಹುದು. ಸ್ಪಷ್ಟ ಯೋಜನೆ ಮತ್ತು ನಿಯಮಿತ ವಿಶ್ರಾಂತಿ ಸಹಾಯ ಮಾಡಬಹುದು.",
                        _ => "Under pressure, the person may become quiet and focus on carrying the responsibility alone. A clear plan and regular recovery time can help."
                    }
                    : language switch
                    {
                        "hi" => "प्रतिक्रिया देने से पहले व्यक्ति को स्थिति समझने के लिए समय चाहिए हो सकता है। शांत बातचीत संतुलन लौटाने में मदद कर सकती है।",
                        "kn" => "ಪ್ರತಿಕ್ರಿಯಿಸುವ ಮೊದಲು ಪರಿಸ್ಥಿತಿಯನ್ನು ಅರ್ಥಮಾಡಿಕೊಳ್ಳಲು ವ್ಯಕ್ತಿಗೆ ಸಮಯ ಬೇಕಾಗಬಹುದು. ಶಾಂತ ಸಂಭಾಷಣೆ ಸಮತೋಲನ ಮರಳಿ ಪಡೆಯಲು ಸಹಾಯ ಮಾಡುತ್ತದೆ.",
                        _ => "Under pressure, the person may need time to understand the situation before responding. Calm communication can help restore balance."
                    },
            GrowthGuidance = BuildGrowth(primary, secondary, sensitive, language)
        };
    }

    public IReadOnlyList<ReportLifeAreaReading> BuildLifeAreaReadings(GenerateKundaliResponse report, string language = "en")
    {
        return report.Predictions
            .Where(item => !string.IsNullOrWhiteSpace(item.LifeArea))
            .Select(item => new ReportLifeAreaReading
            {
                LifeArea = ReportPdfLocalization.LocalizeLifeArea(item.LifeArea, language),
                Tone = ReportPdfLocalization.LocalizeTone(item.Synthesis?.OverallTone ?? item.Claims.FirstOrDefault()?.Tone ?? "Mixed", language),
                Summary = BuildPredictionSummary(item, language),
                Evidence = item.Claims.SelectMany(claim => claim.EvidenceKeys).Where(key => !string.IsNullOrWhiteSpace(key)).Distinct(StringComparer.OrdinalIgnoreCase).Take(5).ToArray(),
                Windows = item.Claims.Where(claim => claim.StartDate.HasValue && claim.EndDate.HasValue)
                    .Select(claim => FormatWindow(claim.StartDate!.Value, claim.EndDate!.Value, language: language))
                    .Distinct()
                    .Take(3)
                    .ToArray()
            })
            .ToArray();
    }

    public IReadOnlyList<ReportStorySignal> BuildStorySignals(GenerateKundaliResponse report, string language = "en")
    {
        var predictions = report.Predictions ?? new List<PredictionResponseDto>();
        return predictions
            .Where(item => !string.IsNullOrWhiteSpace(item.LifeArea))
            .Select(item =>
            {
                var connections = item.Synthesis?.HouseConnections ?? new List<PredictionHouseConnectionResponseDto>();
                var houseNumbers = connections.SelectMany(link => new[] { link.SourceHouse, link.TargetHouse }).ToHashSet();
                var planets = connections.Select(link => link.LordPlanet).Where(value => !string.IsNullOrWhiteSpace(value))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                var relatedYogas = (report.Yogas ?? new List<YogaDto>())
                    .Where(yoga => yoga.InvolvedHouses.Any(houseNumbers.Contains)
                        || yoga.InvolvedPlanets.Any(planets.Contains))
                    .Select(yoga => yoga.Name);
                var relatedDoshas = (report.Doshas ?? new List<DoshaDto>())
                    .Where(dosha => dosha.InvolvedHouses.Any(houseNumbers.Contains)
                        || dosha.InvolvedPlanets.Any(planets.Contains))
                    .Select(dosha => dosha.Name);
                var windows = (item.Answer?.TimingWindows ?? new List<PredictionTimingWindowResponseDto>())
                    .OrderBy(window => window.StartDate)
                    .Take(2)
                    .Select(window =>
                    {
                        var dates = $"{ReportPdfLocalization.FormatReportDate(window.StartDate, language)} - {ReportPdfLocalization.FormatReportDate(window.EndDate, language)}";
                        var triggers = window.TriggerPlanets.Count == 0 ? string.Empty : $" ({string.Join(", ", window.TriggerPlanets)})";
                        return dates + triggers;
                    })
                    .ToArray();
                var periods = (item.Claims ?? new List<PredictionClaimResponseDto>())
                    .Where(claim => !string.IsNullOrWhiteSpace(claim.DashaPlanet))
                    .OrderBy(claim => claim.StartDate ?? DateTimeOffset.MaxValue)
                    .Take(2)
                    .Select(claim =>
                    {
                        var period = $"{claim.DashaLevel} {claim.DashaPlanet}".Trim();
                        if (claim.StartDate.HasValue && claim.EndDate.HasValue)
                        {
                            period += $" ({ReportPdfLocalization.FormatReportDate(claim.StartDate.Value, language)} - {ReportPdfLocalization.FormatReportDate(claim.EndDate.Value, language)})";
                        }
                        return period;
                    })
                    .ToArray();

                return new ReportStorySignal
                {
                    LifeArea = ReportPdfLocalization.LocalizeLifeArea(item.LifeArea, language),
                    Tone = ReportPdfLocalization.LocalizeTone(item.Synthesis?.OverallTone ?? item.Answer?.Outcome ?? "Mixed", language),
                    Finding = BuildPredictionSummary(item, language),
                    HouseConnections = connections.Take(2).Select(link =>
                        KundaliReportMessageCatalog.Format("report.story.house_connection", language,
                            new Dictionary<string, string>
                            {
                                ["source"] = $"H{link.SourceHouse}",
                                ["target"] = $"H{link.TargetHouse}",
                                ["planet"] = link.LordPlanet
                            })).ToArray(),
                    RelatedFormations = relatedYogas.Concat(relatedDoshas)
                        .Where(name => !string.IsNullOrWhiteSpace(name))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Take(3)
                        .ToArray(),
                    PeriodEvidence = periods,
                    TimingWindows = windows
                };
            })
            .OrderByDescending(signal => signal.HouseConnections.Count + signal.RelatedFormations.Count + signal.PeriodEvidence.Count + signal.TimingWindows.Count)
            .ThenBy(signal => signal.LifeArea, StringComparer.Ordinal)
            .ToArray();
    }

    public IReadOnlyList<ReportTwoYearForecast> BuildTwoYearForecast(JsonElement birthProfile, GenerateKundaliResponse report, string language = "en")
    {
        var context = _mapper.Map(report);
        var referenceDate = DateTimeOffset.UtcNow;
        var endDate = referenceDate.AddYears(2);
        var birthDate = ReadBirthDate(birthProfile);
        var specs = new[]
        {
            (PredictionLifeArea.Career, "career_timing"),
            (PredictionLifeArea.Finance, "income_timing"),
            (PredictionLifeArea.Relationships, "marriage_timing"),
            (PredictionLifeArea.Education, "education_timing"),
            (PredictionLifeArea.Family, "family_timing"),
            (PredictionLifeArea.Property, "property_timing"),
            (PredictionLifeArea.Health, "health_timing")
        };

        var result = new List<ReportTwoYearForecast>();
        foreach (var (lifeArea, focusKey) in specs)
        {
            PredictionResult? prediction;
            try
            {
                prediction = _engine.Generate(new PredictionRequest
                {
                    Mode = PredictionMode.CustomQuestion,
                    LifeArea = lifeArea,
                    FocusKey = focusKey,
                    TimeScope = PredictionTimeScope.Future,
                    ReferenceDate = referenceDate,
                    BirthDate = birthDate
                }, context);
            }
            catch (NotSupportedException)
            {
                continue;
            }

            var windows = prediction.Answer?.TimingWindows
                .Where(window => window.EndDate > referenceDate && window.StartDate < endDate)
                    .Select(window => FormatWindow(
                    window.StartDate < referenceDate ? referenceDate : window.StartDate,
                    window.EndDate > endDate ? endDate : window.EndDate,
                    window.Strength,
                    language))
                .Distinct()
                .Take(3)
                .ToArray() ?? Array.Empty<string>();
            if (windows.Length == 0)
            {
                continue;
            }

            result.Add(new ReportTwoYearForecast
            {
                LifeArea = ReportPdfLocalization.LocalizeLifeArea(lifeArea.ToString(), language),
                Tone = ReportPdfLocalization.LocalizeTone(prediction.Answer?.Outcome ?? "Mixed", language),
                Summary = language switch
                {
                    "hi" => $"अगले दो वर्षों के भीतर {ReportPdfLocalization.LocalizeLifeArea(lifeArea.ToString(), language)} के लिए समय संबंधी संकेत उपलब्ध हैं।",
                    "kn" => $"ಮುಂದಿನ ಎರಡು ವರ್ಷಗಳಲ್ಲಿ {ReportPdfLocalization.LocalizeLifeArea(lifeArea.ToString(), language)}ಗೆ ಸಂಬಂಧಿಸಿದ ಕಾಲದ ಸೂಚನೆಗಳಿವೆ.",
                    _ => $"{lifeArea} has future timing evidence within the next two years."
                },
                Windows = windows
            });
        }

        return result;
    }

    private static string BuildPredictionSummary(PredictionResponseDto item, string language)
    {
        var tone = item.Synthesis?.OverallTone ?? item.Claims.FirstOrDefault()?.Tone ?? "Mixed";
        return ReportPdfLocalization.LifeAreaSummary(item.LifeArea, tone, language);
    }

    private static IReadOnlyList<string> BuildStrengths(IReadOnlyList<string> traits, string language)
    {
        var english = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["leadership"] = "Taking responsibility and providing direction",
            ["initiative"] = "Acting decisively when action is needed",
            ["analysis"] = "Examining details and solving practical problems",
            ["communication"] = "Explaining ideas and adapting through conversation",
            ["stability"] = "Building steady and dependable results",
            ["discipline"] = "Remaining committed during demanding periods",
            ["empathy"] = "Understanding and supporting other people",
            ["creativity"] = "Using creativity and relationship awareness constructively",
            ["responsibility"] = "Following through on important duties"
        };
        var hindi = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["leadership"] = "जिम्मेदारी लेना और दिशा प्रदान करना", ["initiative"] = "आवश्यकता पड़ने पर निर्णायक कदम उठाना",
            ["analysis"] = "विवरणों की जांच करना और व्यावहारिक समस्याएं सुलझाना", ["communication"] = "विचार स्पष्ट करना और बातचीत से तालमेल बैठाना",
            ["stability"] = "स्थिर और भरोसेमंद परिणाम बनाना", ["discipline"] = "कठिन समय में प्रतिबद्ध बने रहना",
            ["empathy"] = "दूसरों को समझना और उनका सहयोग करना", ["creativity"] = "रचनात्मकता और संबंधों की समझ का रचनात्मक उपयोग करना",
            ["responsibility"] = "महत्वपूर्ण कर्तव्यों को पूरा करना"
        };
        var kannada = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["leadership"] = "ಜವಾಬ್ದಾರಿ ವಹಿಸಿ ದಿಕ್ಕು ತೋರಿಸುವುದು", ["initiative"] = "ಅಗತ್ಯವಿದ್ದಾಗ ನಿರ್ಧಾರಾತ್ಮಕವಾಗಿ ಕ್ರಮ ಕೈಗೊಳ್ಳುವುದು",
            ["analysis"] = "ವಿವರಗಳನ್ನು ಪರಿಶೀಲಿಸಿ ಪ್ರಾಯೋಗಿಕ ಸಮಸ್ಯೆಗಳನ್ನು ಪರಿಹರಿಸುವುದು", ["communication"] = "ಆಲೋಚನೆಗಳನ್ನು ಸ್ಪಷ್ಟವಾಗಿ ತಿಳಿಸಿ ಸಂಭಾಷಣೆಯ ಮೂಲಕ ಹೊಂದಿಕೊಳ್ಳುವುದು",
            ["stability"] = "ಸ್ಥಿರ ಮತ್ತು ನಂಬಿಕಾರ್ಹ ಫಲಿತಾಂಶಗಳನ್ನು ನಿರ್ಮಿಸುವುದು", ["discipline"] = "ಸವಾಲಿನ ಸಮಯದಲ್ಲೂ ಬದ್ಧತೆಯನ್ನು ಉಳಿಸಿಕೊಳ್ಳುವುದು",
            ["empathy"] = "ಇತರರನ್ನು ಅರ್ಥಮಾಡಿಕೊಂಡು ಬೆಂಬಲಿಸುವುದು", ["creativity"] = "ಸೃಜನಶೀಲತೆ ಮತ್ತು ಸಂಬಂಧಗಳ ಅರಿವನ್ನು ಸಕಾರಾತ್ಮಕವಾಗಿ ಬಳಸುವುದು",
            ["responsibility"] = "ಮುಖ್ಯ ಕರ್ತವ್ಯಗಳನ್ನು ಪೂರ್ಣಗೊಳಿಸುವುದು"
        };
        var map = language == "hi" ? hindi : language == "kn" ? kannada : english;
        return traits.Take(4).Where(map.ContainsKey).Select(trait => map[trait]).ToArray();
    }

    private static IReadOnlyList<string> BuildAwareness(IReadOnlyDictionary<string, int> scores, bool sensitive, string language)
    {
        var areas = new List<string>();
        if (scores.GetValueOrDefault("initiative") >= 3) areas.Add(language switch { "hi" => "प्रगति रुकने पर तुरंत प्रतिक्रिया देना", "kn" => "ಪ್ರಗತಿ ತಡೆಯಾದಾಗ ತಕ್ಷಣ ಪ್ರತಿಕ್ರಿಯಿಸುವುದು", _ => "Reacting quickly when progress is blocked" });
        if (scores.GetValueOrDefault("responsibility") >= 3) areas.Add(language switch { "hi" => "आवश्यकता से अधिक जिम्मेदारी लेना", "kn" => "ಅಗತ್ಯಕ್ಕಿಂತ ಹೆಚ್ಚು ಜವಾಬ್ದಾರಿ ವಹಿಸುವುದು", _ => "Taking on more responsibility than necessary" });
        if (scores.GetValueOrDefault("analysis") >= 3) areas.Add(language switch { "hi" => "कार्रवाई से पहले पूर्ण निश्चितता की प्रतीक्षा करना", "kn" => "ಕ್ರಮ ಕೈಗೊಳ್ಳುವ ಮೊದಲು ಸಂಪೂರ್ಣ ಖಚಿತತೆಯನ್ನು ಕಾಯುವುದು", _ => "Waiting for perfect certainty before acting" });
        if (sensitive) areas.Add(language switch { "hi" => "आसपास के तनाव को अपने ऊपर लेना या भावनाएं निजी रखना", "kn" => "ಸುತ್ತಲಿನ ಒತ್ತಡವನ್ನು ಹೊರುವುದು ಅಥವಾ ಭಾವನೆಗಳನ್ನು ಖಾಸಗಿಯಾಗಿಡುವುದು", _ => "Absorbing surrounding stress or keeping feelings private" });
        return areas.Take(3).ToArray();
    }

    private static string CoreText(string primary, string secondary, string language) => language switch
    {
        "hi" => $"कुंडली {TraitLabel(primary, language)} और {TraitLabel(secondary, language)} पर बल देती है। व्यक्ति महत्वपूर्ण परिस्थितियों में स्वाभाविक रूप से इन गुणों का सहारा ले सकता है।",
        "kn" => $"ಕುಂಡಲಿಯು {TraitLabel(primary, language)} ಮತ್ತು {TraitLabel(secondary, language)} ಗುಣಗಳಿಗೆ ಒತ್ತು ನೀಡುತ್ತದೆ. ವ್ಯಕ್ತಿಯು ಪ್ರಮುಖ ಸಂದರ್ಭಗಳನ್ನು ಸಹಜವಾಗಿ ಈ ಗುಣಗಳ ಮೂಲಕ ಎದುರಿಸಬಹುದು.",
        _ => $"The chart emphasizes {TraitLabel(primary, language)} and {TraitLabel(secondary, language)}. The person may naturally approach important situations through these qualities."
    };

    private static string BuildGrowth(string primary, string secondary, bool sensitive, string language) => language switch
    {
        "hi" when sensitive => "भावनात्मक समझ के साथ कुंडली की शक्तियों का उपयोग करें: अपनी जरूरतें समय पर बताएं, व्यावहारिक प्राथमिकताएं स्पष्ट रखें और भरोसेमंद लोगों का सहयोग स्वीकार करें।",
        "kn" when sensitive => "ಭಾವನಾತ್ಮಕ ಅರಿವಿನೊಂದಿಗೆ ಕುಂಡಲಿಯ ಶಕ್ತಿಗಳನ್ನು ಬಳಸಿ: ಅಗತ್ಯಗಳನ್ನು ಮುಂಚಿತವಾಗಿ ತಿಳಿಸಿ, ಪ್ರಾಯೋಗಿಕ ಆದ್ಯತೆಗಳನ್ನು ಸ್ಪಷ್ಟವಾಗಿಡಿ ಮತ್ತು ನಂಬಿಕೆಯ ಜನರ ಬೆಂಬಲ ಸ್ವೀಕರಿಸಿ.",
        "hi" => $"{TraitLabel(primary, language)} को विकसित करें और {TraitLabel(secondary, language)} के साथ संतुलित रखें। छोटे, नियमित कदम इन गुणों को स्थायी प्रगति में बदल सकते हैं।",
        "kn" => $"{TraitLabel(primary, language)}ಯನ್ನು ಬೆಳೆಸಿ, {TraitLabel(secondary, language)}ದೊಂದಿಗೆ ಸಮತೋಲನದಲ್ಲಿಡಿ. ಸಣ್ಣ, ನಿರಂತರ ಕ್ರಮಗಳು ಈ ಗುಣಗಳನ್ನು ದೀರ್ಘಕಾಲದ ಪ್ರಗತಿಯಾಗಿಸಬಹುದು.",
        _ when sensitive => "Use the chart's strengths with emotional awareness: communicate needs earlier, keep practical priorities clear, and allow trusted people to provide support.",
        _ => $"Develop {TraitLabel(primary, language)} while balancing it with {TraitLabel(secondary, language)}. Small, consistent actions can turn these qualities into sustainable progress."
    };

    private static string TraitLabel(string trait, string language) => (trait, language) switch
    {
        ("leadership", "hi") => "नेतृत्व", ("leadership", "kn") => "ನಾಯಕತ್ವ",
        ("initiative", "hi") => "पहल", ("initiative", "kn") => "ಉಪಕ್ರಮ",
        ("analysis", "hi") => "सावधानीपूर्वक विश्लेषण", ("analysis", "kn") => "ಸೂಕ್ಷ್ಮ ವಿಶ್ಲೇಷಣೆ",
        ("communication", "hi") => "संवाद", ("communication", "kn") => "ಸಂವಹನ",
        ("stability", "hi") => "स्थिरता", ("stability", "kn") => "ಸ್ಥಿರತೆ",
        ("discipline", "hi") => "अनुशासन", ("discipline", "kn") => "ಶಿಸ್ತು",
        ("empathy", "hi") => "सहानुभूति", ("empathy", "kn") => "ಸಹಾನುಭೂತಿ",
        ("creativity", "hi") => "रचनात्मकता", ("creativity", "kn") => "ಸೃಜನಶೀಲತೆ",
        ("responsibility", "hi") => "जिम्मेदारी", ("responsibility", "kn") => "ಜವಾಬ್ದಾರಿ",
        (_, "hi") => "संतुलन", (_, "kn") => "ಸಮತೋಲನ",
        ("analysis", _) => "careful analysis", ("balance", _) => "balance", (_, _) => trait
    };

    private static PlanetDto? FindPlanet(IEnumerable<PlanetDto> planets, string name) =>
        planets.FirstOrDefault(planet => planet.Planet.Equals(name, StringComparison.OrdinalIgnoreCase));

    private static bool IsStrong(PlanetDto? planet) =>
        planet is not null && (planet.DetailedStrength.Contains("Strong", StringComparison.OrdinalIgnoreCase)
            || planet.DetailedStrength.Contains("Exalted", StringComparison.OrdinalIgnoreCase)
            || planet.DetailedStrength.Contains("Own", StringComparison.OrdinalIgnoreCase)
            || planet.ConditionTone.Equals("Supportive", StringComparison.OrdinalIgnoreCase));

    private static bool HasHouse(GenerateKundaliResponse report, int number) => report.Houses?.Any(house => house.HouseNumber == number && house.Score >= 60) == true;

    private static bool ContainsAny(string? value, params string[] values) =>
        !string.IsNullOrWhiteSpace(value) && values.Any(item => value.Contains(item, StringComparison.OrdinalIgnoreCase));

    private static string FormatWindow(DateTimeOffset start, DateTimeOffset end, string? strength = null, string language = "en") =>
        $"{ReportPdfLocalization.FormatReportDate(start, language)} - {ReportPdfLocalization.FormatReportDate(end, language)}{(string.IsNullOrWhiteSpace(strength) ? string.Empty : $" ({ReportPdfLocalization.LocalizeTone(strength, language)})")}";

    private static DateTimeOffset? ReadBirthDate(JsonElement birthProfile)
    {
        if (birthProfile.ValueKind != JsonValueKind.Object) return null;
        foreach (var name in new[] { "birthDate", "dateOfBirth", "BirthDate", "DateOfBirth" })
        {
            if (birthProfile.TryGetProperty(name, out var value)
                && value.ValueKind == JsonValueKind.String
                && DateTimeOffset.TryParse(value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
            {
                return parsed;
            }
        }
        return null;
    }
}

using System.Text.Json;
using System.Text.RegularExpressions;
using KundaliEngine.API.DTOs.Responses;
using KundaliEngine.API.Services.ReportPdf;
using KundaliEngine.API.Services.ReportPdf.Html;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

namespace HoraLife.PredictionEngine.Tests;

public class ReportHtmlHierarchyTests
{
    private static readonly string[] PaidSectionTitles =
    [
        "Panchang",
        "Rashi & Nakshatra Insights",
        "Kundali Charts",
        "At a glance",
        "Your life now",
        "Life chapters",
        "Personality Profile",
        "Two-Year Outlook",
        "Remedies",
        "Yogas",
        "Doshas",
        "Planet Positions & House Highlights",
        "Mahadasha & Antardasha",
        "Kundali Scores",
        "Transit Insight",
        "Strength Summary",
        "Shadbala",
        "Ashtakavarga Support",
        "Sudarshan Chakra",
        "Bhava Details",
        "12 Bhava Score"
    ];

    [Fact]
    public void PaidModes_UseTheSameSectionOrder()
    {
        var service = CreateService();
        var profile = JsonSerializer.SerializeToElement(new { fullName = "Asha", birthDate = "1990-01-01", birthTime = "10:30", birthPlace = "Bidar" });
        var report = SampleReport();
        var chapters = new[]
        {
            new ReportLifeChapter
            {
                Title = "Career",
                Tone = "Supported",
                Summary = "Career looks supportive overall.",
                Window = "01 Jan 2027 - 01 Jun 2027"
            }
        };
        var additions = new ReportPdfAdditions
        {
            Personality = new ReportPersonalityProfile { CorePersonality = "A reflective and steady approach." },
            LifeAreaReadings = [new ReportLifeAreaReading { LifeArea = "Career", Tone = "Supportive", Summary = "Career indicators are steady." }],
            TwoYearForecast = [new ReportTwoYearForecast { LifeArea = "Career", Tone = "Mixed", Summary = "Progress benefits from planning." }]
        };

        var desktopMarkup = service.BuildDesktopColorHtml(profile, report, true, chapters, additions);
        var mobileMarkup = service.BuildMobileFriendlyHtml(profile, report, true, chapters, additions);
        var printMarkup = service.BuildPrintBlackWhiteHtml(profile, report, true, chapters, additions);
        var corporateMarkup = service.BuildCorporateHtml(profile, report, true, chapters, additions);
        var desktop = SectionTitles(desktopMarkup);
        var mobile = SectionTitles(mobileMarkup);
        var print = SectionTitles(printMarkup);
        var corporate = SectionTitles(corporateMarkup);

        Assert.Equal(PaidSectionTitles, desktop);
        Assert.Equal(desktop, mobile);
        Assert.Equal(desktop, print);
        Assert.Equal(desktop, corporate);
        var ganeshaIndex = desktopMarkup.IndexOf("class=\"ganesha-icon\"", StringComparison.Ordinal);
        var panchangIndex = desktopMarkup.IndexOf("section-title\">Panchang", StringComparison.Ordinal);
        var rashiIndex = desktopMarkup.IndexOf("section-title\">Rashi &amp; Nakshatra Insights", StringComparison.Ordinal);
        var kundaliIndex = desktopMarkup.IndexOf("section-title\">Kundali Charts", StringComparison.Ordinal);
        Assert.True(ganeshaIndex >= 0 && ganeshaIndex < panchangIndex);
        Assert.True(panchangIndex < rashiIndex && rashiIndex < kundaliIndex);

        Assert.True(Array.IndexOf(desktop.ToArray(), "Sudarshan Chakra") < Array.IndexOf(desktop.ToArray(), "Bhava Details"));
        Assert.True(Array.IndexOf(desktop.ToArray(), "Bhava Details") < Array.IndexOf(desktop.ToArray(), "12 Bhava Score"));
        Assert.DoesNotContain("Gochar Kundali", desktopMarkup);
        Assert.Contains("D1 Lagna Kundali", desktopMarkup);
        Assert.Contains("Transit Insight", desktop);
        Assert.DoesNotContain("Evidence", service.BuildDesktopColorHtml(profile, report, true, chapters, additions));

        foreach (var html in new[] { desktopMarkup, mobileMarkup, corporateMarkup, printMarkup })
        {
            var sudarshan = SectionMarkup(html, "section-sudarshan-chakra");
            var bhavaDetails = SectionMarkup(html, "section-bhava-details");
            var bhavaScores = SectionMarkup(html, "section-12-bhava-score");
            Assert.Contains("sudarshan-overview", sudarshan);
            Assert.DoesNotContain("sudarshan-emphasis-table", sudarshan);
            Assert.Contains("sudarshan-emphasis-table", bhavaDetails);
            Assert.Contains("bhava-score-row", bhavaScores);
            Assert.Contains("break-before: page;", html);
        }

        Assert.Contains("भाव विवरण", service.BuildDesktopColorHtml(profile, report, true, chapters, additions, "hi"));
        Assert.Contains("ಭಾವದ ವಿವರಗಳು", service.BuildDesktopColorHtml(profile, report, true, chapters, additions, "kn"));
    }

    [Fact]
    public void FreeModes_OmitLifeChaptersAndSudarshan()
    {
        var service = CreateService();
        var profile = JsonSerializer.SerializeToElement(new { fullName = "Asha", birthDate = "2012-01-01" });
        var report = SampleReport();

        foreach (var html in new[]
        {
            service.BuildDesktopColorHtml(profile, report, false, Array.Empty<ReportLifeChapter>()),
            service.BuildMobileFriendlyHtml(profile, report, false, Array.Empty<ReportLifeChapter>()),
            service.BuildPrintBlackWhiteHtml(profile, report, false, Array.Empty<ReportLifeChapter>()),
            service.BuildCorporateHtml(profile, report, false, Array.Empty<ReportLifeChapter>())
        })
        {
            var titles = SectionTitles(html);
            Assert.DoesNotContain("Life chapters", titles);
            Assert.DoesNotContain("Sudarshan Chakra", titles);
            Assert.DoesNotContain("Your life now", titles);
            Assert.DoesNotContain("Personality Profile", titles);
            Assert.DoesNotContain("Life Area Readings", titles);
            Assert.DoesNotContain("Two-Year Outlook", titles);
            Assert.DoesNotContain("Yogas & Doshas", titles);
            Assert.Contains("Remedies", titles);
            Assert.Contains("Shadbala", titles);
            Assert.Contains("Kundali Scores", titles);
            Assert.Contains("Mahadasha & Antardasha", titles);
            Assert.Contains("class=\"ganesha-icon\"", html);
        }
    }

    private static ReportHtmlTemplateService CreateService()
    {
        return new ReportHtmlTemplateService(new TestHostEnvironment(FindApiRoot()));
    }

    private static GenerateKundaliResponse SampleReport()
    {
        return new GenerateKundaliResponse
        {
            Summary = new KundaliSummaryDto
            {
                Name = "Asha",
                Ascendant = "Leo",
                MoonSign = "Cancer",
                CurrentMahadasha = "Jupiter",
                CurrentAntardasha = "Saturn"
            },
            Panchang = new PanchangDto { Tithi = "Dwitiya", Yoga = "Siddhi", Karana = "Balava" },
            Planets = [new PlanetDto { Planet = "Sun", Sign = "Leo", House = 1, Nakshatra = "Magha" }],
            Houses =
            [
                new HouseDto { HouseNumber = 10, HouseName = "Karma", LifeAreas = ["Career"], Sign = "Taurus", Score = 80 },
                new HouseDto { HouseNumber = 6, HouseName = "Ripu", LifeAreas = ["Health"], Sign = "Capricorn", Score = 30 }
            ],
            Scores = new OverallScoreDto { Overall = 70, Stability = 60, Growth = 65, Challenge = 40 },
            CurrentDasha = new CurrentDashaDto
            {
                Mahadasha = "Jupiter",
                Antardasha = "Saturn",
                StartDate = new DateTime(2020, 1, 1),
                EndDate = new DateTime(2036, 1, 1),
                AntardashaStartDate = new DateTime(2026, 1, 1),
                AntardashaEndDate = new DateTime(2028, 6, 1),
                Summary = "A steady period for work."
            },
            MahadashaPeriods =
            [
                new MahadashaPeriodDto { Planet = "Saturn", Start = new DateTime(2018, 1, 1), End = new DateTime(2024, 1, 1) },
                new MahadashaPeriodDto { Planet = "Jupiter", Start = new DateTime(2024, 1, 1), End = new DateTime(2040, 1, 1) }
            ],
            RashiInsight = new RashiInsightDto { Name = "Simha", EnglishName = "Leo" },
            TransitInsight = new TransitInsightDto
            {
                Place = "Bidar",
                NatalAscendant = "Leo",
                Planets = [new PlanetDto { Planet = "Mars", Sign = "Virgo", House = 2, Nakshatra = "Hasta" }]
            },
            RemediesRecommendation = new RemediesRecommendationDto { Summary = "A steady practice supports the chart." },
            Yogas = [new YogaDto { Name = "Gaja Kesari" }],
            Doshas = [new DoshaDto { Name = "Mangal Dosha" }],
            SudarshanChakra = new SudarshanChakraDto
            {
                Purpose = "Overview",
                OverallPrediction = "Balanced emphasis.",
                HouseEmphasis = [new SudarshanHouseEmphasisDto { HouseNumber = 10, Theme = "Career", TotalPlanetCount = 2, Prediction = "Career receives emphasis." }]
            },
            AdvancedStrengthTables = new AdvancedStrengthTableDto
            {
                PlanetaryStrengths = [new PlanetaryStrengthRowDto { Planet = "Sun", TotalScore = 72, StrengthLevel = "Strong", SthanaBala = "High" }],
                Shadbala = [new ShadbalaRowDto { Planet = "Sun", Sign = "Leo", House = 1, Total = 8, Required = 6, Percent = 70, StrengthLevel = "Strong" }],
                HouseSupport = [new HouseSupportRowDto { House = 10, Sign = "Taurus", HouseName = "Karma", Score = 74, EstimatedBavPoints = 5, EstimatedSavPoints = 30, SupportLevel = "Strong", LifeAreas = "Career", TransitUsefulness = "Useful" }]
            }
        };
    }

    private static IReadOnlyList<string> SectionTitles(string html)
    {
        return Regex.Matches(html, "<h2 class=\"section-title\">(.*?)</h2>")
            .Select(match => System.Net.WebUtility.HtmlDecode(match.Groups[1].Value))
            .ToArray();
    }

    private static string SectionMarkup(string html, string className)
    {
        var match = Regex.Match(html, $"<section class=\\\"report-section {Regex.Escape(className)}\\\">.*?</section>", RegexOptions.Singleline);
        Assert.True(match.Success, $"Expected report section '{className}' in generated HTML.");
        return match.Value;
    }

    private static string FindApiRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var direct = Path.Combine(dir.FullName, "Templates", "Reports", "kundali-report.html");
            if (File.Exists(direct))
            {
                return dir.FullName;
            }

            var nested = Path.Combine(dir.FullName, "Kundali portal", "KundaliEngine", "KundaliEngine.API", "Templates", "Reports", "kundali-report.html");
            if (File.Exists(nested))
            {
                return Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(nested)))!;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate the KundaliEngine.API report templates.");
    }

    private sealed class TestHostEnvironment : IWebHostEnvironment
    {
        public TestHostEnvironment(string contentRootPath)
        {
            ContentRootPath = contentRootPath;
            ContentRootFileProvider = new PhysicalFileProvider(contentRootPath);
        }

        public string ApplicationName { get; set; } = "tests";
        public IFileProvider ContentRootFileProvider { get; set; }
        public string ContentRootPath { get; set; }
        public string EnvironmentName { get; set; } = "Development";
        public string WebRootPath { get; set; } = string.Empty;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}

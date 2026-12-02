using System.Globalization;
using System.Text.RegularExpressions;
using KundaliEngine.API.Services.Localization;

namespace KundaliEngine.API.Services.ReportPdf.Html;

internal static class ReportPdfLocalization
{
    public static CultureInfo CultureFor(string? language) => language?.ToLowerInvariant() switch
    {
        "hi" => CultureInfo.GetCultureInfo("hi-IN"),
        "kn" => CultureInfo.GetCultureInfo("kn-IN"),
        _ => CultureInfo.GetCultureInfo("en-IN")
    };

    public static string CoverSentence(string ascendant, string moonSign, string currentPeriod, string? language) =>
        KundaliReportMessageCatalog.Format("report.pdf.cover_sentence", language, new Dictionary<string, string>
        {
            ["ascendant"] = KundaliReportMessageCatalog.LocalizeText(ascendant, language),
            ["moonSign"] = KundaliReportMessageCatalog.LocalizeText(moonSign, language),
            ["currentPeriod"] = currentPeriod
        });

    public static string NextStep(string? language, string strongestHouse, string sensitiveHouse) =>
        KundaliReportMessageCatalog.Format("report.pdf.next_step", language, new Dictionary<string, string>
        {
            ["strongestHouse"] = LocalizeHouseMeaning(strongestHouse, language),
            ["sensitiveHouse"] = LocalizeHouseMeaning(sensitiveHouse, language)
        });

    public static string LifeChapterSummary(string area, string outcome, bool hasPressure, bool beforeReady, bool laterYears, string? caveat, string? language)
    {
        var timing = beforeReady
            ? KundaliReportMessageCatalog.Format("report.life_chapter.timing.18", language)
            : laterYears ? KundaliReportMessageCatalog.Format("report.life_chapter.timing.later", language) : string.Empty;
        var key = outcome switch
        {
            "Supported" when hasPressure => "report.life_chapter.supported.pressure",
            "Supported" => "report.life_chapter.supported",
            "Challenging" => "report.life_chapter.challenging",
            _ => "report.life_chapter.mixed"
        };
        var reading = KundaliReportMessageCatalog.Format(key, language, new Dictionary<string, string> { ["area"] = LocalizeLifeArea(area, language) });
        return timing + reading + (string.IsNullOrWhiteSpace(caveat) ? string.Empty : " " + TranslateCaveat(caveat, language));
    }

    public static string LocalizeLifeArea(string area, string? language) =>
        KundaliReportMessageCatalog.LocalizeText(area, language);

    public static string LocalizeHouseMeaning(string meaning, string? language) =>
        KundaliReportMessageCatalog.LocalizeText(meaning, language);

    public static string LifeAreaSummary(string area, string outcome, string? language)
    {
        var key = outcome switch
        {
            "Supportive" => "report.life_area.supportive",
            "Challenging" => "report.life_area.challenging",
            _ => "report.life_area.mixed"
        };
        return KundaliReportMessageCatalog.Format(key, language, new Dictionary<string, string>
        {
            ["area"] = LocalizeLifeArea(area, language)
        });
    }

    public static string LocalizeTone(string outcome, string? language) =>
        KundaliReportMessageCatalog.LocalizeText(outcome, language);
    public static string FormatReportDate(DateTimeOffset value, string? language) =>
        value.ToString("dd MMM yyyy", CultureFor(language));

    public static string CurrentDashaSentence(string maha, string mahaStart, string mahaEnd, bool mahaIsActive,
        string antara, string antaraStart, string antaraEnd, bool antaraIsActive, string? language)
    {
        var mahaText = KundaliReportMessageCatalog.Format(
            mahaIsActive ? "report.dasha.maha.active" : "report.dasha.maha.range", language,
            mahaIsActive
                ? new Dictionary<string, string> { ["maha"] = maha, ["end"] = mahaEnd }
                : new Dictionary<string, string> { ["maha"] = maha, ["start"] = mahaStart, ["end"] = mahaEnd });
        var antaraText = KundaliReportMessageCatalog.Format(
            antaraIsActive ? "report.dasha.antara.active" : "report.dasha.antara.range", language,
            antaraIsActive
                ? new Dictionary<string, string> { ["antara"] = antara, ["end"] = antaraEnd }
                : new Dictionary<string, string> { ["antara"] = antara, ["start"] = antaraStart, ["end"] = antaraEnd });
        return KundaliReportMessageCatalog.Format("report.dasha.combine", language,
            new Dictionary<string, string> { ["maha"] = mahaText, ["antara"] = antaraText });
    }

    private static string TranslateCaveat(string caveat, string? language)
    {
        var key = caveat switch
        {
            "This is a chart indication, not a medical result." => "report.caveat.chart_not_medical",
            "This describes chart pressure, not a diagnosis." => "report.caveat.pressure_not_diagnosis",
            _ => null
        };
        return key is null ? KundaliReportMessageCatalog.LocalizeText(caveat, language) : KundaliReportMessageCatalog.Format(key, language);
    }
    public static string LocalizeHtml(string html, string? language)
    {
        if (language is not ("hi" or "kn"))
        {
            return html;
        }

        html = KundaliReportMessageCatalog.LocalizeText(html, language);

        html = LocalizeGeneratedNarratives(html, language);

        html = LocalizeDates(html, language);

        return html;
    }

    public static string LocalizeReportText(string? text, string? language)
        => KundaliReportMessageCatalog.LocalizeText(text, language);

    private static string LocalizeGeneratedNarratives(string html, string language)
    {
        // The transit hint is a stable backend-generated sentence. Keep the planet and
        // chart-derived focus text intact while localizing the sentence structure.
        var pattern = @"(?<planet>Sun|Moon|Mars|Mercury|Jupiter|Venus|Saturn|Rahu|Ketu) is transiting your (?<house>\d{1,2}) house(?<activation> activating natal [^,.]+)?[,]? bringing focus to (?<focus>[^.]+?)(?<dasha> with an active Dasha link)?\.";
        return Regex.Replace(html, pattern, match =>
        {
            var planets = match.Groups["activation"].Success
                ? match.Groups["activation"].Value.Replace(" activating natal ", string.Empty, StringComparison.Ordinal)
                : string.Empty;
            var activation = match.Groups["activation"].Success
                ? KundaliReportMessageCatalog.Format("report.transit.activation", language, new Dictionary<string, string>
                {
                    ["planets"] = KundaliReportMessageCatalog.LocalizeText(planets, language)
                })
                : string.Empty;
            var dasha = match.Groups["dasha"].Success
                ? KundaliReportMessageCatalog.Format("report.transit.dasha_link", language)
                : string.Empty;
            return KundaliReportMessageCatalog.Format("report.transit.hint", language, new Dictionary<string, string>
            {
                ["planet"] = KundaliReportMessageCatalog.LocalizeText(match.Groups["planet"].Value, language),
                ["house"] = match.Groups["house"].Value,
                ["activation"] = activation,
                ["focus"] = KundaliReportMessageCatalog.LocalizeText(match.Groups["focus"].Value, language),
                ["dasha"] = dasha
            });
        }, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static string LocalizeDates(string html, string language)
    {
        var months = language == "hi"
            ? new[] { "जनवरी", "फ़रवरी", "मार्च", "अप्रैल", "मई", "जून", "जुलाई", "अगस्त", "सितंबर", "अक्टूबर", "नवंबर", "दिसंबर" }
            : new[] { "ಜನವರಿ", "ಫೆಬ್ರವರಿ", "ಮಾರ್ಚ್", "ಏಪ್ರಿಲ್", "ಮೇ", "ಜೂನ್", "ಜುಲೈ", "ಆಗಸ್ಟ್", "ಸೆಪ್ಟೆಂಬರ್", "ಅಕ್ಟೋಬರ್", "ನವೆಂಬರ್", "ಡಿಸೆಂಬರ್" };
        var englishMonths = new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
        return Regex.Replace(html, @"(?<!\d)(\d{1,2})\s+(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)\s+(\d{4})(?!\d)", match =>
        {
            var monthIndex = Array.FindIndex(englishMonths, month => month.Equals(match.Groups[2].Value, StringComparison.OrdinalIgnoreCase));
            return monthIndex < 0 ? match.Value : $"{match.Groups[1].Value} {months[monthIndex]} {match.Groups[3].Value}";
        }, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}


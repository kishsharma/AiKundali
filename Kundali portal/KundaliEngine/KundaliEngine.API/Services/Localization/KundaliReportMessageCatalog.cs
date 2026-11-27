using KundaliEngine.KnowledgeBase.Services;

namespace KundaliEngine.API.Services.Localization;

/// <summary>API-facing alias for the shared report message catalog.</summary>
public static class KundaliReportMessageCatalog
{
    public static string LocalizeText(string? text, string? language) => KundaliReportTextCatalog.LocalizeText(text, language);

    public static string Format(string key, string? language, IReadOnlyDictionary<string, string>? arguments = null)
        => KundaliReportTextCatalog.Format(key, language, arguments);

    public static IReadOnlyList<string> GetMissingKeys(string? language) => KundaliReportTextCatalog.GetMissingKeys(language);
}

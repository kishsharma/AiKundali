using System.Text.Json;
using KundaliEngine.API.DTOs.Learning;

namespace KundaliEngine.API.Services.Learning;

public sealed class LearningContentService : ILearningContentService
{
    private static readonly string[] SupportedLanguages = ["en", "hi", "kn"];
    private readonly string _contentRoot;
    private readonly ILogger<LearningContentService> _logger;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly SemaphoreSlim _manifestLock = new(1, 1);
    private IReadOnlyList<LearningLevelManifest>? _cachedManifests;

    public LearningContentService(ILogger<LearningContentService> logger)
        : this(Path.Combine(AppContext.BaseDirectory, "LearningContent"), logger)
    {
    }

    public LearningContentService(string contentRoot, ILogger<LearningContentService> logger)
    {
        _contentRoot = contentRoot;
        _logger = logger;
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };
    }

    public async Task<IReadOnlyList<LearningLevelSummary>> GetLevelsAsync(CancellationToken cancellationToken)
    {
        return await GetLevelsAsync(null, cancellationToken);
    }

    public async Task<IReadOnlyList<LearningLevelSummary>> GetLevelsAsync(string? language, CancellationToken cancellationToken)
    {
        var manifests = await LoadManifestsAsync(cancellationToken);
        var summaries = new List<LearningLevelSummary>(manifests.Count);
        foreach (var manifest in manifests)
        {
            var localized = await LocalizeManifestAsync(manifest, language, cancellationToken);
            summaries.Add(ToSummary(localized));
        }

        return summaries;
    }

    public async Task<LearningLevelManifest?> GetLevelAsync(string levelCode, CancellationToken cancellationToken)
    {
        return await GetLevelAsync(levelCode, null, cancellationToken);
    }

    public async Task<LearningLevelManifest?> GetLevelAsync(string levelCode, string? language, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(levelCode))
        {
            return null;
        }

        var manifests = await LoadManifestsAsync(cancellationToken);
        var manifest = manifests.FirstOrDefault(level => string.Equals(level.Code, levelCode.Trim(), StringComparison.OrdinalIgnoreCase));
        return manifest is null ? null : await LocalizeManifestAsync(manifest, language, cancellationToken);
    }

    private async Task<LearningLevelManifest> LocalizeManifestAsync(
        LearningLevelManifest manifest,
        string? requestedLanguage,
        CancellationToken cancellationToken)
    {
        var language = ResolveRequestedLanguage(requestedLanguage, "en");
        if (language == "en")
        {
            return manifest;
        }

        var localizationPath = Path.Combine(_contentRoot, "Levels", "Translations", $"{manifest.Code}.{language}.json");
        if (!File.Exists(localizationPath))
        {
            _logger.LogWarning("Learning level translation {Language} is missing for {LevelCode}; English metadata will be used.", language, manifest.Code);
            return manifest;
        }

        try
        {
            await using var stream = File.OpenRead(localizationPath);
            var localization = await JsonSerializer.DeserializeAsync<LearningLevelLocalization>(stream, _jsonOptions, cancellationToken);
            if (localization is null || !string.Equals(localization.Code, manifest.Code, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Learning level translation {LocalizationPath} has an invalid level code; English metadata will be used.", localizationPath);
                return manifest;
            }

            return new LearningLevelManifest
            {
                Id = manifest.Id,
                Code = manifest.Code,
                Slug = manifest.Slug,
                Title = LocalizedOrDefault(localization.Title, manifest.Title),
                Subtitle = LocalizedOrDefaultNullable(localization.Subtitle, manifest.Subtitle),
                Description = LocalizedOrDefault(localization.Description, manifest.Description),
                SessionCount = manifest.SessionCount,
                EstimatedMinutes = manifest.EstimatedMinutes,
                EstimatedHours = manifest.EstimatedHours,
                Languages = manifest.Languages,
                Status = manifest.Status,
                Audience = manifest.Audience,
                LearningOutcome = LocalizedOrDefault(localization.LearningOutcome, manifest.LearningOutcome),
                RecommendedPace = manifest.RecommendedPace is null
                    ? null
                    : new LearningRecommendedPace
                    {
                        SessionsPerWeek = manifest.RecommendedPace.SessionsPerWeek,
                        EstimatedWeeks = manifest.RecommendedPace.EstimatedWeeks,
                        Note = LocalizedOrDefaultNullable(localization.RecommendedPaceNote, manifest.RecommendedPace.Note)
                    },
                Access = manifest.Access,
                Navigation = manifest.Navigation,
                ContentRules = manifest.ContentRules,
                CompletionRules = manifest.CompletionRules,
                Sessions = LocalizeSessionTitles(manifest.Sessions, localization.Sessions, language, manifest.Code)
            };
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Learning level translation {LocalizationPath} could not be loaded; English metadata will be used.", localizationPath);
            return manifest;
        }
    }

    private static string LocalizedOrDefault(string? localized, string fallback) =>
        string.IsNullOrWhiteSpace(localized) ? fallback : localized;

    private static string? LocalizedOrDefaultNullable(string? localized, string? fallback) =>
        string.IsNullOrWhiteSpace(localized) ? fallback : localized;

    private IReadOnlyList<LearningSessionSummary> LocalizeSessionTitles(
        IReadOnlyList<LearningSessionSummary> sessions,
        IReadOnlyList<LearningSessionLocalization>? translations,
        string language,
        string levelCode)
    {
        var titlesById = (translations ?? Array.Empty<LearningSessionLocalization>())
            .Where(translation => translation.Id != Guid.Empty && !string.IsNullOrWhiteSpace(translation.Title))
            .GroupBy(translation => translation.Id)
            .ToDictionary(group => group.Key, group => group.First().Title!);

        return sessions.Select(session =>
        {
            if (!titlesById.TryGetValue(session.Id, out var localizedTitle))
            {
                _logger.LogWarning(
                    "Learning session title translation {Language} is missing for {LevelCode} session {SessionId}; English title will be used.",
                    language,
                    levelCode,
                    session.Id);
                return session;
            }

            return new LearningSessionSummary
            {
                Id = session.Id,
                SessionNumber = session.SessionNumber,
                Slug = session.Slug,
                Title = localizedTitle,
                EstimatedMinutes = session.EstimatedMinutes,
                Difficulty = session.Difficulty,
                Status = session.Status,
                Languages = session.Languages,
                ContentPathPattern = session.ContentPathPattern,
                PrerequisiteSessionIds = session.PrerequisiteSessionIds,
                IsPreviewAvailable = session.IsPreviewAvailable
            };
        }).ToList();
    }

    public async Task<LearningKnowledgeMapResponse?> GetKnowledgeMapAsync(string? language, CancellationToken cancellationToken)
    {
        var catalogPath = Path.Combine(_contentRoot, "GyanKosha", "knowledge-map.json");
        if (!File.Exists(catalogPath))
        {
            _logger.LogWarning("Gyan Kosha knowledge map was not found at {CatalogPath}.", catalogPath);
            return null;
        }

        await using var stream = File.OpenRead(catalogPath);
        var catalog = await JsonSerializer.DeserializeAsync<LearningKnowledgeMapCatalog>(stream, _jsonOptions, cancellationToken);
        if (catalog is null)
        {
            throw new InvalidOperationException("Gyan Kosha knowledge map content is empty or invalid.");
        }

        var nodeIds = catalog.Nodes.Select(node => node.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (nodeIds.Count != catalog.Nodes.Count || catalog.Nodes.Any(node => string.IsNullOrWhiteSpace(node.Id) || node.SessionIds.Count == 0))
        {
            throw new InvalidOperationException("Gyan Kosha nodes must have unique IDs and at least one linked lesson.");
        }

        if (catalog.Connections.Any(connection =>
                !nodeIds.Contains(connection.From) ||
                !nodeIds.Contains(connection.To) ||
                string.Equals(connection.From, connection.To, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("Gyan Kosha connections must link two distinct concepts from the map.");
        }

        var lessonIds = (await LoadManifestsAsync(cancellationToken))
            .SelectMany(level => level.Sessions)
            .Select(session => session.Id)
            .ToHashSet();
        if (catalog.Nodes.SelectMany(node => node.SessionIds).Any(id => !lessonIds.Contains(id)))
        {
            throw new InvalidOperationException("Gyan Kosha references a lesson ID that is missing from the learning manifests.");
        }

        var resolvedLanguage = ResolveRequestedLanguage(language, "en");
        return new LearningKnowledgeMapResponse
        {
            Language = resolvedLanguage,
            Nodes = catalog.Nodes
                .OrderBy(node => node.Order)
                .Select(node => new LearningKnowledgeMapNode
                {
                    Id = node.Id,
                    Cluster = node.Cluster,
                    Title = ResolveLocalizedText(node.Title, resolvedLanguage),
                    Order = node.Order,
                    X = node.X,
                    Y = node.Y,
                    SessionIds = node.SessionIds
                })
                .ToList(),
            Connections = catalog.Connections
                .Select(connection => new LearningKnowledgeMapConnection
                {
                    From = connection.From,
                    To = connection.To,
                    Label = ResolveLocalizedText(connection.Label, resolvedLanguage)
                })
                .ToList()
        };
    }

    public async Task<LearningSessionResponse?> GetSessionAsync(Guid sessionGuid, string? language, CancellationToken cancellationToken)
    {
        var manifests = await LoadManifestsAsync(cancellationToken);
        var match = manifests
            .SelectMany(level => level.Sessions.Select(session => new { Level = level, Session = session }))
            .FirstOrDefault(item => item.Session.Id == sessionGuid);

        if (match is null)
        {
            _logger.LogInformation("Learning session {SessionGuid} was not found in any manifest.", sessionGuid);
            return null;
        }

        var requestedLanguage = ResolveRequestedLanguage(language, match.Level.Languages.Default);
        var sessionPath = ResolveSessionPath(match.Level.Code, match.Session.SessionNumber, requestedLanguage);
        var resolvedLanguage = requestedLanguage;
        var usedFallback = false;

        if (!File.Exists(sessionPath) && !string.Equals(requestedLanguage, "en", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning(
                "Learning session {SessionGuid} language {Language} was missing. Falling back to English.",
                sessionGuid,
                requestedLanguage);
            sessionPath = ResolveSessionPath(match.Level.Code, match.Session.SessionNumber, "en");
            resolvedLanguage = "en";
            usedFallback = true;
        }

        if (!File.Exists(sessionPath))
        {
            _logger.LogWarning("Learning session file was missing for {SessionGuid} at {SessionPath}.", sessionGuid, sessionPath);
            return null;
        }

        try
        {
            await using var stream = File.OpenRead(sessionPath);
            var session = await JsonSerializer.DeserializeAsync<LearningSession>(stream, _jsonOptions, cancellationToken);
            if (session is null)
            {
                throw new InvalidOperationException("Learning session content is empty or invalid.");
            }

            if (session.Id != sessionGuid || session.Id != match.Session.Id)
            {
                throw new InvalidOperationException($"Learning session GUID mismatch for manifest session {match.Session.Id}.");
            }

            if (!string.Equals(session.LevelCode, match.Level.Code, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Learning session level mismatch for session {sessionGuid}.");
            }

            var glossary = await LoadGlossaryAsync(sessionPath, cancellationToken);

            return new LearningSessionResponse
            {
                ResolvedLanguage = resolvedLanguage,
                UsedFallback = usedFallback,
                ManifestSession = match.Session,
                Session = session,
                Glossary = glossary
            };
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Learning session {SessionGuid} failed validation/deserialization.", sessionGuid);
            throw new InvalidOperationException($"Learning session content is invalid: {ex.Message}", ex);
        }
    }

    private async Task<IReadOnlyList<LearningLevelManifest>> LoadManifestsAsync(CancellationToken cancellationToken)
    {
        if (_cachedManifests is not null)
        {
            return _cachedManifests;
        }

        await _manifestLock.WaitAsync(cancellationToken);
        try
        {
            if (_cachedManifests is not null)
            {
                return _cachedManifests;
            }

            var levelsRoot = Path.Combine(_contentRoot, "Levels");
            if (!Directory.Exists(levelsRoot))
            {
                _logger.LogWarning("Learning levels directory does not exist at {LevelsRoot}.", levelsRoot);
                _cachedManifests = Array.Empty<LearningLevelManifest>();
                return _cachedManifests;
            }

            var manifests = new List<LearningLevelManifest>();
            foreach (var filePath in Directory.EnumerateFiles(levelsRoot, "*.json", SearchOption.TopDirectoryOnly))
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    await using var stream = File.OpenRead(filePath);
                    var manifest = await JsonSerializer.DeserializeAsync<LearningLevelManifest>(stream, _jsonOptions, cancellationToken);
                    if (manifest is not null)
                    {
                        manifests.Add(manifest);
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning(ex, "Learning level manifest {ManifestPath} could not be loaded.", filePath);
                    throw new InvalidOperationException($"Learning level manifest is invalid: {Path.GetFileName(filePath)}", ex);
                }
            }

            _cachedManifests = manifests
                .OrderBy(level => GetLevelSortOrder(level.Code))
                .ThenBy(level => level.Code, StringComparer.OrdinalIgnoreCase)
                .ToList();
            return _cachedManifests;
        }
        finally
        {
            _manifestLock.Release();
        }
    }

    private async Task<IReadOnlyList<LearningGlossaryEntry>> LoadGlossaryAsync(string sessionPath, CancellationToken cancellationToken)
    {
        var glossaryPath = Path.Combine(Path.GetDirectoryName(sessionPath) ?? _contentRoot, "glossary.json");
        if (!File.Exists(glossaryPath))
        {
            return Array.Empty<LearningGlossaryEntry>();
        }

        try
        {
            await using var stream = File.OpenRead(glossaryPath);
            var glossary = await JsonSerializer.DeserializeAsync<IReadOnlyList<LearningGlossaryEntry>>(stream, _jsonOptions, cancellationToken);
            return glossary ?? Array.Empty<LearningGlossaryEntry>();
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Learning glossary {GlossaryPath} failed validation/deserialization.", glossaryPath);
            throw new InvalidOperationException($"Learning glossary content is invalid: {Path.GetFileName(glossaryPath)}", ex);
        }
    }

    private string ResolveSessionPath(string levelCode, int sessionNumber, string language)
    {
        var levelFolder = ToPascalFolder(levelCode);
        var fileName = $"{levelCode}-session-{sessionNumber:00}.{language}.json";
        var sessionRoot = Path.Combine(_contentRoot, "Sessions", levelFolder);
        var candidateFolders = new[]
        {
            $"Session{sessionNumber:00}",
            $"session-{sessionNumber:00}"
        };

        foreach (var sessionFolder in candidateFolders)
        {
            var candidatePath = Path.Combine(sessionRoot, sessionFolder, fileName);
            if (File.Exists(candidatePath))
            {
                return candidatePath;
            }
        }

        return Path.Combine(sessionRoot, candidateFolders[0], fileName);
    }

    private static string ResolveRequestedLanguage(string? language, string defaultLanguage)
    {
        var normalized = string.IsNullOrWhiteSpace(language) ? defaultLanguage : language.Trim().ToLowerInvariant();
        return SupportedLanguages.Contains(normalized, StringComparer.OrdinalIgnoreCase) ? normalized : "en";
    }

    private static string ResolveLocalizedText(IReadOnlyDictionary<string, string> values, string language)
    {
        if (values.TryGetValue(language, out var localized) && !string.IsNullOrWhiteSpace(localized))
        {
            return localized;
        }

        return values.TryGetValue("en", out var fallback) ? fallback : string.Empty;
    }

    private static string ToPascalFolder(string levelCode)
    {
        var parts = levelCode.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return string.Concat(parts.Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
    }


    private static int GetLevelSortOrder(string levelCode)
    {
        return levelCode.ToLowerInvariant() switch
        {
            "level-1" => 1,
            "bonus-bridge" => 2,
            "level-2" => 3,
            _ => 100
        };
    }

    private static LearningLevelSummary ToSummary(LearningLevelManifest manifest)
    {
        return new LearningLevelSummary
        {
            Id = manifest.Id,
            Code = manifest.Code,
            Slug = manifest.Slug,
            Title = manifest.Title,
            Subtitle = manifest.Subtitle,
            Description = manifest.Description,
            SessionCount = manifest.SessionCount,
            EstimatedMinutes = manifest.EstimatedMinutes,
            EstimatedHours = manifest.EstimatedHours,
            Languages = manifest.Languages,
            Status = manifest.Status
        };
    }

}

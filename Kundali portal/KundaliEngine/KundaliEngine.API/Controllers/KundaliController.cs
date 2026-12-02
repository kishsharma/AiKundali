using KundaliEngine.API.DTOs.Requests;
using KundaliEngine.API.DTOs.Responses;
using KundaliEngine.Astrology.Astronomy;
using KundaliEngine.Astrology.Services.Astrology;
using KundaliEngine.Astrology.Services.Dasha;
using KundaliEngine.Astrology.Services.House;
using KundaliEngine.Astrology.Services.KundaliDosha;
using KundaliEngine.Astrology.Services.KundaliYoga;
using KundaliEngine.Astrology.Services.Panchang;
using KundaliEngine.Astrology.Services.Scoring;
using KundaliEngine.Astrology.Services.SudarshanChakra;
using KundaliEngine.Domain.Enums;
using KundaliEngine.Domain.Models;
using KundaliEngine.Domain.Rules;
using KundaliEngine.KnowledgeBase.Services;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Linq;
using KundaliEngine.API.Helper_functions;
using KundaliEngine.API.Services.Recommendations;
using KundaliEngine.API.Services.AdvancedStrength;
using KundaliEngine.API.Services.Audit;
using KundaliEngine.API.Services.Entitlements;
using KundaliEngine.API.Services.YogaDoshaActivation;
using System.Text.Json;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using KundaliEngine.Infrastructure.Data;
using KundaliEngine.Domain.Entities;
using KundaliEngine.Astrology.Services.DivisionalCharts;
using KundaliEngine.Domain.Models.DivisionalCharts;
using Microsoft.AspNetCore.Authorization;
using HoraLife.PredictionEngine.Services;
using KundaliEngine.API.Prediction.Mappers;
using HoraLife.PredictionEngine.Enums;
using HoraLife.PredictionEngine.Models;
using KundaliEngine.API.Prediction.DTOs;
using KundaliEngine.API.Services.KundaliSave;
using KundaliEngine.API.Services.Auth;
using KundaliEngine.API.Services.Localization;

namespace KundaliEngine.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class KundaliController : ControllerBase
    {
        private readonly ChartService _chartService;
        private readonly PanchangService _panchangService;
        private readonly PlanetScoreService _planetScoreService;
        private readonly HouseScoreService _houseScoreservice;
        private readonly DashaService _dashaService;
        private readonly OverallKundaliScoreService _overallScoreService;
        private readonly AspectService _aspectService;
        private readonly YogaDetectionService _yogaDetectionService;
        private readonly DoshaDetectionService _doshaDetectionService;
        private readonly YogaMetadataService _yogaMetadataService;
        private readonly DoshaMetadataService _doshaMetadataService;
        private readonly NakshatraMetadataService _nakshatraMetadataService;
        private readonly RashiMetadataService _rashiMetadataService;
        private readonly IEphemerisProvider _ephemerisProvider;
        private readonly RemediesRecommendationService _remediesRecommendationService;
        private readonly SudarshanChakraService _sudarshanChakraService;
        private readonly YogaDoshaActivationService _yogaDoshaActivationService;
        private readonly AdvancedStrengthTableService _advancedStrengthTableService;
        private readonly KundaliDbContext _dbContext;
        private readonly IAuditLogService _auditLogService;
        private readonly PredictionContextMapper _predictionContextMapper;
        private readonly PredictionEngineService _predictionEngineService;
        private readonly IEntitlementService _entitlementService;
        private readonly DivisionalChartService _divisionalChartService;
        public KundaliController(ChartService chartService, PanchangService panchangService, PlanetScoreService planetScoreService,
            HouseScoreService houseScoreService, DashaService dashaService,
            OverallKundaliScoreService overallScoreService,
            AspectService aspectService,
            YogaDetectionService yogaDetectionService,
            DoshaDetectionService doshaDetectionService,
            YogaMetadataService yogaMetadataService,
            DoshaMetadataService doshaMetadataService,
            NakshatraMetadataService nakshatraMetadataService,
            RashiMetadataService rashiMetadataService,
            IEphemerisProvider ephemerisProvider,
            RemediesRecommendationService remediesRecommendationService,
            SudarshanChakraService sudarshanChakraService,
            YogaDoshaActivationService yogaDoshaActivationService,
            AdvancedStrengthTableService advancedStrengthTableService,
            KundaliDbContext dbContext,
            IAuditLogService auditLogService,
            PredictionContextMapper predictionContextMapper,
            PredictionEngineService predictionEngineService,
            IEntitlementService entitlementService,
            DivisionalChartService divisionalChartService
            )
        {
            _chartService = chartService;
            _panchangService = panchangService;
            _planetScoreService = planetScoreService;
            _houseScoreservice = houseScoreService;
            _dashaService = dashaService;
            _overallScoreService = overallScoreService;
            _aspectService = aspectService;
            _yogaDetectionService = yogaDetectionService;
            _doshaDetectionService = doshaDetectionService;
            _yogaMetadataService = yogaMetadataService;
            _doshaMetadataService = doshaMetadataService;
            _nakshatraMetadataService = nakshatraMetadataService;
            _rashiMetadataService = rashiMetadataService;
            _ephemerisProvider = ephemerisProvider;
            _remediesRecommendationService = remediesRecommendationService;
            _sudarshanChakraService = sudarshanChakraService;
            _yogaDoshaActivationService = yogaDoshaActivationService;
            _advancedStrengthTableService = advancedStrengthTableService;
            _dbContext = dbContext;
            _auditLogService = auditLogService;
            _predictionContextMapper = predictionContextMapper;
            _predictionEngineService = predictionEngineService;
            _entitlementService = entitlementService;
            _divisionalChartService = divisionalChartService;
        }
        [Authorize]
        [HttpPost("generate")]
        public async Task<ActionResult<GenerateKundaliResponse>> Generate([FromBody] GenerateKundaliRequest request)
        {
            if (request == null)
                return BadRequest("Request is required");

            var userId = GetCurrentUserId();
            if (userId == null)
            {
                return Unauthorized();
            }

            var user = await _dbContext.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == userId.Value);

            if (user == null || !user.IsActive)
            {
                return Unauthorized();
            }

            var language = PreferredLanguageHelper.Normalize(request.Language)
                ?? PreferredLanguageHelper.Normalize(user.PreferredLanguage)
                ?? "en";

            var isPremiumUser = _entitlementService.IsPremium(user);

            // Generate planet positions (Kundali chart)
            TimeZoneInfo indiaZone = TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");

            // Assume the input is in IST (India Standard Time)
            var birthLocal = DateTime.SpecifyKind(request.BirthDateTime, DateTimeKind.Unspecified);
            request.BirthDateTime = birthLocal;
            DateTime birthUtc = TimeZoneInfo.ConvertTimeToUtc(request.BirthDateTime, indiaZone);

            request.BirthDateTime = birthUtc;
            var planets = _chartService.GenerateChart(request.BirthDateTime, request.Latitude, request.Longitude);
            // Panchang
            double sunLongitude = planets.First(p => p.Planet == Planet.Sun).Longitude;
            double moonLongitude = planets.First(p => p.Planet == Planet.Moon).Longitude;
            var panchang = _panchangService.Calculate(request.BirthDateTime, sunLongitude, moonLongitude);
            panchang.Akshara = _nakshatraMetadataService.GetPadaAkshara(panchang.Nakshatra, panchang.Pada);

            // Dasha
            var moonPos = planets.First(p => p.Planet == Planet.Moon);
            var birthDasha = _dashaService.GetBirthMahadasha(moonPos);
            var rashiInsight = BuildRashiInsight(moonPos.Sign.ToString(), language);
            var nakshatraInsight = BuildNakshatraInsight(panchang.Nakshatra, panchang.Pada, language);

            // Ascendant
            var location = new GeoLocation(request.Latitude, request.Longitude);
            double ascendantLongitude = _ephemerisProvider.GetAscendant(request.BirthDateTime, location).Longitude;
            int ascendantIndex = (int)(ascendantLongitude / 30.0);
            ZodiacSign ascendantSign = (ZodiacSign)((ascendantIndex % 12) + 1);
            double ascendantDegreeInSign = NormalizeDegreeInSign(ascendantLongitude);
            var divisionalCharts = BuildDivisionalCharts(planets, ascendantSign, ascendantDegreeInSign);
            var d9Chart = divisionalCharts.FirstOrDefault(chart => chart.ChartType == DivisionalChartType.D9.ToString());

            // Houses and house scores
            var aspectResult = _aspectService.CalculateGrahaDrishti(planets);
            var houseScores = _houseScoreservice.CalculateAllHouseScores(ascendantSign, planets, aspectResult);
            var sudarshanChakra = _sudarshanChakraService.Calculate(planets, ascendantSign, language);

            // Compute house signs (house N sign = ascendantSign + (N-1))
            var houseDtos = new List<DTOs.Responses.HouseDto>();
            for (int i = 1; i <= 12; i++)
            {
                var houseNumber = (HouseNumber)i;
                var signIndex = (((int)ascendantSign - 1) + (i - 1)) % 12;
                var houseSign = (ZodiacSign)(signIndex + 1);
                var houseOwner = HelperData.GetSignOwner(houseSign);

                var houseAspects = aspectResult.HouseAspects
                    .Where(a => a.ToHouse == i)
                    .ToList();
                var aspectedBy = houseAspects
                    .Select(a => a.FromPlanet.ToString())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                var occupants = planets.Where(p => (int)p.House == i).Select(p => p.Planet.ToString()).ToList();
                var scoreResult = houseScores.First(h => (int)h.HouseNumber == i);


                houseDtos.Add(new DTOs.Responses.HouseDto
                {
                    HouseNumber = i,
                    Sign = houseSign.ToString(),
                    HouseOwner = houseOwner,
                    HouseSwamy = houseOwner,
                    Occupants = occupants,
                    HasBeneficAspect = houseAspects.Any(a => HelperData.IsNaturalBenefic(a.FromPlanet)),
                    HasMaleficAspect = houseAspects.Any(a => HelperData.IsNaturalMaleficOrShadow(a.FromPlanet)),
                    AspectedBy = aspectedBy,
                    Score = scoreResult.Score,
                    Factors = scoreResult.Factors,
                    DominantThemes = scoreResult.DominantThemes,
                    HouseName = HouseMetadataService.GetHouseName(i),
                    LifeAreas = HouseMetadataService.GetLifeAreas(i),
                });
            }

            // map the new ScoreBreakdown from domain result into DTO
            var overall = _overallScoreService.Calculate(ascendantSign, planets, aspectResult, null);

            var overallDto = new OverallScoreDto
            {
                Overall = overall.OverallScore,
                Stability = overall.StabilityScore,
                Growth = overall.GrowthScore,
                Challenge = overall.ChallengeScore,
                DominantStrengths = overall.DominantStrengths,
                DominantWeaknesses = overall.DominantWeaknesses,
                OverallFactors = overall.OverallFactors,
                StabilityFactors = overall.StabilityFactors,
                GrowthFactors = overall.GrowthFactors,
                ChallengeFactors = overall.ChallengeFactors,
                ScoreBreakdown = new ScoreBreakdownDto
                {
                    Overall = overall.ScoreBreakdown.Overall.Select(c => new ScoreComponentDto { Label = c.Label, Score = c.Score, Weight = c.Weight, Contribution = c.Contribution }).ToList(),
                    Stability = overall.ScoreBreakdown.Stability.Select(c => new ScoreComponentDto { Label = c.Label, Score = c.Score, Weight = c.Weight, Contribution = c.Contribution }).ToList(),
                    Growth = overall.ScoreBreakdown.Growth.Select(c => new ScoreComponentDto { Label = c.Label, Score = c.Score, Weight = c.Weight, Contribution = c.Contribution }).ToList(),
                    Challenge = overall.ScoreBreakdown.Challenge.Select(c => new ScoreComponentDto { Label = c.Label, Score = c.Score, Weight = c.Weight, Contribution = c.Contribution }).ToList()
                }
            };

            var currentUtc = DateTime.UtcNow;
            var dashaCalculation = _dashaService.CalculateCurrentDasha(
                birthDasha.Planet,
                birthDasha.RemainingYears,
                request.BirthDateTime,
                currentUtc);

            var currentDashaDto = new CurrentDashaDto
            {
                Mahadasha = dashaCalculation.CurrentMahadasha.Planet.ToString(),
                Antardasha = dashaCalculation.CurrentAntardasha.SubPlanet.ToString(),
                StartDate = dashaCalculation.CurrentMahadasha.StartDate,
                EndDate = dashaCalculation.CurrentMahadasha.EndDate,
                AntardashaStartDate = dashaCalculation.CurrentAntardasha.StartDate,
                AntardashaEndDate = dashaCalculation.CurrentAntardasha.EndDate,
                Summary = string.Empty
            };
            var transitInsight = BuildTransitInsight(request, ascendantSign, currentDashaDto, currentUtc, planets, houseDtos, language);
            var advancedStrengthTables = _advancedStrengthTableService.Build(planets, houseDtos, aspectResult, language);
            var remediesRecommendation = _remediesRecommendationService.Recommend(
                ascendantSign,
                moonPos.Sign,
                planets,
                currentDashaDto,
                advancedStrengthTables,
                language);
            var houseDomainDtos = houseDtos.Select(h => new Domain.Models.HouseDto
            {
                HouseNumber = (HouseNumber)h.HouseNumber,
                Sign = Enum.Parse<ZodiacSign>(h.Sign),
                Occupants = h.Occupants.Select(o => Enum.Parse<Planet>(o)).ToList()
            }).ToList();

            var mahadashaTimeline = _dashaService.GenerateMahadashaTimelineForYears(
                birthDasha.Planet,
                birthDasha.RemainingYears,
                request.BirthDateTime,
                120);

            var activationTimeline = mahadashaTimeline
                .Select(mahadasha => new MahadashaActivationPeriod
                {
                    Planet = mahadasha.Planet,
                    StartDate = mahadasha.StartDate,
                    EndDate = mahadasha.EndDate,
                    Antardashas = _dashaService.GenerateAntardashaForTimelinePeriod(
                        mahadasha,
                        birthDasha.Planet,
                        birthDasha.RemainingYears)
                })
                .ToList();

            var mahadashaPeriodDtos = activationTimeline
                .Select(mahadasha => new MahadashaPeriodDto
                {
                    Planet = mahadasha.Planet.ToString(),
                    Start = mahadasha.StartDate,
                    End = mahadasha.EndDate,
                    Antardashas = mahadasha.Antardashas
                            .Select(antardasha => new AntardashaPeriodDto
                            {
                                SubPlanet = antardasha.SubPlanet.ToString(),
                                StartDate = antardasha.StartDate,
                                EndDate = antardasha.EndDate,

                                Pratyantardashas = _dashaService
                                    .GeneratePratyantardashaForTimelinePeriod(
                                        new KundaliEngine.Domain.Models.MahadashaPeriod
                                        {
                                            Planet = mahadasha.Planet,
                                            StartDate = mahadasha.StartDate,
                                            EndDate = mahadasha.EndDate
                                        },
                                        antardasha,
                                        birthDasha.Planet,
                                        birthDasha.RemainingYears)
                                    .Select(pratyantar => new PratyantardashaPeriodDto
                                    {
                                        InnerPlanet = pratyantar.InnerPlanet.ToString(),
                                        StartDate = pratyantar.StartDate,
                                        EndDate = pratyantar.EndDate
                                    })
                                    .ToList()
                            })
                            .ToList()
                })
                .ToList();

            // Detect yogas
            var detectedYogas = _yogaDetectionService.DetectYogas(planets, houseDomainDtos);

            // Map to YogaDto
            var yogas = detectedYogas
                .Select(match => new { Match = match, Meta = _yogaMetadataService.GetYoga(match.Key, language) })
                .Where(item => item.Meta != null)
                .Select(item => new YogaDto
                {
                    Key = item.Meta!.Key,
                    Name = item.Meta.Name,
                    SanskritName = item.Meta.SanskritName,
                    Category = item.Meta.Category,
                    Nature = item.Meta.Nature,
                    Description = item.Meta.Description,
                    Impact = isPremiumUser ? item.Meta.Impact : string.Empty,
                    ImpactAreas = isPremiumUser
                        ? item.Meta.ImpactAreas
                            .Select(area => new YogaImpactAreaDto
                            {
                                Category = area.Category,
                                Statements = area.Statements
                            })
                            .ToList()
                        : new(),
                    References = item.Meta.References,
                    Strength = KundaliReportMessageCatalog.LocalizeText(item.Match.Strength, language),
                    InvolvedPlanets = item.Match.InvolvedPlanets,
                    InvolvedHouses = item.Match.InvolvedHouses,
                    Reason = KundaliReportMessageCatalog.LocalizeText(item.Match.Reason, language),
                    ActivationPeriods = isPremiumUser
                        ? _yogaDoshaActivationService.CalculateActivationPeriods(
                            item.Meta!.Key,
                            item.Meta.Name,
                            "Yoga",
                            item.Match.InvolvedPlanets,
                            activationTimeline,
                            currentUtc)
                        : null
                })
                .ToList();

            var doshas = _doshaDetectionService.DetectDoshas(planets, houseDomainDtos)
                .Select(match => new { Match = match, Meta = _doshaMetadataService.GetDosha(match.Key, language) })
                .Select(item => new DoshaDto
                {
                    Key = item.Match.Key,
                    Name = item.Meta?.Name ?? item.Match.Key,
                    Category = item.Meta?.Category ?? string.Empty,
                    Severity = KundaliReportMessageCatalog.Format($"dosha.severity.{item.Match.Severity.ToLowerInvariant()}", language),
                    IsPresent = item.Match.IsPresent,
                    Description = item.Meta?.Description ?? string.Empty,
                    Reason = KundaliReportMessageCatalog.LocalizeText(item.Match.Reason, language),
                    InvolvedPlanets = item.Match.InvolvedPlanets,
                    InvolvedHouses = item.Match.InvolvedHouses,
                    ImpactAreas = isPremiumUser
                        ? item.Meta?.ImpactAreas
                            .Select(area => new DoshaImpactAreaDto
                            {
                                Category = area.Category,
                                Statements = area.Statements
                            })
                            .ToList() ?? new()
                        : new(),
                    Remedies = isPremiumUser ? item.Meta?.Remedies ?? new() : new(),
                    References = item.Meta?.References ?? new(),
                    ActivationPeriods = isPremiumUser
                        ? _yogaDoshaActivationService.CalculateActivationPeriods(
                            item.Match.Key,
                            item.Meta?.Name ?? item.Match.Key,
                            "Dosha",
                            item.Match.InvolvedPlanets,
                            activationTimeline,
                            currentUtc)
                        : null
                })
                .ToList();

            // Build response (mapped)
            var response = new GenerateKundaliResponse
            {
                Summary = new KundaliSummaryDto
                {
                    Name = request.Name,
                    Ascendant = $"{(int)ascendantSign} - {ascendantSign}",
                    MoonSign = moonPos.Sign.ToString(),
                    SunSign = planets.First(p => p.Planet == Planet.Sun).Sign.ToString(),
                    Nakshatra = panchang.Nakshatra,
                    Tithi = panchang.Tithi,
                    CurrentMahadasha = currentDashaDto.Mahadasha,
                    CurrentAntardasha = currentDashaDto.Antardasha,
                    Summary = "Kundali generated successfully"
                },
                Panchang = new PanchangDto
                {
                    Tithi = panchang.Tithi,
                    Paksha = panchang.Paksha,
                    Nakshatra = panchang.Nakshatra,
                    Pada = panchang.Pada,
                    Akshara = panchang.Akshara,
                    Yoga = panchang.Yoga,
                    Karana = panchang.Karana,
                    Vaar = panchang.Vaar,
                    Maas = panchang.Maas,
                    Shake = panchang.Shake,
                    Samvat = panchang.Samvat

                },
                Planets = planets.Select(p => MapPlanetDto(p, aspectResult)).ToList(),
                Houses = houseDtos,
                Scores = overallDto,
                CurrentDasha = currentDashaDto,
                RashiInsight = rashiInsight,
                NakshatraInsight = nakshatraInsight,
                TransitInsight = transitInsight,
                RemediesRecommendation = remediesRecommendation,
                MahadashaPeriods = mahadashaPeriodDtos,
                Yogas = yogas,
                Doshas = doshas,
                D9Chart = d9Chart,
                DivisionalCharts = divisionalCharts,
                SudarshanChakra = MapSudarshanChakraDto(sudarshanChakra),
                AdvancedStrengthTables = advancedStrengthTables
            };
            if (isPremiumUser)
            {
                var predictionContext = _predictionContextMapper.Map(response);
                var predictionLifeAreas = new[]
                {
                    PredictionLifeArea.Career,
                    PredictionLifeArea.Finance,
                    PredictionLifeArea.Relationships,
                    PredictionLifeArea.Education,
                    PredictionLifeArea.Family,
                    PredictionLifeArea.Property,
                    PredictionLifeArea.Health
                };

                foreach (var lifeArea in predictionLifeAreas)
                {
                    var predictionRequest = new PredictionRequest
                    {
                        Mode = PredictionMode.Report,
                        LifeArea = lifeArea,
                        TimeScope = PredictionTimeScope.Current,
                        ReferenceDate = new DateTimeOffset(currentUtc)
                    };

                    var predictionResult = _predictionEngineService.Generate(predictionRequest, predictionContext);

                    response.Predictions.Add(MapPredictionResponse(predictionResult, predictionContext.DashaTimeline));
                }
            }

            return Ok(response);
        }

        [Authorize]
        [HttpPost("save")]
        public async Task<ActionResult<SavedKundaliDetailDto>> Save([FromBody] SaveKundaliRequest request)
        {
            if (request == null)
            {
                return BadRequest("Request is required");
            }

            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return BadRequest("Name is required");
            }

            if (string.IsNullOrWhiteSpace(request.BirthPlace))
            {
                return BadRequest("Birth place is required");
            }

            if (request.ChartData.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            {
                return BadRequest("Generated kundali data is required before saving");
            }

            var userId = GetCurrentUserId();
            if (userId == null)
            {
                return Unauthorized();
            }

            var user = await _dbContext.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == userId.Value);

            if (user == null)
            {
                return Unauthorized();
            }

            if (request.ClientId.HasValue)
            {
                if (!_entitlementService.IsPlus(user))
                {
                    return StatusCode(StatusCodes.Status402PaymentRequired, new { code = "PremiumPlusRequired", message = "Client linking is available on Premium Plus." });
                }
                var clientExists = await _dbContext.PractitionerClients.AnyAsync(x => x.Id == request.ClientId.Value && x.UserId == userId.Value && !x.IsArchived);
                if (!clientExists) return BadRequest(new { message = "Select an active client owned by this account." });
            }

            var dateOfBirth = DateOnly.FromDateTime(request.BirthDateTime);
            var timeOfBirth = TimeOnly.FromDateTime(request.BirthDateTime);
            var latitude = Convert.ToDecimal(request.Latitude);
            var longitude = Convert.ToDecimal(request.Longitude);
            var mode = KundaliBirthMatcher.ParseMode(request.OnDuplicate);

            var sameDay = await _dbContext.Kundalis
                .AsNoTracking()
                .Where(k => k.UserId == userId.Value && k.DateOfBirth == dateOfBirth)
                .ToListAsync();

            var match = KundaliBirthMatcher.FindNewest(
                sameDay,
                userId.Value,
                dateOfBirth,
                timeOfBirth,
                latitude,
                longitude);

            switch (KundaliBirthMatcher.Plan(match is not null, mode))
            {
                case KundaliSaveOutcome.AlreadySaved when match is not null:
                    return Conflict(new
                    {
                        code = "KundaliAlreadySaved",
                        existingId = match.Id,
                        fullName = match.FullName,
                        dateOfBirth = match.DateOfBirth.ToString("yyyy-MM-dd"),
                        timeOfBirth = match.TimeOfBirth.ToString("HH:mm"),
                        birthPlace = match.BirthPlace
                    });

                case KundaliSaveOutcome.ReuseExisting when match is not null:
                    if (request.ClientId.HasValue && match.ClientId != request.ClientId)
                    {
                        var existing = await _dbContext.Kundalis.FirstOrDefaultAsync(k => k.Id == match.Id && k.UserId == userId.Value);
                        if (existing is not null)
                        {
                            existing.ClientId = request.ClientId;
                            await _dbContext.SaveChangesAsync();
                            match = existing;
                        }
                    }
                    var reused = MapSavedKundaliDetail(match);
                    reused.ReusedExisting = true;
                    return Ok(reused);

                case KundaliSaveOutcome.Update when match is not null:
                    var tracked = await _dbContext.Kundalis
                        .FirstOrDefaultAsync(k => k.Id == match.Id && k.UserId == userId.Value);
                    if (tracked == null)
                    {
                        return NotFound();
                    }

                    ApplySaveFields(tracked, request);
                    await _dbContext.SaveChangesAsync();
                    await _auditLogService.LogAsync(new AuditLogEntry
                    {
                        Action = "KundaliUpdated",
                        Category = "DataChange",
                        EntityType = "Kundali",
                        EntityId = tracked.Id.ToString(),
                        Description = $"Kundali updated for {tracked.FullName}.",
                        Status = "Success"
                    });
                    return Ok(MapSavedKundaliDetail(tracked));
            }

            var savedKundaliCount = await _dbContext.Kundalis
                .CountAsync(k => k.UserId == userId.Value);

            if (savedKundaliCount >= user.KundaliSaveLimit)
            {
                return Conflict(new
                {
                    code = "KundaliSaveLimit",
                    message = $"Saved Kundali limit reached. This user can save up to {user.KundaliSaveLimit} Kundalis.",
                    savedCount = savedKundaliCount,
                    kundaliSaveLimit = user.KundaliSaveLimit
                });
            }

            var kundali = new Kundali
            {
                UserId = userId.Value,
                CreatedAt = DateTime.UtcNow
            };
            ApplySaveFields(kundali, request);

            _dbContext.Kundalis.Add(kundali);
            await _dbContext.SaveChangesAsync();
            await _auditLogService.LogAsync(new AuditLogEntry
            {
                Action = "KundaliCreated",
                Category = "DataChange",
                EntityType = "Kundali",
                EntityId = kundali.Id.ToString(),
                Description = $"Kundali saved for {kundali.FullName}.",
                Status = "Success"
            });

            return CreatedAtAction(nameof(GetById), new { id = kundali.Id }, MapSavedKundaliDetail(kundali));
        }

        [Authorize]
        [HttpGet]
        public async Task<ActionResult<List<SavedKundaliListItemDto>>> GetAll()
        {
            var userId = GetCurrentUserId();
            if (userId == null)
            {
                return Unauthorized();
            }

            var kundalis = await _dbContext.Kundalis
                .AsNoTracking()
                .Where(k => k.UserId == userId.Value)
                .OrderByDescending(k => k.CreatedAt)
                .Select(k => new SavedKundaliListItemDto
                {
                    Id = k.Id,
                    ClientId = k.ClientId,
                    FullName = k.FullName,
                    Gender = k.Gender,
                    DateOfBirth = k.DateOfBirth,
                    TimeOfBirth = k.TimeOfBirth,
                    BirthPlace = k.BirthPlace,
                    CreatedAt = k.CreatedAt,
                    DisplayName = k.FullName + " - " + k.DateOfBirth.ToString("yyyy-MM-dd") + " - " + k.BirthPlace
                })
                .ToListAsync();

            return Ok(kundalis);
        }

        [Authorize]
        [HttpGet("{id:guid}")]
        public async Task<ActionResult<SavedKundaliDetailDto>> GetById(Guid id)
        {
            var userId = GetCurrentUserId();
            if (userId == null)
            {
                return Unauthorized();
            }

            var kundali = await _dbContext.Kundalis
                .AsNoTracking()
                .FirstOrDefaultAsync(k => k.Id == id && k.UserId == userId.Value);

            if (kundali == null)
            {
                return NotFound();
            }

            return Ok(MapSavedKundaliDetail(kundali));
        }


        [Authorize]
        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var userId = GetCurrentUserId();
            if (userId == null)
            {
                return Unauthorized();
            }

            var kundali = await _dbContext.Kundalis
                .FirstOrDefaultAsync(k => k.Id == id && k.UserId == userId.Value);

            if (kundali == null)
            {
                return NotFound();
            }

            var reports = await _dbContext.KundaliReports
                .Where(report => report.KundaliId == id)
                .ToListAsync();

            var notes = await _dbContext.PortalNotes
                .Where(note => note.UserId == userId.Value
                    && note.ContextType == "Kundali"
                    && note.ContextId == id)
                .ToListAsync();

            var voiceRecordings = await _dbContext.PortalNoteVoiceRecordings
                .Where(recording => recording.UserId == userId.Value
                    && recording.ContextType == "Kundali"
                    && recording.ContextId == id)
                .ToListAsync();

            _dbContext.KundaliReports.RemoveRange(reports);
            _dbContext.PortalNotes.RemoveRange(notes);
            _dbContext.PortalNoteVoiceRecordings.RemoveRange(voiceRecordings);
            _dbContext.Kundalis.Remove(kundali);
            await _dbContext.SaveChangesAsync();
            await _auditLogService.LogAsync(new AuditLogEntry
            {
                Action = "KundaliDeleted",
                Category = "DataChange",
                EntityType = "Kundali",
                EntityId = id.ToString(),
                Description = $"Kundali deleted for {kundali.FullName}.",
                Status = "Success"
            });

            return NoContent();
        }
        private Guid? GetCurrentUserId()
        {
            var claimValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(claimValue, out var userId) ? userId : null;
        }

        private static PredictionResponseDto MapPredictionResponse(
            PredictionResult predictionResult,
            DashaTimeline dashaTimeline)
        {
            return new PredictionResponseDto
            {
                LifeArea = predictionResult.LifeArea.ToString(),
                TimeScope = predictionResult.TimeScope.ToString(),
                ReferenceDate = predictionResult.ReferenceDate,
                FocusKey = predictionResult.FocusKey,

                Synthesis = predictionResult.Synthesis is null
                    ? null
                    : new PredictionSynthesisResponseDto
                    {
                        OverallTone = predictionResult.Synthesis.OverallTone?.ToString(),
                        EffectiveFrom = predictionResult.Synthesis.EffectiveFrom,
                        EffectiveTo = predictionResult.Synthesis.EffectiveTo,
                        HouseConnections = predictionResult.Synthesis.HouseConnections
                            .Select(connection =>
                                new PredictionHouseConnectionResponseDto
                                {
                                    SourceHouse = connection.SourceHouse,
                                    LordPlanet = connection.LordPlanet,
                                    TargetHouse = connection.TargetHouse,
                                    SourceSignificationKeys = connection.SourceSignificationKeys,
                                    TargetSignificationKeys = connection.TargetSignificationKeys,
                                    EvidenceKey = connection.EvidenceKey
                                })
                            .ToList()
                    },

                Claims = predictionResult.Claims
                    .Select(claim =>
                    {
                        var dashaPeriod = ResolveClaimDashaPeriod(claim.EvidenceKeys, dashaTimeline);

                        return new PredictionClaimResponseDto
                        {
                            Key = claim.Key,
                            Tone = claim.Tone.ToString(),
                            Stage = claim.Stage.ToString(),
                            DashaLevel = dashaPeriod?.Level.ToString(),
                            DashaPlanet = dashaPeriod?.Planet,
                            StartDate = claim.StartDate,
                            EndDate = claim.EndDate,
                            RuleIds = claim.RuleIds,
                            EvidenceKeys = claim.EvidenceKeys
                        };
                    })
                    .ToList()
            };
        }

        private static DashaPeriod? ResolveClaimDashaPeriod(
            IReadOnlyList<string> evidenceKeys,
            DashaTimeline dashaTimeline)
        {
            if (evidenceKeys.Count == 0 || dashaTimeline.Periods.Count == 0)
            {
                return null;
            }

            var periodsById = dashaTimeline.Periods
                .ToDictionary(period => period.PeriodId, StringComparer.OrdinalIgnoreCase);

            foreach (var evidenceKey in evidenceKeys)
            {
                const string prefix = "dasha:";
                if (!evidenceKey.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var periodId = evidenceKey[prefix.Length..];
                if (periodsById.TryGetValue(periodId, out var period))
                {
                    return period;
                }
            }

            return null;
        }
        private static void ApplySaveFields(Kundali kundali, SaveKundaliRequest request)
        {
            kundali.ClientId = request.ClientId;
            kundali.FullName = request.Name.Trim();
            kundali.Surname = NormalizeOptional(request.Surname, 150);
            kundali.FatherName = NormalizeOptional(request.FatherName, 150);
            kundali.MotherName = NormalizeOptional(request.MotherName, 150);
            kundali.Gotra = NormalizeOptional(request.Gotra, 100);
            kundali.Gender = string.IsNullOrWhiteSpace(request.Gender) ? null : request.Gender.Trim();
            kundali.DateOfBirth = DateOnly.FromDateTime(request.BirthDateTime);
            kundali.TimeOfBirth = TimeOnly.FromDateTime(request.BirthDateTime);
            kundali.BirthPlace = request.BirthPlace.Trim();
            kundali.Latitude = Convert.ToDecimal(request.Latitude);
            kundali.Longitude = Convert.ToDecimal(request.Longitude);
            kundali.TimeZone = FormatTimeZoneOffset(request.TimeZoneOffset);
            kundali.ChartDataJson = request.ChartData.GetRawText();
        }

        private static SavedKundaliDetailDto MapSavedKundaliDetail(Kundali kundali)
        {
            return new SavedKundaliDetailDto
            {
                Id = kundali.Id,
                ClientId = kundali.ClientId,
                FullName = kundali.FullName,
                Surname = kundali.Surname,
                FatherName = kundali.FatherName,
                MotherName = kundali.MotherName,
                Gotra = kundali.Gotra,
                Gender = kundali.Gender,
                DateOfBirth = kundali.DateOfBirth,
                TimeOfBirth = kundali.TimeOfBirth,
                BirthPlace = kundali.BirthPlace,
                Latitude = kundali.Latitude,
                Longitude = kundali.Longitude,
                TimeZone = kundali.TimeZone,
                ChartData = JsonSerializer.Deserialize<JsonElement>(kundali.ChartDataJson),
                CreatedAt = kundali.CreatedAt
            };
        }

        private static string? NormalizeOptional(string? value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var trimmed = value.Trim();
            return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
        }

        private static string FormatTimeZoneOffset(double offset)
        {
            var sign = offset < 0 ? "-" : "+";
            var absolute = Math.Abs(offset);
            var hours = (int)Math.Truncate(absolute);
            var minuteValue = absolute - hours;
            var minutes = (int)Math.Round(minuteValue * 100);

            if (minutes > 59)
            {
                minutes = (int)Math.Round(minuteValue * 60);
            }

            return $"UTC{sign}{hours:00}:{minutes:00}";
        }
        private RashiInsightDto? BuildRashiInsight(string moonSign, string language)
        {
            var rashi = _rashiMetadataService.GetRashiBySign(moonSign, language);
            if (rashi == null)
            {
                return null;
            }

            return new RashiInsightDto
            {
                Name = rashi.Name,
                EnglishName = rashi.EnglishName,
                Symbol = rashi.Symbol,
                Ruler = rashi.Ruler,
                Element = rashi.Element,
                Strength = rashi.Strengths.FirstOrDefault() ?? string.Empty,
                Weakness = rashi.Weaknesses.FirstOrDefault() ?? string.Empty,
                Gemstone = rashi.Gemstone,
                Metal = rashi.Metal,
                Color = rashi.Color,
                LuckyNumbers = rashi.LuckyNumbers,
                FavorableDay = rashi.FavorableDay,
                FavorableDirection = rashi.FavorableDirection,
                GhatChakra = MapGhatChakra(rashi.GhatChakra)
            };
        }

        private static GhatChakraDto? MapGhatChakra(RashiMetadataService.GhatChakraMeta? ghat)
        {
            if (ghat == null)
            {
                return null;
            }

            return new GhatChakraDto
            {
                Month = ghat.Month,
                Tithi = ghat.Tithi,
                TithiNumbers = ghat.TithiNumbers,
                Weekday = ghat.Weekday,
                Nakshatra = ghat.Nakshatra,
                Yoga = ghat.Yoga,
                Karana = ghat.Karana,
                MoonMale = ghat.MoonMale,
                MoonFemale = ghat.MoonFemale
            };
        }

        private NakshatraInsightDto? BuildNakshatraInsight(string nakshatraName, int pada, string language)
        {
            var nakshatra = _nakshatraMetadataService.GetNakshatra(nakshatraName, language);
            if (nakshatra == null)
            {
                return null;
            }

            return new NakshatraInsightDto
            {
                Name = nakshatraName,
                Pada = pada,
                Lord = nakshatra.Lord,
                Symbol = nakshatra.Symbol,
                Gana = nakshatra.Gana,
                Yoni = nakshatra.Yoni,
                Nadi = nakshatra.Nadi,
                Varna = nakshatra.Varna,
                Vashya = string.Join(", ", nakshatra.Vashya),
                Dosha = GetDominantDosha(nakshatra.Dosha),
                FastingDay = nakshatra.FastingDay,
                BusinessSuitability = nakshatra.BusinessSuitability.FirstOrDefault() ?? string.Empty
            };
        }

        private static string GetDominantDosha(Dictionary<string, string?>? dosha)
        {
            if (dosha == null || dosha.Count == 0)
            {
                return string.Empty;
            }

            var highDosha = dosha.FirstOrDefault(item =>
                string.Equals(item.Value, "High", StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(highDosha.Key))
            {
                return $"{ToTitleCase(highDosha.Key)}: {highDosha.Value}";
            }

            var rankedDosha = dosha
                .Where(item => !string.IsNullOrWhiteSpace(item.Value))
                .OrderByDescending(item => GetDoshaRank(item.Value!))
                .FirstOrDefault();

            return string.IsNullOrWhiteSpace(rankedDosha.Key)
                ? string.Empty
                : $"{ToTitleCase(rankedDosha.Key)}: {rankedDosha.Value}";
        }

        private static int GetDoshaRank(string value)
        {
            return value.Trim().ToLowerInvariant() switch
            {
                "high" => 3,
                "medium" => 2,
                "low" => 1,
                _ => 0
            };
        }

        private static string ToTitleCase(string value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? string.Empty
                : char.ToUpperInvariant(value[0]) + value[1..].ToLowerInvariant();
        }

        private TransitInsightDto BuildTransitInsight(
            GenerateKundaliRequest request,
            ZodiacSign natalAscendantSign,
            CurrentDashaDto currentDasha,
            DateTime currentUtc,
            List<PlanetPosition> natalPlanets,
            List<DTOs.Responses.HouseDto> natalHouses,
            string language)
        {
            var transitPlanets = _chartService.GenerateChart(currentUtc, request.Latitude, request.Longitude);

            foreach (var planet in transitPlanets)
            {
                planet.House = CalculateHouseFromAscendant(planet.Sign, natalAscendantSign);
            }

            var transitAspectResult = _aspectService.CalculateGrahaDrishti(transitPlanets);
            var moonSign = natalPlanets.First(planet => planet.Planet == Planet.Moon).Sign;
            var activations = transitPlanets
                .Select(planet => BuildTransitActivation(planet, natalPlanets, natalHouses, currentDasha, moonSign, language))
                .OrderByDescending(GetTransitPriority)
                .ThenBy(item => item.NatalHouse)
                .ToList();

            return new TransitInsightDto
            {
                CalculatedAtUtc = currentUtc,
                LocationMode = "BirthLocationNatalHouses",
                Place = request.BirthPlace ?? string.Empty,
                NatalAscendant = $"{(int)natalAscendantSign} - {natalAscendantSign}",
                Planets = transitPlanets.Select(planet => MapPlanetDto(planet, transitAspectResult)).ToList(),
                Activations = activations
            };
        }

        private static TransitActivationDto BuildTransitActivation(
            PlanetPosition transitPlanet,
            List<PlanetPosition> natalPlanets,
            List<DTOs.Responses.HouseDto> natalHouses,
            CurrentDashaDto currentDasha,
            ZodiacSign moonSign,
            string language)
        {
            var natalHouse = (int)transitPlanet.House;
            var natalPlanetsInHouse = natalPlanets
                .Where(planet => (int)planet.House == natalHouse)
                .Select(planet => planet.Planet.ToString())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var houseLord = natalHouses
                .FirstOrDefault(house => house.HouseNumber == natalHouse)
                ?.HouseOwner ?? string.Empty;

            var activation = new TransitActivationDto
            {
                Planet = transitPlanet.Planet.ToString(),
                Sign = transitPlanet.Sign.ToString(),
                NatalHouse = natalHouse,
                HouseFromMoon = (int)CalculateHouseFromAscendant(transitPlanet.Sign, moonSign),
                FocusArea = GetTransitFocusArea(natalHouse),
                NatalPlanetsInHouse = natalPlanetsInHouse,
                NatalHouseLord = houseLord,
                IsMahadashaPlanet = IsDashaPlanet(transitPlanet.Planet.ToString(), currentDasha.Mahadasha),
                IsAntardashaPlanet = IsDashaPlanet(transitPlanet.Planet.ToString(), currentDasha.Antardasha),
                ActivatesNatalMahadashaPlanet = natalPlanetsInHouse.Any(planet => IsDashaPlanet(planet, currentDasha.Mahadasha)),
                ActivatesNatalAntardashaPlanet = natalPlanetsInHouse.Any(planet => IsDashaPlanet(planet, currentDasha.Antardasha)),
                IsHouseLordMahadashaPlanet = IsDashaPlanet(houseLord, currentDasha.Mahadasha),
                IsHouseLordAntardashaPlanet = IsDashaPlanet(houseLord, currentDasha.Antardasha),
                IsRetrograde = transitPlanet.IsRetrograde
            };

            activation.InterpretationHint = BuildTransitInterpretationHint(activation, language);
            return activation;
        }

        private static bool IsDashaPlanet(string? planet, string? dashaPlanet)
        {
            return !string.IsNullOrWhiteSpace(planet)
                && !string.IsNullOrWhiteSpace(dashaPlanet)
                && string.Equals(planet.Trim(), dashaPlanet.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static int GetTransitPriority(TransitActivationDto activation)
        {
            var score = 0;

            if (activation.IsMahadashaPlanet)
            {
                score += 100;
            }

            if (activation.IsAntardashaPlanet)
            {
                score += 90;
            }

            if (activation.ActivatesNatalMahadashaPlanet || activation.ActivatesNatalAntardashaPlanet)
            {
                score += 80;
            }

            if (activation.IsHouseLordMahadashaPlanet || activation.IsHouseLordAntardashaPlanet)
            {
                score += 65;
            }

            score += activation.Planet switch
            {
                "Saturn" => 35,
                "Jupiter" => 32,
                "Rahu" => 30,
                "Ketu" => 30,
                "Moon" => 18,
                _ => 0
            };

            return score;
        }

        private static string BuildTransitInterpretationHint(TransitActivationDto activation, string language)
        {
            var natalActivation = activation.NatalPlanetsInHouse.Count > 0
                ? KundaliReportMessageCatalog.Format("report.transit.activation", language, new Dictionary<string, string>
                {
                    ["planets"] = string.Join(", ", activation.NatalPlanetsInHouse)
                })
                : string.Empty;
            var dashaLink = activation.IsMahadashaPlanet || activation.IsAntardashaPlanet ||
                            activation.ActivatesNatalMahadashaPlanet || activation.ActivatesNatalAntardashaPlanet ||
                            activation.IsHouseLordMahadashaPlanet || activation.IsHouseLordAntardashaPlanet
                ? KundaliReportMessageCatalog.Format("report.transit.dasha_link", language)
                : string.Empty;

            return KundaliReportMessageCatalog.Format("report.transit.hint", language, new Dictionary<string, string>
            {
                ["planet"] = activation.Planet,
                ["house"] = activation.NatalHouse.ToString(),
                ["activation"] = natalActivation,
                ["focus"] = KundaliReportMessageCatalog.LocalizeText(activation.FocusArea, language),
                ["dasha"] = dashaLink
            });
        }

        private static string GetTransitFocusArea(int houseNumber)
        {
            return houseNumber switch
            {
                1 => "Self, vitality and direction",
                2 => "Money, family and speech",
                3 => "Communication, courage and effort",
                4 => "Home, peace and emotional base",
                5 => "Learning, creativity and children",
                6 => "Work, health and problem solving",
                7 => "Partnerships and agreements",
                8 => "Transformation, research and shared matters",
                9 => "Fortune, dharma and guidance",
                10 => "Career, karma and public role",
                11 => "Gains, networks and ambitions",
                12 => "Rest, expenses and spiritual release",
                _ => string.Empty
            };
        }

        private List<DivisionalChartDto> BuildDivisionalCharts(
            List<PlanetPosition> d1Planets,
            ZodiacSign d1AscendantSign,
            double ascendantDegreeInSign)
        {
            var baseChart = new KundaliChart
            {
                AscendantSign = d1AscendantSign,
                PlanetPositions = d1Planets
            };

            return _divisionalChartService.SupportedChartTypes
                .OrderBy(chartType => (int)chartType)
                .Select(chartType => MapDivisionalChart(
                    _divisionalChartService.GenerateDivisionalChart(baseChart, chartType, ascendantDegreeInSign)))
                .ToList();
        }

        private static DivisionalChartDto MapDivisionalChart(DivisionalChart chart)
        {
            var houses = BuildDivisionalHouseDtos(chart.AscendantSign, chart.PlanetPositions);

            return new DivisionalChartDto
            {
                ChartType = chart.ChartType.ToString(),
                Ascendant = $"{(int)chart.AscendantSign} - {chart.AscendantSign}",
                Planets = chart.PlanetPositions.Select(planet => MapPlanetDto(planet)).ToList(),
                Houses = houses,
                Description = chart.Description
            };
        }

        private static List<DTOs.Responses.HouseDto> BuildDivisionalHouseDtos(
            ZodiacSign ascendantSign,
            List<PlanetPosition> planets)
        {
            var houses = new List<DTOs.Responses.HouseDto>();

            for (int i = 1; i <= 12; i++)
            {
                var signIndex = (((int)ascendantSign - 1) + (i - 1)) % 12;
                var houseSign = (ZodiacSign)(signIndex + 1);
                var houseOwner = HelperData.GetSignOwner(houseSign);
                var occupants = planets
                    .Where(p => (int)p.House == i)
                    .Select(p => p.Planet.ToString())
                    .ToList();

                houses.Add(new DTOs.Responses.HouseDto
                {
                    HouseNumber = i,
                    Sign = houseSign.ToString(),
                    HouseOwner = houseOwner,
                    HouseSwamy = houseOwner,
                    Occupants = occupants,
                    HasBeneficAspect = false,
                    HasMaleficAspect = false,
                    AspectedBy = new List<string>(),
                    Score = 0,
                    Factors = new List<string>(),
                    DominantThemes = new List<string>(),
                    HouseName = HouseMetadataService.GetHouseName(i),
                    LifeAreas = HouseMetadataService.GetLifeAreas(i)
                });
            }

            return houses;
        }

        private static PlanetDto MapPlanetDto(PlanetPosition p, AspectCalculationResult? aspectResult = null)
        {
            var aspectedBy = aspectResult?.PlanetAspects
                .Where(aspect => aspect.ToPlanet == p.Planet)
                .Select(aspect => aspect.FromPlanet.ToString())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? new List<string>();
            var hasBeneficAspect = aspectResult?.PlanetAspects
                .Any(aspect => aspect.ToPlanet == p.Planet && HelperData.IsNaturalBenefic(aspect.FromPlanet)) ?? false;
            var hasMaleficAspect = aspectResult?.PlanetAspects
                .Any(aspect => aspect.ToPlanet == p.Planet && HelperData.IsNaturalMaleficOrShadow(aspect.FromPlanet)) ?? false;

            return new PlanetDto
            {
                Planet = p.Planet.ToString(),
                Sign = p.Sign.ToString(),
                Degree = p.Degree,
                Minute = p.Minute,
                House = (int)p.House,
                Longitude = p.Longitude,
                Latitude = p.Latitude,
                IsCombust = p.IsCombust,
                IsRetrograde = p.IsRetrograde,
                DetailedStrength = p.DetailedStrength,
                AspectedBy = aspectedBy,
                HasBeneficAspect = hasBeneficAspect,
                HasMaleficAspect = hasMaleficAspect,
                ConditionTone = GetPlanetConditionTone(p, hasBeneficAspect, hasMaleficAspect),
                Nakshatra = p.Nakshatra.ToString(),
                Pada = p.Pada
            };
        }

        private static SudarshanChakraDto MapSudarshanChakraDto(SudarshanChakraResult result)
        {
            return new SudarshanChakraDto
            {
                Name = result.Name,
                Purpose = result.Purpose,
                Usage = result.Usage,
                CalculationMethod = result.CalculationMethod,
                OverallScore = result.OverallScore,
                OverallPrediction = result.OverallPrediction,
                HouseEmphasis = result.HouseEmphasis.Select(item => new SudarshanHouseEmphasisDto
                {
                    HouseNumber = item.HouseNumber,
                    Theme = item.Theme,
                    LagnaPlanetCount = item.LagnaPlanetCount,
                    MoonPlanetCount = item.MoonPlanetCount,
                    SunPlanetCount = item.SunPlanetCount,
                    TotalPlanetCount = item.TotalPlanetCount,
                    IsRepeatedAcrossReferences = item.IsRepeatedAcrossReferences,
                    Prediction = item.Prediction
                }).ToList(),
                Interpretations = result.Interpretations.Select(item => new SudarshanChakraInterpretationDto
                {
                    Area = item.Area,
                    Score = item.Score,
                    Tone = item.Tone,
                    Factors = item.Factors,
                    Prediction = item.Prediction
                }).ToList()
            };
        }
        private static string GetPlanetConditionTone(
            PlanetPosition planet,
            bool hasBeneficAspect,
            bool hasMaleficAspect)
        {
            var strength = planet.DetailedStrength ?? string.Empty;
            var isWeak = strength.Contains("Weak", StringComparison.OrdinalIgnoreCase)
                || strength.Contains("Enemy", StringComparison.OrdinalIgnoreCase)
                || strength.Contains("Debilitated", StringComparison.OrdinalIgnoreCase);
            var isStrong = strength.Contains("Own", StringComparison.OrdinalIgnoreCase)
                || strength.Contains("Exalted", StringComparison.OrdinalIgnoreCase)
                || strength.Contains("Friendly", StringComparison.OrdinalIgnoreCase);

            if (planet.IsCombust || isWeak || (hasMaleficAspect && !hasBeneficAspect))
            {
                return "Challenging";
            }

            if (planet.IsRetrograde)
            {
                return "Special";
            }

            if (isStrong || (hasBeneficAspect && !hasMaleficAspect))
            {
                return "Supportive";
            }

            if (hasBeneficAspect && hasMaleficAspect)
            {
                return "Mixed";
            }

            return "Neutral";
        }

        private static HouseNumber CalculateHouseFromAscendant(ZodiacSign sign, ZodiacSign ascendantSign)
        {
            var house = (((int)sign - (int)ascendantSign + 12) % 12) + 1;
            return (HouseNumber)house;
        }

        private static double NormalizeDegreeInSign(double longitude)
        {
            longitude %= 360.0;
            if (longitude < 0)
            {
                longitude += 360.0;
            }

            return longitude % 30.0;
        }

        [HttpPost("planet-positions")]
        public ActionResult<List<PlanetDto>> PlanetPositions([FromBody] GenerateKundaliRequest request)
        {
            if (request == null)
                return BadRequest("Request is required");

            var planets = _chartService.GenerateChart(request.BirthDateTime, request.Latitude, request.Longitude);

            var result = planets.Select(p => new PlanetDto
            {
                Planet = p.Planet.ToString(),
                Sign = p.Sign.ToString(),
                Degree = p.Degree,
                Minute = p.Minute,
                House = (int)p.House,
                Longitude = p.Longitude,
                Latitude = p.Latitude,
                IsCombust = p.IsCombust,
                IsRetrograde = p.IsRetrograde,
                DetailedStrength = p.DetailedStrength,
                Nakshatra = p.Nakshatra.ToString(),
                Pada = p.Pada
            }).ToList();

            return Ok(result);
        }

        [Authorize]
        [HttpPost("sudarshan-chakra")]
        public ActionResult<SudarshanChakraDto> SudarshanChakra([FromBody] GenerateKundaliRequest request)
        {
            if (request == null)
                return BadRequest("Request is required");

            TimeZoneInfo indiaZone = TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
            var birthLocal = DateTime.SpecifyKind(request.BirthDateTime, DateTimeKind.Unspecified);
            var birthUtc = TimeZoneInfo.ConvertTimeToUtc(birthLocal, indiaZone);
            var planets = _chartService.GenerateChart(birthUtc, request.Latitude, request.Longitude);
            var location = new GeoLocation(request.Latitude, request.Longitude);
            var ascendantLongitude = _ephemerisProvider.GetAscendant(birthUtc, location).Longitude;
            var ascendantIndex = (int)(ascendantLongitude / 30.0);
            var ascendantSign = (ZodiacSign)((ascendantIndex % 12) + 1);
            var result = _sudarshanChakraService.Calculate(
                planets,
                ascendantSign,
                PreferredLanguageHelper.Normalize(request.Language) ?? "en");

            return Ok(MapSudarshanChakraDto(result));
        }
        [HttpPost("houses")]
        public ActionResult<List<DTOs.Responses.HouseDto>> Houses([FromBody] GenerateKundaliRequest request)
        {
            if (request == null)
                return BadRequest("Request is required");

            var planets = _chartService.GenerateChart(request.BirthDateTime, request.Latitude, request.Longitude);

            // Placeholder: return empty house DTOs for Phase 1
            var result = Enumerable.Range(1, 12).Select(i => new DTOs.Responses.HouseDto()).ToList();

            return Ok(result);
        }

        [HttpPost("summary")]
        public ActionResult<KundaliSummaryDto> Summary([FromBody] GenerateKundaliRequest request)
        {
            if (request == null)
                return BadRequest("Request is required");

            var planets = _chartService.GenerateChart(request.BirthDateTime, request.Latitude, request.Longitude);

            var dto = new KundaliSummaryDto();

            return Ok(dto);
        }

        [HttpPost("score")]
        public ActionResult<OverallScoreDto> Score([FromBody] GenerateKundaliRequest request)
        {
            if (request == null)
                return BadRequest("Request is required");

            var planets = _chartService.GenerateChart(request.BirthDateTime, request.Latitude, request.Longitude);

            // Phase 1: lightweight aggregate using planet base scores
            var planetScores = _planetScoreService.CalculateMany(planets);
            int avgPlanetScore = (int)Math.Round(planetScores.Average(p => p.Score));

            var overall = new OverallScoreDto();

            return Ok(overall);
        }


    }
}

















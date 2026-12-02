using KundaliEngine.API.Services.Audit;
using KundaliEngine.API.Services.Locations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KundaliEngine.API.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/locations/admin/provider-settings")]
public sealed class LocationProviderSettingsController : ControllerBase
{
    private readonly ILocationProviderSettingsService _settings;
    private readonly IAuditLogService _auditLog;

    public LocationProviderSettingsController(
        ILocationProviderSettingsService settings,
        IAuditLogService auditLog)
    {
        _settings = settings;
        _auditLog = auditLog;
    }

    [HttpGet]
    public async Task<ActionResult<LocationProviderSettingsResponse>> Get(CancellationToken cancellationToken)
    {
        var current = await _settings.GetAsync(cancellationToken);
        return Ok(ToResponse(current.PrimaryProviderId, current.UpdatedAtUtc));
    }

    [HttpPut]
    public async Task<ActionResult<LocationProviderSettingsResponse>> Update(
        [FromBody] UpdateLocationProviderSettingsRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var current = await _settings.GetAsync(cancellationToken);
            var updated = await _settings.SetPrimaryProviderAsync(request.ProviderId ?? string.Empty, cancellationToken);
            if (!string.Equals(current.PrimaryProviderId, updated.PrimaryProviderId, StringComparison.OrdinalIgnoreCase))
            {
                await _auditLog.LogAsync(new AuditLogEntry
                {
                    Action = "LocationProviderChanged",
                    Category = "AdminAction",
                    EntityType = "LocationProviderSettings",
                    EntityId = "1",
                    Description = $"Changed primary location provider from {current.PrimaryProviderId} to {updated.PrimaryProviderId}."
                }, cancellationToken);
            }

            return Ok(ToResponse(updated.PrimaryProviderId, updated.UpdatedAtUtc));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
    }

    private static LocationProviderSettingsResponse ToResponse(string primaryProviderId, DateTimeOffset updatedAtUtc)
    {
        return new LocationProviderSettingsResponse
        {
            PrimaryProviderId = primaryProviderId,
            PrimaryProviderName = GetDisplayName(primaryProviderId),
            FallbackProviderId = LocationProviderIds.Nominatim,
            FallbackProviderName = "Nominatim (OpenStreetMap)",
            UpdatedAtUtc = updatedAtUtc,
            SupportedProviders =
            [
                new SupportedLocationProvider(LocationProviderIds.HoraLife, "HoraLife Offline"),
                new SupportedLocationProvider(LocationProviderIds.Nominatim, "Nominatim (OpenStreetMap)")
            ]
        };
    }

    private static string GetDisplayName(string providerId) =>
        string.Equals(providerId, LocationProviderIds.HoraLife, StringComparison.OrdinalIgnoreCase)
            ? "HoraLife Offline"
            : "Nominatim (OpenStreetMap)";
}

public sealed class UpdateLocationProviderSettingsRequest
{
    public string? ProviderId { get; init; }
}

public sealed class LocationProviderSettingsResponse
{
    public string PrimaryProviderId { get; init; } = LocationProviderIds.HoraLife;
    public string PrimaryProviderName { get; init; } = "HoraLife Offline";
    public string FallbackProviderId { get; init; } = LocationProviderIds.Nominatim;
    public string FallbackProviderName { get; init; } = "Nominatim (OpenStreetMap)";
    public DateTimeOffset UpdatedAtUtc { get; init; }
    public IReadOnlyList<SupportedLocationProvider> SupportedProviders { get; init; } = [];
}

public sealed record SupportedLocationProvider(string Id, string Name);

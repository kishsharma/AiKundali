namespace KundaliEngine.Domain.Entities;

public sealed class LocationProviderSetting
{
    public short Id { get; set; } = 1;

    public string PrimaryProviderId { get; set; } = "HoraLife";

    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

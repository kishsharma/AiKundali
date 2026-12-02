namespace KundaliEngine.API.Services.Locations;

public sealed class LocationCatalogOptions
{
    public string DatabasePath { get; set; } = Path.Combine("Data", "Locations", "locations-india.sqlite");
}

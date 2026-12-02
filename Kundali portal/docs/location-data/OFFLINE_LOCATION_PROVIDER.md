# Offline location provider

The API supports two global location search providers:

- `horalife`: searches the packaged, read-only India SQLite catalog first. If India search has no local matches or the catalog is unavailable, it falls back to Nominatim. Countries outside the India catalog go directly to Nominatim.
- `nominatim`: sends the search directly to Nominatim.

Admins can switch the primary provider at **Admin → Location Provider**. The setting is stored in PostgreSQL and read on each request, so it takes effect across API instances without a restart. Location search remains at `/api/locations/search`; OSM attribution is returned and displayed when Nominatim results are shown.

## Catalog contents and rebuild

`KundaliEngine.API/Data/Locations/locations-india.sqlite` is built from the 9,365 screened India candidate rows and excludes only the 667 composite-key matches marked `underreview` in the master status review. The current expected output is 8,698 rows. Valid duplicate city names remain separate records.

From the `Kundali portal` workspace, run:

```powershell
& .\KundaliEngine\tools\LocationCatalogBuilder\Build-LocationCatalog.ps1
```

The script validates the expected row and exclusion counts, creates city/state/country lookup indexes, and runs SQLite integrity validation. Supply a different review folder with `-CatalogReviewFolder <path>` when rebuilding from a new reviewed data release. Review both source inputs before replacing the packaged database.

The API copies the catalog into build and publish output and opens it in SQLite read-only mode. PostgreSQL remains the source of truth for app settings, including the provider choice.

## Data provenance gate

The supplied CSV's original redistribution license has not been verified. Do not publish or redistribute the catalog in production until its source and licensing terms have been confirmed and documented. Reverse-geocoding review data came from Nominatim/OpenStreetMap and carries ODbL attribution requirements; see the review README for the source notes. Attribution shown for live Nominatim results does not replace a license review for the bundled CSV-derived catalog.

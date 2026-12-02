param(
    [string]$CatalogReviewFolder = ''
)

$ErrorActionPreference = 'Stop'
$solutionRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$backendRoot = Split-Path $solutionRoot -Parent
if ([string]::IsNullOrWhiteSpace($CatalogReviewFolder)) {
    $CatalogReviewFolder = Join-Path $backendRoot 'docs\location-data\india-v1-review'
}
$candidateCsv = Join-Path $CatalogReviewFolder 'india-locations-candidate.csv'
$masterStatusCsv = Join-Path $CatalogReviewFolder 'city_coordinates_detailed-master-status-review.csv'
$outputDatabase = Join-Path $solutionRoot 'KundaliEngine.API\Data\Locations\locations-india.sqlite'
$builderProject = Join-Path $PSScriptRoot 'LocationCatalogBuilder.csproj'

foreach ($requiredPath in @($candidateCsv, $masterStatusCsv, $builderProject)) {
    if (-not (Test-Path -LiteralPath $requiredPath)) {
        throw "Required location catalog input was not found: $requiredPath"
    }
}

& dotnet run --project $builderProject -- $candidateCsv $masterStatusCsv $outputDatabase 8698 667
if ($LASTEXITCODE -ne 0) {
    throw "Location catalog generation failed with exit code $LASTEXITCODE."
}

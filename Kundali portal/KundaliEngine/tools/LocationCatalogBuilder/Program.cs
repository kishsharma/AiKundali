using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.VisualBasic.FileIO;

if (args.Length is < 3 or > 5)
{
    Console.Error.WriteLine("Usage: LocationCatalogBuilder <candidate.csv> <master-status.csv> <output.sqlite> [expected-rows] [expected-excluded]");
    return 2;
}

var candidatePath = Path.GetFullPath(args[0]);
var masterStatusPath = Path.GetFullPath(args[1]);
var outputPath = Path.GetFullPath(args[2]);
var expectedRows = args.Length >= 4 ? int.Parse(args[3], CultureInfo.InvariantCulture) : (int?)null;
var expectedExcluded = args.Length >= 5 ? int.Parse(args[4], CultureInfo.InvariantCulture) : (int?)null;

var excludedKeys = ReadCsv(masterStatusPath)
    .Where(row => Get(row, "Country").Equals("India", StringComparison.OrdinalIgnoreCase)
        && Get(row, "Status").Equals("underreview", StringComparison.OrdinalIgnoreCase))
    .Select(BuildKey)
    .ToHashSet(StringComparer.Ordinal);

var candidates = ReadCsv(candidatePath)
    .Where(row => Get(row, "Country").Equals("India", StringComparison.OrdinalIgnoreCase))
    .ToList();
var selected = candidates.Where(row => !excludedKeys.Contains(BuildKey(row))).ToList();
var excludedCount = candidates.Count - selected.Count;

if (expectedRows is not null && selected.Count != expectedRows.Value)
{
    Console.Error.WriteLine($"Expected {expectedRows.Value} catalog rows but selected {selected.Count}.");
    return 3;
}

if (expectedExcluded is not null && excludedCount != expectedExcluded.Value)
{
    Console.Error.WriteLine($"Expected {expectedExcluded.Value} excluded rows but excluded {excludedCount}.");
    return 4;
}

Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
if (File.Exists(outputPath))
{
    File.Delete(outputPath);
}

var connectionString = new SqliteConnectionStringBuilder
{
    DataSource = outputPath,
    Mode = SqliteOpenMode.ReadWriteCreate
}.ToString();

await using (var connection = new SqliteConnection(connectionString))
{
    await connection.OpenAsync();
    using var transaction = connection.BeginTransaction();
    await using (var schema = connection.CreateCommand())
    {
        schema.Transaction = transaction;
        schema.CommandText = """
            PRAGMA journal_mode = DELETE;
            CREATE TABLE "Locations" (
                "Id" TEXT NOT NULL PRIMARY KEY,
                "City" TEXT NOT NULL,
                "CityNormalized" TEXT NOT NULL,
                "State" TEXT NULL,
                "StateCode" TEXT NULL,
                "Country" TEXT NOT NULL,
                "CountryCode" TEXT NOT NULL,
                "Latitude" REAL NOT NULL,
                "Longitude" REAL NOT NULL,
                "TimezoneId" TEXT NOT NULL,
                "Source" TEXT NOT NULL
            );
            CREATE INDEX "IX_Locations_Country_CityNormalized_State"
                ON "Locations" ("CountryCode", "CityNormalized", "State");
            CREATE INDEX "IX_Locations_Country_State_CityNormalized"
                ON "Locations" ("CountryCode", "State", "CityNormalized");
            """;
        await schema.ExecuteNonQueryAsync();
    }

    await using var insert = connection.CreateCommand();
    insert.Transaction = transaction;
    insert.CommandText = """
        INSERT INTO "Locations" (
            "Id", "City", "CityNormalized", "State", "StateCode", "Country", "CountryCode",
            "Latitude", "Longitude", "TimezoneId", "Source")
        VALUES ($id, $city, $cityNormalized, $state, $stateCode, $country, $countryCode,
            $latitude, $longitude, $timezoneId, $source);
        """;
    var idParameter = insert.Parameters.Add("$id", SqliteType.Text);
    var cityParameter = insert.Parameters.Add("$city", SqliteType.Text);
    var cityNormalizedParameter = insert.Parameters.Add("$cityNormalized", SqliteType.Text);
    var stateParameter = insert.Parameters.Add("$state", SqliteType.Text);
    var stateCodeParameter = insert.Parameters.Add("$stateCode", SqliteType.Text);
    var countryParameter = insert.Parameters.Add("$country", SqliteType.Text);
    var countryCodeParameter = insert.Parameters.Add("$countryCode", SqliteType.Text);
    var latitudeParameter = insert.Parameters.Add("$latitude", SqliteType.Real);
    var longitudeParameter = insert.Parameters.Add("$longitude", SqliteType.Real);
    var timezoneParameter = insert.Parameters.Add("$timezoneId", SqliteType.Text);
    var sourceParameter = insert.Parameters.Add("$source", SqliteType.Text);

    foreach (var row in selected)
    {
        if (!double.TryParse(Get(row, "Latitude"), NumberStyles.Float, CultureInfo.InvariantCulture, out var latitude)
            || !double.TryParse(Get(row, "Longitude"), NumberStyles.Float, CultureInfo.InvariantCulture, out var longitude)
            || latitude is < -90 or > 90 || longitude is < -180 or > 180)
        {
            throw new InvalidDataException($"Invalid coordinates for {Get(row, "City")}.");
        }

        var city = Get(row, "City").Trim();
        if (city.Length == 0)
        {
            throw new InvalidDataException("A candidate row has an empty city name.");
        }

        var country = Get(row, "Country").Trim();
        idParameter.Value = StableId(BuildKey(row));
        cityParameter.Value = city;
        cityNormalizedParameter.Value = Normalize(city);
        stateParameter.Value = NullIfEmpty(Get(row, "State"));
        stateCodeParameter.Value = NullIfEmpty(Get(row, "StateCode"));
        countryParameter.Value = country;
        countryCodeParameter.Value = "IN";
        latitudeParameter.Value = latitude;
        longitudeParameter.Value = longitude;
        timezoneParameter.Value = "Asia/Kolkata";
        sourceParameter.Value = Get(row, "Source");
        await insert.ExecuteNonQueryAsync();
    }

    transaction.Commit();
    await using var integrityCheck = connection.CreateCommand();
    integrityCheck.CommandText = "PRAGMA integrity_check;";
    var integrity = Convert.ToString(await integrityCheck.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
    if (!string.Equals(integrity, "ok", StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidDataException($"SQLite integrity check failed: {integrity}");
    }
}

Console.WriteLine($"SQLite location catalog created: {selected.Count} rows; excluded {excludedCount} mismatch rows.");
Console.WriteLine(outputPath);
return 0;

static List<Dictionary<string, string>> ReadCsv(string path)
{
    using var parser = new TextFieldParser(path, Encoding.UTF8)
    {
        TextFieldType = FieldType.Delimited,
        HasFieldsEnclosedInQuotes = true,
        TrimWhiteSpace = false
    };
    parser.SetDelimiters(",");
    var headers = parser.ReadFields() ?? throw new InvalidDataException($"CSV has no header: {path}");
    var rows = new List<Dictionary<string, string>>();
    while (!parser.EndOfData)
    {
        var fields = parser.ReadFields();
        if (fields is null)
        {
            continue;
        }

        var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < headers.Length; index++)
        {
            row[headers[index].TrimStart('\uFEFF')] = index < fields.Length ? fields[index] : string.Empty;
        }

        rows.Add(row);
    }

    return rows;
}

static string Get(IReadOnlyDictionary<string, string> row, string key) =>
    row.TryGetValue(key, out var value) ? value : string.Empty;

static string BuildKey(IReadOnlyDictionary<string, string> row)
{
    var latitude = double.TryParse(Get(row, "Latitude"), NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
        ? lat.ToString("F6", CultureInfo.InvariantCulture)
        : string.Empty;
    var longitude = double.TryParse(Get(row, "Longitude"), NumberStyles.Float, CultureInfo.InvariantCulture, out var lon)
        ? lon.ToString("F6", CultureInfo.InvariantCulture)
        : string.Empty;
    return string.Join('|',
        Get(row, "City").Trim().ToLowerInvariant(),
        Get(row, "State").Trim().ToLowerInvariant(),
        latitude,
        longitude,
        Get(row, "Source").Trim().ToLowerInvariant());
}

static string Normalize(string value)
{
    var decomposed = value.Normalize(NormalizationForm.FormD);
    var builder = new StringBuilder(decomposed.Length);
    foreach (var character in decomposed)
    {
        if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
        {
            continue;
        }

        if (char.IsLetterOrDigit(character))
        {
            builder.Append(char.ToLowerInvariant(character));
        }
    }

    return builder.ToString();
}

static string StableId(string key) =>
    Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))).ToLowerInvariant();

static object NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim();

$ErrorActionPreference = 'Stop'
$dataRoot = Join-Path $PSScriptRoot '..\KundaliEngine.KnowledgeBase\Data'
$locales = @('en', 'hi', 'kn')

function Read-Json([string]$path) {
    return Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
}

function Assert-KeyParity([string[]]$englishKeys, [string[]]$localizedKeys, [string]$label) {
    $missing = @($englishKeys | Where-Object { $_ -notin $localizedKeys })
    $extra = @($localizedKeys | Where-Object { $_ -notin $englishKeys })
    if ($missing.Count -or $extra.Count) {
        throw "$label key mismatch. Missing: $($missing -join ', '); extra: $($extra -join ', ')"
    }
}

function Assert-LocalizedValue([string]$source, [string]$translated, [string]$locale, [string]$label) {
    if ([string]::IsNullOrWhiteSpace($source)) { return }
    if ([string]::IsNullOrWhiteSpace($translated)) { throw "Missing $locale translation for $label" }
    $approvedTerms = @('Chandra Yoga', 'Dhana Yoga', 'Kartari Yoga', 'Pancha Mahapurusha')
    if ($source -eq $translated -and $source -notin $approvedTerms) { throw "Untranslated $locale value for $label" }
    if ($source -eq $translated -and $source -in $approvedTerms) { return }
    $nativeScript = if ($locale -eq 'hi') { '[\u0900-\u097F]' } else { '[\u0C80-\u0CFF]' }
    if ($translated -notmatch $nativeScript) { throw "No $locale script in translated $label" }
}

foreach ($stem in @(
    'KundaliYoga\Yogas',
    'KundaliDosha\dosha-metadata-with-parashara-shlokas'
)) {
    $catalogs = @{}
    foreach ($locale in $locales) {
        $catalogs[$locale] = Read-Json (Join-Path $dataRoot "$stem.$locale.json")
    }

    $englishKeys = @($catalogs.en.Items | ForEach-Object Key | Sort-Object)
    foreach ($locale in @('hi', 'kn')) {
        $localizedKeys = @($catalogs[$locale].Items | ForEach-Object Key | Sort-Object)
        Assert-KeyParity $englishKeys $localizedKeys "$stem/$locale"

        $localizedByKey = @{}
        foreach ($item in $catalogs[$locale].Items) { $localizedByKey[$item.Key] = $item }

        foreach ($source in $catalogs.en.Items) {
            $translated = $localizedByKey[$source.Key]
            foreach ($field in @('Category', 'Nature', 'Description', 'Impact')) {
                Assert-LocalizedValue ([string]$source.$field) ([string]$translated.$field) $locale "$stem/$($source.Key)/$field"
            }

            if ($source.ImpactAreas.Count -ne $translated.ImpactAreas.Count) { throw "$stem/$locale impact-area count mismatch for '$($source.Key)'" }
            for ($area = 0; $area -lt $source.ImpactAreas.Count; $area++) {
                Assert-LocalizedValue ([string]$source.ImpactAreas[$area].Category) ([string]$translated.ImpactAreas[$area].Category) $locale "$stem/$($source.Key)/ImpactAreas[$area]/Category"
                if ($source.ImpactAreas[$area].Statements.Count -ne $translated.ImpactAreas[$area].Statements.Count) { throw "$stem/$locale impact-statement count mismatch for '$($source.Key)'/$area" }
                for ($statement = 0; $statement -lt $source.ImpactAreas[$area].Statements.Count; $statement++) {
                    Assert-LocalizedValue ([string]$source.ImpactAreas[$area].Statements[$statement]) ([string]$translated.ImpactAreas[$area].Statements[$statement]) $locale "$stem/$($source.Key)/ImpactAreas[$area]/Statements[$statement]"
                }
            }

            if ($source.Remedies.Count -ne $translated.Remedies.Count) { throw "$stem/$locale remedy count mismatch for '$($source.Key)'" }
            for ($remedy = 0; $remedy -lt $source.Remedies.Count; $remedy++) {
                Assert-LocalizedValue ([string]$source.Remedies[$remedy]) ([string]$translated.Remedies[$remedy]) $locale "$stem/$($source.Key)/Remedies[$remedy]"
            }
        }
    }
}

$messageCatalogs = @{}
foreach ($locale in $locales) {
    $messageCatalogs[$locale] = Read-Json (Join-Path $dataRoot "Localization\KundaliReportMessages.$locale.json")
}
$englishMessages = @{}
foreach ($entry in $messageCatalogs.en.entries) {
    if ($englishMessages.ContainsKey($entry.key)) { throw "Duplicate English message key '$($entry.key)'" }
    $englishMessages[$entry.key] = $entry.source
}
foreach ($locale in @('hi', 'kn')) {
    $localizedMessages = @{}
    foreach ($entry in $messageCatalogs[$locale].entries) {
        if ($localizedMessages.ContainsKey($entry.key)) { throw "Duplicate $locale message key '$($entry.key)'" }
        if ([string]::IsNullOrWhiteSpace($entry.text) -or $entry.text -eq $entry.source) {
            throw "Untranslated report message '$($entry.key)' in locale '$locale'"
        }
        $nativeScript = if ($locale -eq 'hi') { '[\u0900-\u097F]' } else { '[\u0C80-\u0CFF]' }
        if ($entry.text -notmatch $nativeScript) { throw "No $locale script in report message '$($entry.key)'" }
        $localizedMessages[$entry.key] = $entry.source
        $sourcePlaceholders = @([regex]::Matches($entry.source, '\{([^{}]+)\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object)
        $textPlaceholders = @([regex]::Matches($entry.text, '\{([^{}]+)\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object)
        if (Compare-Object $sourcePlaceholders $textPlaceholders) {
            throw "Placeholder mismatch for '$($entry.key)' in locale '$locale'"
        }
    }
    Assert-KeyParity @($englishMessages.Keys | Sort-Object) @($localizedMessages.Keys | Sort-Object) "report messages/$locale"
}

foreach ($signFile in Get-ChildItem (Join-Path $dataRoot 'Rashi') -Filter '*.en.json') {
    $stem = $signFile.BaseName -replace '\.en$', ''
    $english = Read-Json $signFile.FullName
    foreach ($locale in @('hi', 'kn')) {
        $localized = Read-Json (Join-Path $signFile.DirectoryName "$stem.$locale.json")
        foreach ($field in @('element', 'gemstone', 'metal', 'favorableDay', 'favorableDirection')) {
            if ($english.$field -and $english.$field -eq $localized.$field) { throw "Untranslated Rashi ${field}: $stem/$locale" }
        }
        foreach ($field in @('strengths', 'weaknesses')) {
            if ($english.$field[0] -and $english.$field[0] -eq $localized.$field[0]) { throw "Untranslated Rashi ${field}: $stem/$locale" }
        }
    }
}

foreach ($nakshatraFile in Get-ChildItem (Join-Path $dataRoot 'Nakshatra') -Filter '*.en.json') {
    $stem = $nakshatraFile.BaseName -replace '\.en$', ''
    $english = Read-Json $nakshatraFile.FullName
    foreach ($locale in @('hi', 'kn')) {
        $localized = Read-Json (Join-Path $nakshatraFile.DirectoryName "$stem.$locale.json")
        if ($english.symbol -and $english.symbol -eq $localized.symbol) { throw "Untranslated Nakshatra symbol: $stem/$locale" }
        if ($english.fastingDay -and $english.fastingDay -eq $localized.fastingDay) { throw "Untranslated Nakshatra fasting day: $stem/$locale" }
        if ($english.dosha) {
            foreach ($key in $english.dosha.Keys) {
                if ($english.dosha[$key] -and $english.dosha[$key] -eq $localized.dosha[$key]) { throw "Untranslated Nakshatra dosha level: $stem/$locale/$key" }
            }
        }
    }
}

Write-Output 'Kundali translation key parity and report field coverage passed for en/hi/kn.'

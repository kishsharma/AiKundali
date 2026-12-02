# India location data: first-pass correction review

Input: city_coordinates_detailed.csv supplied by the user. The input file was not modified.

## Output files

- india-locations-candidate.csv: rows passing first-pass coordinate checks. Candidate data only; not yet approved for production.
- india-locations-needs-review.csv: missing or suspicious coordinates excluded from the candidate catalog until verified.
- india-duplicate-city-names-review.csv: every record whose normalized city name occurs more than once. These rows were retained in the candidate file when coordinates passed.

## First-pass counts

- India source rows: 9375
- Candidate rows with coordinates inside broad review bounds: 9365
- Rows requiring coordinate review: 10
- Distinct normalized city names: 8837
- Repeated city-name groups: 377
- Rows in repeated-name groups: 915
- Rows with no state value: 1652
- Distinct source labels: 25

## Automated rules applied

1. Selected rows where Country equals India (case-insensitive).
2. Trimmed leading/trailing whitespace in every source text field; no city/state spelling was silently rewritten.
3. Added CountryCode=IN and TimezoneId=Asia/Kolkata to candidate and review rows. The timezone value follows current Indian app behavior; CSV meridian/correction codes were preserved as source metadata.
4. Parsed decimal coordinates using invariant culture. Missing/non-numeric values were sent to review.
5. Sent coordinates outside the broad screening bounds latitude 6..38 and longitude 68..98 to review. These are screening bounds, not an authoritative political boundary or proof that any row is incorrect.
6. Preserved all valid-coordinate duplicate names. No records were deduplicated or had coordinates guessed.

## Required before production

- Verify each review row against a trusted gazetteer or official source; record the source and correction in a change log.
- Check candidate coordinates against a suitable India boundary polygon, including islands, rather than relying on the broad rectangular screen.
- Review duplicate-name rows using state/district and coordinate proximity; keep distinct localities and assign stable IDs.
- Check source licensing/attribution terms before redistributing the dataset.
- After review, import the approved catalog into SQLite and compare API search results with representative user queries.

No project source code or API registration was changed in this pass.

## Duplicate-name reverse-geocoding pass

- `india-duplicate-city-names-geocoded-review.csv` adds `ResponseName`, `ResponseLocality`, `ResponseState`, `NameMatch`, `StateMatch`, `ValidationStatus`, and `LookupError` columns to the duplicate review rows.
- Looked up 870 unique coordinate pairs for 915 duplicate-name rows using Nominatim reverse geocoding. Duplicate coordinates reuse cached results.
- Classification: 202 `Valid` (similar returned feature/locality name and matching normalized state), 667 `NeedsReview-NameOrStateMismatch`, and 46 `NeedsReview-StateUnavailable`. No lookup errors occurred; one row has a missing returned state.
- Name similarity uses normalized text plus an 80% edit-distance/containment threshold. State must match after case/punctuation normalization. District and county labels are not considered city-name matches.
- `india-nominatim-coordinate-cache.json` stores the provider responses so the review is reproducible without repeating requests.
- Reverse-geocoding source: [Nominatim](https://nominatim.openstreetmap.org/). Data credit: © OpenStreetMap contributors, [ODbL 1.0](https://www.openstreetmap.org/copyright). Preserve attribution when using or sharing this derived review data.

A `Valid` status is a candidate confirmation from the returned coordinate result, not a guarantee that the CSV’s original source or licensing has been verified. Keep all mismatch/unavailable rows for manual review and do not treat this comparison as replacement for source provenance checks.

## Master CSV status review copy

- `city_coordinates_detailed-master-status-review.csv` is a review copy made from the supplied master CSV. It preserves the original 16,433 rows, adds only one `Status` column, and appends no geocoder rows. The downloaded source remains unchanged.
- `valid`: 202 duplicate-name records passed both returned-name and state checks.
- `underreview`: exactly 667 duplicate-name records did not match the returned name/state and are the rows selected for follow-up.
- Blank status: 15,564 rows, including 46 rows where the response state was unavailable and all rows that were not checked. No records are labeled `invalid` in this pass.
- Returned names and response details remain in `india-duplicate-city-names-geocoded-review.csv`; this master status copy contains only the requested `Status` addition.
- OpenStreetMap/Nominatim response data is subject to attribution requirements: © OpenStreetMap contributors, [ODbL 1.0](https://www.openstreetmap.org/copyright).

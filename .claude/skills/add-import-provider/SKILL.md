---
name: add-import-provider
description: Add or change an Open Charge Map data importer (a government registry, an operator feed, a CSV/Excel/JSON/PDF source, or an OCPI endpoint). Use when asked to import charging data from a new source, map a new operator, or fix how an existing source is converted.
---

# Add an import provider

Follow AGENTS.md ("Adding or changing a data import" and "Data licensing"). This is the checklist.

## 1. Qualify the source

- Find the licence. No redistributable licence or agreement: stop and tell the user; you may still build the
  importer with `IsProductionReady = false`.
- Record the source in `Import/Data/<Country>/SOURCES.md`: publisher, URL, format, licence, update cadence,
  record count, and whether the data has stable IDs.
- OCPI 2.x `locations` endpoint? Use config, not code: add to `Import/OCM.Import.Worker/ocpi-providers.json`
  (copy a disabled entry), with `OperatorMappings` keyed by the feed's party/operator name. Then go to step 4.

## 2. Get a fixture

Save 5-50 real records to `Tests/OCM.API.Tests/Assets/<source>.<ext>`, covering each connector type, a record
with missing fields and a duplicate if the source has them. Add a `<Content Include=... CopyToOutputDirectory>`
entry to `Tests/OCM.API.Tests/OCM.API.Tests.csproj`.

## 3. Write the provider

- `Import/OCM.Import.Common/Providers/[<Country>/]ImportProvider_<Name>.cs`, `BaseImportProvider, IImportProvider`.
- Constructor: `ProviderName` (unique, usually the source domain), `OutputNamePrefix`, `DataProviderID`,
  `AutoRefreshURL`, `IsAutoRefreshed`, `IsProductionReady`, `MergeDuplicatePOIEquipment` when the source lists
  one row per charger.
- `Process(CoreReferenceData)`: return one `ChargePoint` per site with stable `DataProvidersReference`,
  `AddressInfo` (Title, AddressLine1, Town, StateOrProvince, Postcode, CountryID, Latitude, Longitude),
  `OperatorID`, `UsageTypeID`, `StatusTypeID`, `SubmissionStatus`, `Connections`.
- Resolve IDs from `coreRefData` by ISO code / title; never hard-code an ID you have not verified.
- Implement `IImportProviderWithUnmappedOperators` if operators come from free text.
- Register in `ImportManager.GetImportProviders`, gated on configuration if it needs a key or an admin-created
  `DataProvider`.

## 4. Test

Add `Tests/OCM.API.Tests/ImportTests/ImportProvider<Name>Tests.cs` (build reference data in the test, as
`ImportProviderIndiaBEETests` does). Run:

```bash
scripts/agent/test.sh <Name>
```

## 5. Report

In the PR/summary state: licence status, record counts in vs. out (and why rows were dropped), unmapped
operators, and what an admin must do (create the `DataProvider` row, map operators, add to `EnabledImports`).

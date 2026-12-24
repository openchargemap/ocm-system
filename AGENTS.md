# Working on Open Charge Map with AI agents

This file is for AI coding agents (Claude Code, Codex, Copilot, Cursor, etc.) and for the people working
alongside them. `CLAUDE.md` points here, so there is one source of truth. Keep it short and accurate: if you
change how the repo builds, tests or imports data, update this file in the same commit.

## What this repository is

The backend of [Open Charge Map](https://openchargemap.org) (OCM), the global open registry of EV charging
locations: the public API, the website, and the server-side importers that pull open data from governments and
charging networks. C# on .NET 10, SQL Server (Entity Framework Core) as the master store, MongoDB as a read cache.

| Path | What it is |
| --- | --- |
| `API/OCM.Net/OCM.API.Model` | Shared data model: `ChargePoint` (a POI), `AddressInfo`, `ConnectionInfo`, reference data, OCPI model + adapter (`OCPI/OCPIDataAdapter.cs`) |
| `API/OCM.Net/OCM.API.Core` | Data access, POI/user/edit-queue managers, MongoDB cache |
| `API/OCM.Net/OCM.API.Web` | Public REST API (`/v3/poi`, `/v3/referencedata`, ...) |
| `API/OCM.Net/OCM.API.Worker` | API mirror / cache sync worker |
| `API/OCM.Net/OCM.API.Client` | .NET client for the API (`OCMClient`) |
| `Website/OCM.Web` | ASP.NET MVC website, admin UI, import queue UI |
| `Import/OCM.Import.Common` | **Import framework and providers** (`Providers/`), `ImportManager` (dedupe, merge, geocode, submit) |
| `Import/OCM.Import.Worker` | Scheduled import runner (see `SCHEDULING.md`); config-driven OCPI feeds in `ocpi-providers.json` |
| `Import/OCM.Import.Analysis` | Spatial helpers (country lookup from coordinates) |
| `Import/Data/<Country>` | Source catalogues, data snapshots and conversion tools for non-API sources (e.g. `Import/Data/India`) |
| `Tests/OCM.API.Tests` | xUnit tests; `ImportTests/` and `Assets/` hold importer fixtures |
| `Localisation` | UI string resources (grunt build) |
| `App` | Legacy Cordova app (superseded by the separate `ocm-app` repo); do not modify |

## Build and test

Use the harness scripts; they work on Linux and in cloud agent sandboxes:

```bash
scripts/agent/setup.sh      # once per machine: checks/installs the .NET 10 SDK and the reference-pack workaround
scripts/agent/build.sh      # builds the test project and everything it references
scripts/agent/test.sh       # runs the offline test suites (no SQL Server / MongoDB needed)
scripts/agent/test.sh India # runs only tests whose name contains "India"
```

What they do, so you can run the commands directly:

- `dotnet build Tests/OCM.API.Tests/OCM.API.Tests.csproj` builds API, Core, Model, Import and tests.
- `dotnet test Tests/OCM.API.Tests/OCM.API.Tests.csproj --filter "FullyQualifiedName~ImportTests"` runs the
  importer tests, which need no database.
- CI (`.github/workflows/dotnetcore.yml`) builds `Website/OCM.Web` on Windows.

Known environment issues:

- **Ubuntu's source-built .NET SDK** (`apt install dotnet-sdk-10.0`) strips IIS types from its ASP.NET reference
  pack, so `OCM.API.Web` fails with `CS0246: IISServerOptions`. `setup.sh` downloads Microsoft's
  `Microsoft.AspNetCore.App.Ref` pack from NuGet into `.agent/packs` and `build.sh`/`test.sh` pass
  `-p:NetCoreTargetingPackRoot=.agent/packs`. Microsoft's own SDK build does not need this.
- **Many tests need SQL Server/MongoDB** (anything that creates a `POIManager`, `UserManager`, etc.). Without
  them they fail at connection time; that is expected. `test.sh` runs only the offline suites by default.
- **`TestOCPIConversions` uses Windows path separators** (`"\\Assets\\..."`) and fails on Linux with
  `FileNotFoundException`. New tests must use `Path.Combine`.

## Adding or changing a data import

Most data enters OCM through importers. Read `Import/OCM.Import.Common/ImportManager.cs` (`PerformImport`) once:
a provider only *converts* source data into `List<ChargePoint>`; the manager then deduplicates
(`DUPLICATE_DISTANCE_METERS`), merges with existing POIs from the same `DataProviderID`, geocodes, and submits.

1. **OCPI feed?** Do not write code. Add an entry to `Import/OCM.Import.Worker/ocpi-providers.json` (see
   `Providers/OCPI/ocpi-providers.example.json`) or use the website's data sharing agreement flow, which stores
   approved configs in the database.
2. **Anything else** (CSV, Excel, bespoke JSON, PDF): add `Providers/ImportProvider_<Name>.cs` deriving from
   `BaseImportProvider, IImportProvider`, register it in `ImportManager.GetImportProviders`, and add the provider
   name to the worker's `EnabledImports` only once it is production ready. Pattern to copy:
   `Providers/India/ImportProvider_IndiaBEE.cs` (CSV, operator mapping resolved from reference data, unit tested
   offline).
3. **Mapping rules**
   - `DataProviderID` must be a real `DataProvider` row (created by an admin with the source's licence and
     attribution). Never reuse another provider's ID.
   - `DataProvidersReference` must be stable between runs, or every run adds duplicates. If the source has no IDs,
     hash stable fields (operator + rounded coordinates), never the row number.
   - Resolve `OperatorID`, `ConnectionTypeID` and `CountryID` from `CoreReferenceData` (by title/ISO code) or the
     `Standard*` enums in `API/OCM.Net/OCM.API.Model/Base/CoreReferenceData.cs`. Do not invent IDs.
   - Report operators you could not map (implement `IImportProviderWithUnmappedOperators`) instead of silently
     dropping them; `ImportManager` logs them and the import queue UI shows them.
   - Set `SubmissionStatus` to imported-and-published (100), `StatusTypeID`, `UsageTypeID`, and per connection
     `LevelID`, `PowerKW`, `CurrentTypeID`, `Quantity`.
4. **Tests**: put a small, real sample of the source in `Tests/OCM.API.Tests/Assets/`, add it to the test
   `.csproj` with `CopyToOutputDirectory`, and assert on mapped fields (see `ImportTests/ImportProviderIndiaBEETests.cs`).
   Tests must not hit the network or a database.

## Data licensing (read before adding any data)

OCM publishes everything it holds as open data. Only import a source whose licence permits redistribution
(open government licences, CC BY/CC0, an OCM data sharing agreement, or written permission). Scraping an
operator's app or website is **not** a licence, and neither is Google Maps/Places, PlugShare or any other
commercial aggregator: never import from them, even if asked. Record the licence and required attribution on the
`DataProvider` record and in the source catalogue (`Import/Data/<Country>/SOURCES.md`). If a licence is unclear,
build the importer but leave it `IsProductionReady = false` and out of `EnabledImports`, and say so in your PR.

## Conventions

- Match the style of the file you are editing (the codebase mixes older and newer C#). No mass reformatting.
- Keep diffs focused; unrelated clean-ups go in separate commits/PRs.
- Never commit secrets: API keys and OCPI tokens come from `appsettings` user secrets / Key Vault
  (`ImportSettings.ApiKeys`, `ImportProcessSettings.Credentials`).
- Do not add a NuGet dependency for something a few lines of code can do.
- Commit messages: imperative summary line ("Add India BEE charging station importer"), body says why.

## Agent tooling in this repo

- `.claude/settings.json`: permissions for the build/test harness and a SessionStart hook running `setup.sh`.
- `.claude/skills/add-import-provider/`: step-by-step skill for adding an importer.
- `.claude/skills/refresh-india-data/`: regenerates the India snapshot from the latest BEE publication.
- `scripts/agent/`: the setup/build/test harness described above.

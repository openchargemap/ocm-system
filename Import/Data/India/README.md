# India public EV charging stations

India's national list of public EV charging stations, as published by the **Bureau of Energy Efficiency (BEE),
Ministry of Power** (the Central Nodal Agency for public charging), converted for import into Open Charge Map.
It covers every operator that reports to BEE: oil marketing companies (IOCL, BPCL, HPCL), state utilities
(KSEB, BESCOM, MSEDCL, ...), and private networks (Tata Power, Jio-bp, Ather, Kazam, ...).

Other government and operator sources, and why they are or are not imported, are listed in
[SOURCES.md](SOURCES.md).

## Files

| File | What it is |
| --- | --- |
| `bee_public_charging_stations.csv` | The snapshot: one row per charger (see columns below) |
| `bee_public_charging_stations.csv.rejected.csv` | Rows dropped during conversion and why (no operator, missing or out-of-India coordinates) |
| `SUMMARY.md` | Counts by operator, state, connector label and ownership (generated) |
| `SOURCES.md` | Catalogue of Indian data sources and their licence status |
| `OPERATORS.md` | Coverage per operator (Jio-bp, Tata, ChargeZone, Statiq, Adani, Mahindra, ...) and a data request template |
| `tools/bee_pdf_to_csv.py` | Converts BEE's PDF into the CSV |
| `tools/summarise.py` | Generates `SUMMARY.md` |

## Current snapshot

- Source: `EV_PCS_Data_29277.pdf` from the
  [BEE e-mobility page](https://beeindia.gov.in/show_content.php?lang=1&level=2&ls_id=345&lid=67)
  (PDF created 17 February 2026; the "29277" in the file name is BEE's count of charging stations).
- 39,641 charger rows in the PDF; **39,524 converted** (117 rejected: latitude repeated as longitude, or
  missing coordinates), with 43,949 connectors, grouped by the importer into **28,951 sites** across 70 operators.
  Full breakdown in `SUMMARY.md`.
- Known source quirks: state names are not consistent (46 spellings for 36 states/UTs); some addresses are
  Plus Codes; one operator (UJOY, ~7,600 chargers) lists only light EV (two/three-wheeler) chargers.

### CSV columns

| Column | Meaning |
| --- | --- |
| `ref` | Stable row reference: hash of operator, location, coordinates, connector and power (`-2`, `-3` for repeats of an identical charger at the same station) |
| `cpo_name` | Charge point operator as written by BEE (e.g. `IOCL`, `Tata Power`) |
| `govt_private` | `Govt.` or `Private` operator |
| `state`, `district`, `city` | Administrative location |
| `location` | Free-text address / site name |
| `latitude`, `longitude` | WGS84 decimal degrees (swapped pairs in the source are corrected) |
| `connector` | Charger/connector label (`CCS-II`, `Type-II AC`, `Bharat AC-001`, `Bharat DC-001`, `LEV AC Charge point`, `Combo (CCS-II+CHAdeMO)`, ...) |
| `charger_kw` | Charger rating, kW |
| `connector_kw` | Connector rating, kW; combo chargers list one per connector (`60+60+22`) |
| `connector_count` | Connectors on the charger |
| `data_as_of` | Date of the BEE release |

## How it maps to OCM

`ImportProvider_IndiaBEE` (`Import/OCM.Import.Common/Providers/India/`) reads the CSV:

- Rows at the same coordinates (to ~1 m) with the same operator become one POI; `NumberOfPoints` is the number
  of chargers. `DataProvidersReference` is `BEE-` plus a hash of operator and coordinates, stable across releases.
- Combo chargers are split into one connection per connector; identical connectors at a site are one
  connection with a quantity.
- Connectors: CCS-II → CCS (Type 2), Type-II → Type 2, CHAdeMO → CHAdeMO, Bharat DC-001 → GB/T DC,
  Bharat AC-001 → IEC 60309 "Blue Commando" (looked up by title), LEV AC/DC (IS 17017-2-6/-7, two- and
  three-wheeler connectors) → Unknown with the label kept in the connection comment, and vehicle type
  "Motorbike" metadata. DC fast connectors are level 3, others level 2.
- Operators are matched to OCM operators by name and by the aliases in `OperatorAliases`; an admin can add
  explicit `OperatorMappings`. Unmatched operators import as "Unknown Operator" and are listed in the import
  report.
- Country is India (looked up by ISO code `IN`); `Postcode` is the PIN code found at the end of the address.

## Enabling the import

1. **Confirm the licence** (see SOURCES.md). Until then, leave `IsProductionReady` false: the import can be
   previewed but not run for real on the production service.
2. An OCM admin creates a `DataProvider` record ("Bureau of Energy Efficiency, India") with the licence and
   the attribution "Public EV charging stations in India, Bureau of Energy Efficiency, Ministry of Power,
   Government of India".
3. Configure the importer (Import Worker or website `appsettings.json`):

   ```json
   "ImportSettings": {
     "IndiaBEE": {
       "DataProviderId": 123,
       "SourceUrl": "https://raw.githubusercontent.com/<owner>/<repo>/<branch>/Import/Data/India/bee_public_charging_stations.csv",
       "IsProductionReady": false,
       "OperatorMappings": { "UJOY": 4567 }
     },
     "EnabledImports": [ "beeindia.gov.in" ]
   }
   ```

   `SourceUrl` may also be a local file path.
4. Run a preview import from the admin Import page, review the unmapped operators, add mappings, then run it.

## Refreshing

When BEE publishes a new list, follow `.claude/skills/refresh-india-data/SKILL.md` (works for people too):
download the PDF, run `tools/bee_pdf_to_csv.py` (about 10 minutes, needs `pdfplumber`), regenerate
`SUMMARY.md`, check for new operator names and connector labels, run `scripts/agent/test.sh India`.

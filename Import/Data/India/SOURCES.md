# India: EV charging data sources

**Coverage plan, largest gain first:** (1) confirm BEE reuse and enable the BEE import: ~29,000 sites against
~1,850 in OCM today; (2) data sharing agreements with the networks BEE under-reports (see OPERATORS.md:
ChargeZone, Statiq, Adani TotalEnergies, Mahindra, Bolt.Earth, MG/Kia app partners) or one agreement with a
roaming hub; (3) state utilities' own lists where openly licensed; (4) UEI/UBC once its terms allow it.

Catalogue of known sources of Indian public charging station data, what they contain, and whether OCM can use
them. Last reviewed: 2026-12-05. Update this file whenever a source is added, changes or is ruled out.

Status key: **imported** (importer exists in this repo) · **candidate** (usable once a licence/agreement is
confirmed) · **reference only** (aggregate counts, useful to check coverage) · **not usable** (no licence to
redistribute).

## Government

| Source | Publisher | Content | Format | Status |
| --- | --- | --- | --- | --- |
| [Public EV charging station list](https://beeindia.gov.in/show_content.php?lang=1&level=2&ls_id=345&lid=67) (`EV_PCS_Data_<n>.pdf`) | Bureau of Energy Efficiency (BEE), Ministry of Power: Central Nodal Agency for public charging | Every public charger reported to BEE: operator, govt/private, state, district, city, address, lat/long, connector, charger and connector kW, connector count. 29,277 chargers in the February 2026 release, about 70 operators | PDF (exported from Excel), ~1,100 pages | **imported**: `ImportProvider_IndiaBEE`. Snapshot in this folder. **Licence to redistribute not yet confirmed** (see below) |
| BEE per-state PDFs (`Andhra Pradesh.pdf`, `Delhi.pdf`, ...) linked from the same page | BEE | Older per-state lists | PDF | Superseded by the national list |
| [EV Yatra](https://evyatra.beeindia.gov.in/) portal and app | BEE | Station locator fed by operators' reports to BEE (the same data as the national list, plus tariffs and availability) | Web/app, no published API | **not usable** until BEE offers an API or bulk export. Do not scrape it |
| [data.gov.in](https://data.gov.in) (e.g. state-wise operational public charging stations as on 31-03-2024; OMC charging stations as on 01-01-2025; FAME-I operational stations) | Ministries via Rajya/Lok Sabha answers | State-level **counts**, no locations | CSV/JSON, Government Open Data License - India (GODL) | **reference only**: compare with `SUMMARY.md` state totals |
| FAME-II sanctioned vs. operational stations (Parliament answers, e.g. [heavyindustries.gov.in rsauq3911](https://www.heavyindustries.gov.in/sites/default/files/2026-03/rsauq3911.pdf)) | Ministry of Heavy Industries | State/city-level counts | PDF | **reference only** |
| State Nodal Agencies (list: [State Nodal Agency for EV.xlsx](https://beeindia.gov.in/WriteReadData/RTF1984/State%20Nodal%20Agency%20for%20EV.xlsx)) | State energy departments / DISCOMs | Some publish their own station lists or maps (e.g. Delhi's EV portal) | Varies | **candidate**: check each state's licence; these overlap with the BEE list, so only add one that is more current or detailed |
| Unified Energy Interface (UEI) / Unified Bharat e-Charge (UBC) | FIDE / UEI Alliance, NPCI | Beckn-protocol network where operators publish live discovery data | API (Beckn) | **candidate**: needs a network participant registration and terms that allow redistribution. A Beckn importer would cover every participating operator at once |

## Third-party compilations

| Source | Content | Status |
| --- | --- | --- |
| [EV Charge India / reclaimchennai/india-ev-charging-dataset](https://github.com/reclaimchennai/india-ev-charging-dataset) | 30,601 stations, 224 operators (Dec 2026), merged from 12 sources | **not usable for import**: most records come from commercial apps (Kia/Numocity, MG eHUB, ChargeZone, Ather Grid, Bolt.Earth, ...) whose terms do not allow relicensing, and its ODbL share-alike licence conflicts with OCM's licence. **Use as a benchmark**: it reports OCM holding ~1,847 Indian stations, and lists which networks exist, so it shows where to ask operators for data |
| [Dataful](https://dataful.in/datasets/23369/) | Re-packaged BEE list | Use BEE directly (this folder) |
| Google Maps / Places, PlugShare, Chargeprice | Proprietary | **not usable**: terms prohibit copying and redistribution |

## Operators

The BEE list already includes the large networks (IOCL, HPCL, BPCL, Tata Power, Jio-bp, Ather, Statiq,
ChargeZone, ...), so an operator feed is only worth adding for live status, tariffs or locations BEE lacks.
None of the operators below publishes an open-licensed feed as of the review date. Several exchange OCPI data
with roaming partners (e.g. ChargeZone with Statiq, Bolt.Earth, Kazam, Pulse Energy, Chargemod, Electreefi),
so the route is OCM's **data sharing agreement** flow (website: Profile > Data Sharing), which produces an
OCPI config entry with no code changes.

| Operator | Notes | Status |
| --- | --- | --- |
| Tata Power EZ Charge | Largest private car-charging network | candidate (approach for OCPI agreement) |
| Jio-bp pulse | Fuel-station hubs | candidate |
| Statiq | OCPI roaming with ChargeZone | candidate |
| ChargeZone | OCPI roaming hub-like role | candidate |
| Ather Grid | Two-wheeler network (LEV DC connector) | candidate |
| Bolt.Earth, Kazam, Electreefi, Chargemod, Pulse Energy | OCPI roaming participants | candidate |
| IOCL / HPCL / BPCL | Public sector oil companies: data also reaches data.gov.in; ask for GODL release of locations | candidate |

## BEE data licence: what is known

- BEE publishes the list publicly, without login, as the Central Nodal Agency under the Ministry of Power's
  charging infrastructure guidelines, which require operators to share station data so the public can find
  chargers.
- India's National Data Sharing and Accessibility Policy (NDSAP) and the Government Open Data License - India
  (GODL) cover data released on data.gov.in. The BEE list is **not** on data.gov.in, and the BEE website's own
  copyright terms have not been confirmed.
- Before enabling the import on the production OCM service: ask BEE (or the Ministry of Power) to confirm reuse
  under GODL, or to publish the list on data.gov.in; record the answer here and on the `DataProvider` record.
  Until then `IsProductionReady` stays `false`.

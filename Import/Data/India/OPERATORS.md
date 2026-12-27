# India: operator coverage and data requests

How well each major Indian charging network is covered by the data in this folder, and how to get the rest.
Last reviewed: 2026-12-05 (BEE snapshot of 2026-02-17).

## Coverage

| Operator | In BEE snapshot as | Chargers in snapshot | Network size it claims (approx.) | Gap |
| --- | --- | ---: | --- | --- |
| Jio-bp pulse | `Reliance BP` | 3,635 | 7,000+ points at 1,100+ locations (Oct 2026) | moderate |
| Tata Power EZ Charge | `Tata Power` | 3,240 | largest private car network | moderate |
| Glida (formerly Fortum Charge & Drive) | `Fortum` | 174 | | small |
| ChargeZone (Tecso ChargeZone) | `Tesco charge zone` | 24 | ~13,500 stations incl. roaming partners | **large** |
| Statiq | absent | 0 | ~1,700+ public car points mapped by third parties | **missing** |
| Adani TotalEnergies E-Mobility | absent | 0 | | **missing** |
| Mahindra (Charge_IN) | absent | 0 | | **missing** |
| Kazam | `KAZAM` | 909 | | |
| Zeon Charging | `Zeon charging` | 76 | | |
| Ather Grid | `Ather` | 1,207 | | |
| Ola Electric | `OLA` | 330 | | |

The missing networks either do not report to BEE or report under another company's name (for example a host
site or oil company), so they cannot be added from government data.

## What is not an option

- **Google Maps / Places**: its terms prohibit copying, caching or redistributing place data outside Google's
  products. OCM redistributes everything it holds, so this data must never be imported, even "just the
  coordinates".
- **PlugShare** (and similar commercial aggregators such as Chargeprice or in-car map providers): the data is
  proprietary and licensed commercially; their terms prohibit scraping and reuse.
- **Scraping operator apps or websites**: same problem. A public locator is not a licence to republish.
- **OpenStreetMap**: ODbL share-alike is not compatible with how OCM licenses its data, so OSM is not
  imported.

## How to get the missing data

1. **Direct agreement with each operator (best).** OCM's data sharing agreement flow (website: Profile > Data
   Sharing) lets an operator give OCM its OCPI `locations` endpoint and a token. Approved, it becomes an OCPI
   import with no code changes. The operators above already run OCPI for roaming, so this is little work for
   them.
2. **A roaming hub agreement.** Hubs such as ChargeIndia (OCPI hub, launch partners include Statiq and
   ChargeZone) and YoCharge connect many Indian networks. One agreement that allows open redistribution of
   location data would cover many operators at once. The hub's terms must say location data may be
   republished under an open licence.
3. **UEI / Unified Bharat e-Charge.** If the network's terms allow redistribution of discovery data, a
   Beckn-protocol importer would cover every participating operator (see SOURCES.md).
4. **Ask BEE to require complete reporting.** Operators are meant to report all public chargers to BEE; the
   gaps above are worth raising with BEE and the state nodal agencies.

Record each outcome in the table above and in SOURCES.md.

## Data request template

Send to the operator's partnerships / business development contact. Replace the bracketed parts.

> **Subject: Listing [Operator] chargers on Open Charge Map (open data)**
>
> Hello [Name],
>
> Open Charge Map (https://openchargemap.org) is the global open registry of EV charging locations, used by
> hundreds of apps, in-car systems, researchers and policy makers. We would like [Operator]'s public chargers
> to appear accurately, so that drivers using these services can find them.
>
> We can import your locations automatically from your existing OCPI 2.1.1/2.2.x `locations` endpoint. You
> would issue us a read-only token, and we refresh daily. We use location, connector, power, operator and
> opening-hours data only: no session, tariff or customer data unless you choose to share it.
>
> Because Open Charge Map publishes its data openly, we need your agreement that the location data may be
> redistributed with attribution to [Operator]. The agreement can be completed online at
> https://openchargemap.org (Profile > Data Sharing), or we can send a short written agreement.
>
> Your chargers listed on the national BEE register today: [n from the table above]. Your network:
> [claimed size]. An OCPI feed would close that gap and keep status current.
>
> Kind regards,
> [Your name], [role], Open Charge Map

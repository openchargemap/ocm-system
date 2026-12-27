#!/usr/bin/env python3
"""
Convert the Bureau of Energy Efficiency (BEE) list of public EV charging stations
(published as a PDF exported from Excel) into the normalised CSV read by
ImportProvider_IndiaBEE.

Usage:
    python3 -I bee_pdf_to_csv.py <input.pdf> <output.csv> [--as-of YYYY-MM-DD]

Source page: https://beeindia.gov.in/show_content.php?lang=1&level=2&ls_id=345&lid=67
Requires: pdfplumber (pip install pdfplumber)

The PDF is one table spread over ~1,100 pages, one row per charger. A few rows are
broken across a page boundary and appear as a fragment with no operator or coordinates
as well as complete. Rows without an operator name or valid coordinates (outside India)
are dropped and counted in the summary printed at the end, and written to
<output>.rejected.csv for review. Identical rows are kept: they are separate chargers of
the same kind at one station.
"""
import argparse
import csv
import hashlib
import re
import sys

import pdfplumber

COLUMNS = [
    "ref", "cpo_name", "govt_private", "state", "district", "city",
    "location", "latitude", "longitude", "connector", "charger_kw",
    "connector_kw", "connector_count", "data_as_of",
]

# India's bounding box (incl. Andaman & Nicobar, Lakshadweep), with a margin.
LAT_RANGE = (6.0, 37.5)
LNG_RANGE = (68.0, 98.0)


def clean(value):
    if value is None:
        return ""
    return re.sub(r"\s+", " ", value.replace("\n", " ")).strip()


def clean_name(value):
    """Operator names wrap inside narrow PDF cells mid-word ("Corporatio\nn", "CORPORAT\nION").
    Rejoin a short letters-only fragment that starts a new line onto a long word before it."""
    if value is None:
        return ""
    lines = [line.strip() for line in value.split("\n")]
    out = lines[0] if lines else ""
    for line in lines[1:]:
        first = line.split(" ")[0]
        last = out.split(" ")[-1] if out else ""
        same_case = (first.islower() and last[-1:].islower()) or (first.isupper() and last.isupper())
        if 1 <= len(first) <= 3 and first.isalpha() and len(last) >= 6 and last.isalpha() and same_case:
            out += line
        else:
            out += " " + line
    return re.sub(r"\s+", " ", out).strip()


def parse_float(value):
    try:
        return float(clean(value).replace(",", ""))
    except ValueError:
        return None


def make_ref(row):
    """Stable reference for a charger row: BEE publishes no IDs, so hash the identifying fields.
    Coordinates are rounded to ~1m so that re-exports with different precision keep the same ref."""
    key = "|".join([
        row["cpo_name"].lower(), row["location"].lower(),
        f"{float(row['latitude']):.5f}", f"{float(row['longitude']):.5f}",
        row["connector"].lower(), row["charger_kw"],
    ])
    return "BEE-" + hashlib.sha1(key.encode("utf-8")).hexdigest()[:12]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("pdf")
    ap.add_argument("csv")
    ap.add_argument("--as-of", default="", help="date the BEE list is reported as of (YYYY-MM-DD)")
    args = ap.parse_args()

    rejected = []
    stats = {"rows": 0, "kept": 0, "header": 0, "no_operator": 0, "bad_coords": 0, "repeated_charger": 0}
    seen_refs = {}
    out_rows = []

    with pdfplumber.open(args.pdf) as pdf:
        for page in pdf.pages:
            for table in page.extract_tables():
                for raw in table:
                    if not raw or len(raw) < 12:
                        continue
                    stats["rows"] += 1
                    cells = [clean(c) for c in raw[:12]]
                    cells[0] = clean_name(raw[0])
                    if cells[0].lower().startswith("cpo name"):
                        stats["header"] += 1
                        continue
                    if not cells[0]:
                        stats["no_operator"] += 1
                        rejected.append(["no_operator"] + cells)
                        continue
                    lat, lng = parse_float(cells[6]), parse_float(cells[7])
                    if lat is None or lng is None:
                        stats["bad_coords"] += 1
                        rejected.append(["bad_coords"] + cells)
                        continue
                    # some rows have latitude and longitude swapped
                    if LAT_RANGE[0] <= lng <= LAT_RANGE[1] and LNG_RANGE[0] <= lat <= LNG_RANGE[1]:
                        lat, lng = lng, lat
                    if not (LAT_RANGE[0] <= lat <= LAT_RANGE[1] and LNG_RANGE[0] <= lng <= LNG_RANGE[1]):
                        stats["bad_coords"] += 1
                        rejected.append(["bad_coords"] + cells)
                        continue

                    row = {
                        "cpo_name": cells[0],
                        "govt_private": cells[1],
                        "state": cells[2],
                        "district": cells[3],
                        "city": cells[4],
                        "location": cells[5],
                        "latitude": f"{lat:.6f}",
                        "longitude": f"{lng:.6f}",
                        "connector": cells[8],
                        "charger_kw": cells[9],
                        "connector_kw": cells[10],
                        "connector_count": cells[11] or "1",
                        "data_as_of": args.as_of,
                    }
                    # identical rows are separate chargers of the same kind at one station (the list has
                    # more charger rows than stations), so keep them all and number the repeats
                    ref = make_ref(row)
                    seen_refs[ref] = seen_refs.get(ref, 0) + 1
                    if seen_refs[ref] > 1:
                        stats["repeated_charger"] += 1
                        ref = f"{ref}-{seen_refs[ref]}"
                    row["ref"] = ref
                    out_rows.append(row)
                    stats["kept"] += 1
            # pdfplumber keeps every parsed page in memory; release it or a ~1,100 page file exhausts RAM
            page.close()

    with open(args.csv, "w", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=COLUMNS)
        writer.writeheader()
        writer.writerows(out_rows)

    with open(args.csv + ".rejected.csv", "w", newline="", encoding="utf-8") as f:
        writer = csv.writer(f)
        writer.writerow(["reason", "cpo_name", "govt_private", "state", "district", "city", "location",
                         "latitude", "longitude", "connector", "charger_kw", "connector_kw", "connector_count"])
        writer.writerows(rejected)

    for k, v in stats.items():
        print(f"{k}: {v}", file=sys.stderr)


if __name__ == "__main__":
    main()

---
name: refresh-india-data
description: Refresh the India public EV charging station snapshot from the Bureau of Energy Efficiency (BEE) list, re-run the conversion and report what changed. Use when asked to update Indian charger data or when BEE publishes a new list.
---

# Refresh India charging station data

1. Open the BEE e-mobility page
   (https://beeindia.gov.in/show_content.php?lang=1&level=2&ls_id=345&lid=67) and find the link to the
   national public charging station list (`EV_PCS_Data_<count>.pdf`). The file name changes with each release.
2. Download it to a scratch directory (not the repo). If `beeindia.gov.in` is blocked by the sandbox proxy,
   fetch it with a web-fetch/scrape tool that returns the original file.
3. Convert (needs `pip install pdfplumber`; takes ~10 minutes and ~100 MB RAM for ~1,100 pages):

   ```bash
   python3 -I Import/Data/India/tools/bee_pdf_to_csv.py <pdf> Import/Data/India/bee_public_charging_stations.csv --as-of <YYYY-MM-DD>
   python3 -I Import/Data/India/tools/summarise.py Import/Data/India/bee_public_charging_stations.csv > Import/Data/India/SUMMARY.md
   ```

   Use the PDF's creation date (printed by `pdfinfo`/pdfplumber metadata) for `--as-of` if the page gives none.
4. Check the summary for new operator names; add aliases for them to `OperatorAliases` in
   `Import/OCM.Import.Common/Providers/India/ImportProvider_IndiaBEE.cs` and new connector labels to
   `MapConnector`, then run `scripts/agent/test.sh India`.
5. Update the snapshot details (file name, date, counts) in `Import/Data/India/README.md` and commit the CSV,
   summary and README together.

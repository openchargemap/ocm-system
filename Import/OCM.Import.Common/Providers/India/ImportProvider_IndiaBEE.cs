using OCM.API.Common.Model;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace OCM.Import.Providers.India
{
    /// <summary>
    /// Imports India's national list of public EV charging stations, published by the Bureau of Energy Efficiency
    /// (BEE, Ministry of Power) as the Central Nodal Agency for public charging. The list covers every operator
    /// reporting to BEE (oil marketing companies, state utilities and private networks).
    ///
    /// BEE publishes the list as a PDF; Import/Data/India/tools/bee_pdf_to_csv.py converts it into the CSV read here.
    /// Each CSV row is one charger, so rows at the same site are grouped into one POI with several connections.
    /// See Import/Data/India/README.md.
    /// </summary>
    public class ImportProvider_IndiaBEE : BaseImportProvider, IImportProvider, IImportProviderWithUnmappedOperators
    {
        public const string PROVIDER_NAME = "beeindia.gov.in";
        public const string INDIA_ISO_CODE = "IN";

        /// <summary>
        /// Operator names as published by BEE, with the OCM operator titles they are known by. Names are compared
        /// after normalisation (see <see cref="NormaliseName"/>), so case, punctuation and suffixes such as
        /// "Pvt Ltd" do not matter. A BEE name which already matches an OCM operator title needs no entry.
        /// </summary>
        public static readonly Dictionary<string, string[]> OperatorAliases = new(StringComparer.OrdinalIgnoreCase)
        {
            { "IOCL", new[] { "Indian Oil", "Indian Oil Corporation", "IndianOil" } },
            { "HPCL", new[] { "Hindustan Petroleum", "Hindustan Petroleum Corporation", "HP" } },
            { "BPCL", new[] { "Bharat Petroleum", "Bharat Petroleum Corporation" } },
            { "Tata Power", new[] { "Tata Power EZ Charge", "Tata Power" } },
            { "Ather", new[] { "Ather Grid", "Ather Energy" } },
            { "Reliance BP", new[] { "Jio-bp pulse", "Jio-bp", "Reliance BP Mobility" } },
            { "Jio-bp", new[] { "Jio-bp pulse", "Jio bp", "Jio-bp" } },
            { "Jio bp", new[] { "Jio-bp pulse", "Jio-bp" } },
            { "EESL", new[] { "Energy Efficiency Services Limited", "EESL" } },
            { "NTPC", new[] { "NTPC", "NTPC Vidyut Vyapar Nigam" } },
            { "Statiq", new[] { "Statiq", "STATIQ" } },
            { "ChargeZone", new[] { "Chargezone", "Charge Zone" } },
            { "Charge Zone", new[] { "Chargezone", "Charge Zone" } },
            { "Zeon", new[] { "Zeon Charging", "Zeon" } },
            { "Zeon charging", new[] { "Zeon Charging", "Zeon" } },
            { "Tesco charge zone", new[] { "Chargezone", "Charge Zone", "Tecso ChargeZone" } },
            { "Tecso ChargeZone", new[] { "Chargezone", "Charge Zone", "Tecso ChargeZone" } },
            { "Adani", new[] { "Adani TotalEnergies E-Mobility", "Adani Total Gas", "Adani" } },
            { "Adani TotalEnergies", new[] { "Adani TotalEnergies E-Mobility", "Adani" } },
            { "ATEL", new[] { "Adani TotalEnergies E-Mobility", "Adani" } },
            { "Mahindra", new[] { "Mahindra Charge_IN", "Charge_IN", "Mahindra" } },
            { "Charge_IN", new[] { "Mahindra Charge_IN", "Charge_IN" } },
            { "Jio-bp pulse", new[] { "Jio-bp pulse", "Jio-bp" } },
            { "Tata Power EZ Charge", new[] { "Tata Power EZ Charge", "Tata Power" } },
            { "OLA", new[] { "Ola Electric", "Ola Hypercharger" } },
            { "Hero Vida", new[] { "Vida", "Hero MotoCorp" } },
            { "Magenta mobility", new[] { "ChargeGrid", "Magenta ChargeGrid", "Magenta" } },
            { "Sun mobility", new[] { "SUN Mobility" } },
            { "Blink", new[] { "Blink Charging", "Blink" } },
            { "BSES Yamuna", new[] { "BSES Yamuna Power", "BSES" } },
            { "PGCIL", new[] { "Power Grid Corporation of India", "POWERGRID" } },
            { "Hyundai", new[] { "Hyundai", "Hyundai Motor India" } },
            { "Exicom", new[] { "Exicom", "Exicom Tele-Systems" } },
            { "Blusmart", new[] { "BluSmart", "BluSmart Charge" } },
            { "Tech Mahindra", new[] { "Tech Mahindra" } },
            { "Bolt.Earth", new[] { "Bolt.Earth", "Bolt Earth", "Bolt" } },
            { "Kazam", new[] { "Kazam", "Kazam EV" } },
            { "Glida", new[] { "Glida", "Fortum Charge & Drive India", "Fortum" } },
            { "Fortum", new[] { "Glida", "Fortum Charge & Drive India", "Fortum" } },
            { "Electreefi", new[] { "Electreefi" } },
            { "Relux", new[] { "Relux Electric", "Relux" } },
            { "Magenta", new[] { "ChargeGrid", "Magenta ChargeGrid", "Magenta" } },
            { "MG Motor", new[] { "MG Motor India", "MG" } },
            { "Tata Motors", new[] { "Tata Motors" } },
            { "BESCOM", new[] { "Bangalore Electricity Supply Company", "BESCOM" } },
            { "KSEB", new[] { "Kerala State Electricity Board", "KSEB" } },
            { "MSEDCL", new[] { "Maharashtra State Electricity Distribution Company", "MSEDCL" } },
            { "CESL", new[] { "Convergence Energy Services Limited", "CESL" } },
            { "REIL", new[] { "Rajasthan Electronics & Instruments", "REIL" } },
            { "BHEL", new[] { "Bharat Heavy Electricals", "BHEL" } },
        };

        /// <summary>
        /// Explicit BEE operator name to OCM operator ID mappings, configured by an admin. These take precedence over
        /// <see cref="OperatorAliases"/> and are the way to map an operator whose OCM title is unrelated to its BEE name.
        /// </summary>
        public Dictionary<string, int> OperatorMappings
        {
            get => _operatorMappings;
            set => _operatorMappings = new Dictionary<string, int>(value ?? new Dictionary<string, int>(), StringComparer.OrdinalIgnoreCase);
        }

        private Dictionary<string, int> _operatorMappings = new(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, int> _unmappedOperators = new(StringComparer.OrdinalIgnoreCase);

        private static readonly Regex PinCodePattern = new(@"\b([1-9][0-9]{2}\s?[0-9]{3})\b\.?\s*$", RegexOptions.Compiled);

        /// <param name="dataProviderId">ID of the DataProvider record an admin created for this source</param>
        /// <param name="sourceUrl">http(s) URL or local path of the CSV produced by bee_pdf_to_csv.py</param>
        public ImportProvider_IndiaBEE(int dataProviderId, string sourceUrl = null)
        {
            ProviderName = PROVIDER_NAME;
            OutputNamePrefix = "bee-india";
            DataProviderID = dataProviderId;
            AutoRefreshURL = sourceUrl;
            IsAutoRefreshed = !string.IsNullOrEmpty(sourceUrl);

            // the licence for redistribution has to be confirmed before this is enabled, see Import/Data/India/SOURCES.md
            IsProductionReady = false;

            // the source has one row per charger; the same site can still appear under slightly different names
            MergeDuplicatePOIEquipment = true;

            // co-located networks (e.g. an oil company forecourt hosting a private network) are separate POIs
            AllowDuplicatePOIWithDifferentOperator = true;

            DataAttribution = "Public EV charging stations in India, Bureau of Energy Efficiency, Ministry of Power, Government of India";
        }

        public Dictionary<string, int> GetPostProcessingUnmappedOperators() => new(_unmappedOperators);

        /// <summary>
        /// Loads the CSV from an http(s) URL or, unlike the base implementation, from a local file path.
        /// </summary>
        public new async Task<bool> LoadInputFromURL(string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                return false;
            }

            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                return await base.LoadInputFromURL(url);
            }

            var path = uri?.IsFile == true ? uri.LocalPath : url;
            if (!File.Exists(path))
            {
                Log("Input file not found: " + path);
                return false;
            }

            InputData = await File.ReadAllTextAsync(path, Encoding.UTF8);
            return true;
        }

        public List<ChargePoint> Process(CoreReferenceData coreRefData)
        {
            ImportRefData = new CommonImportRefData(coreRefData);
            _unmappedOperators.Clear();

            var country = coreRefData.Countries?.FirstOrDefault(c => string.Equals(c.ISOCode, INDIA_ISO_CODE, StringComparison.OrdinalIgnoreCase));
            var operatorLookup = BuildOperatorLookup(coreRefData);
            var connectionTypes = new IndiaConnectionTypes(coreRefData);

            var rows = ParseRows(InputData);

            var output = new List<ChargePoint>();

            // one POI per site: same operator at the same coordinates (rounded to ~1m)
            foreach (var site in rows.GroupBy(r => SiteKey(r)))
            {
                var first = site.First();

                var poi = new ChargePoint
                {
                    DataProviderID = DataProviderID,
                    DataProvidersReference = SiteReference(site.Key),
                    SubmissionStatus = ImportRefData.SubmissionStatus_Imported,
                    SubmissionStatusTypeID = ImportRefData.SubmissionStatus_Imported.ID,
                    StatusTypeID = (int)StandardStatusTypes.Operational,
                    UsageTypeID = (int)StandardUsageTypes.Public,
                    DataQualityLevel = 2,
                    AddressInfo = BuildAddress(first, country),
                    Connections = new List<ConnectionInfo>(),
                    MetadataValues = new List<MetadataValue>()
                };

                poi.OperatorID = ResolveOperator(first.Operator, operatorLookup);

                // the release date is deliberately not stored on the POI: it would mark every POI as changed on
                // every refresh

                var hasLightEVCharger = false;

                // a combo charger is one row with several connectors; identical connectors at a site become
                // one connection with a quantity
                var connectors = site.SelectMany(ExpandConnectors).ToList();
                foreach (var equipment in connectors.GroupBy(c => (c.Label.ToLowerInvariant(), c.PowerKW)))
                {
                    var item = equipment.First();
                    var mapped = connectionTypes.Map(item.Label);

                    var connection = new ConnectionInfo
                    {
                        ConnectionTypeID = mapped.ConnectionTypeID,
                        CurrentTypeID = mapped.CurrentType == StandardCurrentTypes.SinglePhaseAC && item.PowerKW > 7.5
                            ? (int)StandardCurrentTypes.ThreePhaseAC
                            : (int)mapped.CurrentType,
                        PowerKW = item.PowerKW,
                        LevelID = GetLevel(mapped, item.PowerKW),
                        Quantity = equipment.Sum(c => c.Quantity),
                        StatusTypeID = (int)StandardStatusTypes.Operational,
                        Comments = mapped.ConnectionTypeID == (int)StandardConnectionTypes.Unknown || mapped.IsLightEV ? item.Label : null
                    };

                    hasLightEVCharger |= mapped.IsLightEV;
                    poi.Connections.Add(connection);
                }

                // each BEE row is one charger, which may have several connectors
                poi.NumberOfPoints = site.Count();

                if (hasLightEVCharger)
                {
                    poi.MetadataValues.Add(new MetadataValue { MetadataFieldID = (int)StandardMetadataFields.VehicleType, MetadataFieldOptionID = (int)StandardMetadataFieldOptions.Motorbike });
                }

                if (poi.Connections.Any(c => c.ConnectionTypeID != (int)StandardConnectionTypes.Unknown && !connectionTypes.IsLightEV(c.ConnectionTypeID)))
                {
                    poi.MetadataValues.Add(new MetadataValue { MetadataFieldID = (int)StandardMetadataFields.VehicleType, MetadataFieldOptionID = (int)StandardMetadataFieldOptions.Car });
                }

                output.Add(poi);
            }

            Log($"{rows.Count} chargers grouped into {output.Count} sites; {_unmappedOperators.Count} unmapped operator(s).");

            return output;
        }

        public class ConnectorItem
        {
            public string Label { get; set; }
            public double? PowerKW { get; set; }
            public int Quantity { get; set; }
        }

        /// <summary>
        /// Splits a row into its connectors. Most rows are one connector type with a count, but combo chargers are
        /// listed as e.g. "Combo (CCS-II + CHAdeMo + Type II)" with connector power "60+60+22".
        /// </summary>
        public static IEnumerable<ConnectorItem> ExpandConnectors(BEERow row)
        {
            var label = row.Connector ?? "";
            var powers = (row.ConnectorKWText ?? "")
                .Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(p => TryParseDouble(p, out var kw) ? kw : (double?)null)
                .Where(p => p.HasValue)
                .ToList();

            var combo = Regex.Match(label, @"^\s*combo\s*\((.*)\)\s*$", RegexOptions.IgnoreCase);
            if (!combo.Success)
            {
                yield return new ConnectorItem
                {
                    Label = label,
                    PowerKW = powers.Count == 1 ? powers[0] : row.ChargerKW,
                    Quantity = row.ConnectorCount
                };
                yield break;
            }

            var parts = combo.Groups[1].Value.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            for (var i = 0; i < parts.Length; i++)
            {
                double? power;
                if (powers.Count == parts.Length)
                {
                    power = powers[i];
                }
                else if (powers.Count == 1)
                {
                    power = powers[0];
                }
                else if (powers.Count > 1)
                {
                    // power list does not line up with the connector list: DC connectors get the highest value,
                    // AC ones the lowest
                    var isDc = Regex.IsMatch(parts[i], "ccs|chademo|dc|gb", RegexOptions.IgnoreCase);
                    power = isDc ? powers.Max() : powers.Min();
                }
                else
                {
                    power = null;
                }

                yield return new ConnectorItem { Label = parts[i], PowerKW = power, Quantity = 1 };
            }
        }

        private static int GetLevel(IndiaConnectionTypes.Mapping mapped, double? powerKW)
        {
            if (mapped.CurrentType == StandardCurrentTypes.DC && !mapped.IsLightEV)
            {
                return 3;
            }

            return powerKW.HasValue && powerKW <= 2.0 ? 1 : 2;
        }

        private AddressInfo BuildAddress(BEERow row, Country country)
        {
            var address = new AddressInfo
            {
                Title = MakeTitle(row),
                AddressLine1 = row.Location,
                Town = !string.IsNullOrEmpty(row.City) ? row.City : row.District,
                StateOrProvince = NormaliseState(row.State),
                Latitude = row.Latitude,
                Longitude = row.Longitude
            };

            var pin = PinCodePattern.Match(row.Location ?? "");
            if (pin.Success)
            {
                address.Postcode = pin.Groups[1].Value.Replace(" ", "");
            }

            if (country != null)
            {
                address.CountryID = country.ID;
                address.Country = country;
            }

            return address;
        }

        /// <summary>
        /// BEE's "location" is a free text address, often very long. Use its first part as the title, prefixed with
        /// the operator, so sites are recognisable in lists and dedupe has a meaningful title to compare.
        /// </summary>
        public static string MakeTitle(BEERow row)
        {
            var location = row.Location ?? "";
            var firstPart = location.Split(',').Select(p => p.Trim()).FirstOrDefault(p => p.Length > 3 && !Regex.IsMatch(p, @"^[\d\s/\-.]+$")) ?? location;

            if (firstPart.Length > 80)
            {
                firstPart = firstPart.Substring(0, 80).TrimEnd() + "…";
            }

            if (string.IsNullOrWhiteSpace(firstPart))
            {
                firstPart = row.City;
            }

            var op = row.Operator?.Trim();
            if (!string.IsNullOrEmpty(op) && !firstPart.StartsWith(op, StringComparison.OrdinalIgnoreCase))
            {
                return op + " - " + firstPart;
            }

            return firstPart;
        }

        private static string NormaliseState(string state)
        {
            if (string.IsNullOrEmpty(state)) return state;
            return state.Replace("&amp;", "&").Replace(" & ", " and ");
        }

        #region operators

        public static string NormaliseName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";

            var n = name.ToLowerInvariant().Replace("&amp;", "&");
            n = Regex.Replace(n, @"\b(pvt|private|ltd|limited|llp|inc|corporation|corp|co|company|india|indian)\b", " ");
            n = Regex.Replace(n, @"[^a-z0-9]", "");
            return n;
        }

        private static Dictionary<string, int> BuildOperatorLookup(CoreReferenceData coreRefData)
        {
            var lookup = new Dictionary<string, int>();
            foreach (var op in coreRefData.Operators ?? new List<OperatorInfo>())
            {
                if (op.ID == (int)StandardOperators.UnknownOperator) continue;

                // "Hindustan Petroleum (HPCL)" is found by its full title, by "Hindustan Petroleum" and by "HPCL"
                var title = op.Title ?? "";
                var keys = new List<string> { title, Regex.Replace(title, @"\(.*?\)", " ") };
                keys.AddRange(Regex.Matches(title, @"\((.*?)\)").Select(m => m.Groups[1].Value));

                foreach (var key in keys.Select(NormaliseName))
                {
                    if (key.Length > 1 && !lookup.ContainsKey(key))
                    {
                        lookup[key] = op.ID;
                    }
                }
            }
            return lookup;
        }

        private int? ResolveOperator(string beeOperator, Dictionary<string, int> lookup)
        {
            if (string.IsNullOrWhiteSpace(beeOperator))
            {
                return (int)StandardOperators.UnknownOperator;
            }

            if (OperatorMappings.TryGetValue(beeOperator.Trim(), out var mappedId))
            {
                return mappedId;
            }

            var candidates = new List<string> { beeOperator };
            if (OperatorAliases.TryGetValue(beeOperator.Trim(), out var aliases))
            {
                candidates.AddRange(aliases);
            }

            foreach (var candidate in candidates)
            {
                if (lookup.TryGetValue(NormaliseName(candidate), out var id))
                {
                    return id;
                }
            }

            _unmappedOperators[beeOperator.Trim()] = _unmappedOperators.TryGetValue(beeOperator.Trim(), out var count) ? count + 1 : 1;
            return (int)StandardOperators.UnknownOperator;
        }

        #endregion

        #region site identity

        private static string SiteKey(BEERow row)
        {
            return string.Join("|",
                NormaliseName(row.Operator),
                row.Latitude.ToString("F5", CultureInfo.InvariantCulture),
                row.Longitude.ToString("F5", CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// BEE publishes no identifiers, so the reference is derived from the operator and location, which do not
        /// change between releases. It must stay stable or each import would add the site again.
        /// </summary>
        public static string SiteReference(string siteKey)
        {
            var hash = SHA1.HashData(Encoding.UTF8.GetBytes(siteKey));
            return "BEE-" + Convert.ToHexString(hash).Substring(0, 12).ToLowerInvariant();
        }

        #endregion

        #region CSV

        public class BEERow
        {
            public string Operator { get; set; }
            public string GovtPrivate { get; set; }
            public string State { get; set; }
            public string District { get; set; }
            public string City { get; set; }
            public string Location { get; set; }
            public double Latitude { get; set; }
            public double Longitude { get; set; }
            public string Connector { get; set; }
            public double? ChargerKW { get; set; }
            public double? ConnectorKW => TryParseDouble(ConnectorKWText, out var kw) ? kw : null;

            /// <summary>
            /// Connector power as published: a number, or one per connector for combo chargers ("60+60+22").
            /// </summary>
            public string ConnectorKWText { get; set; }
            public int ConnectorCount { get; set; } = 1;
            public string DataAsOf { get; set; }
        }

        public List<BEERow> ParseRows(string csv)
        {
            var rows = new List<BEERow>();
            var records = ParseCsv(csv ?? "");
            if (records.Count == 0) return rows;

            var header = records[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
            int Col(string name) => header.IndexOf(name);
            string Get(List<string> r, string name) => Col(name) >= 0 && Col(name) < r.Count ? r[Col(name)].Trim() : null;

            foreach (var r in records.Skip(1))
            {
                if (!TryParseDouble(Get(r, "latitude"), out var lat) || !TryParseDouble(Get(r, "longitude"), out var lng))
                {
                    Log("Skipping row without coordinates: " + string.Join(",", r));
                    continue;
                }

                rows.Add(new BEERow
                {
                    Operator = Get(r, "cpo_name"),
                    GovtPrivate = Get(r, "govt_private"),
                    State = Get(r, "state"),
                    District = Get(r, "district"),
                    City = Get(r, "city"),
                    Location = Get(r, "location"),
                    Latitude = lat,
                    Longitude = lng,
                    Connector = Get(r, "connector") ?? "",
                    ChargerKW = TryParseDouble(Get(r, "charger_kw"), out var ckw) ? ckw : null,
                    ConnectorKWText = Get(r, "connector_kw"),
                    ConnectorCount = int.TryParse(Get(r, "connector_count"), out var count) && count > 0 ? count : 1,
                    DataAsOf = Get(r, "data_as_of")
                });
            }

            return rows;
        }

        private static bool TryParseDouble(string value, out double result)
        {
            return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result);
        }

        /// <summary>
        /// Minimal RFC 4180 reader: quoted fields may contain commas, quotes ("") and newlines.
        /// </summary>
        public static List<List<string>> ParseCsv(string text)
        {
            var records = new List<List<string>>();
            var record = new List<string>();
            var field = new StringBuilder();
            var inQuotes = false;

            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                        else inQuotes = false;
                    }
                    else field.Append(c);
                }
                else if (c == '"') inQuotes = true;
                else if (c == ',') { record.Add(field.ToString()); field.Clear(); }
                else if (c == '\r') { }
                else if (c == '\n')
                {
                    record.Add(field.ToString()); field.Clear();
                    if (record.Count > 1 || record[0].Length > 0) records.Add(record);
                    record = new List<string>();
                }
                else field.Append(c);
            }

            if (field.Length > 0 || record.Count > 0)
            {
                record.Add(field.ToString());
                records.Add(record);
            }

            return records;
        }

        #endregion
    }
}

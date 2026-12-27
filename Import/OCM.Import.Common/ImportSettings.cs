using System;
using System.Collections.Generic;

namespace OCM.Import
{
    public class ImportSettings
    {
        public string MasterAPIBaseUrl { get; set; } = "https://api-01.openchargemap.io/v3";
        public int ImportRunFrequencyMinutes { get; set; } = 24 * 60;
        public string ImportUserAPIKey { get; set; }

        public string TempFolderPath { get; set; }
        public string GeolocationShapefilePath { get; set; }
        public string ImportUserAgent { get; set; } = "OCM.Import";
        public List<string> EnabledImports { get; set; } = new List<string>();

        public Dictionary<string, string> ApiKeys { get; set; } = new Dictionary<string, string>();

        public string KeyVaultUri { get; set; }
        public string KeyVaultTenantId { get; set; }
        public string KeyVaultClientId { get; set; }
        public string KeyVaultSecret { get; set; }

        /// <summary>
        /// Path to the JSON configuration file for OCPI providers.
        /// If specified, providers will be loaded from this configuration file.
        /// </summary>
        public string OCPIProvidersConfigPath { get; set; }

        /// <summary>
        /// India BEE public charging station import. Not registered unless DataProviderId is set.
        /// </summary>
        public IndiaBEEImportSettings IndiaBEE { get; set; }
    }

    public class IndiaBEEImportSettings
    {
        /// <summary>
        /// ID of the DataProvider record created for the Bureau of Energy Efficiency source.
        /// </summary>
        public int? DataProviderId { get; set; }

        /// <summary>
        /// http(s) URL or local path of the CSV made by Import/Data/India/tools/bee_pdf_to_csv.py
        /// (e.g. the raw URL of Import/Data/India/bee_public_charging_stations.csv).
        /// </summary>
        public string SourceUrl { get; set; }

        /// <summary>
        /// Set only once redistribution of the BEE data is confirmed, see Import/Data/India/SOURCES.md.
        /// </summary>
        public bool IsProductionReady { get; set; } = false;

        /// <summary>
        /// BEE operator name to OCM operator ID, for operators not matched by name.
        /// </summary>
        public Dictionary<string, int> OperatorMappings { get; set; } = new Dictionary<string, int>();
    }

    public class ImportStatus
    {
        public string LastImportedProvider { get; set; }
        public DateTime? DateLastImport { get; set; }
        public string LastImportStatus { get; set; }
        public double ProcessingTimeSeconds { get; set; } = 0;
    }
}

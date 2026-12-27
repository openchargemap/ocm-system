using System;
using System.IO;
using System.Linq;
using System.Reflection;
using OCM.API.Common.Model;
using OCM.Import.Providers.India;
using Xunit;

namespace OCM.API.Tests.ImportTests
{
    /// <summary>
    /// Runs the India BEE importer over the full committed snapshot (Import/Data/India/bee_public_charging_stations.csv)
    /// so that a refreshed snapshot with new connector labels or broken rows fails here rather than in a live import.
    /// </summary>
    public class ImportProviderIndiaBEESnapshotTests
    {
        private static string FindSnapshot()
        {
            var dir = new DirectoryInfo(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location));
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "OCM.Net.sln")))
            {
                dir = dir.Parent;
            }
            return dir == null ? null : Path.Combine(dir.FullName, "Import", "Data", "India", "bee_public_charging_stations.csv");
        }

        [Fact]
        public void Snapshot_ConvertsCompletelyWithKnownConnectorLabels()
        {
            var path = FindSnapshot();
            Assert.True(path != null && File.Exists(path), "India snapshot not found: " + path);

            var csv = File.ReadAllText(path);
            var provider = new ImportProvider_IndiaBEE(9999) { InputData = csv };
            var sourceRows = provider.ParseRows(csv);
            var refData = new CoreReferenceData
            {
                SubmissionStatusTypes = [new SubmissionStatusType { ID = 100 }, new SubmissionStatusType { ID = 1001 }],
                StatusTypes = [new StatusType { ID = 0 }, new StatusType { ID = 50 }, new StatusType { ID = 100 }, new StatusType { ID = 150 }],
                UsageTypes = [new UsageType { ID = 1 }, new UsageType { ID = 2 }, new UsageType { ID = 4 }, new UsageType { ID = 5 }, new UsageType { ID = 7 }],
                Operators = [new OperatorInfo { ID = 1, Title = "Unknown" }],
                ChargerTypes = [new ChargerType { ID = 1 }, new ChargerType { ID = 2 }, new ChargerType { ID = 3 }],
                ConnectionTypes = [new ConnectionType { ID = 0 }, new ConnectionType { ID = 1 }, new ConnectionType { ID = 2 }, new ConnectionType { ID = 25 }, new ConnectionType { ID = 34, Title = "Blue Commando (2P+E)" }],
                Countries = [new Country { ID = 100, ISOCode = "IN", Title = "India" }]
            };

            var pois = provider.Process(refData);

            Assert.True(sourceRows.Count > 30000, $"expected the full BEE list, got {sourceRows.Count} rows");

            // every charger row ends up in exactly one site
            Assert.Equal(sourceRows.Count, pois.Sum(p => p.NumberOfPoints));
            Assert.Equal(pois.Count, pois.Select(p => p.DataProvidersReference).Distinct().Count());

            Assert.All(pois, p =>
            {
                Assert.InRange(p.AddressInfo.Latitude, 6.0, 37.5);
                Assert.InRange(p.AddressInfo.Longitude, 68.0, 98.0);
                Assert.False(string.IsNullOrWhiteSpace(p.AddressInfo.Title));
                Assert.NotEmpty(p.Connections);
            });

            // connectors left Unknown must be light EV connectors (no OCM type in this reference data) - anything
            // else is a new BEE label that IndiaConnectionTypes.Map needs to learn
            var types = new IndiaConnectionTypes(refData);
            var unknownLabels = pois.SelectMany(p => p.Connections)
                .Where(c => c.ConnectionTypeID == (int)StandardConnectionTypes.Unknown)
                .Select(c => c.Comments)
                .Distinct()
                .Where(label => !types.Map(label).IsLightEV)
                .ToList();
            Assert.True(unknownLabels.Count == 0, "Unmapped connector labels: " + string.Join("; ", unknownLabels));
        }
    }
}

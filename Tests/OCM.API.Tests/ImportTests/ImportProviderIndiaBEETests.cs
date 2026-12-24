using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using OCM.API.Common.Model;
using OCM.Import.Providers.India;
using Xunit;

namespace OCM.API.Tests.ImportTests
{
    public class ImportProviderIndiaBEETests
    {
        private const int TestDataProviderId = 9999;
        private const int IndiaCountryId = 100;
        private const int IndianOilOperatorId = 5001;
        private const int TataPowerOperatorId = 5002;
        private const int HPCLOperatorId = 5003;
        private const int AtherOperatorId = 5004;
        private const int JioBpOperatorId = 5005;
        private const int BlueCommandoConnectionTypeId = 34;

        private static string AssetPath => Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "Assets", "india_bee_public_charging_stations.csv");

        private static List<ChargePoint> ProcessFixture(ImportProvider_IndiaBEE provider = null)
        {
            provider ??= new ImportProvider_IndiaBEE(TestDataProviderId);
            provider.InputData = File.ReadAllText(AssetPath);
            return provider.Process(CreateCoreReferenceData());
        }

        [Fact]
        public void Constructor_IsNotProductionReadyAndOnlyAutoRefreshesWithASource()
        {
            var withoutSource = new ImportProvider_IndiaBEE(TestDataProviderId);
            Assert.Equal("beeindia.gov.in", withoutSource.GetProviderName());
            Assert.Equal(TestDataProviderId, withoutSource.GetProviderID());
            Assert.False(withoutSource.IsProductionReady);
            Assert.False(withoutSource.IsAutoRefreshed);

            var withSource = new ImportProvider_IndiaBEE(TestDataProviderId, "https://example.org/bee.csv");
            Assert.True(withSource.IsAutoRefreshed);
            Assert.Equal("https://example.org/bee.csv", withSource.AutoRefreshURL);
        }

        [Fact]
        public void Process_GroupsChargersIntoSitesAndSkipsRowsWithoutCoordinates()
        {
            var results = ProcessFixture();

            // 11 rows: 3 at the same HPCL site, 2 at the same Jio-bp site, 1 without coordinates
            Assert.Equal(7, results.Count);
            Assert.All(results, p =>
            {
                Assert.Equal(TestDataProviderId, p.DataProviderID);
                Assert.Equal(IndiaCountryId, p.AddressInfo.CountryID);
                Assert.Equal((int)StandardStatusTypes.Operational, p.StatusTypeID);
                Assert.Equal((int)StandardUsageTypes.Public, p.UsageTypeID);
                Assert.Equal(100, p.SubmissionStatus.ID);
                Assert.StartsWith("BEE-", p.DataProvidersReference);
            });
            Assert.Equal(results.Count, results.Select(r => r.DataProvidersReference).Distinct().Count());
        }

        [Fact]
        public void Process_ReferencesAreStableBetweenRuns()
        {
            var first = ProcessFixture().Select(p => p.DataProvidersReference).OrderBy(r => r);
            var second = ProcessFixture().Select(p => p.DataProvidersReference).OrderBy(r => r);
            Assert.Equal(first, second);
        }

        [Fact]
        public void Process_MergesIdenticalChargersAndKeepsDifferentOnesSeparate()
        {
            var hpcl = Assert.Single(ProcessFixture(), p => p.OperatorID == HPCLOperatorId);

            Assert.Equal("HPCL - Future Petroleum", hpcl.AddressInfo.Title);
            Assert.Equal(2, hpcl.Connections.Count);

            var ccs = Assert.Single(hpcl.Connections, c => c.ConnectionTypeID == (int)StandardConnectionTypes.CCSComboType2);
            Assert.Equal(2, ccs.Quantity);
            Assert.Equal(30, ccs.PowerKW);
            Assert.Equal(3, ccs.LevelID);
            Assert.Equal((int)StandardCurrentTypes.DC, ccs.CurrentTypeID);

            // Bharat AC-001: three 3.3kW single phase IEC 60309 outlets
            var bharatAc = Assert.Single(hpcl.Connections, c => c.ConnectionTypeID == BlueCommandoConnectionTypeId);
            Assert.Equal(3, bharatAc.Quantity);
            Assert.Equal(3.3, bharatAc.PowerKW);
            Assert.Equal(2, bharatAc.LevelID);
            Assert.Equal((int)StandardCurrentTypes.SinglePhaseAC, bharatAc.CurrentTypeID);

            Assert.Equal(3, hpcl.NumberOfPoints); // chargers (rows), not connectors
        }

        [Fact]
        public void Process_SplitsComboChargersIntoConnectors()
        {
            var site = Assert.Single(ProcessFixture(), p => p.OperatorID == JioBpOperatorId);

            Assert.Equal(2, site.NumberOfPoints);
            Assert.Equal(5, site.Connections.Count);
            Assert.Contains(site.Connections, c => c.ConnectionTypeID == (int)StandardConnectionTypes.CCSComboType2 && c.PowerKW == 60 && c.Quantity == 1);
            Assert.Contains(site.Connections, c => c.ConnectionTypeID == (int)StandardConnectionTypes.CHAdeMO && c.PowerKW == 60 && c.Quantity == 1);
            Assert.Contains(site.Connections, c => c.ConnectionTypeID == (int)StandardConnectionTypes.MennekesType2 && c.PowerKW == 22 && c.Quantity == 1
                && c.CurrentTypeID == (int)StandardCurrentTypes.ThreePhaseAC);
            Assert.Contains(site.Connections, c => c.ConnectionTypeID == (int)StandardConnectionTypes.CCSComboType2 && c.PowerKW == 50 && c.Quantity == 1);
            Assert.Contains(site.Connections, c => c.ConnectionTypeID == (int)StandardConnectionTypes.CHAdeMO && c.PowerKW == 50 && c.Quantity == 1);
        }

        [Theory]
        [InlineData("Combo (CCS-II+Type-II)", "30+30+22", "CCS-II:30|Type-II:22")]
        [InlineData("Combo ( Bharat AC-001 + Type-II AC)", "3.3+7.4", "Bharat AC-001:3.3|Type-II AC:7.4")]
        [InlineData("Combo (CCS-II+CHAdeMO)", "25", "CCS-II:25|CHAdeMO:25")]
        [InlineData("CCS-II", "30", "CCS-II:30")]
        public void ExpandConnectors_SplitsComboLabelsAndPower(string label, string power, string expected)
        {
            var row = new ImportProvider_IndiaBEE.BEERow { Connector = label, ConnectorKWText = power, ConnectorCount = 1 };
            var items = ImportProvider_IndiaBEE.ExpandConnectors(row).Select(i => $"{i.Label}:{i.PowerKW?.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
            Assert.Equal(expected, string.Join("|", items));
        }

        [Fact]
        public void Process_MapsAddressFields()
        {
            var tata = Assert.Single(ProcessFixture(), p => p.OperatorID == TataPowerOperatorId);

            Assert.Equal("Tata Power - Gennext Motors", tata.AddressInfo.Title);
            Assert.Equal("744103", tata.AddressInfo.Postcode);
            Assert.Equal("Port Blair", tata.AddressInfo.Town);
            Assert.Equal("Andaman and Nicobar", tata.AddressInfo.StateOrProvince);
            Assert.Equal(11.630305, tata.AddressInfo.Latitude);
            Assert.Equal(92.724835, tata.AddressInfo.Longitude);
            Assert.Null(tata.GeneralComments);
        }

        [Fact]
        public void Process_MapsLightEVConnectorsAsUnknownWithLabelAndTwoWheelerMetadata()
        {
            var ather = Assert.Single(ProcessFixture(), p => p.OperatorID == AtherOperatorId);

            var connection = Assert.Single(ather.Connections);
            Assert.Equal((int)StandardConnectionTypes.Unknown, connection.ConnectionTypeID);
            Assert.Equal("LEV DC Charge Point (IS-17017-2-7)", connection.Comments);
            Assert.Equal(2, connection.LevelID);
            Assert.Contains(ather.MetadataValues, m => m.MetadataFieldOptionID == (int)StandardMetadataFieldOptions.Motorbike);
            Assert.DoesNotContain(ather.MetadataValues, m => m.MetadataFieldOptionID == (int)StandardMetadataFieldOptions.Car);
        }

        [Fact]
        public void Process_MapsBharatDCAndQuotedCsvFields()
        {
            var site = Assert.Single(ProcessFixture(), p => p.AddressInfo.Postcode == "110001");

            Assert.Equal("12, Some Road, \"Block A\", New Delhi 110001", site.AddressInfo.AddressLine1);
            Assert.Equal("Example Charge Co - Some Road", site.AddressInfo.Title);
            var connection = Assert.Single(site.Connections);
            Assert.Equal((int)StandardConnectionTypes.GB_T_DC, connection.ConnectionTypeID);
            Assert.Equal(3, connection.LevelID);
        }

        [Fact]
        public void Process_ResolvesOperatorsByAliasAndReportsUnmapped()
        {
            var provider = new ImportProvider_IndiaBEE(TestDataProviderId);
            var results = ProcessFixture(provider);

            // "IOCL" maps by alias to "Indian Oil Corporation Ltd"
            Assert.Equal(2, results.Count(p => p.OperatorID == IndianOilOperatorId));

            var unmapped = provider.GetPostProcessingUnmappedOperators();
            Assert.Equal(new[] { "Example Charge Co" }, unmapped.Keys);
            Assert.Single(results, p => p.OperatorID == (int)StandardOperators.UnknownOperator);
        }

        [Fact]
        public void Process_ConfiguredOperatorMappingTakesPrecedence()
        {
            var provider = new ImportProvider_IndiaBEE(TestDataProviderId)
            {
                OperatorMappings = new Dictionary<string, int> { { "example charge co", 6000 } }
            };

            var results = ProcessFixture(provider);

            Assert.Single(results, p => p.OperatorID == 6000);
            Assert.Empty(provider.GetPostProcessingUnmappedOperators());
        }

        [Fact]
        public async Task LoadInputFromURL_ReadsLocalFile()
        {
            var provider = new ImportProvider_IndiaBEE(TestDataProviderId);

            Assert.True(await provider.LoadInputFromURL(AssetPath));
            Assert.StartsWith("ref,cpo_name", provider.InputData);
            Assert.False(await provider.LoadInputFromURL(Path.Combine(Path.GetTempPath(), "missing-bee.csv")));
        }

        [Theory]
        [InlineData("CCS-II", (int)StandardConnectionTypes.CCSComboType2)]
        [InlineData("CCS 2", (int)StandardConnectionTypes.CCSComboType2)]
        [InlineData("CHAdeMO", (int)StandardConnectionTypes.CHAdeMO)]
        [InlineData("Type-II AC", (int)StandardConnectionTypes.MennekesType2)]
        [InlineData("Type 2", (int)StandardConnectionTypes.MennekesType2)]
        [InlineData("Type-I", (int)StandardConnectionTypes.J1772)]
        [InlineData("Bharat AC-001", BlueCommandoConnectionTypeId)]
        [InlineData("Bharat DC-001", (int)StandardConnectionTypes.GB_T_DC)]
        [InlineData("GB/T", (int)StandardConnectionTypes.GB_T_DC)]
        [InlineData("LEV AC Charge point", (int)StandardConnectionTypes.Unknown)]
        [InlineData("Something new", (int)StandardConnectionTypes.Unknown)]
        public void ConnectionTypes_MapIndianLabels(string label, int expectedConnectionTypeId)
        {
            var types = new IndiaConnectionTypes(CreateCoreReferenceData());
            Assert.Equal(expectedConnectionTypeId, types.Map(label).ConnectionTypeID);
        }

        [Fact]
        public void ParseCsv_HandlesQuotesCommasAndNewlines()
        {
            var records = ImportProvider_IndiaBEE.ParseCsv("a,b\r\n\"x, \"\"y\"\"\",\"line1\nline2\"\r\n");
            Assert.Equal(2, records.Count);
            Assert.Equal(new[] { "x, \"y\"", "line1\nline2" }, records[1]);
        }

        private static CoreReferenceData CreateCoreReferenceData()
        {
            return new CoreReferenceData
            {
                SubmissionStatusTypes =
                [
                    new SubmissionStatusType { ID = 100, Title = "Imported and Published" },
                    new SubmissionStatusType { ID = 1001, Title = "Delisted Duplicate" }
                ],
                StatusTypes =
                [
                    new StatusType { ID = 0, Title = "Unknown" },
                    new StatusType { ID = 50, Title = "Operational" },
                    new StatusType { ID = 100, Title = "Not Operational" },
                    new StatusType { ID = 150, Title = "Planned For Future Date" }
                ],
                UsageTypes =
                [
                    new UsageType { ID = 1, Title = "Public" },
                    new UsageType { ID = 2, Title = "Private" },
                    new UsageType { ID = 4, Title = "Public - Membership Required" },
                    new UsageType { ID = 5, Title = "Public - Pay At Location" },
                    new UsageType { ID = 7, Title = "Public - Notice Required" }
                ],
                Operators =
                [
                    new OperatorInfo { ID = 1, Title = "(Unknown Operator)" },
                    new OperatorInfo { ID = IndianOilOperatorId, Title = "Indian Oil Corporation Ltd" },
                    new OperatorInfo { ID = TataPowerOperatorId, Title = "Tata Power EZ Charge" },
                    new OperatorInfo { ID = HPCLOperatorId, Title = "Hindustan Petroleum (HPCL)" },
                    new OperatorInfo { ID = AtherOperatorId, Title = "Ather Grid" },
                    new OperatorInfo { ID = JioBpOperatorId, Title = "Jio-bp pulse" }
                ],
                ChargerTypes =
                [
                    new ChargerType { ID = 1, Title = "Level 1" },
                    new ChargerType { ID = 2, Title = "Level 2" },
                    new ChargerType { ID = 3, Title = "Level 3" }
                ],
                ConnectionTypes =
                [
                    new ConnectionType { ID = 0, Title = "Unknown" },
                    new ConnectionType { ID = 1, Title = "Type 1 (J1772)" },
                    new ConnectionType { ID = 2, Title = "CHAdeMO" },
                    new ConnectionType { ID = 25, Title = "Type 2 (Socket Only)" },
                    new ConnectionType { ID = 33, Title = "CCS (Type 2)" },
                    new ConnectionType { ID = BlueCommandoConnectionTypeId, Title = "Blue Commando (2P+E)" },
                    new ConnectionType { ID = 1040, Title = "GB-T DC - GB/T 20234.3" }
                ],
                Countries =
                [
                    new Country { ID = 1, ISOCode = "GB", Title = "United Kingdom" },
                    new Country { ID = IndiaCountryId, ISOCode = "IN", Title = "India" }
                ]
            };
        }
    }
}

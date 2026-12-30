using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using OCM.API.Common;
using OCM.API.Common.Model;
using OCM.API.Common.Model.OCPI;
using OCM.Model.OCPI;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace OCM.API.Tests
{
    /// <summary>
    /// Unit tests for the OCPI Location.parking_type field on POIs and the parkingtype search filter
    /// </summary>
    public class ParkingTypeTests
    {
        private static ChargePoint GetValidChargePoint()
        {
            return new ChargePoint
            {
                AddressInfo = new AddressInfo
                {
                    Title = "Test Location",
                    AddressLine1 = "1 Test Street",
                    CountryID = 1,
                    Latitude = 1,
                    Longitude = 2
                },
                Connections = new List<ConnectionInfo>
                {
                    new ConnectionInfo { ConnectionTypeID = (int)StandardConnectionTypes.Unknown }
                }
            };
        }

        private static List<int> GetFilteredIDs(string[] parkingTypes)
        {
            var values = new[] { "PARKING_LOT", "ON_STREET", null };

            var poiList = values.Select((value, index) => new Core.Data.ChargePoint
            {
                Id = index + 1,
                SubmissionStatusTypeId = (int)StandardSubmissionStatusTypes.Submitted_Published,
                AddressInfo = new Core.Data.AddressInfo(),
                ParkingType = value
            }).ToList();

            return POIManager.ApplyQueryFilters(new APIRequestParams { ParkingTypes = parkingTypes }, poiList.AsQueryable()).Select(p => p.Id).ToList();
        }

        [Theory]
        [InlineData("parking_lot", "PARKING_LOT")]
        [InlineData(" ON_STREET ", "ON_STREET")]
        [InlineData("", null)]
        [InlineData(null, null)]
        public void ParkingTypeValuesAreNormalised(string value, string expected)
        {
            Assert.True(LocationParkingTypes.TryNormalize(value, out var normalized));
            Assert.Equal(expected, normalized);
        }

        [Theory]
        [InlineData("ROOFTOP")]
        [InlineData("4")]
        [InlineData("UNDERWATER_GARAGE")]
        public void UnknownParkingTypesAreRejected(string value)
        {
            Assert.False(LocationParkingTypes.TryNormalize(value, out _));
        }

        [Fact]
        public void ParkingTypeIsPreservedByDataModelConversionAndCopy()
        {
            var data = new Core.Data.ChargePoint { ParkingType = LocationParkingTypes.ParkingLot };

            var poi = Common.Model.Extensions.ChargePoint.FromDataModel(data, false, false, false, false, null);
            Assert.Equal(LocationParkingTypes.ParkingLot, poi.ParkingType);

            var copy = new ChargePoint(poi);
            Assert.Equal(LocationParkingTypes.ParkingLot, copy.ParkingType);
        }

        [Fact]
        public void ParkingTypeIsSerializedAsOcpiValue()
        {
            var cp = new ChargePoint { ParkingType = LocationParkingTypes.ParkingLot };

            var systemTextJson = System.Text.Json.JsonSerializer.Serialize(cp);
            Assert.Contains("\"ParkingType\":\"PARKING_LOT\"", systemTextJson);

            var newtonsoftJson = Newtonsoft.Json.JsonConvert.SerializeObject(cp);
            Assert.Contains("\"ParkingType\":\"PARKING_LOT\"", newtonsoftJson);
        }

        [Fact]
        public void UnknownParkingTypeIsRejectedByValidation()
        {
            var cp = GetValidChargePoint();
            cp.ParkingType = "ROOFTOP";

            var result = POIManager.IsValid(cp);

            Assert.False(result.IsValid);
            Assert.Contains("Parking Type", result.Message);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("PARKING_GARAGE")]
        [InlineData("parking_lot")]
        public void KnownOrUnsetParkingTypePassesValidation(string value)
        {
            var cp = GetValidChargePoint();
            cp.ParkingType = value;

            Assert.True(POIManager.IsValid(cp).IsValid);
        }

        [Fact]
        public void ParkingTypeFilterExcludesUnknown()
        {
            Assert.Equal(new[] { 1 }, GetFilteredIDs(new[] { "PARKING_LOT" }));
            Assert.Equal(new[] { 1, 2 }, GetFilteredIDs(new[] { "PARKING_LOT", "ON_STREET" }));
            Assert.Empty(GetFilteredIDs(new[] { "PARKING_GARAGE" }));
        }

        [Fact]
        public void ParkingTypeFilterIsAppliedToMirrorQuery()
        {
            var filter = Core.Data.CacheProviderMongoDB.BuildQueryFilter(new APIRequestParams { ParkingTypes = new[] { "PARKING_LOT" } });
            var query = filter.Render(new RenderArgs<Core.Data.POIMongoDB>(BsonSerializer.LookupSerializer<Core.Data.POIMongoDB>(), BsonSerializer.SerializerRegistry));

            Assert.Contains("\"ParkingType\"", query.ToString());
            Assert.Contains("PARKING_LOT", query.ToString());
        }

        [Theory]
        [InlineData("parking_lot", new[] { "PARKING_LOT" })]
        [InlineData("parking_lot, on_street", new[] { "PARKING_LOT", "ON_STREET" })]
        [InlineData("PARKING_LOT,bogus", new[] { "PARKING_LOT" })]
        public void ParkingTypeParameterIsParsed(string value, string[] expected)
        {
            var filter = new APIRequestParams();
            filter.ParseParameters(filter, new NullSafeDictionary<string, string> { { "parkingtype", value } });

            Assert.Equal(expected, filter.ParkingTypes);
        }

        [Fact]
        public void UnknownParkingTypeParameterIsIgnored()
        {
            var filter = new APIRequestParams();
            filter.ParseParameters(filter, new NullSafeDictionary<string, string> { { "parkingtype", "ROOFTOP" } });

            Assert.Null(filter.ParkingTypes);
        }

        [Fact]
        public void ParkingTypeIsMappedFromOcpiLocation()
        {
            var location = new Location
            {
                Id = "LOC-1",
                Name = "Test Location",
                Address = "1 Test Street",
                Publish = true,
                Coordinates = new GeoLocation { Latitude = "1", Longitude = "2" },
                Parking_type = LocationParking_type.PARKING_GARAGE
            };

            var adapter = new OCPIDataAdapter(new CoreReferenceData { Countries = new List<Country>() });
            var poi = adapter.FromOCPI(new[] { location }, 1).Single();

            Assert.Equal(LocationParkingTypes.ParkingGarage, poi.ParkingType);
        }

        [Fact]
        public void ParkingTypeIsMappedToOcpiLocation()
        {
            var cp = new ChargePoint
            {
                ID = 1,
                ParkingType = LocationParkingTypes.ParkingLot,
                AddressInfo = new AddressInfo
                {
                    Title = "Test Location",
                    AddressLine1 = "1 Test Street",
                    Town = "Test Town",
                    Latitude = 1,
                    Longitude = 2,
                    Country = new Country { ISOCode = "US" }
                },
                Connections = new List<ConnectionInfo>()
            };

            var location = OCPIDataAdapter.ToOCPI(new[] { cp }).Single();

            Assert.Equal(LocationParking_type.PARKING_LOT, location.Parking_type);
        }
    }
}

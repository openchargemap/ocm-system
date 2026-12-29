using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using OCM.API.Common;
using OCM.API.Common.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace OCM.API.Tests
{
    /// <summary>
    /// Unit tests for the POI parking summary and the drive through search filter
    /// </summary>
    public class ParkingTests
    {
        private static Parking GetTestParking()
        {
            return new Parking
            {
                DriveThrough = true,
                NumberOfDriveThroughSpaces = 2,
                VehicleTypes = new List<string> { "PERSONAL_VEHICLE", "PERSONAL_VEHICLE_WITH_TRAILER" },
                MaxVehicleLengthCm = 2000,
                Direction = "PARALLEL",
                DateLastConfirmed = new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc)
            };
        }

        private static List<int> GetFilteredIDs(bool? driveThrough)
        {
            var poiList = new List<bool?> { true, false, null }.Select((value, index) => new Core.Data.ChargePoint
            {
                Id = index + 1,
                SubmissionStatusTypeId = (int)StandardSubmissionStatusTypes.Submitted_Published,
                AddressInfo = new Core.Data.AddressInfo(),
                ParkingDriveThrough = value
            }).ToList();

            return POIManager.ApplyQueryFilters(new APIRequestParams { DriveThrough = driveThrough }, poiList.AsQueryable()).Select(p => p.Id).ToList();
        }

        [Fact]
        public void ParkingIsNullWhenNothingIsKnown()
        {
            var poi = Common.Model.Extensions.ChargePoint.FromDataModel(new Core.Data.ChargePoint(), false, false, false, false, null);

            Assert.Null(poi.Parking);
        }

        [Fact]
        public void ParkingIsPreservedByDataModelConversion()
        {
            var data = new Core.Data.ChargePoint();
            Common.Model.Extensions.Parking.ToDataModel(GetTestParking(), data);

            Assert.Equal(6, data.ParkingVehicleTypes);

            var parking = Common.Model.Extensions.ChargePoint.FromDataModel(data, false, false, false, false, null).Parking;

            Assert.True(parking.DriveThrough);
            Assert.Equal(2, parking.NumberOfDriveThroughSpaces);
            Assert.Equal(new[] { "PERSONAL_VEHICLE", "PERSONAL_VEHICLE_WITH_TRAILER" }, parking.VehicleTypes);
            Assert.Equal(2000, parking.MaxVehicleLengthCm);
            Assert.Equal("PARALLEL", parking.Direction);
            Assert.Equal(GetTestParking().DateLastConfirmed, parking.DateLastConfirmed);
        }

        [Fact]
        public void EmptyParkingClearsStoredValues()
        {
            var data = new Core.Data.ChargePoint();
            Common.Model.Extensions.Parking.ToDataModel(GetTestParking(), data);
            Common.Model.Extensions.Parking.ToDataModel(new Parking(), data);

            Assert.Null(Common.Model.Extensions.Parking.FromDataModel(data));
        }

        [Theory]
        [InlineData("SPACESHIP", null)]
        [InlineData("4", null)]
        [InlineData(null, "DIAGONAL")]
        public void UnknownValuesAreRejected(string vehicleType, string direction)
        {
            var parking = new Parking { Direction = direction };
            if (vehicleType != null) parking.VehicleTypes = new List<string> { vehicleType };

            Assert.Throws<OCMAPIException>(() => Common.Model.Extensions.Parking.ToDataModel(parking, new Core.Data.ChargePoint()));
        }

        [Fact]
        public void VehicleTypesAreOutputAsOCPIValues()
        {
            var json = System.Text.Json.JsonSerializer.Serialize(new ChargePoint { Parking = GetTestParking() });

            Assert.Contains("\"VehicleTypes\":[\"PERSONAL_VEHICLE\",\"PERSONAL_VEHICLE_WITH_TRAILER\"]", json);
        }

        [Fact]
        public void AddedParkingIsReadableInEditDifferences()
        {
            var diff = Assert.Single(new POIManager().CheckDifferences(new ChargePoint(), new ChargePoint { Parking = GetTestParking() }));

            Assert.Equal("Drive Through: Yes, Drive Through Spaces: 2, Vehicle Types: PERSONAL_VEHICLE PERSONAL_VEHICLE_WITH_TRAILER, Max Vehicle Length: 2000cm, Direction: PARALLEL, Last Confirmed: 2026-12-20", diff.ValueB);
        }

        [Fact]
        public void DriveThroughFilterExcludesUnknown()
        {
            Assert.Equal(new[] { 1 }, GetFilteredIDs(true));
            Assert.Equal(new[] { 2 }, GetFilteredIDs(false));
            Assert.Equal(new[] { 1, 2, 3 }, GetFilteredIDs(null));
        }

        [Fact]
        public void DriveThroughFilterIsAppliedToMirrorQuery()
        {
            var filter = Core.Data.CacheProviderMongoDB.BuildQueryFilter(new APIRequestParams { DriveThrough = true });
            var query = filter.Render(new RenderArgs<Core.Data.POIMongoDB>(BsonSerializer.LookupSerializer<Core.Data.POIMongoDB>(), BsonSerializer.SerializerRegistry));

            Assert.Contains("\"Parking.DriveThrough\" : true", query.ToString());
        }

        [Theory]
        [InlineData("true", true)]
        [InlineData("false", false)]
        [InlineData("maybe", null)]
        public void DriveThroughParameterIsParsed(string value, bool? expected)
        {
            var filter = new APIRequestParams();
            filter.ParseParameters(filter, new NullSafeDictionary<string, string> { { "drivethrough", value } });

            Assert.Equal(expected, filter.DriveThrough);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace OCM.API.Common.Model
{
    /// <summary>
    /// OCPI 2.3.0 Location.parking_type values, used to describe the type of parking location a POI is in.
    /// </summary>
    public static class LocationParkingTypes
    {
        public const string AlongMotorway = "ALONG_MOTORWAY";
        public const string ParkingGarage = "PARKING_GARAGE";
        public const string ParkingLot = "PARKING_LOT";
        public const string OnDriveway = "ON_DRIVEWAY";
        public const string OnStreet = "ON_STREET";
        public const string UndergroundGarage = "UNDERGROUND_GARAGE";

        public static readonly IReadOnlyList<string> AllowedValues = new[]
        {
            AlongMotorway,
            ParkingGarage,
            ParkingLot,
            OnDriveway,
            OnStreet,
            UndergroundGarage
        };

        private static readonly IReadOnlyDictionary<string, string> DisplayNames = new Dictionary<string, string>
        {
            { AlongMotorway, "Along Motorway" },
            { ParkingGarage, "Parking Garage" },
            { ParkingLot, "Parking Lot" },
            { OnDriveway, "On Driveway" },
            { OnStreet, "On Street" },
            { UndergroundGarage, "Underground Garage" }
        };

        /// <summary>
        /// Normalise a supplied parking type to its OCPI value. Empty or whitespace values are valid and mean unknown.
        /// </summary>
        public static bool TryNormalize(string value, out string normalized)
        {
            normalized = null;

            if (String.IsNullOrWhiteSpace(value)) return true;

            var candidate = value.Trim().ToUpperInvariant();
            if (!AllowedValues.Contains(candidate)) return false;

            normalized = candidate;
            return true;
        }

        public static string GetDisplayName(string value)
        {
            if (String.IsNullOrWhiteSpace(value)) return null;

            return DisplayNames.TryGetValue(value, out var displayName) ? displayName : value;
        }
    }
}

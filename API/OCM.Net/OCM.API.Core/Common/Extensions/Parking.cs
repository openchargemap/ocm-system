using System;
using System.Linq;

namespace OCM.API.Common.Model.Extensions
{
    public class Parking
    {
        private static readonly string[] Directions = { "PARALLEL", "PERPENDICULAR", "ANGLE" };

        /// <summary>
        /// Get the parking summary for a POI, or null if nothing is known about the parking
        /// </summary>
        public static Model.Parking FromDataModel(Core.Data.ChargePoint source)
        {
            if (source.ParkingDriveThrough == null
                && source.ParkingDriveThroughSpaces == null
                && source.ParkingVehicleTypes == null
                && source.ParkingMaxVehicleLengthCm == null
                && source.ParkingDirection == null
                && source.ParkingDateLastConfirmed == null)
            {
                return null;
            }

            var parking = new Model.Parking
            {
                DriveThrough = source.ParkingDriveThrough,
                NumberOfDriveThroughSpaces = source.ParkingDriveThroughSpaces,
                MaxVehicleLengthCm = source.ParkingMaxVehicleLengthCm,
                Direction = source.ParkingDirection
            };

            if (source.ParkingVehicleTypes != null)
            {
                var vehicleTypes = (ParkingVehicleTypes)source.ParkingVehicleTypes.Value;
                parking.VehicleTypes = Enum.GetValues<ParkingVehicleTypes>().Where(v => vehicleTypes.HasFlag(v)).Select(v => v.ToString()).ToList();
            }

            if (source.ParkingDateLastConfirmed != null)
            {
                parking.DateLastConfirmed = DateTime.SpecifyKind(source.ParkingDateLastConfirmed.Value, DateTimeKind.Utc);
            }

            return parking;
        }

        /// <summary>
        /// Replace all stored parking values for a POI with the given summary
        /// </summary>
        public static void ToDataModel(Model.Parking source, Core.Data.ChargePoint dest)
        {
            int vehicleTypes = 0;

            if (source.VehicleTypes != null)
            {
                foreach (var name in source.VehicleTypes)
                {
                    var vehicleType = Enum.GetValues<ParkingVehicleTypes>().FirstOrDefault(v => v.ToString() == name);
                    if (vehicleType == 0) throw new OCMAPIException("Unknown Parking Vehicle Type Specified:" + name);

                    vehicleTypes |= (int)vehicleType;
                }
            }

            var direction = String.IsNullOrEmpty(source.Direction) ? null : source.Direction;
            if (direction != null && !Directions.Contains(direction)) throw new OCMAPIException("Unknown Parking Direction Specified:" + direction);

            dest.ParkingDriveThrough = source.DriveThrough;
            dest.ParkingDriveThroughSpaces = source.NumberOfDriveThroughSpaces;
            dest.ParkingVehicleTypes = vehicleTypes > 0 ? vehicleTypes : null;
            dest.ParkingMaxVehicleLengthCm = source.MaxVehicleLengthCm;
            dest.ParkingDirection = direction;
            dest.ParkingDateLastConfirmed = source.DateLastConfirmed;
        }
    }
}

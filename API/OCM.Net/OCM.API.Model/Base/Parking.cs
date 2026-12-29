using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace OCM.API.Common.Model
{
    /// <summary>
    /// OCPI 2.3.0 VehicleType values. Stored as flags, so existing values must not be renumbered
    /// </summary>
    [Flags]
    public enum ParkingVehicleTypes
    {
        MOTORCYCLE = 1,
        PERSONAL_VEHICLE = 2,
        PERSONAL_VEHICLE_WITH_TRAILER = 4,
        VAN = 8,
        SEMI_TRACTOR = 16,
        RIGID = 32,
        TRUCK_WITH_TRAILER = 64,
        BUS = 128,
        DISABLED = 256
    }

    /// <summary>
    /// Summary of the parking spaces at a POI, based on the OCPI 2.3.0 Parking object. Any null value means unknown.
    /// Describes the spaces rather than the chargers, e.g. whether a vehicle towing a trailer can pull through without reversing
    /// The values describe one real space, so they belong together: the longest drive-through space, or the longest space
    /// if none is drive-through. NumberOfDriveThroughSpaces counts the whole site
    /// </summary>
    public class Parking
    {
        /// <summary>
        /// If true, at least one space lets a vehicle stop, charge and leave without reversing. If false, none do
        /// </summary>
        [DisplayName("Drive Through")]
        public bool? DriveThrough { get; set; }

        [DisplayName("Number Of Drive Through Spaces")]
        [Range(0, 500)]
        public int? NumberOfDriveThroughSpaces { get; set; }

        /// <summary>
        /// Names of ParkingVehicleTypes values, e.g. PERSONAL_VEHICLE_WITH_TRAILER
        /// </summary>
        [DisplayName("Vehicle Types")]
        public List<string> VehicleTypes { get; set; }

        [DisplayName("Max Vehicle Length (cm)")]
        [Range(0, 10000)]
        public int? MaxVehicleLengthCm { get; set; }

        /// <summary>
        /// PARALLEL, PERPENDICULAR or ANGLE
        /// </summary>
        [DisplayName("Parking Direction")]
        public string Direction { get; set; }

        [DisplayName("Date Last Confirmed")]
        public DateTime? DateLastConfirmed { get; set; }

        /// <summary>
        /// Known values only, shown to editors when an edit adds or removes the whole summary
        /// </summary>
        public override string ToString()
        {
            var values = new List<string>();

            if (DriveThrough != null) values.Add("Drive Through: " + (DriveThrough == true ? "Yes" : "No"));
            if (NumberOfDriveThroughSpaces != null) values.Add("Drive Through Spaces: " + NumberOfDriveThroughSpaces);
            if (VehicleTypes != null) values.Add("Vehicle Types: " + String.Join(" ", VehicleTypes));
            if (MaxVehicleLengthCm != null) values.Add("Max Vehicle Length: " + MaxVehicleLengthCm + "cm");
            if (Direction != null) values.Add("Direction: " + Direction);
            if (DateLastConfirmed != null) values.Add("Last Confirmed: " + DateLastConfirmed.Value.ToString("yyyy-MM-dd"));

            return String.Join(", ", values);
        }
    }
}

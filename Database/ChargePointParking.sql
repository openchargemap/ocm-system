IF COL_LENGTH(N'dbo.ChargePoint', N'ParkingDriveThrough') IS NULL
BEGIN
    ALTER TABLE dbo.ChargePoint ADD
        ParkingDriveThrough bit NULL,
        ParkingDriveThroughSpaces int NULL,
        ParkingVehicleTypes int NULL,
        ParkingMaxVehicleLengthCm int NULL,
        ParkingDirection nvarchar(20) NULL,
        ParkingDateLastConfirmed smalldatetime NULL;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ChargePoint_ParkingDriveThrough' AND object_id = OBJECT_ID(N'dbo.ChargePoint'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_ChargePoint_ParkingDriveThrough
        ON dbo.ChargePoint (ParkingDriveThrough);
END
GO

IF COL_LENGTH(N'dbo.ChargePoint', N'ParkingType') IS NULL
BEGIN
    ALTER TABLE dbo.ChargePoint ADD
        ParkingType nvarchar(30) NULL;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ChargePoint_ParkingType' AND object_id = OBJECT_ID(N'dbo.ChargePoint'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_ChargePoint_ParkingType
        ON dbo.ChargePoint (ParkingType);
END
GO

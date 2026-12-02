USE SmartHomeDB;
GO

ALTER TABLE dbo.Devices
ADD
    ConnectionType NVARCHAR(50) NOT NULL
        CONSTRAINT DF_Devices_ConnectionType
        DEFAULT ('Wi-Fi'),

    IsOnline BIT NOT NULL
        CONSTRAINT DF_Devices_IsOnline
        DEFAULT (0);
GO

-- Update existing sample devices
UPDATE dbo.Devices
SET IsOnline = 1;

GO

SELECT * FROM dbo.Devices;
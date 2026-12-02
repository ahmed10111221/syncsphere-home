USE SmartHomeDB;
GO

IF OBJECT_ID('dbo.SecurityEvents', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SecurityEvents
    (
        EventID INT IDENTITY(1,1) PRIMARY KEY,

        ZoneID INT NOT NULL,

        DeviceID INT NULL,

        EventType NVARCHAR(50) NOT NULL,

        EventDescription NVARCHAR(250) NULL,

        Severity NVARCHAR(20) NOT NULL
            DEFAULT ('Info'),

        EventTime DATETIME2 NOT NULL
            DEFAULT SYSDATETIME(),

        CONSTRAINT FK_SecurityEvents_Zones
            FOREIGN KEY (ZoneID)
            REFERENCES dbo.SecurityZones(ZoneID),

        CONSTRAINT FK_SecurityEvents_Devices
            FOREIGN KEY (DeviceID)
            REFERENCES dbo.Devices(DeviceID),

        CONSTRAINT CK_SecurityEvents_Severity
            CHECK (Severity IN
                ('Info', 'Warning', 'Critical'))
    );
END;
GO

SELECT * FROM dbo.SecurityEvents;
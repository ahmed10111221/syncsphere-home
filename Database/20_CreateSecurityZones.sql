USE SmartHomeDB;
GO

IF OBJECT_ID('dbo.SecurityZones', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SecurityZones
    (
        ZoneID INT IDENTITY(1,1) PRIMARY KEY,

        RoomID INT NOT NULL UNIQUE,

        Description NVARCHAR(250) NULL,

        IsSecure BIT NOT NULL
            DEFAULT (1),

        CreatedAt DATETIME2 NOT NULL
            DEFAULT SYSDATETIME(),

        CONSTRAINT FK_SecurityZones_Rooms
            FOREIGN KEY (RoomID)
            REFERENCES dbo.Rooms(RoomID)
    );
END;
GO

SELECT * FROM dbo.SecurityZones;
USE [$(LightingDatabase)];
GO

IF OBJECT_ID('dbo.LightingSettings', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.LightingSettings
    (
        RoomID INT PRIMARY KEY,

        Brightness TINYINT NOT NULL
            DEFAULT (0),

        LightColor CHAR(7) NOT NULL
            DEFAULT ('#7B48F6'),

        IsFavorite BIT NOT NULL
            DEFAULT (0),

        IsAutoOffEnabled BIT NOT NULL
            DEFAULT (0),

        AutoOffMinutes INT NOT NULL
            DEFAULT (30),

        UpdatedAt DATETIME2 NOT NULL
            DEFAULT SYSDATETIME(),

        CONSTRAINT FK_LightingSettings_Rooms
            FOREIGN KEY (RoomID)
            REFERENCES dbo.Rooms(RoomID),

        CONSTRAINT CK_LightingSettings_Brightness
            CHECK (Brightness BETWEEN 0 AND 100),

        CONSTRAINT CK_LightingSettings_AutoOff
            CHECK (AutoOffMinutes > 0)
    );
END;
GO

SELECT * FROM dbo.LightingSettings;
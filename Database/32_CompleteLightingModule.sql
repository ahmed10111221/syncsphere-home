USE [$(LightingDatabase)];
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.DeviceLightingSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DeviceLightingSettings
    (
        DeviceID int NOT NULL CONSTRAINT PK_DeviceLightingSettings PRIMARY KEY,
        Brightness tinyint NOT NULL CONSTRAINT DF_DeviceLighting_Brightness DEFAULT (75),
        LightColor char(7) NOT NULL CONSTRAINT DF_DeviceLighting_Color DEFAULT ('#7B48F6'),
        IsFavorite bit NOT NULL CONSTRAINT DF_DeviceLighting_Favorite DEFAULT (0),
        UpdatedAt datetime2(7) NOT NULL CONSTRAINT DF_DeviceLighting_Updated DEFAULT (SYSDATETIME()),
        CONSTRAINT FK_DeviceLighting_Devices FOREIGN KEY (DeviceID)
            REFERENCES dbo.Devices(DeviceID) ON DELETE CASCADE,
        CONSTRAINT CK_DeviceLighting_Brightness CHECK (Brightness BETWEEN 1 AND 100),
        CONSTRAINT CK_DeviceLighting_Color CHECK
            (LightColor COLLATE Latin1_General_100_BIN2 LIKE '#[0-9A-F][0-9A-F][0-9A-F][0-9A-F][0-9A-F][0-9A-F]')
    );
END;

IF COL_LENGTH('dbo.LightingHistory', 'DeviceID') IS NULL
    ALTER TABLE dbo.LightingHistory ADD DeviceID int NULL;
IF COL_LENGTH('dbo.LightingHistory', 'ActionType') IS NULL
    ALTER TABLE dbo.LightingHistory ADD ActionType nvarchar(32) NULL;
IF COL_LENGTH('dbo.LightingHistory', 'PreviousValue') IS NULL
    ALTER TABLE dbo.LightingHistory ADD PreviousValue nvarchar(100) NULL;
IF COL_LENGTH('dbo.LightingHistory', 'NewValue') IS NULL
    ALTER TABLE dbo.LightingHistory ADD NewValue nvarchar(100) NULL;

-- The DeviceID is an audit snapshot. Device deletion keeps its room's history.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.LightingHistory')
               AND name = 'IX_LightingHistory_Room_Recorded')
    EXEC(N'CREATE INDEX IX_LightingHistory_Room_Recorded
           ON dbo.LightingHistory(RoomID, RecordedAt DESC, HistoryID DESC)
           INCLUDE (DeviceID, Brightness, ActionType, PreviousValue, NewValue)');

COMMIT TRANSACTION;
GO

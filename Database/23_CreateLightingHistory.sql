USE [$(LightingDatabase)];
GO

IF OBJECT_ID('dbo.LightingHistory', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.LightingHistory
    (
        HistoryID INT IDENTITY(1,1)
            PRIMARY KEY,

        RoomID INT NOT NULL,

        Brightness TINYINT NOT NULL,

        RecordedAt DATETIME2 NOT NULL
            DEFAULT SYSDATETIME(),

        CONSTRAINT FK_LightingHistory_Rooms
            FOREIGN KEY (RoomID)
            REFERENCES dbo.Rooms(RoomID),

        CONSTRAINT CK_LightingHistory_Brightness
            CHECK (Brightness BETWEEN 0 AND 100)
    );
END;
GO

SELECT * FROM dbo.LightingHistory;
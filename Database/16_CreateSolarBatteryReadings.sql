USE SmartHomeDB;
GO

IF OBJECT_ID('dbo.SolarBatteryReadings', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SolarBatteryReadings
    (
        ReadingID INT IDENTITY(1,1)
            PRIMARY KEY,

        UserID INT NOT NULL,

        SolarGenerationKWh DECIMAL(12,4) NOT NULL,

        BatteryPercentage DECIMAL(5,2) NOT NULL,

        EstimatedRuntimeMinutes INT NULL,

        ReadingTime DATETIME2 NOT NULL
            DEFAULT SYSDATETIME(),

        CONSTRAINT FK_SolarBatteryReadings_Users
            FOREIGN KEY (UserID)
            REFERENCES dbo.Users(UserID),

        CONSTRAINT CK_SolarBattery_Generation
            CHECK (SolarGenerationKWh >= 0),

        CONSTRAINT CK_SolarBattery_Percentage
            CHECK (BatteryPercentage BETWEEN 0 AND 100),

        CONSTRAINT CK_SolarBattery_Runtime
            CHECK (EstimatedRuntimeMinutes >= 0)
    );
END;
GO

SELECT * FROM dbo.SolarBatteryReadings;
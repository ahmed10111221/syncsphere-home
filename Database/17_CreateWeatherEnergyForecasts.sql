USE SmartHomeDB;
GO

IF OBJECT_ID('dbo.WeatherEnergyForecasts', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.WeatherEnergyForecasts
    (
        ForecastID INT IDENTITY(1,1)
            PRIMARY KEY,

        UserID INT NOT NULL,

        ForecastDate DATE NOT NULL,

        Temperature DECIMAL(5,2) NOT NULL,

        WeatherCondition NVARCHAR(100) NULL,

        AlertMessage NVARCHAR(250) NULL,

        ExpectedACLoadChange DECIMAL(6,2) NULL,

        SolarYield NVARCHAR(50) NULL,

        RecommendedAction NVARCHAR(250) NULL,

        IsActionActive BIT NOT NULL
            DEFAULT (0),

        CreatedAt DATETIME2 NOT NULL
            DEFAULT SYSDATETIME(),

        CONSTRAINT FK_WeatherEnergyForecasts_Users
            FOREIGN KEY (UserID)
            REFERENCES dbo.Users(UserID)
    );
END;
GO

SELECT * FROM dbo.WeatherEnergyForecasts;
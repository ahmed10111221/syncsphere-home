USE SmartHomeDB;
GO

IF OBJECT_ID('dbo.EnergySettings', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.EnergySettings
    (
        UserID INT PRIMARY KEY,

        ElectricityRate DECIMAL(10,4) NOT NULL
            DEFAULT (0.1364),

        CO2Factor DECIMAL(10,4) NOT NULL
            DEFAULT (0.4),

        CurrencyCode CHAR(3) NOT NULL
            DEFAULT ('USD'),

        IsEcoModeEnabled BIT NOT NULL
            DEFAULT (0),

        UpdatedAt DATETIME2 NOT NULL
            DEFAULT SYSDATETIME(),

        CONSTRAINT FK_EnergySettings_Users
            FOREIGN KEY (UserID)
            REFERENCES dbo.Users(UserID),

        CONSTRAINT CK_EnergySettings_Rate
            CHECK (ElectricityRate >= 0),

        CONSTRAINT CK_EnergySettings_CO2
            CHECK (CO2Factor >= 0)
    );
END;
GO

SELECT * FROM dbo.EnergySettings;
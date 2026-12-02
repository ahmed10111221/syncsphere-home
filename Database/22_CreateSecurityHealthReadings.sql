USE SmartHomeDB;
GO

IF OBJECT_ID('dbo.SecurityHealthReadings', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SecurityHealthReadings
    (
        ReadingID INT IDENTITY(1,1) PRIMARY KEY,

        UserID INT NOT NULL,

        SystemIntegrity DECIMAL(5,2) NOT NULL,

        PowerReserve DECIMAL(5,2) NOT NULL,

        NetworkStrength INT NOT NULL,

        IsFirewallActive BIT NOT NULL
            DEFAULT (1),

        ReadingTime DATETIME2 NOT NULL
            DEFAULT SYSDATETIME(),

        CONSTRAINT FK_SecurityHealthReadings_Users
            FOREIGN KEY (UserID)
            REFERENCES dbo.Users(UserID),

        CONSTRAINT CK_SecurityHealth_Integrity
            CHECK (SystemIntegrity BETWEEN 0 AND 100),

        CONSTRAINT CK_SecurityHealth_Power
            CHECK (PowerReserve BETWEEN 0 AND 100)
    );
END;
GO

SELECT * FROM dbo.SecurityHealthReadings;
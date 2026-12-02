USE SmartHomeDB;
GO

IF OBJECT_ID('dbo.SecuritySettings', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SecuritySettings
    (
        UserID INT PRIMARY KEY,

        IsArmed BIT NOT NULL
            DEFAULT (0),

        AutoSimulateEvents BIT NOT NULL
            DEFAULT (0),

        UpdatedAt DATETIME2 NOT NULL
            DEFAULT SYSDATETIME(),

        CONSTRAINT FK_SecuritySettings_Users
            FOREIGN KEY (UserID)
            REFERENCES dbo.Users(UserID)
    );
END;
GO

SELECT * FROM dbo.SecuritySettings;
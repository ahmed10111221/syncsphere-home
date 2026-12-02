USE SmartHomeDB;
GO

CREATE TABLE dbo.UserSettings
(
    UserID INT PRIMARY KEY,

    TwoFactorEnabled BIT NOT NULL DEFAULT 0,

    SecurityAlerts BIT NOT NULL DEFAULT 1,

    DeviceNotifications BIT NOT NULL DEFAULT 1,

    AutomationUpdates BIT NOT NULL DEFAULT 1,

    Theme NVARCHAR(20) NOT NULL DEFAULT 'Dark',

    Language NVARCHAR(20) NOT NULL DEFAULT 'English',

    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),

    CONSTRAINT FK_UserSettings_Users
        FOREIGN KEY (UserID)
        REFERENCES dbo.Users(UserID)
        ON DELETE CASCADE
);
GO

-- Create settings for existing users
INSERT INTO dbo.UserSettings (UserID)
SELECT UserID
FROM dbo.Users;

-- Display settings
SELECT * FROM dbo.UserSettings;
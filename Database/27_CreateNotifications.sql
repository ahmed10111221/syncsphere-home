USE SmartHomeDB;
GO

IF OBJECT_ID('dbo.Notifications', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Notifications
    (
        NotificationID INT IDENTITY(1,1)
            PRIMARY KEY,

        UserID INT NOT NULL,

        Title NVARCHAR(100) NOT NULL,

        Message NVARCHAR(500) NOT NULL,

        NotificationType NVARCHAR(50) NOT NULL,

        IsRead BIT NOT NULL
            DEFAULT (0),

        CreatedAt DATETIME2 NOT NULL
            DEFAULT SYSDATETIME(),

        CONSTRAINT FK_Notifications_Users
            FOREIGN KEY (UserID)
            REFERENCES dbo.Users(UserID)
    );
END;
GO

SELECT * FROM dbo.Notifications;
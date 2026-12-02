USE SmartHomeDB;
GO

DECLARE @UserID INT = 1;

INSERT INTO dbo.Notifications
(
    UserID,
    Title,
    Message,
    NotificationType,
    IsRead
)
SELECT
    @UserID,
    N.Title,
    N.Message,
    N.NotificationType,
    N.IsRead
FROM
(
    VALUES
    (
        'Security Alert',
        'Motion detected in Living Room',
        'Security',
        0
    ),
    (
        'Energy Warning',
        'High energy consumption detected',
        'Energy',
        0
    ),
    (
        'Device Offline',
        'Backyard Camera is disconnected',
        'Device',
        0
    ),
    (
        'Automation Completed',
        'Morning Routine executed successfully',
        'Automation',
        1
    ),
    (
        'Lighting Updated',
        'Bedroom brightness changed to 60%',
        'Lighting',
        1
    )
) N (Title, Message, NotificationType, IsRead)
WHERE NOT EXISTS
(
    SELECT 1
    FROM dbo.Notifications X
    WHERE X.UserID = @UserID
    AND X.Title = N.Title
);

SELECT * FROM dbo.Notifications;
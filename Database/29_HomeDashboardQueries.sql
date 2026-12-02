USE SmartHomeDB;
GO

DECLARE @UserID INT = 1;

SELECT
    (
        SELECT COUNT(*)
        FROM dbo.Rooms
        WHERE UserID = @UserID
    ) AS TotalRooms,

    (
        SELECT COUNT(*)
        FROM dbo.Devices D
        JOIN dbo.Rooms R
            ON D.RoomID = R.RoomID
        WHERE R.UserID = @UserID
    ) AS TotalDevices,

    (
        SELECT COUNT(*)
        FROM dbo.Devices D
        JOIN dbo.Rooms R
            ON D.RoomID = R.RoomID
        WHERE R.UserID = @UserID
        AND D.IsOnline = 1
    ) AS OnlineDevices,

    (
        SELECT COUNT(*)
        FROM dbo.Devices D
        JOIN dbo.Rooms R
            ON D.RoomID = R.RoomID
        WHERE R.UserID = @UserID
        AND D.IsOn = 1
    ) AS ActiveDevices,

    (
        SELECT COUNT(*)
        FROM dbo.Routines
        WHERE UserID = @UserID
        AND IsEnabled = 1
    ) AS ActiveRoutines,

    (
        SELECT COUNT(*)
        FROM dbo.Notifications
        WHERE UserID = @UserID
        AND IsRead = 0
    ) AS UnreadNotifications;
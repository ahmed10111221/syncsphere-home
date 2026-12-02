USE SmartHomeDB;
GO

SELECT *
FROM dbo.LightingSettings;

SELECT *
FROM dbo.LightingHistory;

SELECT
    R.RoomName,
    L.Brightness,
    L.LightColor,
    L.IsFavorite,
    L.IsAutoOffEnabled,
    L.AutoOffMinutes
FROM dbo.LightingSettings L
JOIN dbo.Rooms R
    ON L.RoomID = R.RoomID
WHERE R.UserID = 1;
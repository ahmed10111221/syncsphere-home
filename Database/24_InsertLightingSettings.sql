USE SmartHomeDB;
GO

INSERT INTO dbo.LightingSettings
(
    RoomID,
    Brightness,
    LightColor,
    IsFavorite,
    IsAutoOffEnabled,
    AutoOffMinutes
)
SELECT
    R.RoomID,
    L.Brightness,
    '#7B48F6',
    L.IsFavorite,
    0,
    30
FROM dbo.Rooms R
JOIN
(
    VALUES
        ('Living Room', 75, 1),
        ('Bedroom',     60, 1),
        ('Kitchen',     80, 1),
        ('Bathroom',     0, 0)
) L (RoomName, Brightness, IsFavorite)
    ON R.RoomName = L.RoomName
WHERE R.UserID = 1
AND NOT EXISTS
(
    SELECT 1
    FROM dbo.LightingSettings S
    WHERE S.RoomID = R.RoomID
);

SELECT R.RoomName, L.*
FROM dbo.LightingSettings L
JOIN dbo.Rooms R
    ON L.RoomID = R.RoomID;
USE SmartHomeDB;
GO

DECLARE @Now DATETIME2 = SYSDATETIME();

INSERT INTO dbo.LightingHistory
(
    RoomID,
    Brightness,
    RecordedAt
)
SELECT
    R.RoomID,
    H.Brightness,
    DATEADD(MINUTE, H.MinuteOffset, @Now)
FROM dbo.Rooms R
JOIN
(
    VALUES
        ('Living Room', 75, -60),
        ('Living Room', 75, -30),
        ('Living Room', 75,   0),

        ('Bedroom', 60, -60),
        ('Bedroom',  0, -30),
        ('Bedroom', 60,   0),

        ('Kitchen', 80, -60),
        ('Kitchen', 80, -30),
        ('Kitchen', 80,   0),

        ('Bathroom', 0, -60),
        ('Bathroom', 0, -30),
        ('Bathroom', 0,   0)

) H (RoomName, Brightness, MinuteOffset)
    ON R.RoomName = H.RoomName
WHERE R.UserID = 1
AND NOT EXISTS
(
    SELECT 1
    FROM dbo.LightingHistory LH
    WHERE LH.RoomID = R.RoomID
);

SELECT * FROM dbo.LightingHistory;
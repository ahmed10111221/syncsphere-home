USE [$(LightingDatabase)];
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;

-- Optional initialization. The application also works without room defaults.
INSERT dbo.LightingSettings (RoomID)
SELECT R.RoomID
FROM dbo.Rooms R
WHERE EXISTS (
    SELECT 1
    FROM dbo.Devices D
    WHERE D.RoomID = R.RoomID AND LOWER(LTRIM(RTRIM(REPLACE(REPLACE(D.DeviceType, '-', ' '), '_', ' '))))
        IN ('lighting','smart light','light','smart bulb','bulb','rgb light','color light','smart lighting','white light','dimmer','white bulb')
)
AND NOT EXISTS (
    SELECT 1 FROM dbo.LightingSettings S WITH (UPDLOCK, HOLDLOCK)
    WHERE S.RoomID = R.RoomID
);

COMMIT TRANSACTION;
GO

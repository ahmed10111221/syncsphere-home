USE [$(LightingDatabase)];
GO

SELECT R.UserID, R.RoomID, R.RoomName, S.Brightness, S.LightColor,
       S.IsFavorite, S.IsAutoOffEnabled, S.AutoOffMinutes
FROM dbo.LightingSettings S
JOIN dbo.Rooms R ON R.RoomID = S.RoomID
ORDER BY R.UserID, R.RoomID;

SELECT R.UserID, H.RoomID, H.ActionType, COUNT_BIG(*) AS HistoryRows
FROM dbo.LightingHistory H
JOIN dbo.Rooms R ON R.RoomID = H.RoomID
GROUP BY R.UserID, H.RoomID, H.ActionType
ORDER BY R.UserID, H.RoomID, H.ActionType;
GO

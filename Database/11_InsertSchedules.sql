USE SmartHomeDB;
GO

DECLARE @UserID INT;

SELECT @UserID = UserID
FROM dbo.Users
WHERE Email = 'student@example.com';

IF @UserID IS NULL
    THROW 50001, 'Sample user not found.', 1;

INSERT INTO dbo.Schedules
(
    RoutineID,
    StartTime,
    EndTime,
    IsEnabled
)
SELECT
    R.RoutineID,
    S.StartTime,
    S.EndTime,
    1
FROM dbo.Routines R
INNER JOIN
(
    VALUES
    ('Morning Routine', '07:00:00', '09:00:00'),
    ('Night Mode', '23:00:00', '06:00:00')
) S (RoutineName, StartTime, EndTime)
ON R.RoutineName = S.RoutineName
WHERE R.UserID = @UserID
AND NOT EXISTS
(
    SELECT 1
    FROM dbo.Schedules X
    WHERE X.RoutineID = R.RoutineID
    AND X.StartTime = S.StartTime
    AND X.EndTime = S.EndTime
);

SELECT * FROM dbo.Schedules;
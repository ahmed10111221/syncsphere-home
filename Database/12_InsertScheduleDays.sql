USE SmartHomeDB;
GO

DECLARE @UserID INT;

SELECT @UserID = UserID
FROM dbo.Users
WHERE Email = 'student@example.com';

IF @UserID IS NULL
    THROW 50001, 'Sample user not found.', 1;

INSERT INTO dbo.ScheduleDays
(
    ScheduleID,
    DayOfWeek
)
SELECT
    S.ScheduleID,
    D.DayOfWeek
FROM dbo.Schedules S
INNER JOIN dbo.Routines R
    ON S.RoutineID = R.RoutineID
CROSS JOIN
(
    VALUES (0), (1), (2), (3), (4), (5), (6)
) D (DayOfWeek)
WHERE R.UserID = @UserID
AND
(
    (R.RoutineName = 'Morning Routine'
     AND S.StartTime = '07:00:00'
     AND S.EndTime = '09:00:00'
     AND D.DayOfWeek BETWEEN 1 AND 5)

    OR

    (R.RoutineName = 'Night Mode'
     AND S.StartTime = '23:00:00'
     AND S.EndTime = '06:00:00')
)
AND NOT EXISTS
(
    SELECT 1
    FROM dbo.ScheduleDays SD
    WHERE SD.ScheduleID = S.ScheduleID
    AND SD.DayOfWeek = D.DayOfWeek
);

SELECT * FROM dbo.ScheduleDays
ORDER BY ScheduleID, DayOfWeek;
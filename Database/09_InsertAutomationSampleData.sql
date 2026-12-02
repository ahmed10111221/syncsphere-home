USE SmartHomeDB;
GO

DECLARE @UserID INT;

SELECT @UserID = UserID
FROM dbo.Users
WHERE Email = 'student@example.com';

IF @UserID IS NULL
    THROW 50001, 'Sample user not found.', 1;

INSERT INTO dbo.Routines
(
    UserID,
    RoutineName,
    Description,
    TriggerType,
    IsEnabled
)
SELECT
    @UserID,
    R.RoutineName,
    R.Description,
    R.TriggerType,
    1
FROM
(
    VALUES
    ('Morning Routine', 'Start your day automatically', 'Time'),
    ('Away Mode', 'Secure and save energy', 'Location'),
    ('Night Mode', 'Get comfortable and rest', 'Time'),
    ('Vacation Mode', 'Long-term away setup', 'Date')
) R (RoutineName, Description, TriggerType)
WHERE NOT EXISTS
(
    SELECT 1
    FROM dbo.Routines X
    WHERE X.UserID = @UserID
    AND X.RoutineName = R.RoutineName
);

INSERT INTO dbo.RoutineActions
(
    RoutineID,
    ActionType,
    ActionValue,
    ActionOrder
)
SELECT
    R.RoutineID,
    A.ActionType,
    A.ActionValue,
    A.ActionOrder
FROM dbo.Routines R
INNER JOIN
(
    VALUES
    ('Morning Routine', 'Set Brightness', '70', 1),
    ('Morning Routine', 'Set Temperature', '24', 2),
    ('Away Mode', 'Turn Off Lights', 'OFF', 1),
    ('Away Mode', 'Arm Security', 'ON', 2),
    ('Night Mode', 'Set Brightness', '20', 1),
    ('Vacation Mode', 'Arm Security', 'ON', 1)
) A (RoutineName, ActionType, ActionValue, ActionOrder)
ON R.RoutineName = A.RoutineName
WHERE R.UserID = @UserID
AND NOT EXISTS
(
    SELECT 1
    FROM dbo.RoutineActions RA
    WHERE RA.RoutineID = R.RoutineID
    AND RA.ActionOrder = A.ActionOrder
);

SELECT * FROM dbo.Routines;
SELECT * FROM dbo.RoutineActions;
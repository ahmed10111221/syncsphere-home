USE SmartHomeDB;
GO

DECLARE @UserID INT;

SELECT @UserID = UserID
FROM dbo.Users
WHERE Email = 'student@example.com';

IF @UserID IS NULL
    THROW 50001, 'User not found', 1;

INSERT INTO dbo.AutomationTriggers
(
    UserID,
    TriggerType,
    ConditionOperator,
    ThresholdValue,
    ConditionValue,
    IsEnabled
)
SELECT
    @UserID,
    T.TriggerType,
    T.ConditionOperator,
    T.ThresholdValue,
    T.ConditionValue,
    1
FROM
(
    VALUES
    ('Time', '=', NULL, '07:00'),
    ('Location', '=', NULL, 'Away'),
    ('Motion', '=', NULL, 'Detected'),
    ('Door', '=', NULL, 'Open'),
    ('Temperature', '>', 28, NULL),
    ('Humidity', '>', 70, NULL),
    ('Light Level', '<', 30, NULL)
) T
(
    TriggerType,
    ConditionOperator,
    ThresholdValue,
    ConditionValue
)
WHERE NOT EXISTS
(
    SELECT 1
    FROM dbo.AutomationTriggers A
    WHERE A.UserID = @UserID
    AND A.TriggerType = T.TriggerType
);

SELECT * FROM dbo.AutomationTriggers;
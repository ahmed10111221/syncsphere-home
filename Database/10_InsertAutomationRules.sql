USE SmartHomeDB;
GO

DECLARE @UserID INT;

SELECT @UserID = UserID
FROM dbo.Users
WHERE Email = 'student@example.com';

IF @UserID IS NULL
    THROW 50001, 'Sample user not found.', 1;

INSERT INTO dbo.AutomationRules
(
    UserID,
    RuleName,
    TriggerType,
    ConditionValue,
    ActionType,
    ActionValue,
    IsEnabled
)
SELECT
    @UserID,
    R.RuleName,
    R.TriggerType,
    R.ConditionValue,
    R.ActionType,
    R.ActionValue,
    R.IsEnabled
FROM
(
    VALUES
    ('Motion Detection', 'Motion',
     'Detected', 'Turn On Lights', 'ON', 1),

    ('High Temperature', 'Temperature',
     'Above 28', 'Turn On AC', 'ON', 1),

    ('Door Alert', 'Door',
     'Open', 'Send Notification', 'Door Opened', 1),

    ('Low Light', 'Light Level',
     'Below 30', 'Turn On Lights', 'ON', 1),

    ('High Humidity', 'Humidity',
     'Above 70', 'Turn On Fan', 'ON', 0)

) R
(
    RuleName,
    TriggerType,
    ConditionValue,
    ActionType,
    ActionValue,
    IsEnabled
)
WHERE NOT EXISTS
(
    SELECT 1
    FROM dbo.AutomationRules A
    WHERE A.UserID = @UserID
    AND A.RuleName = R.RuleName
);

SELECT * FROM dbo.AutomationRules;
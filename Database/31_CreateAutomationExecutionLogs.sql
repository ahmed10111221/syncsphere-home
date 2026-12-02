USE SmartHomeDB;
GO

IF OBJECT_ID(
    'dbo.AutomationExecutionLogs', 'U'
) IS NULL
BEGIN

    CREATE TABLE dbo.AutomationExecutionLogs
    (
        ExecutionID BIGINT IDENTITY(1,1)
            PRIMARY KEY,

        UserID INT NOT NULL,

        RoutineID INT NOT NULL,

        ScheduleID INT NOT NULL,

        ActionID INT NOT NULL,

        ActionType NVARCHAR(100) NOT NULL,

        ScheduledAt DATETIME2(0) NOT NULL,

        ExecutedAt DATETIME2(0) NOT NULL
            DEFAULT SYSDATETIME(),

        ExecutionStatus NVARCHAR(20) NOT NULL,

        AffectedDevices INT NOT NULL
            DEFAULT 0,

        ErrorMessage NVARCHAR(500) NULL,

        CONSTRAINT CK_AutomationExecution_Status
            CHECK
            (
                ExecutionStatus IN
                (
                    'Success',
                    'Failed',
                    'Skipped'
                )
            ),

        CONSTRAINT UQ_AutomationExecution
            UNIQUE
            (
                UserID,
                ScheduleID,
                ActionID,
                ScheduledAt
            )
    );

    CREATE INDEX IX_AutomationExecution_User
    ON dbo.AutomationExecutionLogs
    (
        UserID,
        ExecutedAt
    );

END;
GO

SELECT *
FROM dbo.AutomationExecutionLogs;
USE SmartHomeDB;
GO

-- 1. Routines

IF OBJECT_ID('dbo.Routines', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Routines
    (
        RoutineID INT IDENTITY(1,1) PRIMARY KEY,
        UserID INT NOT NULL,
        RoutineName NVARCHAR(100) NOT NULL,
        Description NVARCHAR(250) NULL,
        TriggerType NVARCHAR(50) NOT NULL,
        IsEnabled BIT NOT NULL DEFAULT (1),
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),

        CONSTRAINT FK_Routines_Users
            FOREIGN KEY (UserID)
            REFERENCES dbo.Users(UserID)
    );
END;
GO

-- 2. RoutineActions

IF OBJECT_ID('dbo.RoutineActions', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.RoutineActions
    (
        ActionID INT IDENTITY(1,1) PRIMARY KEY,
        RoutineID INT NOT NULL,
        DeviceID INT NULL,
        ActionType NVARCHAR(100) NOT NULL,
        ActionValue NVARCHAR(100) NULL,
        ActionOrder INT NOT NULL DEFAULT (1),

        CONSTRAINT FK_RoutineActions_Routines
            FOREIGN KEY (RoutineID)
            REFERENCES dbo.Routines(RoutineID)
            ON DELETE CASCADE,

        CONSTRAINT FK_RoutineActions_Devices
            FOREIGN KEY (DeviceID)
            REFERENCES dbo.Devices(DeviceID)
    );
END;
GO

-- 3. AutomationRules

IF OBJECT_ID('dbo.AutomationRules', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AutomationRules
    (
        RuleID INT IDENTITY(1,1) PRIMARY KEY,
        UserID INT NOT NULL,
        RuleName NVARCHAR(100) NOT NULL,
        TriggerType NVARCHAR(50) NOT NULL,
        ConditionValue NVARCHAR(200) NOT NULL,
        ActionType NVARCHAR(100) NOT NULL,
        ActionValue NVARCHAR(100) NULL,
        DeviceID INT NULL,
        IsEnabled BIT NOT NULL DEFAULT (1),
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),

        CONSTRAINT FK_AutomationRules_Users
            FOREIGN KEY (UserID)
            REFERENCES dbo.Users(UserID),

        CONSTRAINT FK_AutomationRules_Devices
            FOREIGN KEY (DeviceID)
            REFERENCES dbo.Devices(DeviceID)
    );
END;
GO

-- 4. Schedules

IF OBJECT_ID('dbo.Schedules', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Schedules
    (
        ScheduleID INT IDENTITY(1,1) PRIMARY KEY,
        RoutineID INT NOT NULL,
        StartTime TIME(0) NOT NULL,
        EndTime TIME(0) NULL,
        StartDate DATE NULL,
        EndDate DATE NULL,
        IsEnabled BIT NOT NULL DEFAULT (1),
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),

        CONSTRAINT FK_Schedules_Routines
            FOREIGN KEY (RoutineID)
            REFERENCES dbo.Routines(RoutineID)
            ON DELETE CASCADE,

        CONSTRAINT CK_Schedules_Dates
            CHECK (EndDate >= StartDate)
    );
END;
GO

-- 5. ScheduleDays

IF OBJECT_ID('dbo.ScheduleDays', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ScheduleDays
    (
        ScheduleID INT NOT NULL,
        DayOfWeek TINYINT NOT NULL,

        CONSTRAINT PK_ScheduleDays
            PRIMARY KEY (ScheduleID, DayOfWeek),

        CONSTRAINT FK_ScheduleDays_Schedules
            FOREIGN KEY (ScheduleID)
            REFERENCES dbo.Schedules(ScheduleID)
            ON DELETE CASCADE,

        CONSTRAINT CK_ScheduleDays_Day
            CHECK (DayOfWeek BETWEEN 0 AND 6)
    );
END;
GO

-- 6. AutomationTriggers

IF OBJECT_ID('dbo.AutomationTriggers', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AutomationTriggers
    (
        TriggerID INT IDENTITY(1,1) PRIMARY KEY,
        UserID INT NOT NULL,
        TriggerType NVARCHAR(50) NOT NULL,
        ConditionOperator NVARCHAR(30) NULL,
        ThresholdValue DECIMAL(10,2) NULL,
        ConditionValue NVARCHAR(200) NULL,
        IsEnabled BIT NOT NULL DEFAULT (1),
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),

        CONSTRAINT FK_AutomationTriggers_Users
            FOREIGN KEY (UserID)
            REFERENCES dbo.Users(UserID)
    );
END;
GO

-- Display Automation Tables

SELECT * FROM dbo.Routines;
SELECT * FROM dbo.RoutineActions;
SELECT * FROM dbo.AutomationRules;
SELECT * FROM dbo.Schedules;
SELECT * FROM dbo.ScheduleDays;
SELECT * FROM dbo.AutomationTriggers;
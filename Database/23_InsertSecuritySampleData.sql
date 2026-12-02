USE SmartHomeDB;
GO

DECLARE @UserID INT;

SELECT @UserID = UserID
FROM dbo.Users
WHERE Email = 'student@example.com';

IF @UserID IS NULL
    THROW 50001, 'Sample user not found.', 1;

-- 1. Security Settings

IF NOT EXISTS
(
    SELECT 1
    FROM dbo.SecuritySettings
    WHERE UserID = @UserID
)
BEGIN
    INSERT INTO dbo.SecuritySettings
    (
        UserID,
        IsArmed,
        AutoSimulateEvents
    )
    VALUES (@UserID, 0, 0);
END;

-- 2. Security Zones

INSERT INTO dbo.SecurityZones
(
    RoomID,
    Description,
    IsSecure
)
SELECT
    R.RoomID,
    CASE R.RoomType
        WHEN 'Living Room' THEN 'Main entertainment area'
        WHEN 'Bedroom' THEN 'Rest and sleep zone'
        WHEN 'Kitchen' THEN 'Cooking and dining area'
        WHEN 'Bathroom' THEN 'Personal care area'
        WHEN 'Garage' THEN 'Parking and storage area'
        ELSE 'Home security zone'
    END,
    1
FROM dbo.Rooms R
WHERE R.UserID = @UserID
AND NOT EXISTS
(
    SELECT 1
    FROM dbo.SecurityZones Z
    WHERE Z.RoomID = R.RoomID
);

-- 3. Security Events

INSERT INTO dbo.SecurityEvents
(
    ZoneID,
    EventType,
    EventDescription,
    Severity
)
SELECT
    Z.ZoneID,
    E.EventType,
    E.EventDescription,
    E.Severity
FROM dbo.SecurityZones Z
JOIN dbo.Rooms R
    ON Z.RoomID = R.RoomID
CROSS JOIN
(
    VALUES
    ('Motion', 'Motion detected', 'Warning'),
    ('Door', 'Door closed', 'Info'),
    ('Camera', 'Camera activated', 'Info'),
    ('Reset', 'Zone reset completed', 'Info')
) E (EventType, EventDescription, Severity)
WHERE R.UserID = @UserID
AND NOT EXISTS
(
    SELECT 1
    FROM dbo.SecurityEvents S
    WHERE S.ZoneID = Z.ZoneID
    AND S.EventType = E.EventType
);

-- 4. Security Health Readings

IF NOT EXISTS
(
    SELECT 1
    FROM dbo.SecurityHealthReadings
    WHERE UserID = @UserID
)
BEGIN
    INSERT INTO dbo.SecurityHealthReadings
    (
        UserID,
        SystemIntegrity,
        PowerReserve,
        NetworkStrength,
        IsFirewallActive
    )
    VALUES
    (
        @UserID,
        100,
        85,
        -55,
        1
    );
END;

-- Display Results

SELECT * FROM dbo.SecuritySettings;
SELECT * FROM dbo.SecurityZones;
SELECT * FROM dbo.SecurityEvents;
SELECT * FROM dbo.SecurityHealthReadings;
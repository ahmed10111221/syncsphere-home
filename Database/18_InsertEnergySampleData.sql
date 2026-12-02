USE SmartHomeDB;
GO

DECLARE @UserID INT;
DECLARE @Today DATE = CAST(GETDATE() AS DATE);

SELECT @UserID = UserID
FROM dbo.Users
WHERE Email = 'student@example.com';

IF @UserID IS NULL
    THROW 50001, 'User not found', 1;

-- 1. Energy Settings

IF NOT EXISTS
(
    SELECT 1 FROM dbo.EnergySettings
    WHERE UserID = @UserID
)
BEGIN
    INSERT INTO dbo.EnergySettings
    (
        UserID,
        ElectricityRate,
        CO2Factor,
        CurrencyCode,
        IsEcoModeEnabled
    )
    VALUES
    (
        @UserID, 0.1364, 0.4, 'USD', 1
    );
END;

-- 2. Solar and Battery

IF NOT EXISTS
(
    SELECT 1 FROM dbo.SolarBatteryReadings
    WHERE UserID = @UserID
    AND CAST(ReadingTime AS DATE) = @Today
)
BEGIN
    INSERT INTO dbo.SolarBatteryReadings
    (
        UserID,
        SolarGenerationKWh,
        BatteryPercentage,
        EstimatedRuntimeMinutes
    )
    VALUES
    (
        @UserID, 15.4, 82, 975
    );
END;

-- 3. Weather Forecast

IF NOT EXISTS
(
    SELECT 1 FROM dbo.WeatherEnergyForecasts
    WHERE UserID = @UserID
    AND ForecastDate = @Today
)
BEGIN
    INSERT INTO dbo.WeatherEnergyForecasts
    (
        UserID,
        ForecastDate,
        Temperature,
        WeatherCondition,
        AlertMessage,
        ExpectedACLoadChange,
        SolarYield,
        RecommendedAction,
        IsActionActive
    )
    VALUES
    (
        @UserID,
        @Today,
        39,
        'Sunny',
        'High Temperature Warning',
        30,
        'Low',
        'Pre-cooling / Battery prep',
        1
    );
END;

-- 4. Energy Readings
-- Generate sample readings for 180 days

;WITH Days AS
(
    SELECT 0 AS DayNumber

    UNION ALL

    SELECT DayNumber + 1
    FROM Days
    WHERE DayNumber < 179
)
INSERT INTO dbo.EnergyReadings
(
    DeviceID,
    ReadingTime,
    EnergyKWh
)
SELECT
    D.DeviceID,
    DATEADD
    (
        HOUR, 19,
        CAST(DATEADD(DAY, -N.DayNumber, @Today)
        AS DATETIME2)
    ),
    CAST
    (
        0.5 + ((D.DeviceID + N.DayNumber) % 30) / 10.0
        AS DECIMAL(12,4)
    )
FROM dbo.Devices D
JOIN dbo.Rooms R
    ON D.RoomID = R.RoomID
CROSS JOIN Days N
WHERE R.UserID = @UserID
AND NOT EXISTS
(
    SELECT 1
    FROM dbo.EnergyReadings E
    WHERE E.DeviceID = D.DeviceID
    AND CAST(E.ReadingTime AS DATE) =
        DATEADD(DAY, -N.DayNumber, @Today)
)
OPTION (MAXRECURSION 180);


-- Display Results

SELECT * FROM dbo.EnergySettings;

SELECT * FROM dbo.SolarBatteryReadings;

SELECT * FROM dbo.WeatherEnergyForecasts;

SELECT COUNT(*) AS TotalEnergyReadings
FROM dbo.EnergyReadings;
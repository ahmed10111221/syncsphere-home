using System.Data;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace WinFormsApp2.classes;

internal sealed class EnergyConsumptionSimulator(int userId)
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);
    private readonly object lifecycle = new();
    private readonly CancellationTokenSource cancellation = new();
    private readonly Dictionary<int, decimal> remainders = [];
    private Task? runTask;
    private Task? stopTask;

    internal int UserId => userId;
    internal event EventHandler? ReadingsRecorded;

    internal void Start()
    {
        lock (lifecycle)
        {
            if (stopTask is null && UserSession.UserID == userId && userId > 0)
                runTask ??= RunAsync(cancellation.Token);
        }
    }

    internal Task StopAsync()
    {
        lock (lifecycle)
            return stopTask ??= StopCoreAsync();
    }

    private async Task StopCoreAsync()
    {
        try
        {
            await cancellation.CancelAsync().ConfigureAwait(false);
            if (runTask is not null)
                await runTask.ConfigureAwait(false);
        }
        finally
        {
            cancellation.Dispose();
        }
    }

    private async Task RunAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(Interval);
        long previousTick = Stopwatch.GetTimestamp();
        try
        {
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                if (UserSession.UserID != userId)
                    return;

                long now = Stopwatch.GetTimestamp();
                TimeSpan elapsed = Stopwatch.GetElapsedTime(previousTick, now);
                previousTick = now;

                // A suspended process cannot observe device state during missed intervals.
                if (elapsed > Interval)
                    elapsed = Interval;

                try
                {
                    if (await RecordIntervalAsync(DateTimeOffset.UtcNow, elapsed, token).ConfigureAwait(false) > 0)
                        ReadingsRecorded?.Invoke(this, EventArgs.Empty);
                }
                catch (SqlException ex) when (!token.IsCancellationRequested)
                {
                    Debug.WriteLine($"Energy simulation for user {userId} failed. {ex}");
                }
                catch (InvalidOperationException ex)
                {
                    Debug.WriteLine($"Energy simulation for user {userId} failed. {ex}");
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The owning session closed.
        }
        catch (SqlException) when (token.IsCancellationRequested)
        {
            // SqlClient can report a canceled command as a SQL error.
        }
    }

    private async Task<int> RecordIntervalAsync(DateTimeOffset sampleTime, TimeSpan elapsed, CancellationToken token)
    {
        if (elapsed <= TimeSpan.Zero || UserSession.UserID != userId)
            return 0;

        using var connection = DatabaseConnection.GetConnection();
        await connection.OpenAsync(token).ConfigureAwait(false);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(token).ConfigureAwait(false);
        using var command = new SqlCommand("""
            DECLARE @Result int;
            EXEC @Result = sys.sp_getapplock
                @Resource = @LockName, @LockMode = 'Exclusive', @LockOwner = 'Transaction',
                @LockTimeout = 0;
            SELECT @Result;
            """, connection, transaction);
        command.Parameters.Add("@LockName", SqlDbType.NVarChar, 255).Value = $"SmartHome.EnergySimulator.{userId}";
        int lockResult = (int)(await command.ExecuteScalarAsync(token).ConfigureAwait(false))!;
        if (lockResult == -1)
            return 0; // Another instance is recording this user's interval.
        if (lockResult < 0)
            throw new InvalidOperationException($"Could not acquire the energy simulator lock ({lockResult}).");

        DateTime readingTime = GetReadingTime(sampleTime);
        command.Parameters.Clear();
        command.Parameters.Add("@UserID", SqlDbType.Int).Value = userId;
        command.Parameters.Add(new SqlParameter("@ReadingTime", SqlDbType.DateTime2) { Scale = 7, Value = readingTime });
        command.CommandText = $"""
            SELECT D.DeviceID, D.DeviceType,
                   CASE WHEN {LightingRepository.TypeSql} IN {LightingRepository.LightTypes}
                        THEN {LightingRepository.SavedLevelSql} ELSE 100 END
            FROM dbo.Devices D WITH (UPDLOCK)
            INNER JOIN dbo.Rooms R WITH (HOLDLOCK) ON R.RoomID = D.RoomID
            LEFT JOIN dbo.DeviceLightingSettings S ON S.DeviceID=D.DeviceID
            LEFT JOIN dbo.LightingSettings F ON F.RoomID=D.RoomID
            WHERE R.UserID = @UserID AND D.IsOn = 1 AND D.IsOnline = 1
              AND NOT EXISTS (
                  SELECT 1 FROM dbo.EnergyReadings E
                  WHERE E.DeviceID = D.DeviceID AND E.ReadingTime = @ReadingTime
              );
            """;

        var readings = new List<Reading>();
        var nextRemainders = new Dictionary<int, decimal>();
        using (var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false))
        {
            while (await reader.ReadAsync(token).ConfigureAwait(false))
            {
                int deviceId = reader.GetInt32(0);
                string type = reader.GetString(1);
                decimal watts = LightingRepository.IsLightingType(type)
                    ? GetLightingWatts(reader.GetInt32(2)) : EstimateWatts(type);
                decimal exact = watts * elapsed.Ticks / (1000m * TimeSpan.TicksPerHour);
                exact += remainders.GetValueOrDefault(deviceId);
                decimal stored = Math.Max(0, decimal.Round(exact, 4, MidpointRounding.AwayFromZero));
                readings.Add(new Reading(deviceId, stored));
                nextRemainders.Add(deviceId, exact - stored);
            }
        }

        if (readings.Count == 0 || UserSession.UserID != userId)
            return 0;

        command.Parameters.Add("@Readings", SqlDbType.NVarChar, -1).Value = JsonSerializer.Serialize(readings);
        command.CommandText = """
            INSERT dbo.EnergyReadings (DeviceID, ReadingTime, EnergyKWh)
            SELECT D.DeviceID, @ReadingTime, Reading.Kwh
            FROM OPENJSON(@Readings) WITH (DeviceId int, Kwh decimal(12,4)) Reading
            INNER JOIN dbo.Devices D ON D.DeviceID = Reading.DeviceId
            INNER JOIN dbo.Rooms R ON R.RoomID = D.RoomID
            WHERE R.UserID = @UserID AND D.IsOn = 1 AND D.IsOnline = 1
              AND NOT EXISTS (
                  SELECT 1 FROM dbo.EnergyReadings E
                  WHERE E.DeviceID = D.DeviceID AND E.ReadingTime = @ReadingTime
              );
            """;
        int inserted = await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
        if (inserted != readings.Count || UserSession.UserID != userId)
            return 0; // Disposal rolls back this batch and leaves the carry unchanged.

        token.ThrowIfCancellationRequested();
        await transaction.CommitAsync(token).ConfigureAwait(false);
        foreach (var (deviceId, remainder) in nextRemainders)
            remainders[deviceId] = remainder;
        return inserted;
    }

    private static DateTime GetReadingTime(DateTimeOffset sampleTime)
    {
        long utcTicks = sampleTime.UtcTicks;
        var slot = new DateTimeOffset(utcTicks - utcTicks % Interval.Ticks, TimeSpan.Zero);
        var local = slot.ToLocalTime();
        // Keep existing local-date chart grouping while distinguishing repeated daylight-saving slots.
        return TimeZoneInfo.Local.IsAmbiguousTime(local.DateTime)
            ? local.DateTime.AddTicks((long)local.Offset.TotalMinutes + 1441)
            : local.DateTime;
    }

    internal static decimal GetLightingWatts(int brightness) => 9m * brightness / 100m;

    // Typical running watts, not measured usage. Generic types use a modest smart-device estimate.
    internal static int EstimateWatts(string deviceType) => string.Join(" ", deviceType.Trim().ToUpperInvariant()
        .Split([' ', '-', '_', '\t'], StringSplitOptions.RemoveEmptyEntries)) switch
    {
        "LIGHTING" or "LIGHT" or "SMART LIGHT" or "BULB" or "SMART BULB" or "LED" => 9,
        "CAMERA" or "SECURITY CAMERA" or "SMART CAMERA" or "SECURITY" => 8,
        "LOCK" or "SMART LOCK" or "DOOR LOCK" or "SMART DOOR LOCK" or "SMOKE DETECTOR" or "MOTION SENSOR" => 2,
        "TV" or "SMART TV" or "TELEVISION" or "ENTERTAINMENT" => 100,
        "AC" or "SMART AC" or "AIR CONDITIONER" or "SMART AIR CONDITIONER" => 1200,
        "TEMPERATURE" or "THERMOSTAT" or "SMART THERMOSTAT" or "CLIMATE" => 5,
        "SMART PLUG" or "SMART OUTLET" or "PLUG" => 2,
        "GARAGE DOOR" or "GARAGE CONTROLLER" or "GARAGE" => 8,
        "CURTAIN CONTROLLER" or "CURTAINS" or "SMART CURTAINS" => 5,
        "SPEAKER" or "SMART SPEAKER" or "SOUNDBAR" => 15,
        "FRIDGE" or "REFRIGERATOR" => 120,
        "FAN" or "SMART FAN" => 45,
        "HEATER" or "SPACE HEATER" => 1500,
        "WASHING MACHINE" or "WASHER" => 500,
        _ => 25
    };

    private sealed record Reading(int DeviceId, decimal Kwh);
}

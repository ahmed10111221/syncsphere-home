using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace WinFormsApp2.classes;

internal sealed record LightingDevice(int Id, int RoomId, string Room, string RoomType, string Name,
    bool On, bool Online, int Level, string Color, bool Favorite, bool SupportsColor)
{
    internal int Brightness => On ? Level : 0;
}

internal sealed record LightingSample(int RoomId, int Brightness, DateTime Time);
internal sealed record LightingRoom(int Id, string Name);
internal sealed record LightingSnapshot(List<LightingDevice> Devices, List<LightingSample> History, List<LightingRoom> Rooms);
internal enum LightingAction { Power, Brightness, Color, Favorite, Settings, Night, Relax, ToggleAll }
internal sealed record LightingChange(LightingAction Action, int? DeviceId = null, int? RoomId = null,
    bool? On = null, int? Brightness = null, string? Color = null, bool? ExpectedPower = null,
    int? ExpectedLevel = null, string? ExpectedColor = null);
internal sealed record LightingResult(int Matched, int Online, int Eligible, int Changed);

internal sealed class LightingRepository
{
    internal const string TypeSql = """
        LOWER(LTRIM(RTRIM(REPLACE(REPLACE(D.DeviceType, '-', ' '), '_', ' '))))
        """;
    private const string ColorTypes = "('lighting','smart light','light','smart bulb','bulb','rgb light','color light','smart lighting')";
    internal const string LightTypes = "('lighting','smart light','light','smart bulb','bulb','rgb light','color light','smart lighting','white light','dimmer','white bulb')";
    internal const string SavedLevelSql = "COALESCE(S.Brightness, NULLIF(F.Brightness, 0), 75)";

    internal static bool IsLightingType(string type) =>
        LightTypes.Contains($"'{type.Replace('-', ' ').Replace('_', ' ').Trim().ToLowerInvariant()}'",
            StringComparison.Ordinal) && !type.Contains('\'');
    private const string StoredColor = """
        CASE WHEN UPPER(COALESCE(S.LightColor,F.LightColor)) COLLATE Latin1_General_100_BIN2
            LIKE '#[0-9A-F][0-9A-F][0-9A-F][0-9A-F][0-9A-F][0-9A-F]'
            THEN UPPER(COALESCE(S.LightColor,F.LightColor)) ELSE '#7B48F6' END
        """;
    private const string Owned = $"""
        FROM dbo.Devices D
        JOIN dbo.Rooms R ON R.RoomID=D.RoomID
        LEFT JOIN dbo.DeviceLightingSettings S ON S.DeviceID=D.DeviceID
        LEFT JOIN dbo.LightingSettings F ON F.RoomID=R.RoomID
        WHERE R.UserID=@UserID AND {TypeSql} IN {LightTypes}
        """;

    internal async Task<LightingSnapshot> LoadAsync(int userId, CancellationToken token)
    {
        ValidateUser(userId);
        using var connection = DatabaseConnection.GetConnection();
        await connection.OpenAsync(token).ConfigureAwait(false);
        using var command = new SqlCommand($"""
            SELECT D.DeviceID, R.RoomID, R.RoomName, R.RoomType, D.DeviceName, D.IsOn, D.IsOnline,
                   {SavedLevelSql},
                   {StoredColor},
                   CAST(COALESCE(S.IsFavorite, F.IsFavorite, 0) AS bit),
                   CAST(CASE WHEN {TypeSql} IN {ColorTypes} THEN 1 ELSE 0 END AS bit)
            {Owned}
            ORDER BY R.RoomName, R.RoomID, D.DeviceName, D.DeviceID;
            SELECT TOP (160) H.RoomID, H.Brightness, H.RecordedAt
            FROM dbo.LightingHistory H JOIN dbo.Rooms R ON R.RoomID=H.RoomID
            WHERE R.UserID=@UserID AND (H.ActionType IS NULL OR H.ActionType='RoomBrightness')
            ORDER BY H.RecordedAt DESC, H.HistoryID DESC;
            SELECT RoomID, RoomName FROM dbo.Rooms WHERE UserID=@UserID ORDER BY RoomName, RoomID;
            """, connection);
        command.Parameters.Add(Parameter("@UserID", SqlDbType.Int, userId));
        var devices = new List<LightingDevice>();
        var history = new List<LightingSample>();
        using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
        while (await reader.ReadAsync(token).ConfigureAwait(false))
            devices.Add(new(reader.GetInt32(0), reader.GetInt32(1), reader.GetString(2), reader.GetString(3),
                reader.GetString(4), reader.GetBoolean(5), reader.GetBoolean(6), reader.GetInt32(7),
                reader.GetString(8), reader.GetBoolean(9), reader.GetBoolean(10)));
        await reader.NextResultAsync(token).ConfigureAwait(false);
        while (await reader.ReadAsync(token).ConfigureAwait(false))
            history.Add(new(reader.GetInt32(0), reader.GetByte(1), reader.GetDateTime(2)));
        var rooms = new List<LightingRoom>();
        await reader.NextResultAsync(token).ConfigureAwait(false);
        while (await reader.ReadAsync(token).ConfigureAwait(false))
            rooms.Add(new(reader.GetInt32(0), reader.GetString(1)));
        return new(devices, history, rooms);
    }

    internal DataTable ReadActivity(int userId, int? roomId)
    {
        ValidateUser(userId);
        return DatabaseHelper.ExecuteQuery("""
            SELECT TOP (100) H.RecordedAt AS [Recorded], R.RoomName AS [Room],
                CASE WHEN H.DeviceID IS NULL THEN 'Room sample'
                     ELSE COALESCE(D.DeviceName, CONCAT('Device #', H.DeviceID)) END AS [Light],
                COALESCE(H.ActionType, 'Brightness sample') AS [Action],
                H.PreviousValue AS [Previous],
                COALESCE(H.NewValue, CONCAT(H.Brightness, '%')) AS [New]
            FROM dbo.LightingHistory H
            JOIN dbo.Rooms R ON R.RoomID=H.RoomID
            LEFT JOIN dbo.Devices D ON D.DeviceID=H.DeviceID AND D.RoomID=H.RoomID
            WHERE R.UserID=@UserID AND (@RoomID IS NULL OR H.RoomID=@RoomID)
              AND (H.ActionType IS NULL OR H.ActionType<>'RoomBrightness')
            ORDER BY H.RecordedAt DESC, H.HistoryID DESC;
            """, Parameter("@UserID", SqlDbType.Int, userId), Parameter("@RoomID", SqlDbType.Int, roomId));
    }

    internal async Task<LightingResult> ChangeAsync(int userId, LightingChange change, CancellationToken token)
    {
        ValidateUser(userId);
        using var connection = DatabaseConnection.GetConnection();
        await connection.OpenAsync(token).ConfigureAwait(false);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable, token).ConfigureAwait(false);
        var result = await ChangeAsync(connection, transaction, userId, change, token).ConfigureAwait(false);
        ValidateUser(userId);
        token.ThrowIfCancellationRequested();
        await transaction.CommitAsync(token).ConfigureAwait(false);
        return result;
    }

    internal static async Task<LightingResult> ChangeAsync(SqlConnection connection, SqlTransaction transaction,
        int userId, LightingChange change, CancellationToken token, IReadOnlyCollection<int>? deviceIds = null)
    {
        ValidateUser(userId);
        if (!Enum.IsDefined(change.Action) || change.DeviceId is <= 0 || change.RoomId is <= 0 ||
            change.Brightness is < 0 or > 100 || change.ExpectedLevel is < 1 or > 100 ||
            (change.Color is { } color && !IsHexColor(color)) ||
            (change.ExpectedColor is { } expectedColor && !IsHexColor(expectedColor)))
            throw new ArgumentException("The lighting selection or value is invalid.");

        string action = change.Action == LightingAction.Power && change.DeviceId is null
            ? change.RoomId.HasValue ? "RoomPower" : "AllPower" : change.Action.ToString();
        using var command = new SqlCommand($"""
            SET NOCOUNT ON;
            SET XACT_ABORT ON;
            DECLARE @Result int;
            EXEC @Result=sys.sp_getapplock @Resource=@Lock, @LockMode='Exclusive',
                @LockOwner='Transaction', @LockTimeout=3000;
            IF @Result<0 THROW 50040, 'Lighting is busy.', 1;
            DECLARE @Current TABLE
            (Id int PRIMARY KEY, RoomId int, IsOn bit, Online bit, Level int, Color char(7), Favorite bit, SupportsColor bit);
            INSERT @Current
            SELECT D.DeviceID, R.RoomID, D.IsOn, D.IsOnline,
                   {SavedLevelSql},
                   {StoredColor},
                   COALESCE(S.IsFavorite,F.IsFavorite,0),
                   CASE WHEN {TypeSql} IN {ColorTypes} THEN 1 ELSE 0 END
            {Owned.Replace("FROM dbo.Devices D", "FROM dbo.Devices D WITH (UPDLOCK, HOLDLOCK)")}
              AND (@DeviceID IS NULL OR D.DeviceID=@DeviceID)
              AND (@RoomID IS NULL OR R.RoomID=@RoomID)
              AND (@Devices IS NULL OR D.DeviceID IN (SELECT Id FROM OPENJSON(@Devices) WITH (Id int '$')));

            DECLARE @Next TABLE (Id int PRIMARY KEY, IsOn bit, Level int, Color char(7), Favorite bit);
            INSERT @Next
            SELECT Id,
                   CASE WHEN @Action IN ('Night','Relax') THEN 1
                        WHEN @Action='ToggleAll' THEN IIF(EXISTS (SELECT 1 FROM @Current WHERE Online=1 AND IsOn=1),0,1)
                        WHEN @Brightness IS NOT NULL THEN IIF(@Brightness=0,0,1)
                        ELSE COALESCE(@On,IsOn) END,
                   COALESCE(NULLIF(@Brightness,0),Level),
                   CASE WHEN SupportsColor=1 THEN COALESCE(@Color,Color) ELSE Color END,
                   CASE WHEN @Action='Favorite' THEN 1-Favorite ELSE Favorite END
            FROM @Current WHERE Online=1 AND (@Action NOT IN ('Color','Settings') OR @Color IS NULL OR SupportsColor=1)
                AND (@ExpectedPower IS NULL OR IsOn=@ExpectedPower)
                AND (@ExpectedLevel IS NULL OR Level=@ExpectedLevel)
                AND (@ExpectedColor IS NULL OR Color=@ExpectedColor);

            DECLARE @Eligible int = (SELECT COUNT(*) FROM @Next);
            DELETE N FROM @Next N JOIN @Current C ON C.Id=N.Id
            WHERE N.IsOn=C.IsOn AND N.Level=C.Level AND N.Color=C.Color AND N.Favorite=C.Favorite;

            UPDATE D SET IsOn=N.IsOn FROM dbo.Devices D JOIN @Next N ON N.Id=D.DeviceID
            WHERE D.IsOn<>N.IsOn;
            UPDATE S SET Brightness=N.Level, LightColor=N.Color, IsFavorite=N.Favorite, UpdatedAt=SYSDATETIME()
                FROM dbo.DeviceLightingSettings S JOIN @Next N ON N.Id=S.DeviceID;
            INSERT dbo.DeviceLightingSettings(DeviceID,Brightness,LightColor,IsFavorite)
            SELECT N.Id,N.Level,N.Color,N.Favorite FROM @Next N WHERE NOT EXISTS
                (SELECT 1 FROM dbo.DeviceLightingSettings S WHERE S.DeviceID=N.Id);

            INSERT dbo.LightingHistory(RoomID,DeviceID,Brightness,ActionType,PreviousValue,NewValue)
            SELECT C.RoomId,C.Id,IIF(N.IsOn=1,N.Level,0),@Action,
                   CASE WHEN @Action='Favorite' THEN IIF(C.Favorite=1,'Favorite','Unstarred')
                        ELSE CONCAT(IIF(C.IsOn=1,'On','Off'),' / ',IIF(C.IsOn=1,C.Level,0),'% / ',C.Color) END,
                   CASE WHEN @Action='Favorite' THEN IIF(N.Favorite=1,'Favorite','Unstarred')
                        ELSE CONCAT(IIF(N.IsOn=1,'On','Off'),' / ',IIF(N.IsOn=1,N.Level,0),'% / ',N.Color) END
            FROM @Next N JOIN @Current C ON C.Id=N.Id;

            -- The device audit and room chart have different levels of aggregation.
            INSERT dbo.LightingHistory(RoomID,Brightness,ActionType)
            SELECT D.RoomID,
                   CAST(ROUND(AVG(CAST(CASE WHEN D.IsOn=1 AND D.IsOnline=1 THEN {SavedLevelSql} ELSE 0 END AS decimal(9,2))),0) AS tinyint),
                   'RoomBrightness'
            FROM dbo.Devices D
            JOIN dbo.Rooms R ON R.RoomID=D.RoomID
            LEFT JOIN dbo.DeviceLightingSettings S ON S.DeviceID=D.DeviceID
            LEFT JOIN dbo.LightingSettings F ON F.RoomID=D.RoomID
            WHERE R.UserID=@UserID AND {TypeSql} IN {LightTypes}
              AND EXISTS (
                  SELECT 1 FROM @Next N JOIN @Current C ON C.Id=N.Id
                  WHERE C.RoomId=R.RoomID AND (N.IsOn<>C.IsOn OR (N.IsOn=1 AND N.Level<>C.Level))
              )
            GROUP BY D.RoomID;

            SELECT (SELECT COUNT(*) FROM @Current),
                   (SELECT COUNT(*) FROM @Current WHERE Online=1), @Eligible,
                   (SELECT COUNT(*) FROM @Next);
            """, connection, transaction);
        command.Parameters.AddRange(new[]
        {
            Parameter("@UserID", SqlDbType.Int, userId),
            Text("@Lock", 100, $"SmartHome.Lighting.{userId}"),
            Parameter("@DeviceID", SqlDbType.Int, change.DeviceId),
            Parameter("@RoomID", SqlDbType.Int, change.RoomId),
            Text("@Devices", -1, deviceIds is null ? null : JsonSerializer.Serialize(deviceIds)),
            Text("@Action", 32, action),
            Parameter("@On", SqlDbType.Bit, change.On),
            Parameter("@Brightness", SqlDbType.Int, change.Brightness),
            Text("@Color", 7, change.Color?.ToUpperInvariant()),
            Parameter("@ExpectedPower", SqlDbType.Bit, change.ExpectedPower),
            Parameter("@ExpectedLevel", SqlDbType.Int, change.ExpectedLevel),
            Text("@ExpectedColor", 7, change.ExpectedColor)
        });
        LightingResult result;
        using (var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false))
        {
            await reader.ReadAsync(token).ConfigureAwait(false);
            result = new(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(3));
        }
        ValidateUser(userId);
        return result;
    }

    private static void ValidateUser(int userId)
    {
        if (userId <= 0 || userId != UserSession.UserID)
            throw new InvalidOperationException("Sign in to control your lights.");
    }

    private static bool IsHexColor(string value) => value.Length == 7 && value[0] == '#' &&
        value.Skip(1).All(Uri.IsHexDigit);

    private static SqlParameter Parameter(string name, SqlDbType type, object? value) =>
        new(name, type) { Value = value ?? DBNull.Value };

    private static SqlParameter Text(string name, int length, string? value) =>
        new(name, SqlDbType.NVarChar, length) { Value = (object?)value ?? DBNull.Value };
}

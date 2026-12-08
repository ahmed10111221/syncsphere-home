
using System;
using System.Data;
using System.Globalization;
using System.Threading;
using Microsoft.Data.SqlClient;

namespace WinFormsApp2.classes
{
    public static class AutomationActionExecutor
    {
        // ==========================================
        // EXECUTION RESULT
        // ==========================================

        public sealed class ExecutionResult
        {
            public string Status { get; set; } = "";

            public int AffectedDevices { get; set; }

            public string? ErrorMessage { get; set; }
        }


        // ==========================================
        // EXECUTE AUTOMATION ACTION
        // ==========================================

        public static ExecutionResult ExecuteAction(
            SqlConnection connection,
            SqlTransaction transaction,
            int userID,
            string actionType,
            int? deviceID,
            string? actionValue,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string action =
                actionType.Trim().ToLowerInvariant();

            switch (action)
            {
                case "turn on lights":

                    return UpdateLighting(connection, transaction, userID,
                        new(LightingAction.Power, deviceID, On: true), cancellationToken);


                case "turn off lights":

                    return UpdateLighting(connection, transaction, userID,
                        new(LightingAction.Power, deviceID, On: false), cancellationToken);


                case "activate security":

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        "Security",
                        true,
                        cancellationToken
                    );


                case "deactivate security":

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        "Security",
                        false,
                        cancellationToken
                    );


                case "turn on tv":

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        "TV",
                        true,
                        cancellationToken
                    );


                case "turn off tv":

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        "TV",
                        false,
                        cancellationToken
                    );


                case "turn on device":

                    if (!deviceID.HasValue)
                    {
                        return Skipped(
                            "No device selected."
                        );
                    }

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        null,
                        true,
                        cancellationToken
                    );


                case "turn off device":

                    if (!deviceID.HasValue)
                    {
                        return Skipped(
                            "No device selected."
                        );
                    }

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        null,
                        false,
                        cancellationToken
                    );


                case "dim lights":
                    if (!int.TryParse(actionValue?.Trim().TrimEnd('%'), NumberStyles.Integer,
                            CultureInfo.InvariantCulture, out int level) || level is < 0 or > 100)
                        return Skipped("Set a lighting brightness from 0 to 100.");
                    return UpdateLighting(connection, transaction, userID,
                        new(LightingAction.Brightness, deviceID, Brightness: level), cancellationToken);


                case "set temperature":

                    return Skipped(
                        "Temperature control is not " +
                        "integrated yet."
                    );


                case "lock doors":

                    return Skipped(
                        "Door lock control is not " +
                        "integrated yet."
                    );


                case "send notification":

                    return Skipped(
                        "Notification execution is not " +
                        "integrated yet."
                    );


                default:

                    return Skipped(
                        "Unsupported action: " +
                        actionType
                    );
            }
        }


        // ==========================================
        // UPDATE DEVICE STATE
        // ==========================================

        private static ExecutionResult UpdateLighting(SqlConnection connection, SqlTransaction transaction,
            int userId, LightingChange change, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var result = LightingRepository.ChangeAsync(connection, transaction, userId, change,
                    cancellationToken).GetAwaiter().GetResult();
                cancellationToken.ThrowIfCancellationRequested();
                return result.Changed == 0
                    ? Skipped("No matching online lights require a change.")
                    : new ExecutionResult { Status = "Success", AffectedDevices = result.Changed };
            }
            catch (Exception ex) when (DatabaseHelper.IsCancellationException(ex, cancellationToken))
            {
                if (ex is OperationCanceledException)
                    throw;

                throw new OperationCanceledException("Lighting automation action was cancelled.", ex, cancellationToken);
            }
        }

        private static ExecutionResult UpdateDeviceState(
            SqlConnection connection,
            SqlTransaction transaction,
            int userID,
            int? deviceID,
            string? deviceType,
            bool isOn,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string query = @"

                UPDATE D

                SET D.IsOn = @IsOn

                FROM dbo.Devices D

                INNER JOIN dbo.Rooms R
                    ON D.RoomID = R.RoomID

                WHERE R.UserID = @UserID

                AND D.IsOnline = 1

                AND D.IsOn <> @IsOn

                AND
                (
                    @DeviceID IS NULL
                    OR D.DeviceID = @DeviceID
                )

                AND
                (
                    @DeviceType IS NULL
                    OR D.DeviceType = @DeviceType
                );
            ";

            using SqlCommand command =
                new SqlCommand(
                    query,
                    connection,
                    transaction
                );

            command.Parameters.Add(
                "@UserID",
                SqlDbType.Int
            ).Value = userID;


            command.Parameters.Add(
                "@DeviceID",
                SqlDbType.Int
            ).Value =
                deviceID.HasValue
                    ? (object)deviceID.Value
                    : DBNull.Value;


            command.Parameters.Add(
                "@DeviceType",
                SqlDbType.NVarChar,
                50
            ).Value =
                deviceType != null
                    ? (object)deviceType
                    : DBNull.Value;


            command.Parameters.Add(
                "@IsOn",
                SqlDbType.Bit
            ).Value = isOn;


            int affectedDevices;
            try
            {
                using var cancelScope = DatabaseHelper.RegisterCommandCancellation(command, cancellationToken);
                affectedDevices = command.ExecuteNonQuery();
            }
            catch (Exception ex) when (DatabaseHelper.IsCancellationException(ex, cancellationToken))
            {
                if (ex is OperationCanceledException)
                    throw;

                throw new OperationCanceledException("Device state update was cancelled.", ex, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();


            if (affectedDevices == 0)
            {
                return Skipped(
                    "No matching online devices " +
                    "require a state change."
                );
            }


            return new ExecutionResult
            {
                Status = "Success",

                AffectedDevices = affectedDevices,

                ErrorMessage = null
            };
        }


        // ==========================================
        // SKIPPED RESULT
        // ==========================================

        private static ExecutionResult Skipped(
            string message)
        {
            return new ExecutionResult
            {
                Status = "Skipped",

                AffectedDevices = 0,

                ErrorMessage = message
            };
        }
    }
}

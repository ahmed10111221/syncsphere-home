
using System;
using System.Data;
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
            string? actionValue)
        {
            string action =
                actionType.Trim().ToLowerInvariant();

            switch (action)
            {
                case "turn on lights":

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        "Lighting",
                        true
                    );


                case "turn off lights":

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        "Lighting",
                        false
                    );


                case "activate security":

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        "Security",
                        true
                    );


                case "deactivate security":

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        "Security",
                        false
                    );


                case "turn on tv":

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        "TV",
                        true
                    );


                case "turn off tv":

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        "TV",
                        false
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
                        true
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
                        false
                    );


                case "dim lights":

                    return Skipped(
                        "Brightness control is not " +
                        "integrated yet."
                    );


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

        private static ExecutionResult UpdateDeviceState(
            SqlConnection connection,
            SqlTransaction transaction,
            int userID,
            int? deviceID,
            string? deviceType,
            bool isOn)
        {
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


            int affectedDevices =
                command.ExecuteNonQuery();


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

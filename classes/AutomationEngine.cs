
using System;
using System.Data;
using System.Diagnostics;
using Microsoft.Data.SqlClient;

namespace WinFormsApp2.classes
{
    public sealed class AutomationEngine : IDisposable
    {
        private readonly System.Windows.Forms.Timer timer;

        private bool isRunning;

        private bool isDisposed;

        private DateTime lastCheck;

        public event EventHandler? AutomationExecuted;


        // ==========================================
        // CONSTRUCTOR
        // ==========================================

        public AutomationEngine()
        {
            timer = new System.Windows.Forms.Timer();

            timer.Interval = 5000;

            timer.Tick += Timer_Tick;
        }


        // ==========================================
        // START ENGINE
        // ==========================================

        public void Start()
        {
            if (isDisposed ||
                !UserSession.IsLoggedIn ||
                timer.Enabled)
            {
                return;
            }

            lastCheck = DateTime.Now;

            timer.Start();
        }


        // ==========================================
        // STOP ENGINE
        // ==========================================

        public void Stop()
        {
            timer.Stop();
        }


        // ==========================================
        // TIMER TICK
        // ==========================================

        private void Timer_Tick(
            object? sender,
            EventArgs e)
        {
            if (isRunning || isDisposed)
                return;

            if (!UserSession.IsLoggedIn)
            {
                Stop();

                return;
            }

            isRunning = true;

            try
            {
                DateTime currentTime =
                    DateTime.Now;

                if (currentTime < lastCheck)
                {
                    lastCheck = currentTime;

                    return;
                }

                int userID =
                    UserSession.UserID;

                bool executed =
                    CheckScheduledRoutines(
                        userID,
                        lastCheck,
                        currentTime
                    );

                lastCheck = currentTime;

                if (executed)
                {
                    AutomationExecuted?.Invoke(
                        this,
                        EventArgs.Empty
                    );
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(
                    "Automation Engine Error: " +
                    ex.Message
                );
            }
            finally
            {
                isRunning = false;
            }
        }


        // ==========================================
        // CHECK SCHEDULED ROUTINES
        // ==========================================

        private bool CheckScheduledRoutines(
            int userID,
            DateTime fromTime,
            DateTime toTime)
        {
            bool executed = false;

            // Check every date covered by the interval.
            for (
                DateTime date = fromTime.Date;
                date <= toTime.Date;
                date = date.AddDays(1)
            )
            {
                DataTable schedules =
                    LoadSchedules(
                        userID,
                        date
                    );

                foreach (DataRow row in schedules.Rows)
                {
                    int routineID =
                        Convert.ToInt32(
                            row["RoutineID"]
                        );

                    int scheduleID =
                        Convert.ToInt32(
                            row["ScheduleID"]
                        );

                    TimeSpan startTime =
                        (TimeSpan)row["StartTime"];

                    DateTime scheduledAt =
                        date.Add(startTime);

                    // Match the current execution window.
                    if (scheduledAt <= fromTime ||
                        scheduledAt > toTime)
                    {
                        continue;
                    }

                    // Normalize to DATETIME2(0).
                    scheduledAt = new DateTime(
                        scheduledAt.Year,
                        scheduledAt.Month,
                        scheduledAt.Day,
                        scheduledAt.Hour,
                        scheduledAt.Minute,
                        scheduledAt.Second
                    );

                    if (ExecuteRoutine(
                        userID,
                        routineID,
                        scheduleID,
                        scheduledAt))
                    {
                        executed = true;
                    }
                }
            }

            return executed;
        }


        // ==========================================
        // LOAD ENABLED SCHEDULES
        // ==========================================

        private DataTable LoadSchedules(
            int userID,
            DateTime date)
        {
            string query = @"

                SELECT
                    S.ScheduleID,
                    S.RoutineID,
                    S.StartTime

                FROM dbo.Schedules S

                INNER JOIN dbo.Routines R
                    ON S.RoutineID = R.RoutineID

                WHERE R.UserID = @UserID

                AND R.IsEnabled = 1

                AND S.IsEnabled = 1

                AND
                (
                    S.StartDate IS NULL
                    OR S.StartDate <= @Date
                )

                AND
                (
                    S.EndDate IS NULL
                    OR S.EndDate >= @Date
                )

                AND
                (
                    EXISTS
                    (
                        SELECT 1

                        FROM dbo.ScheduleDays SD

                        WHERE SD.ScheduleID =
                            S.ScheduleID

                        AND SD.DayOfWeek =
                            @DayOfWeek
                    )

                    OR
                    (
                        S.StartDate = @Date

                        AND S.EndDate = @Date

                        AND NOT EXISTS
                        (
                            SELECT 1

                            FROM dbo.ScheduleDays SD

                            WHERE SD.ScheduleID =
                                S.ScheduleID
                        )
                    )
                )

                ORDER BY
                    S.StartTime,
                    S.ScheduleID;
            ";

            return DatabaseHelper.ExecuteQuery(
                query,

                new SqlParameter(
                    "@UserID",
                    SqlDbType.Int
                )
                {
                    Value = userID
                },

                new SqlParameter(
                    "@Date",
                    SqlDbType.Date
                )
                {
                    Value = date.Date
                },

                new SqlParameter(
                    "@DayOfWeek",
                    SqlDbType.TinyInt
                )
                {
                    Value = (byte)date.DayOfWeek
                }
            );
        }


        // ==========================================
        // EXECUTE ROUTINE
        // ==========================================

        private bool ExecuteRoutine(
            int userID,
            int routineID,
            int scheduleID,
            DateTime scheduledAt)
        {
            bool executed = false;

            string query = @"

                SELECT
                    A.ActionID,
                    A.ActionType,
                    A.ActionValue,
                    A.DeviceID

                FROM dbo.RoutineActions A

                INNER JOIN dbo.Routines R
                    ON A.RoutineID = R.RoutineID

                WHERE A.RoutineID = @RoutineID

                AND R.UserID = @UserID

                AND R.IsEnabled = 1

                ORDER BY
                    A.ActionOrder,
                    A.ActionID;
            ";

            DataTable actions =
                DatabaseHelper.ExecuteQuery(
                    query,

                    new SqlParameter(
                        "@RoutineID",
                        SqlDbType.Int
                    )
                    {
                        Value = routineID
                    },

                    new SqlParameter(
                        "@UserID",
                        SqlDbType.Int
                    )
                    {
                        Value = userID
                    }
                );

            foreach (DataRow row in actions.Rows)
            {
                int actionID =
                    Convert.ToInt32(
                        row["ActionID"]
                    );

                string actionType =
                    row["ActionType"]
                        .ToString() ?? "";

                string? actionValue =
                    row["ActionValue"] == DBNull.Value
                        ? null
                        : row["ActionValue"].ToString();

                int? deviceID =
                    row["DeviceID"] == DBNull.Value
                        ? null
                        : Convert.ToInt32(
                            row["DeviceID"]
                        );

                if (ExecuteSingleAction(
                    userID,
                    routineID,
                    scheduleID,
                    actionID,
                    actionType,
                    deviceID,
                    actionValue,
                    scheduledAt))
                {
                    executed = true;
                }
            }

            return executed;
        }


        // ==========================================
        // EXECUTE SINGLE ACTION
        // ==========================================

        private bool ExecuteSingleAction(
            int userID,
            int routineID,
            int scheduleID,
            int actionID,
            string actionType,
            int? deviceID,
            string? actionValue,
            DateTime scheduledAt)
        {
            using SqlConnection connection =
                DatabaseConnection.GetConnection();

            connection.Open();

            using SqlTransaction transaction =
                connection.BeginTransaction(
                    IsolationLevel.Serializable
                );

            try
            {
                // Prevent duplicate execution.
                if (AlreadyExecuted(
                    connection,
                    transaction,
                    userID,
                    scheduleID,
                    actionID,
                    scheduledAt))
                {
                    transaction.Commit();

                    return false;
                }

                // Recheck ownership and enabled status.
                if (!CanExecute(
                    connection,
                    transaction,
                    userID,
                    routineID,
                    scheduleID,
                    actionID))
                {
                    transaction.Commit();

                    return false;
                }

                AutomationActionExecutor.ExecutionResult result =
                    AutomationActionExecutor.ExecuteAction(
                        connection,
                        transaction,
                        userID,
                        actionType,
                        deviceID,
                        actionValue
                    );

                SaveExecutionLog(
                    connection,
                    transaction,
                    userID,
                    routineID,
                    scheduleID,
                    actionID,
                    actionType,
                    scheduledAt,
                    result.Status,
                    result.AffectedDevices,
                    result.ErrorMessage
                );

                transaction.Commit();

                return true;
            }
            catch (Exception ex)
            {
                try
                {
                    transaction.Rollback();
                }
                catch (Exception rollbackError)
                {
                    Debug.WriteLine(
                        rollbackError.Message
                    );
                }

                Debug.WriteLine(
                    "Action execution failed: " +
                    ex.Message
                );

                SaveFailureLog(
                    userID,
                    routineID,
                    scheduleID,
                    actionID,
                    actionType,
                    scheduledAt,
                    ex.Message
                );

                return false;
            }
        }


        // ==========================================
        // CHECK ENABLED STATUS
        // ==========================================

        private bool CanExecute(
            SqlConnection connection,
            SqlTransaction transaction,
            int userID,
            int routineID,
            int scheduleID,
            int actionID)
        {
            string query = @"

                SELECT COUNT(*)

                FROM dbo.Routines R

                INNER JOIN dbo.Schedules S
                    ON R.RoutineID = S.RoutineID

                INNER JOIN dbo.RoutineActions A
                    ON R.RoutineID = A.RoutineID

                WHERE R.UserID = @UserID

                AND R.RoutineID = @RoutineID

                AND S.ScheduleID = @ScheduleID

                AND A.ActionID = @ActionID

                AND R.IsEnabled = 1

                AND S.IsEnabled = 1;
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
                "@RoutineID",
                SqlDbType.Int
            ).Value = routineID;

            command.Parameters.Add(
                "@ScheduleID",
                SqlDbType.Int
            ).Value = scheduleID;

            command.Parameters.Add(
                "@ActionID",
                SqlDbType.Int
            ).Value = actionID;

            return Convert.ToInt32(
                command.ExecuteScalar()
            ) > 0;
        }


        // ==========================================
        // PREVENT DUPLICATE EXECUTION
        // ==========================================

        private bool AlreadyExecuted(
            SqlConnection connection,
            SqlTransaction transaction,
            int userID,
            int scheduleID,
            int actionID,
            DateTime scheduledAt)
        {
            string query = @"

                SELECT COUNT(*)

                FROM dbo.AutomationExecutionLogs
                WITH (UPDLOCK, HOLDLOCK)

                WHERE UserID = @UserID

                AND ScheduleID = @ScheduleID

                AND ActionID = @ActionID

                AND ScheduledAt = @ScheduledAt;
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
                "@ScheduleID",
                SqlDbType.Int
            ).Value = scheduleID;

            command.Parameters.Add(
                "@ActionID",
                SqlDbType.Int
            ).Value = actionID;

            command.Parameters.Add(
                "@ScheduledAt",
                SqlDbType.DateTime2
            ).Value = scheduledAt;

            return Convert.ToInt32(
                command.ExecuteScalar()
            ) > 0;
        }


        // ==========================================
        // SAVE EXECUTION LOG
        // ==========================================

        private void SaveExecutionLog(
            SqlConnection connection,
            SqlTransaction transaction,
            int userID,
            int routineID,
            int scheduleID,
            int actionID,
            string actionType,
            DateTime scheduledAt,
            string status,
            int affectedDevices,
            string? errorMessage)
        {
            string query = @"

                INSERT INTO dbo.AutomationExecutionLogs
                (
                    UserID,
                    RoutineID,
                    ScheduleID,
                    ActionID,
                    ActionType,
                    ScheduledAt,
                    ExecutedAt,
                    ExecutionStatus,
                    AffectedDevices,
                    ErrorMessage
                )

                VALUES
                (
                    @UserID,
                    @RoutineID,
                    @ScheduleID,
                    @ActionID,
                    @ActionType,
                    @ScheduledAt,
                    SYSDATETIME(),
                    @ExecutionStatus,
                    @AffectedDevices,
                    @ErrorMessage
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
                "@RoutineID",
                SqlDbType.Int
            ).Value = routineID;

            command.Parameters.Add(
                "@ScheduleID",
                SqlDbType.Int
            ).Value = scheduleID;

            command.Parameters.Add(
                "@ActionID",
                SqlDbType.Int
            ).Value = actionID;

            command.Parameters.Add(
                "@ActionType",
                SqlDbType.NVarChar,
                100
            ).Value = actionType;

            command.Parameters.Add(
                "@ScheduledAt",
                SqlDbType.DateTime2
            ).Value = scheduledAt;

            command.Parameters.Add(
                "@ExecutionStatus",
                SqlDbType.NVarChar,
                20
            ).Value = status;

            command.Parameters.Add(
                "@AffectedDevices",
                SqlDbType.Int
            ).Value = affectedDevices;

            if (errorMessage != null &&
                errorMessage.Length > 500)
            {
                errorMessage =
                    errorMessage.Substring(0, 500);
            }

            command.Parameters.Add(
                "@ErrorMessage",
                SqlDbType.NVarChar,
                500
            ).Value =
                errorMessage == null
                    ? DBNull.Value
                    : (object)errorMessage;

            command.ExecuteNonQuery();
        }


        // ==========================================
        // SAVE FAILED EXECUTION
        // ==========================================

        private void SaveFailureLog(
            int userID,
            int routineID,
            int scheduleID,
            int actionID,
            string actionType,
            DateTime scheduledAt,
            string errorMessage)
        {
            try
            {
                using SqlConnection connection =
                    DatabaseConnection.GetConnection();

                connection.Open();

                using SqlTransaction transaction =
                    connection.BeginTransaction(
                        IsolationLevel.Serializable
                    );

                if (!AlreadyExecuted(
                    connection,
                    transaction,
                    userID,
                    scheduleID,
                    actionID,
                    scheduledAt))
                {
                    SaveExecutionLog(
                        connection,
                        transaction,
                        userID,
                        routineID,
                        scheduleID,
                        actionID,
                        actionType,
                        scheduledAt,
                        "Failed",
                        0,
                        errorMessage
                    );
                }

                transaction.Commit();
            }
            catch (Exception ex)
            {
                Debug.WriteLine(
                    "Unable to save failure log: " +
                    ex.Message
                );
            }
        }


        // ==========================================
        // DISPOSE ENGINE
        // ==========================================

        public void Dispose()
        {
            if (isDisposed)
                return;

            isDisposed = true;

            timer.Stop();

            timer.Tick -= Timer_Tick;

            timer.Dispose();
        }
    }
}

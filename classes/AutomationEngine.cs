using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace WinFormsApp2.classes
{
    public sealed record AutomationEngineSnapshot(
        bool IsRunning,
        int WorkerThreadId,
        int TotalCyclesCompleted,
        int TotalRoutinesExecuted,
        int TotalActionsSucceeded,
        int TotalActionsSkipped,
        int TotalActionsFailed,
        int PendingManualRuns,
        string ActiveRoutineName,
        DateTime? LastCycleTime);

    public sealed record AutomationActivityEntry(
        DateTime Timestamp,
        int ThreadId,
        string Category,
        string Message);

    public sealed record AutomationBatchProgress(
        int Percentage,
        string Status,
        string CurrentRoutineName,
        int CompletedRoutines,
        int TotalRoutines,
        int SucceededActions,
        int SkippedActions,
        int FailedActions,
        string DetailMessage);

    public sealed record AutomationBatchResult(
        int RoutinesProcessed,
        int SucceededActions,
        int SkippedActions,
        int FailedActions,
        int WorkerThreadId,
        TimeSpan Duration);

    public sealed class AutomationStatusEventArgs : EventArgs
    {
        public AutomationEngineSnapshot Snapshot { get; }
        public string StatusMessage { get; }

        public AutomationStatusEventArgs(AutomationEngineSnapshot snapshot, string statusMessage)
        {
            Snapshot = snapshot;
            StatusMessage = statusMessage;
        }
    }

    /// <summary>
    /// Background multithreaded automation engine using an explicit Worker Thread (Thread + Thread.Start),
    /// lock-based synchronization for shared runtime counters/logs/queues, Task-based batch execution
    /// with IProgress&lt;T&gt; and CancellationToken, and safe graceful shutdown.
    /// </summary>
    public sealed class AutomationEngine : IDisposable
    {
        private const int PollIntervalMs = 5000;
        private const int MaxActivityLogEntries = 120;

        private sealed record ManualRoutineRequest(int UserId, int RoutineId, string RoutineName);

        // Dedicated locks protecting lifecycle transitions and shared runtime state against race conditions
        private readonly object lifecycleLock = new();
        private readonly object stateLock = new();

        private readonly AutoResetEvent wakeSignal = new(false);
        private readonly List<AutomationActivityEntry> recentActivities = new();
        private readonly Queue<ManualRoutineRequest> manualQueue = new();

        private Thread? workerThread;
        private CancellationTokenSource? workerCts;
        private bool isEngineRunning;
        private bool isDisposed;
        private DateTime lastCheck;

        // Shared counters protected exclusively via lock(stateLock)
        private int workerThreadId;
        private int totalCyclesCompleted;
        private int totalRoutinesExecuted;
        private int totalActionsSucceeded;
        private int totalActionsSkipped;
        private int totalActionsFailed;
        private string activeRoutineName = "Idle";
        private DateTime? lastCycleTime;

        public event EventHandler? AutomationExecuted;
        public event EventHandler<AutomationStatusEventArgs>? StatusChanged;
        public event EventHandler<AutomationActivityEntry>? ActivityLogged;

        public bool IsRunning
        {
            get
            {
                lock (stateLock)
                {
                    return isEngineRunning;
                }
            }
        }

        // ==========================================
        // CONSTRUCTOR
        // ==========================================

        public AutomationEngine()
        {
            lastCheck = DateTime.Now;
        }

        // ==========================================
        // THREAD-SAFE SNAPSHOTS (LOCK-PROTECTED)
        // ==========================================

        public AutomationEngineSnapshot GetSnapshot()
        {
            lock (stateLock)
            {
                return new AutomationEngineSnapshot(
                    isEngineRunning,
                    workerThreadId,
                    totalCyclesCompleted,
                    totalRoutinesExecuted,
                    totalActionsSucceeded,
                    totalActionsSkipped,
                    totalActionsFailed,
                    manualQueue.Count,
                    activeRoutineName,
                    lastCycleTime);
            }
        }

        public IReadOnlyList<AutomationActivityEntry> GetRecentActivities()
        {
            lock (stateLock)
            {
                return recentActivities.ToArray();
            }
        }

        // ==========================================
        // START WORKER THREAD (Thread + Thread.Start)
        // ==========================================

        public void Start()
        {
            CancellationToken token;
            int startedThreadId;

            lock (lifecycleLock)
            {
                if (isDisposed || !UserSession.IsLoggedIn || isEngineRunning)
                    return;

                workerCts?.Dispose();
                workerCts = new CancellationTokenSource();
                token = workerCts.Token;
                lastCheck = DateTime.Now;

                Thread thread = new Thread(() => WorkerLoop(token))
                {
                    Name = "AutomationEngineWorker",
                    IsBackground = true
                };

                workerThread = thread;

                lock (stateLock)
                {
                    isEngineRunning = true;
                    workerThreadId = thread.ManagedThreadId;
                    activeRoutineName = "Monitoring Schedules";
                    startedThreadId = workerThreadId;
                }

                thread.Start();
            }

            RecordActivity("Engine", $"Background Worker Thread #{startedThreadId} started (5s schedule interval).");
            RaiseStatusChanged($"Running on Worker Thread #{startedThreadId}");
        }

        // ==========================================
        // STOP WORKER THREAD SAFELY
        // ==========================================

        public void Stop()
        {
            CancellationTokenSource? ctsToCancel;
            Thread? threadToStop;
            bool wasRunning;

            lock (lifecycleLock)
            {
                wasRunning = isEngineRunning;
                ctsToCancel = workerCts;
                threadToStop = workerThread;
                workerCts = null;
                workerThread = null;

                lock (stateLock)
                {
                    isEngineRunning = false;
                    activeRoutineName = "Stopped";
                }
            }

            if (ctsToCancel != null)
            {
                try
                {
                    ctsToCancel.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // Already disposed.
                }
            }

            try
            {
                wakeSignal.Set();
            }
            catch (ObjectDisposedException)
            {
                // Already disposed during shutdown.
            }

            // Never block the calling thread if it could be the WinForms UI thread while worker exits;
            // only join briefly if called from a non-UI background thread.
            if (threadToStop != null &&
                threadToStop.IsAlive &&
                Thread.CurrentThread.ManagedThreadId != threadToStop.ManagedThreadId &&
                SynchronizationContext.Current == null)
            {
                threadToStop.Join(TimeSpan.FromSeconds(2));
            }

            ctsToCancel?.Dispose();

            if (wasRunning)
            {
                RecordActivity("Engine", "Background Automation Worker Thread stopped safely.");
                RaiseStatusChanged("Worker Stopped");
            }
        }

        public Task StopAsync()
        {
            return Task.Run(Stop);
        }

        // ==========================================
        // QUEUE MANUAL ROUTINE ON WORKER THREAD
        // ==========================================

        public bool QueueRoutineExecution(int routineId, string routineName)
        {
            if (isDisposed || !UserSession.IsLoggedIn)
                return false;

            int userId = UserSession.UserID;
            string safeName = string.IsNullOrWhiteSpace(routineName) ? $"Routine #{routineId}" : routineName.Trim();

            lock (stateLock)
            {
                manualQueue.Enqueue(new ManualRoutineRequest(userId, routineId, safeName));
            }

            RecordActivity("Queue", $"Queued '{safeName}' for background worker execution.");

            if (!IsRunning)
            {
                // Execute on an explicit background worker Thread if the continuous scheduler is currently paused.
                Thread onDemandWorker = new Thread(() =>
                {
                    try
                    {
                        ProcessManualQueue(CancellationToken.None);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine("On-demand routine worker failed: " + ex.Message);
                        RecordActivity("Error", $"On-demand worker error: {ex.Message}");
                    }
                })
                {
                    Name = $"AutomationManualWorker_{routineId}",
                    IsBackground = true
                };

                onDemandWorker.Start();
            }
            else
            {
                try
                {
                    wakeSignal.Set();
                }
                catch (ObjectDisposedException)
                {
                    return false;
                }
            }

            RaiseStatusChanged($"Queued '{safeName}'");
            return true;
        }

        // ==========================================
        // RUN ALL ENABLED ROUTINES ASYNC (BATCH)
        // ==========================================

        public async Task<AutomationBatchResult> RunAllEnabledRoutinesAsync(
            int userId,
            IProgress<AutomationBatchProgress>? progress,
            CancellationToken cancellationToken)
        {
            if (userId <= 0)
                throw new InvalidOperationException("Please log in to run automation routines.");

            var stopwatch = Stopwatch.StartNew();

            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new AutomationBatchProgress(
                5,
                "In Progress",
                "Loading Routines",
                0,
                0,
                0,
                0,
                0,
                "Loading enabled automation routines from database..."));

            using DataTable routinesTable = await DatabaseHelper.ExecuteQueryAsync(
                @"SELECT RoutineID, RoutineName
                  FROM dbo.Routines
                  WHERE UserID = @UserID AND IsEnabled = 1
                  ORDER BY RoutineID;",
                cancellationToken,
                new SqlParameter("@UserID", SqlDbType.Int) { Value = userId }).ConfigureAwait(false);

            return await Task.Run(() =>
            {
                int currentThreadId = Environment.CurrentManagedThreadId;
                int totalRoutines = routinesTable.Rows.Count;
                int completed = 0;
                int batchSucceeded = 0;
                int batchSkipped = 0;
                int batchFailed = 0;
                bool anyChanged = false;

                if (totalRoutines == 0)
                {
                    stopwatch.Stop();
                    RecordActivity("Batch", "No enabled automation routines available to execute.");
                    progress?.Report(new AutomationBatchProgress(
                        100,
                        "Completed",
                        "None",
                        0,
                        0,
                        0,
                        0,
                        0,
                        "No enabled routines found."));
                    return new AutomationBatchResult(0, 0, 0, 0, currentThreadId, stopwatch.Elapsed);
                }

                RecordActivity("Batch", $"Starting background batch run of {totalRoutines} enabled routine(s) on Worker Thread #{currentThreadId}.");

                try
                {
                    foreach (DataRow row in routinesTable.Rows)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        int routineId = Convert.ToInt32(row["RoutineID"]);
                        string routineName = Convert.ToString(row["RoutineName"]) ?? $"Routine #{routineId}";

                        SetActiveRoutine($"Batch: {routineName}");
                        int startPct = 10 + (int)Math.Round((completed / (double)totalRoutines) * 85.0);
                        progress?.Report(new AutomationBatchProgress(
                            Math.Min(95, startPct),
                            "In Progress",
                            routineName,
                            completed,
                            totalRoutines,
                            batchSucceeded,
                            batchSkipped,
                            batchFailed,
                            $"Executing '{routineName}' ({completed + 1}/{totalRoutines}) on Worker Thread #{currentThreadId}..."));

                        DateTime runAt = NormalizeTimestamp(DateTime.Now);
                        var stats = ExecuteRoutineCore(
                            userId,
                            routineId,
                            routineName,
                            scheduleID: 0,
                            scheduledAt: runAt,
                            requireScheduleEnabled: false,
                            cancellationToken: cancellationToken);

                        batchSucceeded += stats.Succeeded;
                        batchSkipped += stats.Skipped;
                        batchFailed += stats.Failed;
                        if (stats.Succeeded > 0)
                            anyChanged = true;

                        completed++;

                        int donePct = 10 + (int)Math.Round((completed / (double)totalRoutines) * 85.0);
                        progress?.Report(new AutomationBatchProgress(
                            Math.Min(95, donePct),
                            "In Progress",
                            routineName,
                            completed,
                            totalRoutines,
                            batchSucceeded,
                            batchSkipped,
                            batchFailed,
                            $"Finished '{routineName}' — Success: {stats.Succeeded}, Skipped: {stats.Skipped}, Failed: {stats.Failed}."));

                        // Cooperative cancellation pause between routines so user can observe and cancel safely
                        if (completed < totalRoutines && cancellationToken.WaitHandle.WaitOne(250))
                            cancellationToken.ThrowIfCancellationRequested();
                    }

                    stopwatch.Stop();

                    if (anyChanged)
                    {
                        AutomationExecuted?.Invoke(this, EventArgs.Empty);
                    }

                    RecordActivity(
                        "Batch",
                        $"Batch completed ({completed} routines) — Success: {batchSucceeded}, Skipped: {batchSkipped}, Failed: {batchFailed} in {stopwatch.Elapsed.TotalSeconds:0.00}s.");

                    progress?.Report(new AutomationBatchProgress(
                        100,
                        "Completed",
                        "Completed",
                        completed,
                        totalRoutines,
                        batchSucceeded,
                        batchSkipped,
                        batchFailed,
                        $"Completed {completed} routine(s) in {stopwatch.Elapsed.TotalSeconds:0.00}s (Success: {batchSucceeded}, Skipped: {batchSkipped}, Failed: {batchFailed})."));

                    return new AutomationBatchResult(
                        completed,
                        batchSucceeded,
                        batchSkipped,
                        batchFailed,
                        currentThreadId,
                        stopwatch.Elapsed);
                }
                catch (OperationCanceledException)
                {
                    RecordActivity("Batch", $"Batch execution cancelled safely after {completed}/{totalRoutines} routine(s).");
                    throw;
                }
                finally
                {
                    SetActiveRoutine(IsRunning ? "Monitoring Schedules" : "Idle");
                    RaiseStatusChanged(IsRunning ? $"Monitoring (Thread #{GetSnapshot().WorkerThreadId})" : "Idle");
                }
            }, cancellationToken).ConfigureAwait(false);
        }

        // ==========================================
        // WORKER THREAD MAIN LOOP
        // ==========================================

        private void WorkerLoop(CancellationToken token)
        {
            int threadId = Environment.CurrentManagedThreadId;

            try
            {
                WaitHandle[] waitHandles = { wakeSignal, token.WaitHandle };

                while (!token.IsCancellationRequested && !isDisposed)
                {
                    if (!UserSession.IsLoggedIn)
                    {
                        RecordActivity("Engine", "User logged out; stopping automation worker thread.");
                        break;
                    }

                    try
                    {
                        // 1. Drain any manually queued routine runs immediately
                        ProcessManualQueue(token);

                        if (token.IsCancellationRequested || isDisposed)
                            break;

                        // 2. Check scheduled routines for the elapsed time window
                        DateTime currentTime = DateTime.Now;
                        if (currentTime < lastCheck)
                        {
                            lastCheck = currentTime;
                        }
                        else
                        {
                            int userID = UserSession.UserID;
                            bool executed = CheckScheduledRoutines(userID, lastCheck, currentTime, token);
                            lastCheck = currentTime;

                            lock (stateLock)
                            {
                                totalCyclesCompleted++;
                                lastCycleTime = currentTime;
                                activeRoutineName = "Monitoring Schedules";
                            }

                            if (executed)
                            {
                                AutomationExecuted?.Invoke(this, EventArgs.Empty);
                            }

                            RaiseStatusChanged($"Monitoring (Thread #{threadId} · Cycle #{GetSnapshot().TotalCyclesCompleted})");
                        }
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine("Automation Engine Worker Error: " + ex.Message);
                        RecordActivity("Error", $"Worker cycle error: {ex.Message}");
                        RaiseStatusChanged($"Error recovered: {ex.Message}");
                    }

                    // Sleep cooperatively until PollIntervalMs expires, manual work is queued, or Stop() cancels
                    try
                    {
                        int signaledIndex = WaitHandle.WaitAny(waitHandles, PollIntervalMs);
                        if (signaledIndex == 1)
                            break; // Cancellation token signaled
                    }
                    catch (ObjectDisposedException)
                    {
                        break;
                    }
                }
            }
            finally
            {
                lock (stateLock)
                {
                    if (workerThreadId == threadId)
                    {
                        isEngineRunning = false;
                        activeRoutineName = "Stopped";
                    }
                }
            }
        }

        private void ProcessManualQueue(CancellationToken token)
        {
            while (!token.IsCancellationRequested && !isDisposed)
            {
                ManualRoutineRequest? next = null;
                lock (stateLock)
                {
                    if (manualQueue.Count > 0)
                        next = manualQueue.Dequeue();
                }

                if (next == null)
                    break;

                SetActiveRoutine($"Running: {next.RoutineName}");
                RaiseStatusChanged($"Executing '{next.RoutineName}' on Worker Thread #{Environment.CurrentManagedThreadId}...");

                try
                {
                    DateTime runAt = NormalizeTimestamp(DateTime.Now);
                    var stats = ExecuteRoutineCore(
                        next.UserId,
                        next.RoutineId,
                        next.RoutineName,
                        scheduleID: 0,
                        scheduledAt: runAt,
                        requireScheduleEnabled: false,
                        cancellationToken: token);

                    if (stats.Succeeded > 0)
                    {
                        AutomationExecuted?.Invoke(this, EventArgs.Empty);
                    }

                    RecordActivity(
                        "Manual Run",
                        $"Executed '{next.RoutineName}' — Success: {stats.Succeeded}, Skipped: {stats.Skipped}, Failed: {stats.Failed}.");
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    RecordActivity("Error", $"Failed executing '{next.RoutineName}': {ex.Message}");
                }
                finally
                {
                    SetActiveRoutine(IsRunning ? "Monitoring Schedules" : "Idle");
                    RaiseStatusChanged(IsRunning ? $"Monitoring (Thread #{GetSnapshot().WorkerThreadId})" : "Idle");
                }
            }
        }

        // ==========================================
        // CHECK SCHEDULED ROUTINES
        // ==========================================

        private bool CheckScheduledRoutines(
            int userID,
            DateTime fromTime,
            DateTime toTime,
            CancellationToken cancellationToken)
        {
            bool executed = false;

            for (DateTime date = fromTime.Date; date <= toTime.Date; date = date.AddDays(1))
            {
                cancellationToken.ThrowIfCancellationRequested();

                using DataTable schedules = LoadSchedules(userID, date);

                foreach (DataRow row in schedules.Rows)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    int routineID = Convert.ToInt32(row["RoutineID"]);
                    int scheduleID = Convert.ToInt32(row["ScheduleID"]);
                    string routineName = row.Table.Columns.Contains("RoutineName")
                        ? Convert.ToString(row["RoutineName"]) ?? $"Routine #{routineID}"
                        : $"Routine #{routineID}";

                    TimeSpan startTime = (TimeSpan)row["StartTime"];
                    DateTime scheduledAt = date.Add(startTime);

                    if (scheduledAt <= fromTime || scheduledAt > toTime)
                        continue;

                    scheduledAt = NormalizeTimestamp(scheduledAt);

                    SetActiveRoutine($"Scheduled: {routineName}");
                    RaiseStatusChanged($"Running scheduled routine '{routineName}'...");

                    var stats = ExecuteRoutineCore(
                        userID,
                        routineID,
                        routineName,
                        scheduleID,
                        scheduledAt,
                        requireScheduleEnabled: true,
                        cancellationToken: cancellationToken);

                    if (stats.ExecutedAny)
                    {
                        executed = true;
                        RecordActivity(
                            "Schedule",
                            $"Scheduled routine '{routineName}' ran — Success: {stats.Succeeded}, Skipped: {stats.Skipped}, Failed: {stats.Failed}.");
                    }
                }
            }

            return executed;
        }

        // ==========================================
        // LOAD ENABLED SCHEDULES
        // ==========================================

        private DataTable LoadSchedules(int userID, DateTime date)
        {
            string query = @"
                SELECT
                    S.ScheduleID,
                    S.RoutineID,
                    R.RoutineName,
                    S.StartTime
                FROM dbo.Schedules S
                INNER JOIN dbo.Routines R
                    ON S.RoutineID = R.RoutineID
                WHERE R.UserID = @UserID
                AND R.IsEnabled = 1
                AND S.IsEnabled = 1
                AND (S.StartDate IS NULL OR S.StartDate <= @Date)
                AND (S.EndDate IS NULL OR S.EndDate >= @Date)
                AND (
                    EXISTS (
                        SELECT 1
                        FROM dbo.ScheduleDays SD
                        WHERE SD.ScheduleID = S.ScheduleID
                          AND SD.DayOfWeek = @DayOfWeek
                    )
                    OR (
                        S.StartDate = @Date
                        AND S.EndDate = @Date
                        AND NOT EXISTS (
                            SELECT 1
                            FROM dbo.ScheduleDays SD
                            WHERE SD.ScheduleID = S.ScheduleID
                        )
                    )
                )
                ORDER BY S.StartTime, S.ScheduleID;";

            return DatabaseHelper.ExecuteQuery(
                query,
                new SqlParameter("@UserID", SqlDbType.Int) { Value = userID },
                new SqlParameter("@Date", SqlDbType.Date) { Value = date.Date },
                new SqlParameter("@DayOfWeek", SqlDbType.TinyInt) { Value = (byte)date.DayOfWeek });
        }

        // ==========================================
        // EXECUTE ROUTINE ACTIONS
        // ==========================================

        private readonly record struct RoutineRunStats(bool ExecutedAny, int Succeeded, int Skipped, int Failed);

        private RoutineRunStats ExecuteRoutineCore(
            int userID,
            int routineID,
            string routineName,
            int scheduleID,
            DateTime scheduledAt,
            bool requireScheduleEnabled,
            CancellationToken cancellationToken)
        {
            bool executedAny = false;
            int succeeded = 0;
            int skipped = 0;
            int failed = 0;

            string query = requireScheduleEnabled
                ? @"SELECT A.ActionID, A.ActionType, A.ActionValue, A.DeviceID
                    FROM dbo.RoutineActions A
                    INNER JOIN dbo.Routines R ON A.RoutineID = R.RoutineID
                    WHERE A.RoutineID = @RoutineID AND R.UserID = @UserID AND R.IsEnabled = 1
                    ORDER BY A.ActionOrder, A.ActionID;"
                : @"SELECT A.ActionID, A.ActionType, A.ActionValue, A.DeviceID
                    FROM dbo.RoutineActions A
                    INNER JOIN dbo.Routines R ON A.RoutineID = R.RoutineID
                    WHERE A.RoutineID = @RoutineID AND R.UserID = @UserID
                    ORDER BY A.ActionOrder, A.ActionID;";

            using DataTable actions = DatabaseHelper.ExecuteQuery(
                query,
                new SqlParameter("@RoutineID", SqlDbType.Int) { Value = routineID },
                new SqlParameter("@UserID", SqlDbType.Int) { Value = userID });

            if (actions.Rows.Count == 0)
            {
                RecordActivity("Routine", $"'{routineName}' has no configured actions to run.");
            }

            foreach (DataRow row in actions.Rows)
            {
                cancellationToken.ThrowIfCancellationRequested();

                int actionID = Convert.ToInt32(row["ActionID"]);
                string actionType = Convert.ToString(row["ActionType"]) ?? "";
                string? actionValue = row["ActionValue"] == DBNull.Value ? null : Convert.ToString(row["ActionValue"]);
                int? deviceID = row["DeviceID"] == DBNull.Value ? null : Convert.ToInt32(row["DeviceID"]);

                string? outcome = ExecuteSingleAction(
                    userID,
                    routineID,
                    scheduleID,
                    actionID,
                    actionType,
                    deviceID,
                    actionValue,
                    scheduledAt,
                    requireScheduleEnabled);

                if (outcome != null)
                {
                    executedAny = true;
                    if (outcome.Equals("Success", StringComparison.OrdinalIgnoreCase))
                        succeeded++;
                    else if (outcome.Equals("Skipped", StringComparison.OrdinalIgnoreCase))
                        skipped++;
                    else
                        failed++;
                }
            }

            lock (stateLock)
            {
                if (executedAny || actions.Rows.Count == 0)
                    totalRoutinesExecuted++;

                totalActionsSucceeded += succeeded;
                totalActionsSkipped += skipped;
                totalActionsFailed += failed;
            }

            return new RoutineRunStats(executedAny, succeeded, skipped, failed);
        }

        // ==========================================
        // EXECUTE SINGLE ACTION IN TRANSACTION
        // ==========================================

        private string? ExecuteSingleAction(
            int userID,
            int routineID,
            int scheduleID,
            int actionID,
            string actionType,
            int? deviceID,
            string? actionValue,
            DateTime scheduledAt,
            bool requireScheduleEnabled)
        {
            using SqlConnection connection = DatabaseConnection.GetConnection();
            connection.Open();

            using SqlTransaction transaction = connection.BeginTransaction(IsolationLevel.Serializable);

            try
            {
                if (AlreadyExecuted(connection, transaction, userID, scheduleID, actionID, scheduledAt))
                {
                    transaction.Commit();
                    return null;
                }

                if (requireScheduleEnabled)
                {
                    if (!CanExecuteScheduled(connection, transaction, userID, routineID, scheduleID, actionID))
                    {
                        transaction.Commit();
                        return null;
                    }
                }
                else
                {
                    if (!CanExecuteManual(connection, transaction, userID, routineID, actionID))
                    {
                        transaction.Commit();
                        return null;
                    }
                }

                AutomationActionExecutor.ExecutionResult result =
                    AutomationActionExecutor.ExecuteAction(
                        connection,
                        transaction,
                        userID,
                        actionType,
                        deviceID,
                        actionValue);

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
                    result.ErrorMessage);

                transaction.Commit();
                return result.Status;
            }
            catch (Exception ex)
            {
                try
                {
                    transaction.Rollback();
                }
                catch (Exception rollbackError)
                {
                    Debug.WriteLine("Rollback failed: " + rollbackError.Message);
                }

                Debug.WriteLine("Action execution failed: " + ex.Message);

                SaveFailureLog(
                    userID,
                    routineID,
                    scheduleID,
                    actionID,
                    actionType,
                    scheduledAt,
                    ex.Message);

                return "Failed";
            }
        }

        private bool CanExecuteScheduled(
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
                INNER JOIN dbo.Schedules S ON R.RoutineID = S.RoutineID
                INNER JOIN dbo.RoutineActions A ON R.RoutineID = A.RoutineID
                WHERE R.UserID = @UserID
                  AND R.RoutineID = @RoutineID
                  AND S.ScheduleID = @ScheduleID
                  AND A.ActionID = @ActionID
                  AND R.IsEnabled = 1
                  AND S.IsEnabled = 1;";

            using SqlCommand command = new SqlCommand(query, connection, transaction);
            command.Parameters.Add("@UserID", SqlDbType.Int).Value = userID;
            command.Parameters.Add("@RoutineID", SqlDbType.Int).Value = routineID;
            command.Parameters.Add("@ScheduleID", SqlDbType.Int).Value = scheduleID;
            command.Parameters.Add("@ActionID", SqlDbType.Int).Value = actionID;

            return Convert.ToInt32(command.ExecuteScalar()) > 0;
        }

        private bool CanExecuteManual(
            SqlConnection connection,
            SqlTransaction transaction,
            int userID,
            int routineID,
            int actionID)
        {
            string query = @"
                SELECT COUNT(*)
                FROM dbo.Routines R
                INNER JOIN dbo.RoutineActions A ON R.RoutineID = A.RoutineID
                WHERE R.UserID = @UserID
                  AND R.RoutineID = @RoutineID
                  AND A.ActionID = @ActionID;";

            using SqlCommand command = new SqlCommand(query, connection, transaction);
            command.Parameters.Add("@UserID", SqlDbType.Int).Value = userID;
            command.Parameters.Add("@RoutineID", SqlDbType.Int).Value = routineID;
            command.Parameters.Add("@ActionID", SqlDbType.Int).Value = actionID;

            return Convert.ToInt32(command.ExecuteScalar()) > 0;
        }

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
                FROM dbo.AutomationExecutionLogs WITH (UPDLOCK, HOLDLOCK)
                WHERE UserID = @UserID
                  AND ScheduleID = @ScheduleID
                  AND ActionID = @ActionID
                  AND ScheduledAt = @ScheduledAt;";

            using SqlCommand command = new SqlCommand(query, connection, transaction);
            command.Parameters.Add("@UserID", SqlDbType.Int).Value = userID;
            command.Parameters.Add("@ScheduleID", SqlDbType.Int).Value = scheduleID;
            command.Parameters.Add("@ActionID", SqlDbType.Int).Value = actionID;
            command.Parameters.Add("@ScheduledAt", SqlDbType.DateTime2).Value = scheduledAt;

            return Convert.ToInt32(command.ExecuteScalar()) > 0;
        }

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
                    UserID, RoutineID, ScheduleID, ActionID, ActionType,
                    ScheduledAt, ExecutedAt, ExecutionStatus, AffectedDevices, ErrorMessage
                )
                VALUES
                (
                    @UserID, @RoutineID, @ScheduleID, @ActionID, @ActionType,
                    @ScheduledAt, SYSDATETIME(), @ExecutionStatus, @AffectedDevices, @ErrorMessage
                );";

            using SqlCommand command = new SqlCommand(query, connection, transaction);
            command.Parameters.Add("@UserID", SqlDbType.Int).Value = userID;
            command.Parameters.Add("@RoutineID", SqlDbType.Int).Value = routineID;
            command.Parameters.Add("@ScheduleID", SqlDbType.Int).Value = scheduleID;
            command.Parameters.Add("@ActionID", SqlDbType.Int).Value = actionID;
            command.Parameters.Add("@ActionType", SqlDbType.NVarChar, 100).Value = actionType;
            command.Parameters.Add("@ScheduledAt", SqlDbType.DateTime2).Value = scheduledAt;
            command.Parameters.Add("@ExecutionStatus", SqlDbType.NVarChar, 20).Value = status;
            command.Parameters.Add("@AffectedDevices", SqlDbType.Int).Value = affectedDevices;

            if (errorMessage != null && errorMessage.Length > 500)
                errorMessage = errorMessage.Substring(0, 500);

            command.Parameters.Add("@ErrorMessage", SqlDbType.NVarChar, 500).Value =
                errorMessage == null ? DBNull.Value : (object)errorMessage;

            command.ExecuteNonQuery();
        }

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
                using SqlConnection connection = DatabaseConnection.GetConnection();
                connection.Open();

                using SqlTransaction transaction = connection.BeginTransaction(IsolationLevel.Serializable);

                if (!AlreadyExecuted(connection, transaction, userID, scheduleID, actionID, scheduledAt))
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
                        errorMessage);
                }

                transaction.Commit();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Unable to save failure log: " + ex.Message);
            }
        }

        // ==========================================
        // HELPERS
        // ==========================================

        private static DateTime NormalizeTimestamp(DateTime dt) =>
            new DateTime(dt.Year, dt.Month, dt.Day, dt.Hour, dt.Minute, dt.Second);

        private void SetActiveRoutine(string name)
        {
            lock (stateLock)
            {
                activeRoutineName = name;
            }
        }

        private void RecordActivity(string category, string message)
        {
            var entry = new AutomationActivityEntry(
                DateTime.Now,
                Environment.CurrentManagedThreadId,
                category,
                message);

            lock (stateLock)
            {
                recentActivities.Add(entry);
                if (recentActivities.Count > MaxActivityLogEntries)
                    recentActivities.RemoveAt(0);
            }

            ActivityLogged?.Invoke(this, entry);
        }

        private void RaiseStatusChanged(string statusMessage)
        {
            StatusChanged?.Invoke(this, new AutomationStatusEventArgs(GetSnapshot(), statusMessage));
        }

        // ==========================================
        // DISPOSE ENGINE SAFELY
        // ==========================================

        public void Dispose()
        {
            lock (lifecycleLock)
            {
                if (isDisposed)
                    return;

                isDisposed = true;
            }

            Stop();

            try
            {
                wakeSignal.Dispose();
            }
            catch (ObjectDisposedException)
            {
                // Already disposed.
            }
        }
    }
}

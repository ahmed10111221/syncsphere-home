using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using WinFormsApp2.classes;

namespace Smarthome_.net9
{
    public partial class dashboard
    {
        private System.Windows.Forms.Timer? dashboardRefreshTimer;
        private CancellationTokenSource? dashboardRefreshCts;
        private bool isRefreshingDashboard = false;

        private void InitializeDashboardRefresh()
        {
            if (dashboardRefreshTimer != null)
                return;

            dashboardRefreshTimer = new System.Windows.Forms.Timer();
            dashboardRefreshTimer.Interval = 5000;
            dashboardRefreshTimer.Tick += DashboardRefreshTimer_Tick;

            VisibleChanged += Dashboard_VisibleChanged;
            Disposed += Dashboard_Disposed;

            UpdateAutoRefreshTimerState();
        }

        private void UpdateAutoRefreshTimerState()
        {
            if (dashboardRefreshTimer == null)
                return;

            bool autoEnabled = chkDashboardAutoSync?.Checked ?? true;
            if (autoEnabled && Visible && !IsDisposed && UserSession.IsLoggedIn)
            {
                dashboardRefreshTimer.Start();
            }
            else
            {
                dashboardRefreshTimer.Stop();
            }
        }

        private async void DashboardRefreshTimer_Tick(
            object? sender,
            EventArgs e)
        {
            if (IsDisposed ||
                Disposing ||
                !Visible ||
                !UserSession.IsLoggedIn)
            {
                dashboardRefreshTimer?.Stop();
                return;
            }

            await RefreshDashboardAsync(includeClimateAndSecurity: true, isBackgroundTick: true);
        }

        private void CancelActiveDashboardRefresh()
        {
            try
            {
                dashboardRefreshCts?.Cancel();
            }
            catch (ObjectDisposedException) { }
        }

        private void RefreshDashboard(bool includeClimateAndSecurity)
        {
            _ = RefreshDashboardAsync(includeClimateAndSecurity, isBackgroundTick: true);
        }

        private async Task RefreshDashboardAsync(
            bool includeClimateAndSecurity,
            bool isBackgroundTick)
        {
            if (isRefreshingDashboard || IsDisposed || Disposing || !UserSession.IsLoggedIn)
                return;

            if (isBackgroundTick && !Visible)
                return;

            dashboardRefreshCts?.Dispose();
            dashboardRefreshCts = new CancellationTokenSource();
            CancellationToken token = dashboardRefreshCts.Token;

            isRefreshingDashboard = true;
            SetDashboardRefreshingButtons(true);
            UpdateSyncStatusUi("Refreshing asynchronously...", Color.FromArgb(56, 217, 245), 10);

            int totalStages = includeClimateAndSecurity ? 4 : 2;
            int completedStages = 0;

            IProgress<(int Percent, string Stage)> progress = new Progress<(int Percent, string Stage)>(update =>
            {
                if (IsDisposed || Disposing)
                    return;

                UpdateSyncStatusUi($"In Progress — {update.Stage}", Color.FromArgb(56, 217, 245), update.Percent);
            });

            void ReportStageComplete(string stageName)
            {
                int done = Interlocked.Increment(ref completedStages);
                int pct = Math.Clamp((int)Math.Round(done * 100.0 / totalStages), 10, 100);
                progress.Report((pct, stageName));
            }

            try
            {
                Task devicesTask = LoadDeviceOverviewAsync(silentOnError: isBackgroundTick, token)
                    .ContinueWith(
                        t =>
                        {
                            if (!t.IsCanceled && !t.IsFaulted)
                                ReportStageComplete("Devices synced");
                        },
                        CancellationToken.None,
                        TaskContinuationOptions.ExecuteSynchronously,
                        TaskScheduler.Default);

                Task energyTask = LoadEnergyUsageAsync(silentOnError: isBackgroundTick, token)
                    .ContinueWith(
                        t =>
                        {
                            if (!t.IsCanceled && !t.IsFaulted)
                                ReportStageComplete("Energy synced");
                        },
                        CancellationToken.None,
                        TaskContinuationOptions.ExecuteSynchronously,
                        TaskScheduler.Default);

                if (includeClimateAndSecurity)
                {
                    Task climateTask = LoadIndoorClimateAsync(silentOnError: isBackgroundTick, token)
                        .ContinueWith(
                            t =>
                            {
                                if (!t.IsCanceled && !t.IsFaulted)
                                    ReportStageComplete("Climate synced");
                            },
                            CancellationToken.None,
                            TaskContinuationOptions.ExecuteSynchronously,
                            TaskScheduler.Default);

                    Task securityTask = LoadSecurityStatusAsync(silentOnError: isBackgroundTick, token)
                        .ContinueWith(
                            t =>
                            {
                                if (!t.IsCanceled && !t.IsFaulted)
                                    ReportStageComplete("Security synced");
                            },
                            CancellationToken.None,
                            TaskContinuationOptions.ExecuteSynchronously,
                            TaskScheduler.Default);

                    await Task.WhenAll(devicesTask, energyTask, climateTask, securityTask);
                }
                else
                {
                    await Task.WhenAll(devicesTask, energyTask);
                }

                token.ThrowIfCancellationRequested();

                int cycleNumber;
                lock (dashboardStateLock)
                {
                    refreshCycleCount++;
                    lastSyncTimestamp = DateTime.Now;
                    cycleNumber = refreshCycleCount;
                }

                if (!IsDisposed && !Disposing)
                {
                    UpdateSyncStatusUi($"Synced at {DateTime.Now:HH:mm:ss} (Cycle #{cycleNumber})", Color.LimeGreen, 100);
                    UpdateSyncStatsBanner();
                    if (!isBackgroundTick || cycleNumber == 1)
                    {
                        SafeDashboardBeginInvoke(() =>
                            AppendDashboardFeed($"[{DateTime.Now:HH:mm:ss}] Async sync #{cycleNumber} completed."));
                    }
                }
            }
            catch (OperationCanceledException)
            {
                if (!IsDisposed && !Disposing)
                {
                    UpdateSyncStatusUi("Cancelled — Ready to refresh", Color.Orange, 0);
                    SafeDashboardBeginInvoke(() =>
                        AppendDashboardFeed($"[{DateTime.Now:HH:mm:ss}] Async refresh cancelled safely."));
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Dashboard Refresh Error: " + ex.Message);
                if (!IsDisposed && !Disposing)
                {
                    UpdateSyncStatusUi($"Error — {ex.Message}", Color.IndianRed, 0);
                    SafeDashboardBeginInvoke(() =>
                        AppendDashboardFeed($"[{DateTime.Now:HH:mm:ss}] Sync error: {ex.Message}"));
                }
            }
            finally
            {
                isRefreshingDashboard = false;
                dashboardRefreshCts?.Dispose();
                dashboardRefreshCts = null;

                if (!IsDisposed && !Disposing)
                {
                    SetDashboardRefreshingButtons(false);
                }
            }
        }

        private void Dashboard_VisibleChanged(
            object? sender,
            EventArgs e)
        {
            if (Visible && !IsDisposed && UserSession.IsLoggedIn)
            {
                UpdateAutoRefreshTimerState();
            }
            else
            {
                dashboardRefreshTimer?.Stop();
                CancelActiveDashboardRefresh();
            }
        }

        private void Dashboard_Disposed(
            object? sender,
            EventArgs e)
        {
            CancelActiveDashboardRefresh();
            dashboardRefreshCts?.Dispose();
            dashboardRefreshCts = null;

            if (dashboardRefreshTimer != null)
            {
                dashboardRefreshTimer.Stop();
                dashboardRefreshTimer.Tick -= DashboardRefreshTimer_Tick;
                dashboardRefreshTimer.Dispose();
                dashboardRefreshTimer = null;
            }

            DisposeAsyncMonitorCard();

            VisibleChanged -= Dashboard_VisibleChanged;
            Disposed -= Dashboard_Disposed;
        }
    }
}

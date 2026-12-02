
using System;
using System.Windows.Forms;
using WinFormsApp2.classes;

namespace Smarthome_.net9
{
    public partial class dashboard
    {
        private System.Windows.Forms.Timer? dashboardRefreshTimer;

        private bool isRefreshingDashboard = false;

        private void InitializeDashboardRefresh()
        {
            if (dashboardRefreshTimer != null)
                return;

            dashboardRefreshTimer =
                new System.Windows.Forms.Timer();

            dashboardRefreshTimer.Interval = 5000;

            dashboardRefreshTimer.Tick +=
                DashboardRefreshTimer_Tick;

            VisibleChanged += Dashboard_VisibleChanged;

            Disposed += Dashboard_Disposed;

            if (Visible && UserSession.IsLoggedIn)
            {
                dashboardRefreshTimer.Start();
            }
        }

        private void DashboardRefreshTimer_Tick(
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

            RefreshDashboard(includeClimateAndSecurity: true);
        }

        private void RefreshDashboard(bool includeClimateAndSecurity)
        {
            if (isRefreshingDashboard || IsDisposed || Disposing || !Visible || !UserSession.IsLoggedIn)
                return;

            try
            {
                isRefreshingDashboard = true;

                LoadDeviceOverview();

                LoadEnergyUsage();

                if (includeClimateAndSecurity)
                {
                    LoadIndoorClimate();
                    LoadSecurityStatus();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    "Dashboard Refresh Error: " +
                    ex.Message
                );
            }
            finally
            {
                isRefreshingDashboard = false;
            }
        }

        private void Dashboard_VisibleChanged(
            object? sender,
            EventArgs e)
        {
            if (Visible &&
                !IsDisposed &&
                UserSession.IsLoggedIn)
            {
                dashboardRefreshTimer?.Start();
            }
            else
            {
                dashboardRefreshTimer?.Stop();
            }
        }

        private void Dashboard_Disposed(
            object? sender,
            EventArgs e)
        {
            if (dashboardRefreshTimer != null)
            {
                dashboardRefreshTimer.Stop();

                dashboardRefreshTimer.Tick -=
                    DashboardRefreshTimer_Tick;

                dashboardRefreshTimer.Dispose();

                dashboardRefreshTimer = null;
            }

            VisibleChanged -= Dashboard_VisibleChanged;

            Disposed -= Dashboard_Disposed;
        }
    }
}

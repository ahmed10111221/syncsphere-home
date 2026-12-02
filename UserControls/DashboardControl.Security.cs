using System;
using System.Drawing;
using Microsoft.Data.SqlClient;
using WinFormsApp2.classes;
using WinFormsApp2.SmartHomeSecurity;

namespace Smarthome_.net9
{
    public partial class dashboard
    {
        private void LoadSecurityStatus()
        {
            if (!UserSession.IsLoggedIn)
            {
                ResetSecurityStatus();
                return;
            }

            try
            {
                var security = new SqlSecurityRepository().Load(includeDetails: false);
                int alerts = security.Zones.Count(zone => !zone.IsSecure || zone.Door is "Open" or "Unlocked");
                SetLabel(lblsecure,
                    security.Zones.Count == 0 ? "Not monitored" : alerts == 0 ? "All Zones Secure" : $"{alerts} Zone Alert",
                    security.Zones.Count == 0 ? Color.Silver : alerts == 0 ? Color.LimeGreen : Color.OrangeRed);

                int active = security.Cameras.Count(camera => camera.IsOn && camera.IsOnline);
                SetLabel(lblactive,
                    security.Cameras.Count == 0 ? "No cameras" : active == 0 ? "Inactive" : $"{active} Active",
                    security.Cameras.Count == 0 ? Color.Silver : active == 0 ? Color.OrangeRed : Color.LimeGreen);

                SetLabel(lblarmed, security.Alarm.State.ToString(), security.Alarm.State switch
                {
                    AlarmState.Armed => Color.LimeGreen,
                    AlarmState.Triggered => Color.OrangeRed,
                    _ => Color.Orange
                });

                var latestDoor = security.Zones.Where(zone => zone.DoorTime.HasValue)
                    .OrderByDescending(zone => zone.DoorTime).FirstOrDefault();
                if (latestDoor is null)
                {
                    SetLabel(lbllocked, "No data", Color.Silver);
                }
                else
                {
                    SetLabel(lbllocked, latestDoor.Door + (latestDoor.DoorSimulated ? " (simulated)" : ""), latestDoor.Door switch
                    {
                        "Open" or "Unlocked" => Color.OrangeRed,
                        "Locked" => Color.LimeGreen,
                        _ => Color.Silver
                    });
                }

                var motion = security.Zones.Where(zone => zone.MotionTime.HasValue)
                    .OrderByDescending(zone => zone.MotionTime).FirstOrDefault();
                if (motion?.MotionTime is { } time)
                {
                    var now = DateTime.Now;
                    bool recent = time >= now.AddMinutes(-5) && time <= now;
                    SetLabel(lblnoactivity,
                        recent ? (motion.MotionSimulated ? "Simulated Motion" : "Recent Motion") : "See Events",
                        recent ? Color.OrangeRed : Color.Silver);
                }
                else
                {
                    SetLabel(lblnoactivity, "No data", Color.Silver);
                }
            }
            catch (SqlException ex)
            {
                if (!isRefreshingDashboard)
                {
                    ResetSecurityStatus();
                    SetLabel(lblsecure, "Unavailable", Color.OrangeRed);
                }

                System.Diagnostics.Debug.WriteLine(ex);
            }
        }

        private void ResetSecurityStatus()
        {
            SetLabel(lblsecure, "Not monitored", Color.Silver);
            SetLabel(lblactive, "No data", Color.Silver);
            SetLabel(lbllocked, "No data", Color.Silver);
            SetLabel(lblnoactivity, "No data", Color.Silver);
            SetLabel(lblarmed, "No data", Color.Silver);
        }
    }
}

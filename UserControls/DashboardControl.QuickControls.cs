
using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;
using WinFormsApp2.classes;

namespace Smarthome_.net9
{
    public partial class dashboard
    {
        private void InitializeQuickControls()
        {
            // Lighting
            piclight.Cursor = Cursors.Hand;
            lblonn.Cursor = Cursors.Hand;

            piclight.Click += ToggleQuickLighting;
            lblonn.Click += ToggleQuickLighting;

            // Air Conditioning
            picsnow.Cursor = Cursors.Hand;
            lblonn2.Cursor = Cursors.Hand;

            picsnow.Click += (s, e) =>
                ToggleQuickDevices("Temperature", "Air conditioner");

            lblonn2.Click += (s, e) =>
                ToggleQuickDevices("Temperature", "Air conditioner");

            // Television
            pictureBox3.Cursor = Cursors.Hand;
            lblonn3.Cursor = Cursors.Hand;

            pictureBox3.Click += (s, e) =>
                ToggleQuickDevices("TV", "Smart TV");

            lblonn3.Click += (s, e) =>
                ToggleQuickDevices("TV", "Smart TV");

            // More
            lblmore.Cursor = Cursors.Hand;

            lblmore.Click += (s, e) =>
                OpenQuickDevicesPage();
        }

        private bool lightingChangePending;

        private async void ToggleQuickLighting(object? sender, EventArgs e)
        {
            int userId = UserSession.UserID;
            if (userId <= 0 || lightingChangePending)
                return;

            lightingChangePending = true;
            try
            {
                var result = await new LightingRepository().ChangeAsync(userId,
                    new(LightingAction.ToggleAll), CancellationToken.None);
                if (IsDisposed || userId != UserSession.UserID)
                    return;

                if (result.Online == 0)
                {
                    MessageBox.Show("No online lights found.", "Quick Controls",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                await Task.WhenAll(
                    LoadDeviceOverviewAsync(silentOnError: false, CancellationToken.None),
                    LoadEnergyUsageAsync(silentOnError: false, CancellationToken.None));

                if (!IsDisposed && !Disposing)
                {
                    UpdateSyncStatsBanner();
                    AppendDashboardFeed($"[{DateTime.Now:HH:mm:ss}] Quick control toggled lighting ({result.Changed} updated).");
                }
            }
            catch (Exception ex) when (ex is SqlException or InvalidOperationException)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                if (!IsDisposed && userId == UserSession.UserID)
                    MessageBox.Show("Could not update the lights.", "Quick Controls",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                lightingChangePending = false;
            }
        }

        private bool quickDeviceChangePending;

        private async void ToggleQuickDevices(
            string deviceType,
            string alternativeType)
        {
            if (!UserSession.IsLoggedIn || quickDeviceChangePending || IsDisposed)
                return;

            int userId = UserSession.UserID;
            quickDeviceChangePending = true;

            try
            {
                string query = @"
                    UPDATE D
                    SET D.IsOn =
                        CASE
                            WHEN EXISTS
                            (
                                SELECT 1
                                FROM dbo.Devices D2
                                INNER JOIN dbo.Rooms R2
                                    ON D2.RoomID = R2.RoomID
                                WHERE R2.UserID = @UserID
                                  AND D2.DeviceType IN
                                      (@DeviceType, @AlternativeType)
                                  AND D2.IsOnline = 1
                                  AND D2.IsOn = 1
                            )
                            THEN 0
                            ELSE 1
                        END
                    FROM dbo.Devices D
                    INNER JOIN dbo.Rooms R
                        ON D.RoomID = R.RoomID
                    WHERE R.UserID = @UserID
                      AND D.DeviceType IN
                          (@DeviceType, @AlternativeType)
                      AND D.IsOnline = 1;";

                int rows = await DatabaseHelper.ExecuteNonQueryAsync(
                    query,
                    CancellationToken.None,
                    new SqlParameter("@UserID", SqlDbType.Int) { Value = userId },
                    new SqlParameter("@DeviceType", SqlDbType.NVarChar, 50) { Value = deviceType },
                    new SqlParameter("@AlternativeType", SqlDbType.NVarChar, 50) { Value = alternativeType });

                if (IsDisposed || Disposing || userId != UserSession.UserID)
                    return;

                if (rows == 0)
                {
                    MessageBox.Show(
                        "No online devices of this type found.",
                        "Quick Controls",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information
                    );

                    return;
                }

                await Task.WhenAll(
                    LoadDeviceOverviewAsync(silentOnError: false, CancellationToken.None),
                    LoadEnergyUsageAsync(silentOnError: false, CancellationToken.None));

                if (!IsDisposed && !Disposing)
                {
                    UpdateSyncStatsBanner();
                    AppendDashboardFeed($"[{DateTime.Now:HH:mm:ss}] Quick control toggled {deviceType} ({rows} updated).");
                }
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing)
                {
                    MessageBox.Show(
                        "Unable to control devices.\n" +
                        ex.Message,
                        "Quick Controls Error",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error
                    );
                }
            }
            finally
            {
                quickDeviceChangePending = false;
            }
        }

        private void RefreshQuickControlStatus(DataTable devices)
        {
            bool lightOn = false;
            bool acOn = false;
            bool tvOn = false;

            foreach (DataRow row in devices.Rows)
            {
                string type =
                    Convert.ToString(row["DeviceType"])
                    ?.Trim().ToLowerInvariant() ?? "";

                bool isOn =
                    Convert.ToBoolean(row["IsOn"]);

                if (!isOn || !row.Field<bool>("IsOnline"))
                    continue;

                if (LightingRepository.IsLightingType(type))
                {
                    lightOn = true;
                }

                if (type == "temperature" ||
                    type == "air conditioner")
                {
                    acOn = true;
                }

                if (type == "tv" ||
                    type == "smart tv")
                {
                    tvOn = true;
                }
            }

            SetQuickStatus(lblonn, lightOn);
            SetQuickStatus(lblonn2, acOn);
            SetQuickStatus(lblonn3, tvOn);
        }

        private void SetQuickStatus(
            Label label,
            bool isOn)
        {
            SetLabel(label, isOn ? "On" : "Off", isOn ? Color.LimeGreen : Color.LightGray);
        }

        private void OpenQuickDevicesPage()
        {
            if (FindForm() is WinFormsApp2.main parent)
            {
                parent.OpenDevicesPage();
            }
        }
    }
}

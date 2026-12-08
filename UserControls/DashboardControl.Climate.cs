using System;
using System.Data;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;
using WinFormsApp2.classes;

namespace Smarthome_.net9
{
    public partial class dashboard
    {
        private decimal? climateTemperature;

        private void LoadIndoorClimate()
        {
            _ = LoadIndoorClimateAsync(silentOnError: false, CancellationToken.None);
        }

        private async Task LoadIndoorClimateAsync(
            bool silentOnError,
            CancellationToken cancellationToken,
            bool propagateErrors = false)
        {
            if (!UserSession.IsLoggedIn || IsDisposed || Disposing)
            {
                SafeDashboardBeginInvoke(ResetIndoorClimate);
                return;
            }

            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                int userId = UserSession.UserID;

                string query = @"
                    SELECT TOP 1
                        R.RoomName,
                        C.Temperature,
                        C.Humidity,
                        C.AirQuality,
                        C.IsSimulated,
                        C.ReadingTime
                    FROM dbo.ClimateReadings C
                    INNER JOIN dbo.Rooms R
                        ON C.RoomID = R.RoomID
                    WHERE R.UserID = @UserID
                    ORDER BY
                        C.ReadingTime DESC,
                        C.ReadingID DESC";

                using DataTable dt = await DatabaseHelper.ExecuteQueryAsync(
                    query,
                    cancellationToken,
                    new SqlParameter("@UserID", userId)).ConfigureAwait(false);

                cancellationToken.ThrowIfCancellationRequested();

                if (IsDisposed || Disposing || userId != UserSession.UserID)
                    return;

                if (dt.Rows.Count == 0)
                {
                    SafeDashboardBeginInvoke(ResetIndoorClimate);
                    return;
                }

                DataRow row = dt.Rows[0];

                string roomName = Convert.ToString(row["RoomName"]) ?? "";
                decimal temperature = Convert.ToDecimal(row["Temperature"]);
                decimal humidity = Convert.ToDecimal(row["Humidity"]);
                int airQuality = Convert.ToInt32(row["AirQuality"]);
                bool isSimulated = Convert.ToBoolean(row["IsSimulated"]);

                SafeDashboardInvoke(() =>
                {
                    SetText(lblClimateRoom, roomName);
                    SetLabel(lblClimateTemperature, $"Temperature: {temperature:0.#}°C", Color.LightGreen);
                    SetLabel(lblClimateHumidity, $"Humidity: {humidity:0.#}%", Color.LightGreen);
                    SetLabel(lblClimateAirQuality, $"Air Quality: {airQuality}", GetAirQualityColor(airQuality));
                    SetLabel(lblcomfortable, isSimulated ? "Simulated" : "Live", Color.White);
                    SetClimateTemperature(temperature);
                });
            }
            catch (Exception ex) when (DatabaseHelper.IsCancellationException(ex, cancellationToken))
            {
                if (propagateErrors)
                {
                    if (ex is OperationCanceledException)
                        throw;
                    throw new OperationCanceledException("Climate sync cancelled.", ex, cancellationToken);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Could not refresh indoor climate. {ex}");

                if (propagateErrors)
                {
                    if (!silentOnError)
                    {
                        SafeDashboardBeginInvoke(ResetIndoorClimate);
                    }
                    throw;
                }

                if (silentOnError)
                    return;

                SafeDashboardBeginInvoke(() =>
                {
                    ResetIndoorClimate();
                    MessageBox.Show(
                        "Unable to load climate readings.\n" + ex.Message,
                        "Climate Error",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                });
            }
        }

        private void ResetIndoorClimate()
        {
            SetText(lblClimateRoom, "No room data");
            SetLabel(lblClimateTemperature, "Temperature: N/A", Color.Gray);
            SetLabel(lblClimateHumidity, "Humidity: N/A", Color.Gray);
            SetLabel(lblClimateAirQuality, "Air Quality: N/A", Color.Gray);
            SetLabel(lblcomfortable, "No data", Color.White);
            SetClimateTemperature(null);
        }

        private void SetClimateTemperature(decimal? temperature)
        {
            if (climateTemperature == temperature)
                return;
            climateTemperature = temperature;
            climatePanel.Invalidate();
        }

        private Color GetAirQualityColor(int aqi)
        {
            if (aqi <= 50)
                return Color.LimeGreen;

            if (aqi <= 100)
                return Color.Gold;

            if (aqi <= 150)
                return Color.Orange;

            if (aqi <= 200)
                return Color.OrangeRed;

            if (aqi <= 300)
                return Color.MediumPurple;

            return Color.DarkRed;
        }
    }
}

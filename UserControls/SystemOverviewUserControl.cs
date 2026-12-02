using System.Windows.Forms;
using WinFormsApp2.classes;

namespace WinFormsApp2.UserControls
{
    // Small summary card: overall brightness and how many rooms are on / off.
    public partial class SystemOverviewUserControl : UserControl
    {
        public SystemOverviewUserControl()
        {
            InitializeComponent();
            DoubleBuffered = true;
        }

        public void RefreshData()
        {
            int average = AppData.GetAverageBrightness();

            gaugeBrightness.Value = average;
            lblOverallValue.Text = average + "%";
            lblOnRoomsValue.Text = AppData.GetOnRoomsCount().ToString();
            lblOffRoomsValue.Text = AppData.GetOffRoomsCount().ToString();
            lblTotalRoomsValue.Text = AppData.Rooms.Count.ToString();
        }

        internal void RefreshDevices(IReadOnlyList<LightingDevice> devices)
        {
            int on = devices.Count(item => item.On && item.Online);
            int offline = devices.Count(item => !item.Online);
            int average = devices.Count == 0 ? 0 : (int)Math.Round(
                devices.Average(item => item.Online ? item.Brightness : 0), MidpointRounding.AwayFromZero);
            gaugeBrightness.Value = average;
            lblOverallValue.Text = $"{average}%";
            lblOnRooms.Text = "Active lights";
            lblOffRooms.Text = "Inactive lights";
            lblTotalRooms.Text = "Rooms with lights";
            lblOnRooms.Width = lblOffRooms.Width = lblTotalRooms.Width = 125;
            lblOnRoomsValue.Text = on.ToString();
            lblOffRoomsValue.Text = (devices.Count - on - offline).ToString();
            lblTotalRoomsValue.Text = devices.Select(item => item.RoomId).Distinct().Count().ToString();
            lblSubtitle.Text = $"{devices.Count} lights · {offline} offline";
        }
    }
}

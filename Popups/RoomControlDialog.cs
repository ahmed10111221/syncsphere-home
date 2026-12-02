namespace SmartHomeRooms;

public partial class RoomControlDialog : Form
{
    public string SelectedAction => cmbAction.SelectedItem?.ToString() ?? "";

    public RoomControlDialog()
    {
        InitializeComponent();
        WinFormsApp2.Controls.RoundedUIHelper.ApplyToForm(this, popup: true);
    }

    public RoomControlDialog(string roomName) : this()
    {
        lblTitle.Text = $"More controls — {roomName}";
        Text = $"Smart Home — {roomName}";
    }

    private void btnCancel_Click(object sender, EventArgs e)
    {

    }
}

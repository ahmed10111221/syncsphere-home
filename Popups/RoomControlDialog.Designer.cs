namespace SmartHomeRooms;

partial class RoomControlDialog
{
    private System.ComponentModel.IContainer components = null;
    private Label lblTitle;
    private Label lblAction;
    private ComboBox cmbAction;
    private Button btnCancel;
    private Button btnSave;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
            components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        lblTitle = new Label();
        lblAction = new Label();
        cmbAction = new ComboBox();
        btnCancel = new Button();
        btnSave = new Button();
        SuspendLayout();
        // 
        // lblTitle
        // 
        lblTitle.AutoSize = true;
        lblTitle.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
        lblTitle.ForeColor = Color.White;
        lblTitle.Location = new Point(24, 20);
        lblTitle.Name = "lblTitle";
        lblTitle.Size = new Size(145, 28);
        lblTitle.TabIndex = 0;
        lblTitle.Text = "More controls";
        // 
        // lblAction
        // 
        lblAction.AutoSize = true;
        lblAction.ForeColor = Color.FromArgb(180, 180, 200);
        lblAction.Location = new Point(24, 64);
        lblAction.Name = "lblAction";
        lblAction.Size = new Size(106, 20);
        lblAction.TabIndex = 1;
        lblAction.Text = "Choose action:";
        // 
        // cmbAction
        // 
        cmbAction.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbAction.FormattingEnabled = true;
        cmbAction.Items.AddRange(new object[] { "Turn all lights ON", "Turn all lights OFF", "Set temperature 22°C", "Night mode" });
        cmbAction.Location = new Point(24, 88);
        cmbAction.Name = "cmbAction";
        cmbAction.Size = new Size(360, 28);
        cmbAction.TabIndex = 2;
        // 
        // btnCancel
        // 
        btnCancel.BackColor = Color.FromArgb(55, 55, 85);
        btnCancel.DialogResult = DialogResult.Cancel;
        btnCancel.FlatAppearance.BorderSize = 0;
        btnCancel.FlatStyle = FlatStyle.Flat;
        btnCancel.ForeColor = Color.White;
        btnCancel.Location = new Point(24, 220);
        btnCancel.Name = "btnCancel";
        btnCancel.Size = new Size(100, 36);
        btnCancel.TabIndex = 3;
        btnCancel.Text = "Cancel";
        btnCancel.UseVisualStyleBackColor = false;
        btnCancel.Click += btnCancel_Click;
        // 
        // btnSave
        // 
        btnSave.BackColor = Color.FromArgb(108, 92, 231);
        btnSave.DialogResult = DialogResult.OK;
        btnSave.FlatAppearance.BorderSize = 0;
        btnSave.FlatStyle = FlatStyle.Flat;
        btnSave.ForeColor = Color.White;
        btnSave.Location = new Point(284, 220);
        btnSave.Name = "btnSave";
        btnSave.Size = new Size(100, 36);
        btnSave.TabIndex = 4;
        btnSave.Text = "Save";
        btnSave.UseVisualStyleBackColor = false;
        // 
        // RoomControlDialog
        // 
        AcceptButton = btnSave;
        BackColor = Color.FromArgb(26, 26, 46);
        CancelButton = btnCancel;
        ClientSize = new Size(420, 280);
        Controls.Add(lblTitle);
        Controls.Add(lblAction);
        Controls.Add(cmbAction);
        Controls.Add(btnCancel);
        Controls.Add(btnSave);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Name = "RoomControlDialog";
        StartPosition = FormStartPosition.CenterParent;
        Text = "Smart Home";
        ResumeLayout(false);
        PerformLayout();
    }
}

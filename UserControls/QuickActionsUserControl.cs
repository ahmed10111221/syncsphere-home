using System;
using System.Windows.Forms;
using WinFormsApp2.classes;

namespace WinFormsApp2.UserControls
{
    // Four buttons that change all rooms with one click.
    public partial class QuickActionsUserControl : UserControl
    {
        internal event Action<LightingChange>? ChangeRequested;
        public QuickActionsUserControl()
        {
            InitializeComponent();
            DoubleBuffered = true;
        }

        private void btnAllOn_Click(object sender, EventArgs e)
        {
            if (ChangeRequested is { } change) change(new(LightingAction.Power, On: true));
            else AppData.AllLightsOn();
        }

        private void btnAllOff_Click(object sender, EventArgs e)
        {
            if (ChangeRequested is { } change) change(new(LightingAction.Power, On: false));
            else AppData.AllLightsOff();
        }

        private void btnNightMode_Click(object sender, EventArgs e)
        {
            if (ChangeRequested is { } change) change(new(LightingAction.Night, Brightness: 20, Color: "#FFA45C"));
            else AppData.NightMode();
        }

        private void btnRelaxMode_Click(object sender, EventArgs e)
        {
            if (ChangeRequested is { } change) change(new(LightingAction.Relax, Brightness: 35, Color: "#A78BFA"));
            else AppData.RelaxMode();
        }
    }
}

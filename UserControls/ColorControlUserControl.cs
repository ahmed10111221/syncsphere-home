using System;
using System.Drawing;
using System.Windows.Forms;
using WinFormsApp2.classes;
using WinFormsApp2.Controls;

namespace WinFormsApp2.UserControls
{
    // Selects the saved color of one compatible light.
    public partial class ColorControlUserControl : UserControl
    {
        internal event Action<LightingChange>? ChangeRequested;
        private readonly ComboBox devicePicker = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Label targetLabel = new() { Text = "Apply to", AutoSize = true };
        private LightingDevice[] targets = [];
        private bool updatingTargets;
        internal bool IsPicking => gradientBar.Capture;

        public ColorControlUserControl()
        {
            InitializeComponent();
            DoubleBuffered = true;
            devicePicker.Visible = targetLabel.Visible = false;
            devicePicker.AccessibleName = "Light to apply color to";
            devicePicker.SetBounds(108, 39, 220, 24);
            devicePicker.BackColor = pnlColor.FillColor;
            devicePicker.ForeColor = lblSelectedColorName.ForeColor;
            targetLabel.Location = new Point(46, 41);
            targetLabel.ForeColor = devicePicker.ForeColor;
            pnlColor.Controls.AddRange([targetLabel, devicePicker]);
            devicePicker.SelectedIndexChanged += (_, _) =>
            {
                if (!updatingTargets) RestoreSelection();
            };
            gradientBar.ColorPreviewChanged += (_, _) =>
            {
                MarkSelected(null);
                ShowColor(gradientBar.PickedColor, Hex(gradientBar.PickedColor));
            };
        }

        private sealed record Target(int Id, string Label)
        {
            public override string ToString() => Label;
        }

        internal void BindTargets(IEnumerable<LightingDevice> devices, bool restore)
        {
            targets = devices.Where(item => item.Online && item.SupportsColor).ToArray();
            int? selectedId = (devicePicker.SelectedItem as Target)?.Id;
            var choices = targets.Select(item => new Target(item.Id, $"{item.Name} · {item.Room}")).ToArray();
            lblSubtitle.Hide();
            devicePicker.Visible = targetLabel.Visible = true;
            if (!devicePicker.Items.Cast<Target>().SequenceEqual(choices))
            {
                updatingTargets = true;
                devicePicker.BeginUpdate();
                try
                {
                    devicePicker.Items.Clear();
                    devicePicker.Items.AddRange(choices.Cast<object>().ToArray());
                    if (choices.Length > 0)
                        devicePicker.SelectedIndex = Math.Max(0, Array.FindIndex(choices, item => item.Id == selectedId));
                }
                finally
                {
                    devicePicker.EndUpdate();
                    updatingTargets = false;
                }
            }
            if (restore) RestoreSelection();
        }

        internal void SetAvailable(bool enabled)
        {
            devicePicker.Enabled = btnCustomColor.Enabled = gradientBar.Enabled = enabled;
            foreach (var item in GetSwatches())
                item.Enabled = enabled;
        }

        internal void RestoreSelection()
        {
            if (IsPicking) return;
            int? id = (devicePicker.SelectedItem as Target)?.Id;
            var selected = targets.FirstOrDefault(item => item.Id == id);
            var color = selected is null ? AppColors.PrimaryPurple : ColorTranslator.FromHtml(selected.Color);
            var swatch = selected is null ? null :
                GetSwatches().FirstOrDefault(item => item.SwatchColor.ToArgb() == color.ToArgb());
            MarkSelected(swatch);
            ShowColor(color, swatch?.Tag?.ToString() ?? selected?.Color ?? "No color lights");
        }

        private ColorSwatchButton[] GetSwatches()
        {
            return new ColorSwatchButton[]
            {
                swatchPurple, swatchBlue, swatchCyan, swatchGreen, swatchYellow, swatchOrange, swatchPink
            };
        }

        // One of the 7 round color buttons was clicked
        private void Swatch_Click(object sender, EventArgs e)
        {
            ColorSwatchButton clicked = (ColorSwatchButton)sender;
            MarkSelected(clicked);
            SelectColor(clicked.SwatchColor, clicked.Tag.ToString());
        }

        // The user clicked somewhere on the rainbow bar
        private void gradientBar_ColorPicked(object sender, EventArgs e)
        {
            MarkSelected(null);
            SelectColor(gradientBar.PickedColor, "Custom");
        }

        private void btnCustomColor_Click(object sender, EventArgs e)
        {
            if (colorDialog.ShowDialog() == DialogResult.OK)
            {
                MarkSelected(null);
                SelectColor(colorDialog.Color, "Custom");
            }
        }

        private void MarkSelected(ColorSwatchButton? selected)
        {
            foreach (ColorSwatchButton swatch in GetSwatches())
            {
                if (swatch.Selected != (swatch == selected))
                    swatch.Selected = swatch == selected;
            }
        }

        private void SelectColor(Color color, string colorName)
        {
            ShowColor(color, colorName);
            if (ChangeRequested is { } change)
            {
                if (devicePicker.SelectedItem is Target target)
                    change(new(LightingAction.Color, DeviceId: target.Id, Color: Hex(color)));
            }
            else
                AppData.SetColorForAllRooms(color);
        }

        internal void ShowColor(Color color, string colorName)
        {
            if (pnlSelectedColor.FillColor.ToArgb() != color.ToArgb())
            {
                pnlSelectedColor.FillColor = color;
                pnlSelectedColor.Invalidate();
            }
            if (lblSelectedColorName.Text != colorName)
                lblSelectedColorName.Text = colorName;
        }

        private static string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    }
}

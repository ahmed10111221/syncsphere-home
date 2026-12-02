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
            devicePicker.BackColor = pnlColor.FillColor;
            devicePicker.ForeColor = lblSelectedColorName.ForeColor;
            targetLabel.Font = devicePicker.Font = lblSubtitle.Font;
            targetLabel.BackColor = Color.Transparent;
            targetLabel.ForeColor = devicePicker.ForeColor;
            pnlColor.Controls.AddRange([targetLabel, devicePicker]);
            pnlColor.Layout += (_, _) => LayoutTargetPicker();
            LayoutTargetPicker();
            devicePicker.SelectedIndexChanged += (_, _) =>
            {
                if (!updatingTargets) RestoreSelection();
            };
            gradientBar.ColorPreviewChanged += (_, _) => DisplayColor(gradientBar.PickedColor, moveMarker: false);
            gradientBar.PickCanceled += (_, _) => RestoreSelection();
        }

        private void LayoutTargetPicker()
        {
            int gap = Math.Max(6, lblSubtitle.Font.Height / 3);
            int left = lblSubtitle.Left + targetLabel.PreferredWidth + gap;
            int top = lblSubtitle.Top;
            devicePicker.SetBounds(left, top, Math.Max(1, gradientBar.Right - left), devicePicker.PreferredHeight);
            targetLabel.Location = new Point(lblSubtitle.Left, top + Math.Max(0,
                (devicePicker.Height - targetLabel.PreferredHeight) / 2));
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
            DisplayColor(color, moveMarker: true, hasTarget: selected is not null);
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
            SelectColor(clicked.SwatchColor);
        }

        // The user clicked somewhere on the rainbow bar
        private void gradientBar_ColorPicked(object sender, EventArgs e)
        {
            SelectColor(gradientBar.PickedColor, moveMarker: false);
        }

        private void btnCustomColor_Click(object sender, EventArgs e)
        {
            colorDialog.Color = pnlSelectedColor.FillColor;
            if (colorDialog.ShowDialog(FindForm()) == DialogResult.OK)
                SelectColor(colorDialog.Color);
        }

        private void MarkSelected(ColorSwatchButton? selected)
        {
            foreach (ColorSwatchButton swatch in GetSwatches())
            {
                if (swatch.Selected != (swatch == selected))
                    swatch.Selected = swatch == selected;
            }
        }

        private void SelectColor(Color color, bool moveMarker = true)
        {
            DisplayColor(color, moveMarker);
            if (ChangeRequested is { } change)
            {
                string hex = Hex(color);
                if (devicePicker.SelectedItem is Target target &&
                    targets.Any(item => item.Id == target.Id && item.Color != hex))
                    change(new(LightingAction.Color, DeviceId: target.Id, Color: hex));
            }
            else
                AppData.SetColorForAllRooms(color);
        }

        private void DisplayColor(Color color, bool moveMarker, bool hasTarget = true)
        {
            if (moveMarker)
                gradientBar.ShowColor(color);
            var swatch = hasTarget
                ? GetSwatches().FirstOrDefault(item => item.SwatchColor.ToArgb() == color.ToArgb())
                : null;
            MarkSelected(swatch);
            string colorName = hasTarget ? swatch?.Tag?.ToString() ?? Hex(color) : "No color lights";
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

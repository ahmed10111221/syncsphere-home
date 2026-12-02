using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WinFormsApp2.classes
{
    public static class UiRoundHelper
    {
        public static GraphicsPath GetRoundedPath(Rectangle rect, int radius) =>
            WinFormsApp2.Controls.RoundedUIHelper.CreatePath(rect, radius);

        public static void ApplyRoundedRegion(Control control, int radius) =>
            WinFormsApp2.Controls.RoundedUIHelper.Apply(control, radius);
    }
}

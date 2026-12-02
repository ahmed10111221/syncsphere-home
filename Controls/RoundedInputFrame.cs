using System.Drawing.Drawing2D;

namespace WinFormsApp2.Controls;

internal sealed class RoundedInputFrame : Control
{
    private readonly Control input;
    private bool arranging;

    internal RoundedInputFrame(Control input)
    {
        this.input = input;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Color.Transparent;
        TabStop = false;
        input.Enter += (_, _) => Invalidate();
        input.Leave += (_, _) => Invalidate();
        input.BackColorChanged += (_, _) => Invalidate();
        input.VisibleChanged += (_, _) => Invalidate();
        input.FontChanged += (_, _) => ArrangeInput();
        DpiChangedAfterParent += (_, _) => ArrangeInput();
        input.Dock = DockStyle.None;
        input.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        input.TabIndex = 0;
        if (input is TextBoxBase text)
            text.BorderStyle = BorderStyle.None;
        Controls.Add(input);
        ArrangeInput();
    }

    internal static void Wrap(Control input, int height)
    {
        if (input.Parent is not { } parent || parent is RoundedInputFrame)
            return;

        Rectangle old = input.Bounds;
        int index = parent.Controls.GetChildIndex(input);
        var anchor = input.Anchor;
        var tabIndex = input.TabIndex;

        parent.SuspendLayout();
        try
        {
            var frame = new RoundedInputFrame(input)
            {
                Bounds = new Rectangle(old.Location, new Size(old.Width, height)),
                Anchor = anchor,
                TabIndex = tabIndex
            };
            parent.Controls.Add(frame);
            parent.Controls.SetChildIndex(frame, index);
        }
        finally
        {
            parent.ResumeLayout(true);
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ArrangeInput();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < 2 || Height < 2 || !input.Visible)
            return;

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RoundedUIHelper.CreatePath(new RectangleF(.5f, .5f, Width - 1, Height - 1),
            RoundedUIHelper.ScaleRadius(this, RoundedUIHelper.InputRadius));
        using var fill = new SolidBrush(input.BackColor);
        using var outline = new Pen(Color.FromArgb(input.Focused ? 170 : 85, input.ForeColor));
        e.Graphics.FillPath(fill, path);
        e.Graphics.DrawPath(outline, path);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && input.Visible)
            input.Focus();
    }

    private void ArrangeInput()
    {
        if (arranging || input.Parent != this)
            return;

        arranging = true;
        try
        {
            int nativeHeight = input switch
            {
                TextBoxBase { Multiline: true } => Math.Max(1, Height - RoundedUIHelper.ScalePixels(this, 12)),
                TextBoxBase text => text.PreferredHeight,
                ComboBox combo => combo.PreferredHeight,
                _ => input.Height
            };
            int inset = Math.Min(RoundedUIHelper.ScalePixels(this, 12), Math.Max(0, (Width - 24) / 2));
            input.SetBounds(inset, Math.Max(0, (Height - nativeHeight) / 2),
                Math.Max(1, Width - inset * 2), nativeHeight);
        }
        finally
        {
            arranging = false;
        }
    }

}

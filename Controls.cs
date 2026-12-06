using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace SteelSeriesIndicator;

/// <summary>Flat, rounded button in Windows 11 style.</summary>
internal sealed class PillButton : Control
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Color Fill { get; set; } = Color.FromArgb(55, 55, 55);
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Color HoverFill { get; set; } = Color.FromArgb(70, 70, 70);
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Color TextColor { get; set; } = Color.White;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Color Border { get; set; } = Color.Empty;
    bool hover, down;

    public PillButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.PushButton;
    }

    // Screen readers / UI Automation can press the button
    protected override AccessibleObject CreateAccessibilityInstance() => new PressableAccessible(this, () => OnClick(EventArgs.Empty));

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode is Keys.Space or Keys.Enter) OnClick(EventArgs.Empty); base.OnKeyUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float k = DeviceDpi / 96f;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        var fill = hover ? HoverFill : Fill;
        if (down) fill = ControlPaint.Dark(fill, 0.05f);
        using (var b = new SolidBrush(fill)) Renderer.FillRounded(g, b, r, 4.5f * k);
        if (!Border.IsEmpty) using (var p = new Pen(Border)) Renderer.DrawRounded(g, p, r, 4.5f * k);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, TextColor, fill,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        if (Focused && ShowFocusCues)
            using (var p = new Pen(Color.FromArgb(120, TextColor)) { DashStyle = DashStyle.Dot })
                Renderer.DrawRounded(g, p, RectangleF.Inflate(r, -2.5f * k, -2.5f * k), 3 * k);
    }
}

/// <summary>Accessibility for the custom buttons: role "button", default action clicks.</summary>
internal sealed class PressableAccessible(Control owner, Action press) : Control.ControlAccessibleObject(owner)
{
    public override string DefaultAction => "Press";
    public override void DoDefaultAction() { if (Owner?.Enabled == true) press(); }
}

/// <summary>"Support me on Ko-fi" button in Ko-fi style (blue, cup with heart).</summary>
internal sealed class KofiButton : Control
{
    static readonly Color Blue = Color.FromArgb(0x29, 0xAB, 0xE0), BlueHover = Color.FromArgb(0x45, 0xBA, 0xEA);
    bool hover;
    readonly ToolTip tip = new();

    public KofiButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        Text = L.T("Unterstütze mich auf Ko-fi", "Support me on Ko-fi");
        AccessibleRole = AccessibleRole.PushButton;
        tip.SetToolTip(this, L.KofiUrl);
        Click += (_, _) => L.OpenKofi();
    }

    protected override AccessibleObject CreateAccessibilityInstance() => new PressableAccessible(this, () => OnClick(EventArgs.Empty));

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float k = DeviceDpi / 96f;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        var fill = hover ? BlueHover : Blue;
        using (var b = new SolidBrush(fill)) Renderer.FillRounded(g, b, r, Height / 2f);
        float ch = Height * 0.46f;
        Renderer.DrawKofiCup(g, new RectangleF(12 * k, (Height - ch) / 2f, ch * 1.3f, ch));
        var tr = new Rectangle((int)(12 * k + ch * 1.45f + 6 * k), 0, Width, Height);
        using var f = new Font(Font, FontStyle.Bold);
        TextRenderer.DrawText(g, Text, f, tr, Color.White, fill, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.Left);
    }

    protected override void Dispose(bool disposing) { if (disposing) tip.Dispose(); base.Dispose(disposing); }
}

/// <summary>Context menu colors for the dark theme.</summary>
internal sealed class DarkMenuColors : ProfessionalColorTable
{
    static readonly Color Back = Color.FromArgb(0x2B, 0x2B, 0x2B), Hover = Color.FromArgb(0x3D, 0x3D, 0x3D), Line = Color.FromArgb(0x45, 0x45, 0x45);
    public override Color ToolStripDropDownBackground => Back;
    public override Color ImageMarginGradientBegin => Back;
    public override Color ImageMarginGradientMiddle => Back;
    public override Color ImageMarginGradientEnd => Back;
    public override Color MenuBorder => Line;
    public override Color MenuItemBorder => Hover;
    public override Color MenuItemSelected => Hover;
    public override Color SeparatorDark => Line;
    public override Color SeparatorLight => Back;
}

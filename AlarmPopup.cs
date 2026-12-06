using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace SteelSeriesIndicator;

/// <summary>Warning popup at the bottom right (above the taskbar): "Charge your headset".</summary>
internal sealed class AlarmPopup : Form
{
    public event Action Snoozed;
    public event Action Dismissed;

    int battery;
    readonly Settings settings;
    readonly bool dark = Theme.DarkApps;
    readonly PillButton btnLater, btnOk;
    readonly System.Windows.Forms.Timer anim = new() { Interval = 15 };
    int animStep, targetY;
    float k = 1f;

    public AlarmPopup(int battery, Settings settings)
    {
        this.battery = battery;
        this.settings = settings;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        BackColor = dark ? Color.FromArgb(0x2B, 0x2B, 0x2B) : Color.FromArgb(0xFB, 0xFB, 0xFB);
        Text = L.T("Headset aufladen", "Charge your headset");

        btnLater = new PillButton { Text = L.T("Später erinnern", "Remind me later") };
        btnOk = new PillButton { Text = "OK" };
        btnLater.Click += (_, _) => { Snoozed?.Invoke(); Close(); };
        btnOk.Click += (_, _) => { Dismissed?.Invoke(); Close(); };
        Controls.Add(btnLater);
        Controls.Add(btnOk);
        anim.Tick += Animate;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE;
            return cp;
        }
    }

    // Warning color; if the alert threshold is still in the green range, show orange anyway
    Color Accent => settings.Scheme != ColorScheme.Gradient && !Theme.Warning(battery, settings)
        ? Theme.Orange(dark)
        : Theme.Level(battery, false, settings, dark);

    public void SetBattery(int pct) { battery = pct; Invalidate(); }

    public void Popup()
    {
        var area = Screen.PrimaryScreen.WorkingArea;
        k = (Native.GetDpiForWindow(Native.FindWindow("Shell_TrayWnd", null)) is var d and > 0 ? d : 96) / 96f;
        Font = new Font("Segoe UI", 13f * k, GraphicsUnit.Pixel);

        Size = new Size((int)(372 * k), (int)(136 * k));
        int bw = (int)(132 * k), bh = (int)(32 * k), m = (int)(18 * k);
        btnOk.Bounds = new Rectangle(Width - m - (int)(84 * k), Height - m - bh, (int)(84 * k), bh);
        btnLater.Bounds = new Rectangle(btnOk.Left - (int)(8 * k) - bw, btnOk.Top, bw, bh);
        btnLater.Font = btnOk.Font = Font;

        var accent = Accent;
        btnOk.Fill = accent; btnOk.HoverFill = ControlPaint.Light(accent, 0.25f);
        btnOk.TextColor = dark ? Color.FromArgb(20, 20, 20) : Color.White;
        btnLater.Fill = dark ? Color.FromArgb(0x3A, 0x3A, 0x3A) : Color.FromArgb(0xEC, 0xEC, 0xEC);
        btnLater.HoverFill = dark ? Color.FromArgb(0x46, 0x46, 0x46) : Color.FromArgb(0xE0, 0xE0, 0xE0);
        btnLater.TextColor = Theme.Text(dark);
        btnLater.Border = dark ? Color.FromArgb(0x48, 0x48, 0x48) : Color.FromArgb(0xD5, 0xD5, 0xD5);

        targetY = area.Bottom - Height - (int)(12 * k);
        Location = new Point(area.Right - Width - (int)(12 * k), targetY + (int)(14 * k));
        Opacity = 0;
        Show();
        Native.RoundCorners(Handle);
        Native.UseDarkTitleBar(Handle, dark);
        if (settings.AlarmSound) System.Media.SystemSounds.Exclamation.Play();
        animStep = 0;
        anim.Start();
    }

    void Animate(object sender, EventArgs e)
    {
        animStep++;
        double t = Math.Min(1, animStep / 14.0), ease = 1 - Math.Pow(1 - t, 3);
        Opacity = ease;
        Top = targetY + (int)((1 - ease) * 14 * k);
        if (t >= 1) anim.Stop();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var accent = Accent;
        float m = 18 * k;

        // accent stripe on the left
        using (var ab = new SolidBrush(accent)) g.FillRectangle(ab, 0, 0, 4 * k, Height);

        // large battery icon
        var body = new RectangleF(m + 2 * k, 24 * k, 40 * k, 20 * k);
        Renderer.DrawBattery(g, body, 1.6f * k, battery, accent, Theme.Text(dark), false, dark);

        float tx = 84 * k;
        using var title = new Font(Renderer.NumFont(1).FontFamily, 16 * k, FontStyle.Regular, GraphicsUnit.Pixel);
        using var sub = Renderer.TextFont(13 * k);
        using (var tb = new SolidBrush(Theme.Text(dark)))
            g.DrawString(Text, title, tb, tx, 15 * k);
        using (var tb = new SolidBrush(Theme.SubText(dark)))
            g.DrawString(L.T($"Dein Arctis Nova 5 hat nur noch {Renderer.Pct(battery)} Akku.\nBitte jetzt ans Ladekabel anschließen.",
                             $"Your Arctis Nova 5 is down to {Renderer.Pct(battery)} battery.\nPlease plug in the charging cable now."), sub, tb,
                new RectangleF(tx, 40 * k, Width - tx - m, 40 * k));
        using (var pb = new SolidBrush(accent))
        using (var big = Renderer.NumFont(13 * k))
        {
            var s = Renderer.Pct(battery);
            var sz = g.MeasureString(s, big);
            g.DrawString(s, big, pb, body.X + body.Width / 2 - sz.Width / 2 + 1.5f * k, body.Bottom + 5 * k);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) anim.Dispose();
        base.Dispose(disposing);
    }
}
